using MyWealthV2.Application.AdvisoryFees.Accruals;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Fees.AdvisorySchedules;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Disclosure;

/// <summary>Advice-disclosure R1, R24 to R28, R36: <c>GET /users/customers/{customerId}/disclosures</c>.</summary>
[Authorize(Policy = Policies.AdviceRead)]
public record GetCustomerDisclosuresQuery(Guid CustomerId) : IRequest<CustomerDisclosuresDto>;

public class GetCustomerDisclosuresQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetCustomerDisclosuresQuery, CustomerDisclosuresDto>
{
    public async Task<CustomerDisclosuresDto> Handle(GetCustomerDisclosuresQuery request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var tenantId = customer.TenantId!.Value;
        var moment = await DisclosureMoment.ReadAsync(db, tenantId, [customer.Id], cancellationToken);
        var state = moment.StateOf(customer.Id);
        var lines = moment.LinesOf(customer.Id);
        var adviser = await db.Users.AsNoTracking().SingleAsync(user => user.Id == customer.AdviserId, cancellationToken);
        var feeScheduleChangedOn = DisclosureStates.FeeScheduleChangedOn(
            lines, await FirstDaysInEffectAsync(tenantId, cancellationToken));
        return new CustomerDisclosuresDto(
            state.Statement?.Number ?? 0,
            state.NatureAndScope.ToString(),
            state.Advice.ToString(),
            state.Sections.Select(entry => Section(entry, feeScheduleChangedOn)).ToList(),
            Adviser(adviser, state.Adviser),
            await DisclosureLineReader.RowsAsync(db, lines, cancellationToken));
    }

    /// <summary>R28: the first days of the advisory fee schedules of the Tenant that are in effect.</summary>
    private async Task<IReadOnlyList<DateOnly>> FirstDaysInEffectAsync(int tenantId, CancellationToken cancellationToken)
    {
        var today = AdvisoryFeeScheduleRules.Today(time);
        return (await AdvisoryFeeScheduleReader.OfTenantAsync(db, tenantId, null, cancellationToken))
            .Where(schedule => schedule.IsInEffect(today))
            .Select(schedule => schedule.EffectiveFrom)
            .ToList();
    }

    private static SectionDisclosureDto Section(SectionDisclosure entry, DateOnly? feeScheduleChangedOn)
    {
        var section = new SectionDisclosureDto(
            entry.Section.ToString(),
            entry.Stage.ToString(),
            entry.State.ToString(),
            entry.ChangedIn,
            entry.Given is { } line ? new SectionGivenDto(line.PublicId, line.StatementVersion!.Number, line.GivenOn) : null,
            entry.Changes.Select(version => new SectionChangeDto(version.Number, version.WrittenAt, version.ChangeNote)).ToList());
        return entry.Section == DisclosureSection.Fees
            ? new FeesDisclosureDto(
                section.Section, section.Stage, section.State, section.ChangedIn, section.Given, section.Changes, feeScheduleChangedOn)
            : section;
    }

    private static AdviserDisclosureDto Adviser(User person, AdviserDisclosure adviser) => new(
        new PersonRefDto(person.PublicId, person.Name),
        adviser.Statement?.Number ?? 0,
        adviser.Statement?.FinancialAdviser,
        adviser.Statement?.Reliability,
        adviser.State.ToString(),
        adviser.Statement?.ChangedIn,
        adviser.Given is { } line
            ? new AdviserGivenDto(line.PublicId, line.AdviserStatementVersion!.Number, line.GivenOn)
            : null);
}
