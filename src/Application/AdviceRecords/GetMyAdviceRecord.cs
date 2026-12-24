using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R40: <c>GET /users/me/advice-records/{adviceRecordId}</c>, one record of
/// <see cref="GetMyAdviceRecordsQuery"/>; any other → 404.</summary>
[Authorize(Policy = Policies.UsersMe)]
public sealed record GetMyAdviceRecordQuery(Guid AdviceRecordId) : IRequest<MyAdviceRecordDto>;

public class GetMyAdviceRecordQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyAdviceRecordQuery, MyAdviceRecordDto>
{
    public async Task<MyAdviceRecordDto> Handle(GetMyAdviceRecordQuery request, CancellationToken cancellationToken)
    {
        var customer = MyAdviceRecords.Caller(currentUser);
        var record = await AdviceRecordReader.StoredAsync(db, customer, request.AdviceRecordId, cancellationToken);
        if (record.Status != AdviceRecordStatus.Given)
        {
            throw new NotFoundException("Advice record", request.AdviceRecordId);
        }

        var item = await AdviceRecordReader.KeptItemAsync(db, record, cancellationToken);
        var replacesStands = await MyAdviceRecords.Of(db, customer)
            .AnyAsync(row => row.Id == record.ReplacesAdviceRecordId, cancellationToken);
        var document = await AdviceDocuments.OfRecordAsync(db, record.TenantId, record.PublicId, cancellationToken);
        return new MyAdviceRecordDto(
            item.Id,
            item.Status,
            item.Title,
            item.Scope,
            replacesStands ? item.Replaces : null,
            item.ReplacedBy,
            item.ChangeFromEarlier,
            item.FactFind,
            item.RiskProfile is { } profile
                ? new MyAdviceRiskProfileDto(profile.AssessmentId, profile.StatedOn, profile.Profile, profile.ProfileDescription)
                : null,
            item.NetWorth,
            item.Recommendations.Select(Recommendation).ToList(),
            item.Projections.Select(Projection).ToList(),
            item.OtherAdvice,
            item.Given is { } given
                ? new MyAdviceGivenDto(given.On, given.Channel, given.At, given.By.Name, given.Adviser.Name)
                : null,
            item.Decision is { } decision ? Decision(decision) : null,
            item.Decisions.Select(Decision).ToList(),
            document?.ToMyDto(),
            item.UpdatedAt);
    }

    private static MyAdviceRecommendationDto Recommendation(AdviceRecommendationDto row) => new(
        row.Id, row.Account, row.Action, row.Portfolio is { } portfolio ? Portfolio(portfolio) : null, row.HeldPortfolio, row.Goals,
        row.Reasons, row.Benefits, row.Risks, row.Alternatives, row.WhatChanges, row.DepartureReason, row.ProfileMatch);

    private static MyAdvicePortfolioDto Portfolio(AdvicePortfolioDto row) => new(
        row.Id, row.Name, row.BaseCurrency, row.Description, row.Objective, row.SuitedProfiles, row.PurposeStatedAt, row.Lines,
        row.AssetMix);

    private static MyAdviceProjectionDto Projection(GoalProjectionDto row) => new(
        row.Goal, row.Currency, row.Accounts, row.OtherAmount, row.ContributionPerYear, row.ReturnProfile, row.SpendingYears, row.Result);

    private static MyAdviceDecisionDto Decision(AdviceDecisionDto line) =>
        new(line.Outcome, line.DecidedOn, line.Channel, line.Note, line.RecordedAt);
}
