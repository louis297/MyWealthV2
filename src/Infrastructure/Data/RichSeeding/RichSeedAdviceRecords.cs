using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.AdviceReviews;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.GoalProjections;
using MyWealthV2.Application.Portfolios.Commands.LinkAssignmentAdvice;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R40: advice records of the first three Customers of the Custodial accounts, in each state a record can have,
/// written and given by their Adviser through the commands of the feature, and the advice links of two assignments. Every text
/// is invented (roadmap P10). It runs after the portfolios are assigned (R25). The two Customers whose advice is in force get a
/// review of it (advice-review R49).
/// </summary>
public static class RichSeedAdviceRecords
{
    private const string Currency = "NZD";

    public const string AssignmentNote = "Sample data: the customer chose this portfolio and asked for no advice.";

    /// <summary>Advice-review R49: the note of the reason a person raised, and that of the decision that closed it.</summary>
    public const string ReviewReasonNote = "Sample data: an invented reason.";

    public const string NoNewAdviceNote = "Sample data: an invented review.";

    public static async Task RunAsync(
        IServiceProvider services,
        SeedWindow window,
        IReadOnlyList<RichSeedCustodial.OpenedAccount> accounts,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var equities = await PortfolioAsync(services, RichSeedTrading.PortfolioNames[0], cancellationToken);
        var income = await PortfolioAsync(services, RichSeedTrading.PortfolioNames[1], cancellationToken);

        // The first Customer has no risk profile: advice given under the wrong name, and withdrawn.
        var first = new Writer(services, actor, directory, accounts[0], window.RunDay);
        var mistaken = await first.OpenAsync(new OpenAdviceRecordCommand
        {
            Title = "A long-term account in United States shares",
            Scope = Scope(window.RunDay.AddDays(-12)),
            Recommendations =
            [
                new AdviceRecommendationBody
                {
                    Action = nameof(AdviceAction.Assign),
                    PortfolioId = equities,
                    Reasons = "The money is not needed for twenty years.",
                    Risks = "The value can fall by a third or more in a bad year."
                }
            ]
        }, cancellationToken);
        await first.GiveAsync(mistaken, daysAgo: 10, AdviceChannel.Email, cancellationToken);
        await first.SendAsync(mistaken, version => new WithdrawAdviceRecordCommand
        {
            Note = "Sample data: given under the wrong customer.",
            RowVersion = version
        }, cancellationToken);

        // The second is set to Balanced: a departure with its reason, which waits for the Customer's decision, and a record being
        // written. It is the one of the three whose fact find names goals, so both hold a projection (goal-projections R40).
        var second = new Writer(services, actor, directory, accounts[1], window.RunDay);
        var goals = await second.GoalsAsync(2, cancellationToken);
        var departure = await second.OpenAsync(new OpenAdviceRecordCommand
        {
            Title = "A small part of your savings in United States shares",
            Scope = Scope(window.RunDay.AddDays(-8)),
            Recommendations =
            [
                new AdviceRecommendationBody
                {
                    Action = nameof(AdviceAction.Assign),
                    PortfolioId = equities,
                    GoalIds = [goals[0]],
                    Reasons = "This part of your savings is for retirement, and you hold no shares outside New Zealand.",
                    Benefits = "Higher expected growth on this part, and companies you cannot buy in New Zealand.",
                    Risks = "The value can fall by a third or more in a bad year, and it moves with the United States dollar.",
                    Alternatives = "Adding to the account you have, which would leave all of your shares in one country.",
                    DepartureReason = "Your risk profile is Balanced, and our firm states this portfolio for Growth. It would be about a tenth of what you own."
                }
            ],
            Projections = await second.ProjectionsAsync(new GoalProjectionBody
            {
                GoalId = goals[0],
                Currency = Currency,
                AccountIds = [accounts[1].Id],
                ContributionPerYear = await second.SavingsPerYearAsync(cancellationToken),
                ReturnProfile = "Balanced",
                SpendingYears = 25
            }, cancellationToken),
            OtherAdvice = "Keep three months of spending at the bank before you add to this account.",
            Conduct = new AdviceConductBody
            {
                Conflicts = "Our firm earns its fee on what is held here. We compared this with paying off the car loan first, and wrote down why not.",
                ExtraCare = null
            }
        }, cancellationToken);
        await second.GiveAsync(departure, daysAgo: 6, AdviceChannel.VideoCall, cancellationToken);
        await actor.SendAsync(
            second.Adviser, new LinkAssignmentAdviceCommand { AdviceNote = AssignmentNote }.For(accounts[1].Id), cancellationToken);

        await second.OpenAsync(new OpenAdviceRecordCommand
        {
            Title = "Income from New Zealand companies",
            Scope = Scope(window.RunDay.AddDays(-1)),
            Recommendations =
            [
                new AdviceRecommendationBody
                {
                    Action = nameof(AdviceAction.Assign),
                    PortfolioId = income,
                    Reasons = "You asked for some income in New Zealand dollars.",
                    Risks = "All of it is in the shares of three companies, so the value can fall a long way."
                }
            ],
            Projections = await second.ProjectionsAsync(new GoalProjectionBody
            {
                GoalId = goals[1],
                Currency = Currency,
                OtherAmount = 25_000m,
                ReturnProfile = "Growth"
            }, cancellationToken)
        }, cancellationToken);

        // The third is set to Aggressive: advice, and the review that replaces it and says Keep.
        var third = new Writer(services, actor, directory, accounts[2], window.RunDay);
        var start = await third.OpenAsync(new OpenAdviceRecordCommand
        {
            Title = "Investing your savings for the long term",
            Scope = Scope(window.RunDay.AddDays(-24)),
            Recommendations =
            [
                new AdviceRecommendationBody
                {
                    Action = nameof(AdviceAction.Assign),
                    PortfolioId = equities,
                    Reasons = "You will leave most of this money for twenty years or more, and you want it to grow.",
                    Benefits = "Higher expected growth over twenty years than bonds or a bank account.",
                    Risks = "The value can fall by a third or more in a bad year, and may take some years to recover.",
                    Alternatives = "A portfolio of New Zealand companies that pay dividends, which grows less."
                }
            ]
        }, cancellationToken);
        await third.GiveAsync(start, daysAgo: 21, AdviceChannel.InPerson, cancellationToken);

        var review = await third.OpenAsync(new OpenAdviceRecordCommand
        {
            Title = "Your account after its first review",
            Scope = Scope(window.RunDay.AddDays(-5)),
            Replaces = start,
            ChangeFromEarlier = "Nothing changes for your account. We looked at it again after you told us when you will use a small part of the money.",
            Recommendations =
            [
                new AdviceRecommendationBody
                {
                    AccountId = accounts[2].Id,
                    Action = nameof(AdviceAction.Keep),
                    Reasons = "The part you will use in eight years is small, and the rest stays invested for much longer.",
                    Risks = "The value can fall by a third or more in a bad year, also in the year you use the first part."
                }
            ]
        }, cancellationToken);
        await third.GiveAsync(review, daysAgo: 4, AdviceChannel.Phone, cancellationToken);
        await third.SendAsync(review, version => new RecordAdviceDecisionCommand
        {
            Outcome = nameof(AdviceOutcome.Accepted),
            DecidedOn = Day(window.RunDay.AddDays(-3)),
            Channel = nameof(AdviceChannel.Phone),
            Understanding = "The customer said in their own words what a fall of a third would mean for them.",
            RowVersion = version
        }, cancellationToken);
        await actor.SendAsync(
            third.Adviser,
            new LinkAssignmentAdviceCommand { RecommendationId = await third.RecommendationAsync(review, cancellationToken) }.For(accounts[2].Id),
            cancellationToken);

        // Advice-review R49: the second told the firm of one thing more, so the check asks a person to look at the departure;
        // the third was looked at and needed no new advice.
        await second.AddToFactFindAsync(cancellationToken);
        await second.CheckReviewAsync(cancellationToken);
        await third.ReviewWithNoNewAdviceAsync(cancellationToken);
    }

    /// <summary>What the Adviser of one Customer writes.</summary>
    private sealed class Writer(
        IServiceProvider services,
        IRichSeedActor actor,
        RichSeedPeopleDirectory directory,
        RichSeedCustodial.OpenedAccount account,
        DateOnly runDay)
    {
        private readonly Guid _customer = directory[account.CustomerEmail];

        public Guid Adviser { get; } = directory[account.AdviserEmail];

        public Task<Guid> OpenAsync(OpenAdviceRecordCommand command, CancellationToken cancellationToken) =>
            actor.SendAsync(Adviser, command.For(_customer), cancellationToken);

        public Task GiveAsync(Guid record, int daysAgo, AdviceChannel channel, CancellationToken cancellationToken) =>
            SendAsync(record, version => new GiveAdviceRecordCommand
            {
                GivenOn = Day(runDay.AddDays(-daysAgo)),
                Channel = channel.ToString(),
                RowVersion = version
            }, cancellationToken);

        /// <summary>Sends a step on a stored record, with the row version it has now.</summary>
        public async Task SendAsync<T>(Guid record, Func<string, T> command, CancellationToken cancellationToken)
            where T : AdviceRecordCommand
        {
            var version = await ReadAsync(
                db => db.AdviceRecords.Where(row => row.PublicId == record).Select(row => row.RowVersion).SingleAsync(cancellationToken));
            await actor.SendAsync(Adviser, command(Convert.ToBase64String(version)).For(_customer, record), cancellationToken);
        }

        public Task<Guid> RecommendationAsync(Guid record, CancellationToken cancellationToken) =>
            ReadAsync(db => db.AdviceRecords.Where(row => row.PublicId == record)
                .SelectMany(row => row.Recommendations)
                .Select(row => row.PublicId)
                .SingleAsync(cancellationToken));

        /// <summary>The first goals of the Customer's fact find.</summary>
        public Task<List<Guid>> GoalsAsync(int count, CancellationToken cancellationToken) =>
            ReadAsync(db => db.FactFinds
                .Where(row => db.DomainUsers.Any(user => user.Id == row.CustomerId && user.PublicId == _customer))
                .SelectMany(row => row.Versions)
                .SelectMany(version => version.Goals)
                .OrderBy(statement => statement.Position)
                .Select(statement => statement.Goal.PublicId)
                .Take(count)
                .ToListAsync(cancellationToken));

        public async Task<decimal?> SavingsPerYearAsync(CancellationToken cancellationToken) =>
            (await actor.SendAsync(Adviser, new GetCustomerFactFindQuery(_customer), cancellationToken)).Situation?.SavingsPerYear?.Amount;

        /// <summary>The projection, or none when the firm assumes no return for its risk profile: a Tenant that wrote its own
        /// assumptions before the seed may have none, and a record with such a projection cannot be given.</summary>
        public async Task<List<GoalProjectionBody?>> ProjectionsAsync(GoalProjectionBody projection, CancellationToken cancellationToken)
        {
            var tenant = await ReadAsync(db => db.Tenants
                .Where(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                .Select(row => row.PublicId)
                .SingleAsync(cancellationToken));
            var assumptions = await actor.SendAsync(Adviser, new GetProjectionAssumptionsQuery(tenant), cancellationToken);
            return assumptions.Returns.Any(row => row.Profile == projection.ReturnProfile) ? [projection] : [];
        }

        /// <summary>Saves the fact find as it reads, with one line more.</summary>
        public async Task AddToFactFindAsync(CancellationToken cancellationToken)
        {
            var read = await actor.SendAsync(Adviser, new GetCustomerFactFindQuery(_customer), cancellationToken);
            var situation = read.Situation!;
            await actor.SendAsync(Adviser, new SaveCustomerFactFindCommand
            {
                Path = _customer,
                Situation = new FactFindSituationBody
                {
                    StatedOn = Day(situation.StatedOn),
                    Lines =
                    [
                        .. situation.Lines.Select(line => new FactFindLineBody
                        {
                            Kind = line.Kind, Name = line.Name, Amount = line.Amount, Currency = line.Currency
                        }),
                        new FactFindLineBody
                        {
                            Kind = nameof(FactFindLineKind.Asset), Name = "Term deposit", Amount = 15_000m, Currency = Currency
                        }
                    ],
                    SavingsPerYear = Amount(situation.SavingsPerYear),
                    Note = situation.Note
                },
                Needs = Text(read.Needs),
                Experience = Text(read.Experience),
                Goals = read.Goals is not { } goals
                    ? null
                    : new FactFindGoalsBody
                    {
                        StatedOn = Day(goals.StatedOn),
                        Items =
                        [
                            .. goals.Items.Select(goal => new FactFindGoalBody
                            {
                                Id = goal.Id,
                                Name = goal.Name,
                                Amount = Amount(goal.Amount),
                                TargetDate = goal.TargetDate is { } target ? Day(target) : null,
                                Importance = goal.Importance
                            })
                        ]
                    },
                RowVersion = read.RowVersion
            }, cancellationToken);
        }

        public Task CheckReviewAsync(CancellationToken cancellationToken) =>
            actor.SendAsync(Adviser, new CheckAdviceReviewCommand { CustomerId = _customer }, cancellationToken);

        public async Task ReviewWithNoNewAdviceAsync(CancellationToken cancellationToken)
        {
            var reason = await actor.SendAsync(
                Adviser, new RaiseAdviceReviewReasonCommand { CustomerId = _customer, Note = ReviewReasonNote }, cancellationToken);
            await actor.SendAsync(
                Adviser,
                new DecideNoNewAdviceCommand { CustomerId = _customer, Reasons = [reason], Note = NoNewAdviceNote },
                cancellationToken);
        }

        private static FactFindTextBody? Text(FactFindTextDto? text) =>
            text is null ? null : new FactFindTextBody { StatedOn = Day(text.StatedOn), Text = text.Text };

        private static FactFindAmountBody? Amount(FactFindAmountDto? amount) =>
            amount is null ? null : new FactFindAmountBody { Amount = amount.Amount, Currency = amount.Currency };

        private async Task<T> ReadAsync<T>(Func<ApplicationDbContext, Task<T>> read)
        {
            await using var scope = services.CreateAsyncScope();
            return await read(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
        }
    }

    private static AdviceScopeBody Scope(DateOnly explainedOn) => new()
    {
        Text = "How to invest the money you hold with us. Sample data: every text of this record is invented.",
        Limits = "We looked at the portfolios of our own firm only, and at no insurance and no tax.",
        ExplainedOn = Day(explainedOn)
    };

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task<Guid> PortfolioAsync(IServiceProvider services, string name, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Portfolios.AsNoTracking()
            .Where(row => row.Name == name
                && db.Tenants.Any(tenant => tenant.Id == row.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode))
            .Select(row => row.PublicId)
            .SingleAsync(cancellationToken);
    }
}
