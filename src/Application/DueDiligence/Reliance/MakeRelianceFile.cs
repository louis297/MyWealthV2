using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence.File;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R24: <c>POST /users/customers/{customerId}/due-diligence/reliance-file</c>. A class
/// whose <see cref="ToString"/> names the Customer only, never the reason (R37).</summary>
[Authorize(Policy = Policies.DueDiligenceFile)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class MakeRelianceFileCommand : IRequest<DueDiligenceFileResult>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public Guid? Arrangement { get; init; }

    /// <summary>R24: optional, a boolean; read as a JSON value so that another value is refused at <c>errors.Copies</c>.</summary>
    public JsonElement? Copies { get; init; }

    /// <summary>R24: a day as <c>yyyy-MM-dd</c>, or null.</summary>
    public string? RequestedOn { get; init; }

    public string? Reason { get; init; }

    /// <summary>R24: <c>false</c> when it is left out or null.</summary>
    [JsonIgnore]
    public bool WithCopies => Copies is { ValueKind: JsonValueKind.True };

    public override string ToString() => $"{nameof(MakeRelianceFileCommand)} {{ CustomerId = {CustomerId} }}";
}

public class MakeRelianceFileCommandValidator : AbstractValidator<MakeRelianceFileCommand>
{
    public const string RequestedOnMessage =
        "RequestedOn must be a date from 1900-01-01 to the day after the current UTC day.";

    public MakeRelianceFileCommandValidator(TimeProvider time)
    {
        // R37: every message names the field and the rule, never the value sent.
        RuleFor(command => command.Arrangement).NotNull().WithMessage(MakeRelianceFileCommandHandler.ArrangementMessage);
        RuleFor(command => command.Reason)
            .Must(reason => CustomerRestriction.Text(reason, DueDiligenceFileExport.ReasonMaxLength) is not null)
            .WithMessage(DueDiligenceFileExport.ReasonMessage);
        RuleFor(command => command.Copies)
            .Must(copies => copies is null or { ValueKind: JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null })
            .WithMessage(MakeDueDiligenceFileCommand.CopiesMessage);
        RuleFor(command => command.RequestedOn)
            .Must(day => day is null
                         || (DueDiligenceBodies.TryParseDay(day, out var requestedOn)
                             && EvidenceDays.IsTypedDay(requestedOn!.Value, EvidenceReader.Today(time))))
            .WithMessage(RequestedOnMessage);
    }
}

public class MakeRelianceFileCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    RelianceFileReader reader,
    IIdentityDocumentStore store,
    IOptions<IdentityDocumentStorageOptions> storage)
    : IRequestHandler<MakeRelianceFileCommand, DueDiligenceFileResult>
{
    public const string ArrangementMessage =
        "Arrangement must be an outward reliance arrangement of the firm that has not ended.";

    public const string StatusMessage = "A reliance file is made for a customer whose due diligence record is approved.";

    /// <summary>R27: the name of the PDF in an archive.</summary>
    public const string PdfName = "reliance-file.pdf";

    public async Task<DueDiligenceFileResult> Handle(MakeRelianceFileCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);

        // R24: an outward arrangement of the Tenant in force, found under the tenant filter.
        var arrangement = await db.RelianceArrangements.AsNoTracking()
            .SingleOrDefaultAsync(row => row.PublicId == request.Arrangement, cancellationToken);
        if (arrangement is not { Direction: RelianceDirection.Outward, InForce: true })
        {
            throw new ValidationException([new ValidationFailure("Arrangement", ArrangementMessage)]);
        }

        // R24: the record is approved (due-diligence-decision R5).
        var record = await reader.RecordAsync(request.CustomerId, cancellationToken);
        if (record.Status != nameof(DueDiligenceSubmissionStatus.Approved) || record.Approved is null)
        {
            throw new ValidationException([new ValidationFailure("Status", StatusMessage)]);
        }

        var content = await reader.ReadAsync(request.CustomerId, record, cancellationToken);
        var caller = currentUser.Person!;
        var madeAt = timeProvider.GetUtcNow();
        var reason = CustomerRestriction.Text(request.Reason, DueDiligenceFileExport.ReasonMaxLength)!;
        DueDiligenceBodies.TryParseDay(request.RequestedOn, out var requestedOn);
        if (!request.WithCopies)
        {
            var pdf = DueDiligenceFilePdf.Render(RelianceFile.Build(content, arrangement.FirmName, madeAt, null));

            // R28: the row is committed before the first byte of the response is sent.
            db.DueDiligenceFileExports.Add(DueDiligenceFileExport.RecordReliance(
                customer.TenantId!.Value, customer.Id, caller.Id, caller.Name, madeAt, reason, false, 0, 0, arrangement, requestedOn));
            await db.SaveChangesAsync(cancellationToken);
            return new DueDiligenceFileResult(pdf, "application/pdf", FileName(request.CustomerId, madeAt, "pdf"));
        }

        // R27: the copies of the printed documents add up to at most the limit of the host, by their stored sizes.
        var copies = content.Documents.SelectMany(document => document.Copies).ToList();
        if (copies.Sum(copy => (long)copy.SizeBytes) > storage.Value.MaxArchiveBytes)
        {
            throw new ValidationException(
                [new ValidationFailure("Copies", MakeDueDiligenceFileCommandHandler.CopiesTooLargeMessage)]);
        }

        var ids = copies.Select(copy => copy.Id).ToList();
        var stored = await db.IdentityDocuments.AsNoTracking()
            .SelectMany(document => document.Files)
            .Where(file => ids.Contains(file.PublicId))
            .ToDictionaryAsync(file => file.PublicId, cancellationToken);
        var included = new List<(RelianceFileCopy Copy, IdentityDocumentFile File, byte[] Bytes)>();
        foreach (var copy in copies)
        {
            // R27: read and checked against its stored hash; a copy that cannot be read is left out.
            if (!stored.TryGetValue(copy.Id, out var file))
            {
                continue;
            }

            var bytes = await store.OpenReadAsync(file.StorageKey, cancellationToken);
            if (bytes is not null && SHA256.HashData(bytes).AsSpan().SequenceEqual(file.Sha256))
            {
                included.Add((copy, file, bytes));
            }
        }

        var archiveCopies = new FileArchiveCopies(included.Select(row => row.Copy.Id).ToHashSet(), copies.Count - included.Count);
        var zip = DueDiligenceFileArchive.Pack(
            DueDiligenceFilePdf.Render(RelianceFile.Build(content, arrangement.FirmName, madeAt, archiveCopies)),
            included.Select(row => (row.Copy.ArchiveName, row.Bytes)).ToList(),
            PdfName);

        // R27, R28: the row and a recorded read of each copy put in, committed before the first byte is sent.
        db.DueDiligenceFileExports.Add(DueDiligenceFileExport.RecordReliance(
            customer.TenantId!.Value, customer.Id, caller.Id, caller.Name, madeAt, reason, true, included.Count,
            archiveCopies.Missing, arrangement, requestedOn));
        foreach (var (_, file, _) in included)
        {
            db.DocumentReads.Add(DocumentRead.OfCopy(customer.TenantId!.Value, file.DocumentId, file.Id, caller.Id, madeAt));
        }

        await db.SaveChangesAsync(cancellationToken);
        return new DueDiligenceFileResult(zip, "application/zip", FileName(request.CustomerId, madeAt, "zip"));
    }

    /// <summary>R24: the id of the Customer and the UTC day, and no name of a person.</summary>
    public static string FileName(Guid customerId, DateTimeOffset madeAt, string extension) =>
        $"reliance-file-{customerId:D}-{madeAt.UtcDateTime:yyyyMMdd}.{extension}";
}
