using System.Globalization;
using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-records R2, R3, R5, R9 to R11, R14 to R17, R22, R23; due-diligence-enhanced R6 to R12:
/// <c>PUT /users/customers/{customerId}/due-diligence</c>, the whole document, with the enhanced part and the source of
/// wealth. A field left out is read as
/// <c>null</c>; a field the rule does not name is refused. Declared as a class, not a record, with a
/// <see cref="ToString"/> that names the Customer only, so the request log prints none of its values (R28).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class SaveCustomerDueDiligenceCommand : IRequest
{
    private readonly string? _rowVersion;

    [JsonIgnore]
    public Guid Path { get; set; }

    public string? HolderKind { get; init; }

    public List<DueDiligencePartyBody?>? Parties { get; init; }

    public DueDiligenceRelationshipBody? Relationship { get; init; }

    /// <summary>Due-diligence-enhanced R6: the enhanced part, or <c>null</c> for the standard level.</summary>
    public DueDiligenceEnhancedBody? Enhanced { get; init; }

    /// <summary>R23: the row version the read returned, <c>null</c> while the Customer has no record.</summary>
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

    /// <summary>R28: what the request log prints, the command and the Customer and none of the values of the body.</summary>
    public override string ToString() => $"{nameof(SaveCustomerDueDiligenceCommand)} {{ CustomerId = {Path} }}";
}

/// <summary>R22: one entry of <c>parties</c>.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligencePartyBody
{
    public Guid? Id { get; init; }

    public string? Role { get; init; }

    public DueDiligencePersonBody? Person { get; init; }

    /// <summary>Due-diligence-entities R13: the particulars of an entity.</summary>
    public DueDiligenceEntityBody? Entity { get; init; }
}

/// <summary>Due-diligence-entities R13, R14: the particulars of an entity as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceEntityBody
{
    public string? LegalName { get; init; }

    public string? LegalForm { get; init; }

    public string? Country { get; init; }

    public string? RegistrationNumber { get; init; }

    /// <summary>A day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its field.</summary>
    public string? FormedOn { get; init; }

    public DueDiligenceAddressBody? Address { get; init; }

    public string? Structure { get; init; }

    public string? BeneficiaryClasses { get; init; }

    public string? CharitableObjects { get; init; }
}

/// <summary>§4.3: the particulars of a person as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligencePersonBody
{
    public string? FirstName { get; init; }

    public string? MiddleNames { get; init; }

    public string? FamilyName { get; init; }

    /// <summary>R10: a day as <c>yyyy-MM-dd</c>; parsed by the validator so that a bad one is refused at its field.</summary>
    public string? DateOfBirth { get; init; }

    public DueDiligenceAddressBody? Address { get; init; }
}

/// <summary>R11: an address as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceAddressBody
{
    public List<string?>? Lines { get; init; }

    public string? Country { get; init; }
}

/// <summary>§4.4: the relationship as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceRelationshipBody
{
    public string? Purpose { get; init; }

    public string? SourceOfFunds { get; init; }

    public DueDiligenceAmountBody? ExpectedDeposits { get; init; }

    public string? ExpectedActivity { get; init; }

    /// <summary>Due-diligence-enhanced R10.</summary>
    public string? SourceOfWealth { get; init; }
}

/// <summary>Due-diligence-enhanced R6 to R9: the enhanced part as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceEnhancedBody
{
    public List<string?>? Circumstances { get; init; }

    public string? Reason { get; init; }

    public List<string?>? Examines { get; init; }
}

/// <summary>R16: an amount in a currency as sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DueDiligenceAmountBody
{
    public decimal? Amount { get; init; }

    public string? Currency { get; init; }
}

public class SaveCustomerDueDiligenceCommandValidator : AbstractValidator<SaveCustomerDueDiligenceCommand>
{
    public const string HolderKindMessage = "HolderKind must be Individual.";

    public const string PartiesMessage = "Parties must hold the customer and nothing else.";

    public const string AmountRequiredMessage = "Amount is required.";

    public const string CurrencyMessage = "Currency must be an enabled currency of the catalog.";

    public const string RowVersionMessage = "RowVersion is required; send null while the customer has no record.";

    public SaveCustomerDueDiligenceCommandValidator(ICurrencyCatalog catalog, TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R28). The keys are the field names of
        // §8.2, not the paths of the body.
        RuleFor(command => command).Custom((command, context) =>
        {
            if (command.HolderKind != nameof(Domain.Enums.HolderKind.Individual))
            {
                context.AddFailure(nameof(command.HolderKind), HolderKindMessage);
            }

            if (DueDiligenceBodies.CustomerPerson(command) is { } person)
            {
                var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
                var dateOfBirthIsDay = DueDiligenceBodies.TryParseDay(person.DateOfBirth, out var dateOfBirth);
                if (!dateOfBirthIsDay)
                {
                    context.AddFailure(nameof(person.DateOfBirth), PersonParticulars.DateOfBirthMessage);
                }

                foreach (var refusal in PersonParticulars.RefusalsOf(
                             person.FirstName, person.MiddleNames, person.FamilyName, dateOfBirth, today))
                {
                    context.AddFailure(refusal.Field, refusal.Message);
                }

                if (person.Address is { } address)
                {
                    foreach (var refusal in Address.RefusalsOf(address.Lines, address.Country))
                    {
                        context.AddFailure(refusal.Field, refusal.Message);
                    }
                }
            }
            else
            {
                context.AddFailure(nameof(command.Parties), PartiesMessage);
            }

            if (command.Relationship is { } relationship)
            {
                foreach (var (field, text) in new[]
                         {
                             (nameof(relationship.Purpose), relationship.Purpose),
                             (nameof(relationship.SourceOfFunds), relationship.SourceOfFunds),
                             (nameof(relationship.ExpectedActivity), relationship.ExpectedActivity),
                             (nameof(relationship.SourceOfWealth), relationship.SourceOfWealth)
                         })
                {
                    if (DueDiligenceRelationship.TextRefusalOf(field, text) is { } refusal)
                    {
                        context.AddFailure(refusal.Field, refusal.Message);
                    }
                }

                if (relationship.ExpectedDeposits is { } deposits)
                {
                    if (deposits.Amount is not { } amount)
                    {
                        context.AddFailure(nameof(deposits.Amount), AmountRequiredMessage);
                    }
                    else if (DueDiligenceRelationship.AmountRefusalOf(amount) is { } refusal)
                    {
                        context.AddFailure(refusal.Field, refusal.Message);
                    }

                    if (deposits.Currency?.Trim().ToUpperInvariant() is not { Length: > 0 } currency
                        || !catalog.IsActive(currency))
                    {
                        context.AddFailure(nameof(deposits.Currency), CurrencyMessage);
                    }
                }
            }

            // Due-diligence-enhanced R6 to R9: the shape of the enhanced part, each field at its own key.
            if (command.Enhanced is { } enhanced)
            {
                foreach (var refusal in EnhancedDueDiligence.RefusalsOf(
                             DueDiligenceBodies.Names<EnhancedCircumstance>(enhanced.Circumstances),
                             enhanced.Reason,
                             DueDiligenceBodies.Names<ExaminedSource>(enhanced.Examines)))
                {
                    context.AddFailure(refusal.Field, refusal.Message);
                }
            }

            if (!command.RowVersionSent)
            {
                context.AddFailure(nameof(command.RowVersion), RowVersionMessage);
            }
        });
    }
}

/// <summary>Reads the body of <see cref="SaveCustomerDueDiligenceCommand"/> into the values of the domain.</summary>
internal static class DueDiligenceBodies
{
    /// <summary>R22: the person of the one party of the role Customer, or <c>null</c> when <c>parties</c> is anything
    /// else.</summary>
    public static DueDiligencePersonBody? CustomerPerson(SaveCustomerDueDiligenceCommand command) =>
        command.Parties is [{ Role: nameof(PartyRole.Customer), Person: { } person }] ? person : null;

    /// <summary>R10: <c>null</c>, or a day of the calendar as <c>yyyy-MM-dd</c>.</summary>
    public static bool TryParseDay(string? text, out DateOnly? day)
    {
        day = null;
        if (text is null)
        {
            return true;
        }

        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }

        day = parsed;
        return true;
    }

    /// <summary>The particulars of the body, once the validator has passed it.</summary>
    public static PersonParticulars Particulars(DueDiligencePersonBody person, DateOnly today)
    {
        TryParseDay(person.DateOfBirth, out var dateOfBirth);
        return PersonParticulars.Create(
            person.FirstName,
            person.MiddleNames,
            person.FamilyName,
            dateOfBirth,
            person.Address is { } address ? Address.Create(address.Lines, address.Country) : null,
            today);
    }

    /// <summary>The relationship of the body, once the validator has passed it. A left-out relationship is empty.</summary>
    public static DueDiligenceRelationship Relationship(DueDiligenceRelationshipBody? relationship) =>
        relationship is null
            ? DueDiligenceRelationship.Empty
            : DueDiligenceRelationship.Create(
                relationship.Purpose,
                relationship.SourceOfFunds,
                relationship.ExpectedDeposits is { Amount: { } amount, Currency: { } currency }
                    ? Money.Create(amount, currency)
                    : null,
                relationship.ExpectedActivity,
                relationship.SourceOfWealth);

    /// <summary>Due-diligence-enhanced R6: the enhanced part of the body, once the validator has passed it; a left-out
    /// or null part is none.</summary>
    public static EnhancedDueDiligence? Enhanced(DueDiligenceEnhancedBody? enhanced) =>
        enhanced is null
            ? null
            : EnhancedDueDiligence.Create(
                Names<EnhancedCircumstance>(enhanced.Circumstances)!,
                enhanced.Reason,
                Names<ExaminedSource>(enhanced.Examines)!);

    /// <summary>The values of a list of names, or <c>null</c> when the list is left out or names something unknown.
    /// A reserved name, such as the circumstance <c>Trust</c>, has no value and is unknown.</summary>
    public static IReadOnlyList<TEnum>? Names<TEnum>(List<string?>? names)
        where TEnum : struct, Enum
    {
        if (names is null)
        {
            return null;
        }

        var values = new List<TEnum>(names.Count);
        foreach (var name in names)
        {
            if (!EvidenceBodies.TryParseEnum<TEnum>(name, out var value))
            {
                return null;
            }

            values.Add(value);
        }

        return values;
    }
}

public class SaveCustomerDueDiligenceCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<SaveCustomerDueDiligenceCommand>
{
    public async Task Handle(SaveCustomerDueDiligenceCommand request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.Path, cancellationToken);
        var at = timeProvider.GetUtcNow();
        var party = request.Parties![0]!;
        var particulars = DueDiligenceBodies.Particulars(party.Person!, DateOnly.FromDateTime(at.UtcDateTime));
        var relationship = DueDiligenceBodies.Relationship(request.Relationship);
        var enhanced = DueDiligenceBodies.Enhanced(request.Enhanced);
        var by = currentUser.Person!.Id;

        var record = await DueDiligenceReader.RecordAsync(db, customer.Id, tracked: true, cancellationToken);
        if (record is null)
        {
            // R23: null while the Customer has no record.
            if (request.RowVersion is not null)
            {
                throw new ConcurrencyException();
            }

            // R22: there is no stored party id to carry.
            if (party.Id is not null)
            {
                throw PartiesRefused();
            }

            record = DueDiligenceRecord.Open(customer.TenantId!.Value, customer.Id, HolderKind.Individual, by, at);
            record.Prepare(HolderKind.Individual, particulars, relationship, by, at, enhanced);
            db.DueDiligenceRecords.Add(record);
        }
        else
        {
            if (!string.Equals(Convert.ToBase64String(record.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
            {
                throw new ConcurrencyException();
            }

            // Due-diligence-decision R6: only a current submission in preparation is written.
            if (record.WriteRefusal() is { } refusal)
            {
                throw DueDiligenceActions.StatusRefused(refusal);
            }

            if (party.Id is { } partyId && partyId != record.CustomerParty.PublicId)
            {
                throw PartiesRefused();
            }

            record.Prepare(HolderKind.Individual, particulars, relationship, by, at, enhanced);

            // R23: the token is the record's; a write that changes only a child row still changes it.
            db.MarkModified(record);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
        catch (Common.Exceptions.ValidationException) when (record.RowVersion is null)
        {
            // Another first write won the race on the Customer's one record (R4).
            throw new ConcurrencyException();
        }
    }

    private static Common.Exceptions.ValidationException PartiesRefused() =>
        new([new ValidationFailure(
            nameof(SaveCustomerDueDiligenceCommand.Parties), SaveCustomerDueDiligenceCommandValidator.PartiesMessage)]);
}
