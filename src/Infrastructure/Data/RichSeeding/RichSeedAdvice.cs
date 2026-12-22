using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FactFinds;
using MyWealthV2.Application.RiskProfiles;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R39: the fact find and the risk profile assessments of the Customers of the Custodial accounts, written by
/// their Adviser through the commands of the two features. Every fact is invented (roadmap P10).
/// </summary>
public static class RichSeedAdvice
{
    private const string Currency = "NZD";

    /// <summary>What a Customer gets. <see cref="FactFind"/> is <c>null</c> for the one that has none.</summary>
    public sealed record PlannedAdvice(
        PlannedCustomer Customer, SaveCustomerFactFindCommand? FactFind, IReadOnlyList<PlannedAssessment> Assessments);

    /// <summary>An assessment on the starting questionnaire: the number of the answer to each question in turn, the profile set
    /// when it is not the worked-out one, and the note of its withdrawal when it is withdrawn.</summary>
    public sealed record PlannedAssessment(
        DateOnly StatedOn, IReadOnlyList<int> Answers, string? Profile = null, string? Reason = null, string? Withdrawal = null);

    /// <summary>Answers to the starting questionnaire with no ceiling, by the profile their score gives.</summary>
    private static readonly int[] BalancedAnswers = [3, 3, 3, 3, 3, 2, 2, 4, 3, 3];
    private static readonly int[] GrowthAnswers = [4, 4, 4, 3, 3, 3, 2, 4, 3, 3];
    private static readonly int[] AggressiveAnswers = [5, 5, 5, 4, 3, 4, 3, 4, 3, 3];

    /// <summary>A score of Aggressive, for money that is needed in 5 to 10 years: a ceiling of Balanced.</summary>
    private static readonly int[] CeilingAnswers = [5, 5, 5, 4, 3, 4, 3, 3, 3, 3];

    /// <summary>The Customers of the Custodial accounts of R19, each once. The first three hold what is out of the ordinary, so
    /// every scale shows it: the first has no goals and only a withdrawn assessment; the second two assessments, the later set
    /// lower; the third no fact find and a profile above its ceiling.</summary>
    public static IReadOnlyList<PlannedAdvice> Plan(RichSeedSettings settings, PeoplePlan people, DateOnly runDay)
    {
        var active = people.Customers.Where(customer => !customer.Disabled).ToList();
        return Enumerable.Range(0, RichSeedCustodial.AccountCount(settings))
            .Select(index => active[index % active.Count])
            .Distinct()
            .Select((customer, index) => new PlannedAdvice(
                customer,
                index == 2 ? null : FactFind(settings, index, runDay.AddDays(-45 - index)),
                Assessments(index, runDay)))
            .ToList();
    }

    public static async Task RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        SeedWindow window,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var onStartingQuestionnaire = await IsOnStartingQuestionnaireAsync(services, cancellationToken);
        foreach (var planned in Plan(settings, people, window.RunDay))
        {
            var customer = directory[planned.Customer.Email];
            var adviser = directory[planned.Customer.AdviserEmail];
            if (planned.FactFind is { } factFind)
            {
                factFind.Path = customer;
                await actor.SendAsync(adviser, factFind, cancellationToken);
            }

            // The answers are those of the starting questionnaire. A Tenant that wrote its own before the seed gets none.
            if (!onStartingQuestionnaire)
            {
                continue;
            }

            foreach (var assessment in planned.Assessments)
            {
                var id = await actor.SendAsync(adviser, new RecordRiskProfileAssessmentCommand
                {
                    QuestionnaireVersion = RiskQuestionnaireVersion.StartingNumber,
                    StatedOn = Day(assessment.StatedOn),
                    Answers = assessment.Answers
                        .Select((answer, index) => (RiskAnswerChoiceBody?)new RiskAnswerChoiceBody { Question = index + 1, Answer = answer })
                        .ToList(),
                    Profile = assessment.Profile,
                    Reason = assessment.Reason
                }.For(customer), cancellationToken);
                if (assessment.Withdrawal is { } note)
                {
                    await actor.SendAsync(
                        adviser, new WithdrawRiskProfileAssessmentCommand { Note = note }.For(customer, id), cancellationToken);
                }
            }
        }
    }

    private static IReadOnlyList<PlannedAssessment> Assessments(int index, DateOnly runDay) => index switch
    {
        0 =>
        [
            new PlannedAssessment(
                runDay.AddDays(-20), BalancedAnswers,
                Withdrawal: "Sample data: recorded for the wrong customer.")
        ],
        1 =>
        [
            new PlannedAssessment(runDay.AddDays(-300), AggressiveAnswers),
            new PlannedAssessment(
                runDay.AddDays(-30), AggressiveAnswers, "Balanced",
                "The customer said that a fall of a third would worry them more than their answers show, so we set the profile two steps lower.")
        ],
        2 =>
        [
            new PlannedAssessment(
                runDay.AddDays(-25), CeilingAnswers, "Aggressive",
                "The customer plans to spend a small part of this money in eight years, and to leave the rest for twenty years or more.")
        ],
        _ => [new PlannedAssessment(runDay.AddDays(-40 - index), index % 2 == 0 ? BalancedAnswers : GrowthAnswers)]
    };

    private static SaveCustomerFactFindCommand FactFind(RichSeedSettings settings, int index, DateOnly day)
    {
        var random = RichSeedRandom.For(settings.Seed, "fact-find", index);
        decimal Thousands(int from, int to) => random.Next(from, to + 1) * 1_000m;

        var income = Thousands(70, 180);
        var spending = decimal.Round(income * 0.6m / 1_000m) * 1_000m;
        var lines = new List<FactFindLineBody?>
        {
            Line(FactFindLineKind.Income, "Salary", income),
            Line(FactFindLineKind.Spending, "Living costs", spending),
            Line(FactFindLineKind.Asset, "Savings at the bank", Thousands(10, 80))
        };
        if (index % 3 != 2)
        {
            lines.Add(Line(FactFindLineKind.Asset, "Home", Thousands(600, 1_400)));
            lines.Add(Line(FactFindLineKind.Debt, "Mortgage", Thousands(100, 500)));
        }

        if (index % 2 == 1)
        {
            lines.Add(Line(FactFindLineKind.Debt, "Car loan", Thousands(5, 25)));
        }

        // The first Customer was not asked for goals yet.
        var goals = index == 0
            ? null
            : new[]
                {
                    new FactFindGoalBody
                    {
                        Name = "Retire at 65",
                        TargetDate = Day(new DateOnly(day.Year + 12 + index, 6, 30)),
                        Importance = nameof(GoalImportance.Essential)
                    },
                    new FactFindGoalBody
                    {
                        Name = "A year of travel",
                        Amount = Amount(40_000m),
                        TargetDate = Day(new DateOnly(day.Year + 9, 1, 31)),
                        Importance = nameof(GoalImportance.NiceToHave)
                    },
                    new FactFindGoalBody
                    {
                        Name = "Help the children with their first homes",
                        Amount = Amount(100_000m),
                        Importance = nameof(GoalImportance.Important)
                    }
                }
                .Take(1 + index % 3)
                .ToList<FactFindGoalBody?>();

        return new SaveCustomerFactFindCommand
        {
            Situation = new FactFindSituationBody
            {
                StatedOn = Day(day),
                Lines = lines,
                SavingsPerYear = Amount(decimal.Round((income - spending) / 4_000m) * 1_000m),
                Note = "Sample data: an invented situation. Works full time and expects no large change in the next five years."
            },
            Needs = new FactFindTextBody
            {
                StatedOn = Day(day),
                Text = "Wants savings invested for the long term, and to keep three months of spending at the bank."
            },
            Experience = new FactFindTextBody
            {
                StatedOn = Day(day),
                Text = index % 2 == 0
                    ? "Has had a growth fund in a retirement scheme for some years. Has never bought shares."
                    : "Has held shares and funds for some years, and kept them through a fall."
            },
            Goals = goals is null ? null : new FactFindGoalsBody { StatedOn = Day(day), Items = goals },
            RowVersion = null
        };
    }

    private static FactFindLineBody Line(FactFindLineKind kind, string name, decimal amount) =>
        new() { Kind = kind.ToString(), Name = name, Amount = amount, Currency = Currency };

    private static FactFindAmountBody Amount(decimal amount) => new() { Amount = amount, Currency = Currency };

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static async Task<bool> IsOnStartingQuestionnaireAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return !await db.RiskQuestionnaireVersions.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(
                version => version.Number > RiskQuestionnaireVersion.StartingNumber
                    && db.Tenants.Any(tenant => tenant.Id == version.TenantId && tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode),
                cancellationToken);
    }
}
