using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.NetWorth;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.AdviceRecords;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.AdviceRecords;

/// <summary>Advice-records R19, R21 to R29: <c>POST …/advice-records/{adviceRecordId}/give</c>. A person says that the advice was
/// given to the Customer: the record keeps what it rests on, and its content never changes again.</summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class GiveAdviceRecordCommand : AdviceRecordCommand
{
    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its key.</summary>
    public string? GivenOn { get; init; }

    public string? Channel { get; init; }

    /// <summary>R25: the Adviser who gave the advice, when that is not the Adviser of the Customer now.</summary>
    public Guid? AdviserId { get; init; }
}

public class GiveAdviceRecordCommandValidator : AdviceRecordCommandValidator<GiveAdviceRecordCommand>
{
    public GiveAdviceRecordCommandValidator(TimeProvider time)
    {
        RuleFor(command => command.GivenOn)
            .Must(sent => AdviceRecordDocuments.Day(sent) is { } day
                          && day >= AdviceRecordContent.EarliestDay
                          && day <= AdviceRecordDocuments.LatestDay(time))
            .WithMessage(AdviceRecord.GivenOnMessage);
        RuleFor(command => command.Channel)
            .Must(channel => AdviceRecordDocuments.Name<AdviceChannel>(channel) is not null)
            .WithMessage(AdviceRecord.ChannelMessage);
    }
}

public class GiveAdviceRecordCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IMarketData marketData,
    IFxRate fxRates,
    ICurrencyCatalog currencies,
    GoalProjectionReader goalProjections,
    TimeProvider time)
    : IRequestHandler<GiveAdviceRecordCommand>
{
    public Task Handle(GiveAdviceRecordCommand request, CancellationToken cancellationToken) =>
        db.ExecuteInTransactionAsync(async token =>
        {
            db.ClearTrackedChanges();

            // R25: under the lock two gives cannot both replace one record, and no assessment is recorded in between.
            await db.LockTenantAsync(currentUser.TenantId!.Value, token);
            var (customer, record) = await AdviceRecordWrites.LoadAsync(db, currentUser, request, token);
            AdviceRecordWrites.ThrowIfAny(record.StatusRefusal(AdviceRecordStatus.InPreparation, "given"));

            var named = request.AdviserId is { } adviserId
                ? await NamedAdviser.ReadAsync(db, currentUser, adviserId, token)
                : null;

            // The fact find first and tracked: a write of it that comes after this read makes the save a 409.
            var factFind = await db.FactFinds.Include(row => row.Versions)
                .SingleOrDefaultAsync(row => row.CustomerId == customer.Id && row.TenantId == customer.TenantId, token);
            var moment = await AdviceMoment.ReadAsync(db, record.TenantId, [record], token, named?.Id);
            var givenOn = AdviceRecordDocuments.Day(request.GivenOn)!.Value;
            var projections = await goalProjections.ForGiveAsync(record, token);
            AdviceRecordWrites.ThrowIfAny([.. record.GiveRefusals(moment.BasisOf(record, projections), givenOn)]);

            // Advice-disclosure R32: after every other check of a give, and on the day of the advice.
            if (DisclosureGate.Check(
                    moment.DisclosureSettings, moment.DisclosureOf(record, givenOn), moment.DisclosureOf(record)) is { } failure)
            {
                throw new DisclosureRequiredException(failure);
            }

            var netWorth = await NetWorthReader.ReadAsync(
                db, marketData, fxRates, currencies, time, record.TenantId, customer.Id, assignedAdviserId: null, token);
            var basis = await moment.KeptBasisAsync(record, givenOn, FactFindNetWorthDto.From(netWorth), projections, token);
            var by = currentUser.Person!;
            var adviser = named is not null
                ? new AdvicePerson(named.Id, named.Name)
                : await db.Users.AsNoTracking().IgnoreQueryFilters()
                    .Where(user => user.Id == customer.AdviserId)
                    .Select(user => new AdvicePerson(user.Id, user.Name))
                    .SingleAsync(token);
            var at = time.GetUtcNow();
            record.Give(
                basis,
                givenOn,
                AdviceRecordDocuments.Name<AdviceChannel>(request.Channel)!.Value,
                new AdvicePerson(by.Id, by.Name),
                adviser,
                at);
            if (factFind is not null)
            {
                // R28: the version stays as it is from here, and a write that read the fact find before now is stale.
                factFind.Keep(at);
                db.MarkModified(factFind);
            }

            // Advice-review R26: the reasons that this advice answers.
            await AdviceReviewClosings.NewAdviceAsync(db, record, AdviceReviewCaller.Of(currentUser), at, token);
            await AdviceRecordWrites.SaveAsync(db, token);
        }, cancellationToken);
}
