using System.Globalization;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.FactFinds;

namespace MyWealthV2.Application.FactFinds;

/// <summary>
/// Fact-finds R2, R3, R6, R7, R9, R11, R12, R14 to R17, R25, R26: <c>PUT /users/customers/{customerId}/fact-find</c>, the
/// whole document. A part left out is read as <c>null</c>; a field the spec does not name is refused. Declared as a class,
/// not a record, with a <see cref="ToString"/> that names the Customer only, so the request log prints none of its values
/// (R30).
/// </summary>
[Authorize(Policy = Policies.AdviceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SaveCustomerFactFindCommand : IRequest
{
    private readonly string? _rowVersion;

    [JsonIgnore]
    public Guid Path { get; set; }

    public FactFindSituationBody? Situation { get; init; }

    public FactFindTextBody? Needs { get; init; }

    public FactFindTextBody? Experience { get; init; }

    public FactFindGoalsBody? Goals { get; init; }

    /// <summary>R26: the row version the read returned, <c>null</c> while the Customer has no fact find.</summary>
    public string? RowVersion
    {
        get => _rowVersion;
        init
        {
            _rowVersion = value;
            RowVersionSent = true;
        }
    }

    /// <summary>True when the body carried <c>rowVersion</c>, a value or <c>null</c>.</summary>
    [JsonIgnore]
    public bool RowVersionSent { get; private init; }

    /// <summary>R30: what the request log prints, the command and the Customer and none of the values of the body.</summary>
    public override string ToString() => $"{nameof(SaveCustomerFactFindCommand)} {{ CustomerId = {Path} }}";
}

/// <summary>§4.3: the financial situation as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindSituationBody
{
    /// <summary>R7: a day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its part.</summary>
    public string? StatedOn { get; init; }

    public List<FactFindLineBody?>? Lines { get; init; }

    public FactFindAmountBody? SavingsPerYear { get; init; }

    public string? Note { get; init; }
}

/// <summary>R9: a line as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindLineBody
{
    public string? Kind { get; init; }

    public string? Name { get; init; }

    public decimal? Amount { get; init; }

    public string? Currency { get; init; }
}

/// <summary>R14, R15: the needs or the investment experience as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindTextBody
{
    public string? StatedOn { get; init; }

    public string? Text { get; init; }
}

/// <summary>§4.5: the goals as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindGoalsBody
{
    public string? StatedOn { get; init; }

    public List<FactFindGoalBody?>? Items { get; init; }
}

/// <summary>R16, R17: a goal as sent, with the id the read returned, or none for a new goal.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindGoalBody
{
    public Guid? Id { get; init; }

    public string? Name { get; init; }

    public FactFindAmountBody? Amount { get; init; }

    public string? TargetDate { get; init; }

    public string? Importance { get; init; }
}

/// <summary>An amount in a currency as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class FactFindAmountBody
{
    public decimal? Amount { get; init; }

    public string? Currency { get; init; }
}

public class SaveCustomerFactFindCommandValidator : AbstractValidator<SaveCustomerFactFindCommand>
{
    public const string RowVersionMessage = "RowVersion is required; send null while the customer has no fact find.";

    public SaveCustomerFactFindCommandValidator(ICurrencyCatalog catalog, TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R30). The keys are those of §8.2, not the
        // paths of the body.
        RuleFor(command => command).Custom((command, context) =>
        {
            var content = FactFindBodies.Content(command);
            var latest = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime).AddDays(1);
            var refusals = content.Refusals()
                .Concat(LateDays(content, latest))
                .Concat(DisabledCurrencies(content, catalog));
            if (command.Goals?.Items?.Any(goal =>
                    goal?.TargetDate is not null && FactFindBodies.Day(goal.TargetDate) is null) == true)
            {
                refusals = refusals.Append(
                    new FactFindRefusal(nameof(content.Goals), FactFindContent.GoalTargetDateMessage));
            }

            foreach (var refusal in refusals.Distinct())
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }

            if (!command.RowVersionSent)
            {
                context.AddFailure(nameof(command.RowVersion), RowVersionMessage);
            }
        });
    }

    /// <summary>R7: no part is stated after the day after the current UTC day.</summary>
    private static IEnumerable<FactFindRefusal> LateDays(FactFindContent content, DateOnly latest) =>
        new[]
            {
                (Part: nameof(content.Situation), Day: content.Situation?.StatedOn),
                (Part: nameof(content.Needs), Day: content.Needs?.StatedOn),
                (Part: nameof(content.Experience), Day: content.Experience?.StatedOn),
                (Part: nameof(content.Goals), Day: content.Goals?.StatedOn)
            }
            .Where(sent => sent.Day > latest)
            .Select(sent => new FactFindRefusal(sent.Part, FactFindContent.StatedOnMessage(sent.Part)));

    /// <summary>R9, R11, R16: every currency is enabled in the catalog. One that is missing is a refusal of the content.</summary>
    private static IEnumerable<FactFindRefusal> DisabledCurrencies(FactFindContent content, ICurrencyCatalog catalog)
    {
        if (content.Situation?.Lines.Any(line => IsDisabled(line.Currency)) == true)
        {
            yield return new FactFindRefusal(nameof(FactFindSituation.Lines), FactFindContent.LineCurrencyMessage);
        }

        if (IsDisabled(content.Situation?.SavingsPerYear?.Currency))
        {
            yield return new FactFindRefusal(
                nameof(FactFindSituation.SavingsPerYear), FactFindContent.SavingsCurrencyMessage);
        }

        if (content.Goals?.Items.Any(goal => IsDisabled(goal.Amount?.Currency)) == true)
        {
            yield return new FactFindRefusal(nameof(FactFindContent.Goals), FactFindContent.GoalCurrencyMessage);
        }

        bool IsDisabled(string? currency) =>
            FactFindContent.Normalise(currency) is { } code && !catalog.IsActive(code.ToUpperInvariant());
    }
}

/// <summary>The body of a write as the content the domain records. A day or a name of a list that cannot be read is
/// <c>null</c>.</summary>
internal static class FactFindBodies
{
    public static FactFindContent Content(SaveCustomerFactFindCommand command) => new(
        command.Situation is not { } situation
            ? null
            : new FactFindSituation(
                Day(situation.StatedOn),
                (situation.Lines ?? [])
                    .Select(line => new FactFindLineEntry(
                        Name<FactFindLineKind>(line?.Kind), line?.Name, line?.Amount, line?.Currency))
                    .ToList(),
                Amount(situation.SavingsPerYear),
                situation.Note),
        Text(command.Needs),
        Text(command.Experience),
        command.Goals is not { } goals
            ? null
            : new FactFindGoals(
                Day(goals.StatedOn),
                (goals.Items ?? [])
                    .Select(goal => new FactFindGoalEntry(
                        goal?.Id, goal?.Name, Amount(goal?.Amount), Day(goal?.TargetDate), Name<GoalImportance>(goal?.Importance)))
                    .ToList()));

    public static DateOnly? Day(string? text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static T? Name<T>(string? text) where T : struct, Enum =>
        text is not null && Enum.GetNames<T>().Contains(text) ? Enum.Parse<T>(text) : null;

    private static FactFindText? Text(FactFindTextBody? body) =>
        body is null ? null : new FactFindText(Day(body.StatedOn), body.Text);

    private static FactFindAmount? Amount(FactFindAmountBody? body) =>
        body is null ? null : new FactFindAmount(body.Amount, body.Currency);
}

public class SaveCustomerFactFindCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<SaveCustomerFactFindCommand>
{
    public async Task Handle(SaveCustomerFactFindCommand request, CancellationToken cancellationToken)
    {
        var customer = await CustomerScope.CustomerAsync(db, currentUser, request.Path, cancellationToken);
        var content = FactFindBodies.Content(request);
        var by = currentUser.Person!.Id;
        var at = timeProvider.GetUtcNow();

        var stored = await FactFindReader.StoredAsync(db, customer, cancellationToken);

        // R26: null while the Customer has no fact find, else the value the read returned. It comes before the ids of the
        // goals: a caller with a stale read hears that, not that a goal is gone.
        var current = stored is null ? null : Convert.ToBase64String(stored.RowVersion);
        if (!string.Equals(current, request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var factFind = stored ?? FactFind.Open(customer.TenantId!.Value, customer.Id, by, at);
        if (factFind.GoalIdRefusal(content) is { } refusal)
        {
            throw new Common.Exceptions.ValidationException([new ValidationFailure(refusal.Field, refusal.Message)]);
        }

        // Advice-records R13, goal-projections R27: a goal that a recommendation or a projection names keeps its row, also when
        // this write drops it.
        var goals = factFind.Goals.Select(goal => goal.Id).ToList();
        var namedByAdvice = await db.AdviceRecommendationGoals
            .Where(row => goals.Contains(row.GoalId))
            .Select(row => row.GoalId)
            .Union(db.AdviceProjections.Where(row => goals.Contains(row.GoalId)).Select(row => row.GoalId))
            .ToListAsync(cancellationToken);
        factFind.Record(content, by, at, namedByAdvice);
        if (stored is null)
        {
            db.FactFinds.Add(factFind);
        }
        else
        {
            // R26: the token is the fact find's; a write that changes only another table still changes it.
            db.MarkModified(factFind);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
        catch (Common.Exceptions.ValidationException)
        {
            // Another write won the race: on the Customer's one fact find (R4), or on the place of a line or a goal, whose row is
            // written before the fact find's own token is compared (R26).
            throw new ConcurrencyException();
        }
    }
}
