using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation.Results;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence.File;

/// <summary>R15: the bytes of a file, its content type and its file name.</summary>
public sealed record DueDiligenceFileResult(byte[] Content, string ContentType, string FileName);

/// <summary>Due-diligence-file-and-register R15: <c>POST /users/customers/{customerId}/due-diligence/file</c>. A class
/// whose <see cref="ToString"/> names the Customer only, never the reason (R55).</summary>
[Authorize(Policy = Policies.DueDiligenceFile)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class MakeDueDiligenceFileCommand : IRequest<DueDiligenceFileResult>
{
    public const string CopiesMessage = "Copies must be true or false.";

    [JsonIgnore]
    public Guid CustomerId { get; set; }

    /// <summary>R15: optional, a boolean; read as a JSON value so that another value is refused at <c>errors.Copies</c>.</summary>
    public JsonElement? Copies { get; init; }

    public string? Reason { get; init; }

    /// <summary>R15: <c>false</c> when it is left out or null.</summary>
    [JsonIgnore]
    public bool WithCopies => Copies is { ValueKind: JsonValueKind.True };

    public override string ToString() => $"{nameof(MakeDueDiligenceFileCommand)} {{ CustomerId = {CustomerId} }}";
}

public class MakeDueDiligenceFileCommandValidator : AbstractValidator<MakeDueDiligenceFileCommand>
{
    public MakeDueDiligenceFileCommandValidator()
    {
        RuleFor(command => command.Reason)
            .Must(reason => CustomerRestriction.Text(reason, DueDiligenceFileExport.ReasonMaxLength) is not null)
            .WithMessage(DueDiligenceFileExport.ReasonMessage);
        RuleFor(command => command.Copies)
            .Must(copies => copies is null or { ValueKind: JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null })
            .WithMessage(MakeDueDiligenceFileCommand.CopiesMessage);
    }
}

public class MakeDueDiligenceFileCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    DueDiligenceFileReader reader,
    IIdentityDocumentStore store,
    IOptions<IdentityDocumentStorageOptions> storage)
    : IRequestHandler<MakeDueDiligenceFileCommand, DueDiligenceFileResult>
{
    public const string CopiesTooLargeMessage =
        "The copies of this customer are larger than this host puts in one archive. Make the file without copies and open each copy on its own.";

    public async Task<DueDiligenceFileResult> Handle(MakeDueDiligenceFileCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var items = await reader.ReadAsync(request.CustomerId, cancellationToken);
        var caller = currentUser.Person!;
        var madeAt = timeProvider.GetUtcNow();
        var reason = CustomerRestriction.Text(request.Reason, DueDiligenceFileExport.ReasonMaxLength)!;
        if (!request.WithCopies)
        {
            var pdf = DueDiligenceFilePdf.Render(DueDiligenceFile.Build(items, caller.Name, madeAt, reason, null));

            // R17: the row is committed before the first byte of the response is sent.
            db.DueDiligenceFileExports.Add(DueDiligenceFileExport.Record(
                customer.TenantId!.Value, customer.Id, caller.Id, caller.Name, madeAt, reason, false, 0, 0));
            await db.SaveChangesAsync(cancellationToken);
            return new DueDiligenceFileResult(pdf, "application/pdf", FileName(request.CustomerId, madeAt, "pdf"));
        }

        // R16: the copies add up to at most the limit of the host, by their stored sizes; above it nothing is recorded.
        var copies = DueDiligenceFile.CopiesOf(items);
        if (copies.Sum(copy => (long)copy.Copy.SizeBytes) > storage.Value.MaxArchiveBytes)
        {
            throw new ValidationException([new ValidationFailure("Copies", CopiesTooLargeMessage)]);
        }

        var ids = copies.Select(copy => copy.Copy.Id).ToList();
        var stored = await db.IdentityDocuments.AsNoTracking()
            .SelectMany(document => document.Files)
            .Where(file => ids.Contains(file.PublicId))
            .ToDictionaryAsync(file => file.PublicId, cancellationToken);
        var included = new List<(FileCopy Copy, IdentityDocumentFile File, byte[] Bytes)>();
        foreach (var copy in copies)
        {
            // R16: read and checked against its stored hash, as a download is; a copy that cannot be read is left out.
            if (!stored.TryGetValue(copy.Copy.Id, out var file))
            {
                continue;
            }

            var bytes = await store.OpenReadAsync(file.StorageKey, cancellationToken);
            if (bytes is not null && SHA256.HashData(bytes).AsSpan().SequenceEqual(file.Sha256))
            {
                included.Add((copy, file, bytes));
            }
        }

        var archiveCopies = new FileArchiveCopies(included.Select(row => row.Copy.Copy.Id).ToHashSet(), copies.Count - included.Count);
        var content = DueDiligenceFile.Build(items, caller.Name, madeAt, reason, archiveCopies);
        var zip = DueDiligenceFileArchive.Pack(
            DueDiligenceFilePdf.Render(content),
            included.Select(row => (row.Copy.ArchiveName, row.Bytes)).ToList());

        // R16, R17: the row and a recorded read of each copy put in, committed before the first byte is sent.
        db.DueDiligenceFileExports.Add(DueDiligenceFileExport.Record(
            customer.TenantId!.Value, customer.Id, caller.Id, caller.Name, madeAt, reason, true, included.Count, archiveCopies.Missing));
        foreach (var (_, file, _) in included)
        {
            db.DocumentReads.Add(DocumentRead.OfCopy(customer.TenantId!.Value, file.DocumentId, file.Id, caller.Id, madeAt));
        }

        await db.SaveChangesAsync(cancellationToken);
        return new DueDiligenceFileResult(zip, "application/zip", FileName(request.CustomerId, madeAt, "zip"));
    }

    /// <summary>R15: the id of the Customer and the UTC day, and no name of a person.</summary>
    public static string FileName(Guid customerId, DateTimeOffset madeAt, string extension) =>
        $"due-diligence-file-{customerId:D}-{madeAt.UtcDateTime:yyyyMMdd}.{extension}";
}
