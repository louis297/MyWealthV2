using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.DueDiligence.File;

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

public class MakeRelianceFileCommandHandler : IRequestHandler<MakeRelianceFileCommand, DueDiligenceFileResult>
{
    public Task<DueDiligenceFileResult> Handle(MakeRelianceFileCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();

    /// <summary>R24: the id of the Customer and the UTC day, and no name of a person.</summary>
    public static string FileName(Guid customerId, DateTimeOffset madeAt, string extension) =>
        throw new NotImplementedException();
}
