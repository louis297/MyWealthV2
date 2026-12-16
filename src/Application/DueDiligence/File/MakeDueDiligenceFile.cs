using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;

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
}

public class MakeDueDiligenceFileCommandHandler : IRequestHandler<MakeDueDiligenceFileCommand, DueDiligenceFileResult>
{
    public Task<DueDiligenceFileResult> Handle(MakeDueDiligenceFileCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
