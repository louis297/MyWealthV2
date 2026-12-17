using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>Due-diligence-reliance R8: <c>POST /reliance-arrangements</c>. A class whose <see cref="ToString"/> names
/// nothing of the body (R37).</summary>
[Authorize(Policy = Policies.RelianceArrangementsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CreateRelianceArrangementCommand : IRequest<Guid>
{
    public string? Direction { get; init; }

    public string? Basis { get; init; }

    public string? FirmName { get; init; }

    public string? Country { get; init; }

    public string? Registration { get; init; }

    public string? AgreedOn { get; init; }

    public string? Note { get; init; }

    public override string ToString() => nameof(CreateRelianceArrangementCommand);
}

/// <summary>R11: <c>GET /reliance-arrangements</c>, with its filters as typed.</summary>
[Authorize(Policy = RelianceArrangementReads.Policy)]
public class GetRelianceArrangementsQuery : IRequest<PagedList<RelianceArrangementDto>>
{
    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 20;

    public string? Direction { get; init; }

    public string? Status { get; init; }

    public string? Basis { get; init; }

    public string? Search { get; init; }

    public override string ToString() => nameof(GetRelianceArrangementsQuery);
}

/// <summary>R11: <c>GET /reliance-arrangements/{id}</c>.</summary>
[Authorize(Policy = RelianceArrangementReads.Policy)]
public record GetRelianceArrangementQuery(Guid Id) : IRequest<RelianceArrangementDto>;

/// <summary>R1: who reads the arrangements: a holder of the permission, and everyone who prepares records.</summary>
public static class RelianceArrangementReads
{
    public const string Policy = Policies.RelianceArrangementsManage + "," + Policies.CustomersManage + ","
                                 + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage;
}

/// <summary>R11: a person as the arrangement kept them.</summary>
public sealed record RelianceArrangementPersonDto(Guid Id, string Name);

/// <summary>R11: the end of an arrangement.</summary>
public sealed record RelianceArrangementEndDto(DateOnly On, RelianceArrangementPersonDto By, DateTimeOffset At, string Note);

/// <summary>R11: the item of an arrangement. It names no Customer.</summary>
public sealed record RelianceArrangementDto(
    Guid Id,
    string Direction,
    string Basis,
    string FirmName,
    string Country,
    string CountryName,
    string? Registration,
    DateOnly AgreedOn,
    string? Note,
    string Status,
    RelianceArrangementPersonDto CreatedBy,
    DateTimeOffset CreatedAt,
    RelianceArrangementEndDto? Ended,
    int VerificationsInForce,
    int RecordsAwaited,
    int FilesMade,
    string RowVersion);

public class CreateRelianceArrangementCommandHandler
    : IRequestHandler<CreateRelianceArrangementCommand, Guid>
{
    public Task<Guid> Handle(CreateRelianceArrangementCommand request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class GetRelianceArrangementsQueryHandler
    : IRequestHandler<GetRelianceArrangementsQuery, PagedList<RelianceArrangementDto>>
{
    public Task<PagedList<RelianceArrangementDto>> Handle(GetRelianceArrangementsQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}

public class GetRelianceArrangementQueryHandler
    : IRequestHandler<GetRelianceArrangementQuery, RelianceArrangementDto>
{
    public Task<RelianceArrangementDto> Handle(GetRelianceArrangementQuery request, CancellationToken cancellationToken) =>
        throw new NotImplementedException();
}
