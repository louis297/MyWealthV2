using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.RiskProfiles;

/// <summary>Risk-profiles R31: <c>GET /users/me/risk-profile</c>, the caller's own risk profile when the caller is a Customer;
/// any other role → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyRiskProfileQuery : IRequest<MyRiskProfileDto>;

public class GetMyRiskProfileQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyRiskProfileQuery, MyRiskProfileDto>
{
    public async Task<MyRiskProfileDto> Handle(GetMyRiskProfileQuery request, CancellationToken cancellationToken)
    {
        var customer = MyRiskProfile.Customer(currentUser, "Risk profile");
        var lines = await MyRiskProfile.LinesAsync(db, customer, cancellationToken);
        var current = lines.SingleOrDefault(line => line.Current);
        return new MyRiskProfileDto(
            current is null
                ? null
                : MyRiskProfileAssessmentDto.From(await RiskProfileReader.ItemAsync(db, customer, current, cancellationToken)),
            lines);
    }
}

/// <summary>Risk-profiles R31: <c>GET /users/me/risk-profile/assessments/{assessmentId}</c>, one assessment of the caller's own.
/// A withdrawn one → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyRiskProfileAssessmentQuery(Guid AssessmentId) : IRequest<MyRiskProfileAssessmentDto>;

public class GetMyRiskProfileAssessmentQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyRiskProfileAssessmentQuery, MyRiskProfileAssessmentDto>
{
    public async Task<MyRiskProfileAssessmentDto> Handle(
        GetMyRiskProfileAssessmentQuery request, CancellationToken cancellationToken)
    {
        var customer = MyRiskProfile.Customer(currentUser, "Risk profile assessment");
        var lines = await MyRiskProfile.LinesAsync(db, customer, cancellationToken);
        var line = lines.SingleOrDefault(row => row.Id == request.AssessmentId)
                   ?? throw new NotFoundException("Risk profile assessment", request.AssessmentId);
        return MyRiskProfileAssessmentDto.From(await RiskProfileReader.ItemAsync(db, customer, line, cancellationToken));
    }
}

/// <summary>Risk-profiles R31: what the two reads of the Customer share.</summary>
internal static class MyRiskProfile
{
    /// <summary>The caller, who is a Customer; else 404.</summary>
    public static User Customer(ICurrentUser currentUser, string name) =>
        currentUser.Role == UserRole.Customer && currentUser.Person is { } person
            ? person
            : throw new NotFoundException(name, currentUser.PublicId ?? Guid.Empty);

    /// <summary>The lines of the assessments in force: a withdrawn one is in no read of the Customer.</summary>
    public static async Task<IReadOnlyList<RiskProfileAssessmentLineDto>> LinesAsync(
        IApplicationDbContext db, User customer, CancellationToken cancellationToken) =>
        (await RiskProfileReader.LinesAsync(db, customer, cancellationToken)).Where(line => !line.Withdrawn).ToList();
}
