using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;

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
    DueDiligenceFileReader reader)
    : IRequestHandler<MakeDueDiligenceFileCommand, DueDiligenceFileResult>
{
    public async Task<DueDiligenceFileResult> Handle(MakeDueDiligenceFileCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        if (request.WithCopies)
        {
            throw new NotImplementedException("The archive of a file is not built yet.");
        }

        var items = await reader.ReadAsync(request.CustomerId, cancellationToken);
        var caller = currentUser.Person!;
        var madeAt = timeProvider.GetUtcNow();
        var export = DueDiligenceFileExport.Record(
            customer.TenantId!.Value, customer.Id, caller.Id, caller.Name, madeAt, request.Reason, false, 0, 0);
        var content = DueDiligenceFile.Build(items, caller.Name, madeAt, export.Reason, null);
        var pdf = DueDiligenceFilePdf.Render(content);

        // R17: the row is committed before the first byte of the response is sent.
        db.DueDiligenceFileExports.Add(export);
        await db.SaveChangesAsync(cancellationToken);
        return new DueDiligenceFileResult(pdf, "application/pdf", FileName(request.CustomerId, madeAt, "pdf"));
    }

    /// <summary>R15: the id of the Customer and the UTC day, and no name of a person.</summary>
    public static string FileName(Guid customerId, DateTimeOffset madeAt, string extension) =>
        $"due-diligence-file-{customerId:D}-{madeAt.UtcDateTime:yyyyMMdd}.{extension}";
}
