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

    /// <summary>Due-diligence-entities R16.</summary>
    public List<string?>? Positions { get; init; }

    /// <summary>Due-diligence-entities R17.</summary>
    public List<string?>? BeneficialOwner { get; init; }

    /// <summary>Due-diligence-entities R18.</summary>
    public bool? ActsOnBehalf { get; init; }

    public string? Authority { get; init; }

    /// <summary>Due-diligence-entities R19.</summary>
    public bool? HoldsLogin { get; init; }

    /// <summary>Due-diligence-entities R20.</summary>
    public string? Note { get; init; }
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

    /// <summary>Due-diligence-entities R27.</summary>
    public string? RiskMitigated { get; init; }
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
    public const string HolderKindMessage = DueDiligenceRecord.HolderKindMessage;

    public const string PartiesMessage = DueDiligenceRecord.PartiesMessage;

    public const string AmountRequiredMessage = "Amount is required.";

    public const string CurrencyMessage = "Currency must be an enabled currency of the catalog.";

    public const string RowVersionMessage = "RowVersion is required; send null while the customer has no record.";

    public SaveCustomerDueDiligenceCommandValidator(ICurrencyCatalog catalog, TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R28). The keys are the field names of
        // §8.2, not the paths of the body.
        RuleFor(command => command).Custom((command, context) =>
        {
            var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
            var holderKind = DueDiligenceBodies.HolderKindOf(command.HolderKind);
            if (holderKind is null)
            {
                context.AddFailure(nameof(command.HolderKind), HolderKindMessage);
            }

            // Due-diligence-entities R10, R40: the customer once, as the object its kind of holder gives, and each other
            // party as a person or an entity.
            if (command.Parties is { Count: > DueDiligenceRecord.MaxParties })
            {
                context.AddFailure(nameof(command.Parties), DueDiligenceRecord.PartiesLimitMessage);
            }
            else if (DueDiligenceBodies.HasShape(command, holderKind))
            {
                foreach (var party in command.Parties!)
                {
                    var isCustomer = party!.Role == nameof(PartyRole.Customer);
                    if (party.Person is { } person)
                    {
                        AddPersonRefusals(context, person, today);
                    }

                    if (party.Entity is { } entity)
                    {
                        AddEntityRefusals(context, entity, isCustomer && holderKind == Domain.Enums.HolderKind.Trust, today);
                    }

                    if (!isCustomer && holderKind is { } kind)
                    {
                        AddStandingRefusals(context, party, kind);
                    }
                }

                if (command.Parties!.Count(party => party!.Role == nameof(PartyRole.Related) && party.HoldsLogin == true) > 1)
                {
                    context.AddFailure(nameof(DueDiligencePartyBody.HoldsLogin), PartyStanding.HoldsLoginMessage);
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
                var circumstances = DueDiligenceBodies.Names<EnhancedCircumstance>(enhanced.Circumstances);
                var shape = EnhancedDueDiligence.RefusalsOf(
                    circumstances,
                    enhanced.Reason,
                    DueDiligenceBodies.Names<ExaminedSource>(enhanced.Examines),
                    enhanced.RiskMitigated);
                foreach (var refusal in shape)
                {
                    context.AddFailure(refusal.Field, refusal.Message);
                }

                // Due-diligence-entities R25, R27: what the enhanced part may say for this kind of holder.
                if (holderKind is { } enhancedKind)
                {
                    foreach (var refusal in EnhancedDueDiligence.RefusalsFor(
                                 enhancedKind,
                                 circumstances ?? [],
                                 PersonParticulars.Normalise(enhanced.RiskMitigated) is not null))
                    {
                        if (!shape.Any(other => other.Field == refusal.Field))
                        {
                            context.AddFailure(refusal.Field, refusal.Message);
                        }
                    }
                }
            }

            if (!command.RowVersionSent)
            {
                context.AddFailure(nameof(command.RowVersion), RowVersionMessage);
            }
        });
    }

    /// <summary>Due-diligence-records R9 to R11: the particulars of a person, each refusal at its field.</summary>
    private static void AddPersonRefusals(
        ValidationContext<SaveCustomerDueDiligenceCommand> context, DueDiligencePersonBody person, DateOnly today)
    {
        if (!DueDiligenceBodies.TryParseDay(person.DateOfBirth, out var dateOfBirth))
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

    /// <summary>Due-diligence-entities R16 to R20: what a related entry says it is to the Customer, each refusal at its
    /// field. An unknown name of a position or of a basis is refused at its list.</summary>
    private static void AddStandingRefusals(
        ValidationContext<SaveCustomerDueDiligenceCommand> context, DueDiligencePartyBody party, HolderKind holderKind)
    {
        var positions = DueDiligenceBodies.Names<PartyPosition>(party.Positions ?? []);
        var bases = party.BeneficialOwner is null ? null : DueDiligenceBodies.Names<BeneficialOwnershipBasis>(party.BeneficialOwner);
        var kind = party.Person is not null ? PartyKind.Person : PartyKind.Entity;
        if (positions is null)
        {
            context.AddFailure(nameof(party.Positions), PartyStanding.PositionsMessage);
        }

        if (party.BeneficialOwner is not null && bases is null)
        {
            context.AddFailure(
                nameof(party.BeneficialOwner),
                kind == PartyKind.Entity ? PartyStanding.BeneficialOwnerPersonMessage : PartyStanding.BeneficialOwnerMessage);
        }

        foreach (var refusal in PartyStanding.RefusalsOf(
                     holderKind,
                     kind,
                     positions ?? [],
                     party.BeneficialOwner is null ? null : bases ?? [BeneficialOwnershipBasis.Ownership],
                     party.ActsOnBehalf ?? false,
                     party.Authority,
                     party.HoldsLogin ?? false,
                     party.Note))
        {
            if ((refusal.Field == nameof(party.Positions) && positions is null)
                || (refusal.Field == nameof(party.BeneficialOwner) && bases is null))
            {
                continue;
            }

            context.AddFailure(refusal.Field, refusal.Message);
        }
    }

    /// <summary>Due-diligence-entities R13, R14: the particulars of an entity, each refusal at its field. The classes and
    /// the objects of a trust are taken on the Customer party of a trust alone.</summary>
    private static void AddEntityRefusals(
        ValidationContext<SaveCustomerDueDiligenceCommand> context,
        DueDiligenceEntityBody entity,
        bool trustCustomer,
        DateOnly today)
    {
        if (!DueDiligenceBodies.TryParseDay(entity.FormedOn, out var formedOn))
        {
            context.AddFailure(nameof(entity.FormedOn), EntityParticulars.FormedOnMessage);
        }

        foreach (var refusal in EntityParticulars.RefusalsOf(
                     entity.LegalName,
                     entity.LegalForm,
                     entity.Country,
                     entity.RegistrationNumber,
                     formedOn,
                     entity.Structure,
                     trustCustomer ? entity.BeneficiaryClasses : null,
                     trustCustomer ? entity.CharitableObjects : null,
                     today))
        {
            context.AddFailure(refusal.Field, refusal.Message);
        }

        if (entity.Address is { } address)
        {
            foreach (var refusal in Address.RefusalsOf(address.Lines, address.Country))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        }

        if (!trustCustomer)
        {
            if (PersonParticulars.Normalise(entity.BeneficiaryClasses) is not null)
            {
                context.AddFailure(nameof(entity.BeneficiaryClasses), EntityParticulars.BeneficiaryClassesMessage);
            }

            if (PersonParticulars.Normalise(entity.CharitableObjects) is not null)
            {
                context.AddFailure(nameof(entity.CharitableObjects), EntityParticulars.CharitableObjectsMessage);
            }
        }
    }
}

/// <summary>Reads the body of <see cref="SaveCustomerDueDiligenceCommand"/> into the values of the domain.</summary>
internal static class DueDiligenceBodies
{
    /// <summary>Due-diligence-entities R4: the kind of holder named, or <c>null</c> when it is none of the three.</summary>
    public static HolderKind? HolderKindOf(string? name) =>
        name is nameof(HolderKind.Individual) or nameof(HolderKind.Company) or nameof(HolderKind.Trust)
            ? Enum.Parse<HolderKind>(name)
            : null;

    /// <summary>Due-diligence-entities R40: whether <c>parties</c> holds the customer once, as the object
    /// <paramref name="holderKind"/> gives when it is known and with none of the fields of a related party, every other
    /// entry of the role Related, each with exactly one of <c>person</c> and <c>entity</c>, and no id twice.</summary>
    public static bool HasShape(SaveCustomerDueDiligenceCommand command, HolderKind? holderKind)
    {
        if (command.Parties is not { Count: > 0 } parties
            || parties.Any(party => party is null
                                    || party.Role is not (nameof(PartyRole.Customer) or nameof(PartyRole.Related))
                                    || (party.Person is null) == (party.Entity is null))
            || parties.Count(party => party!.Role == nameof(PartyRole.Customer)) != 1
            || parties.Where(party => party!.Id is not null).GroupBy(party => party!.Id).Any(group => group.Count() > 1))
        {
            return false;
        }

        var customer = parties.Single(party => party!.Role == nameof(PartyRole.Customer))!;
        if (customer.Positions is not null || customer.BeneficialOwner is not null || customer.ActsOnBehalf is not null
            || customer.Authority is not null || customer.HoldsLogin is not null || customer.Note is not null)
        {
            return false;
        }

        return holderKind is not { } kind
               || (DueDiligenceRecord.CustomerKindOf(kind) == PartyKind.Person) == (customer.Person is not null);
    }

    /// <summary>Due-diligence-entities R16 to R20: what a related entry says it is to the Customer, once the validator
    /// has passed it.</summary>
    public static PartyStanding Standing(DueDiligencePartyBody party, HolderKind holderKind) =>
        PartyStanding.Create(
            holderKind,
            party.Person is not null ? PartyKind.Person : PartyKind.Entity,
            Names<PartyPosition>(party.Positions ?? [])!,
            party.BeneficialOwner is null ? null : Names<BeneficialOwnershipBasis>(party.BeneficialOwner),
            party.ActsOnBehalf ?? false,
            party.Authority,
            party.HoldsLogin ?? false,
            party.Note);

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

    /// <summary>Due-diligence-entities R40: one entry of <c>parties</c> as the domain takes it, once the validator has
    /// passed it.</summary>
    public static DueDiligencePartyEntry Entry(DueDiligencePartyBody party, HolderKind holderKind, DateOnly today) =>
        new(
            party.Id,
            Enum.Parse<PartyRole>(party.Role!),
            party.Person is { } person ? Particulars(person, today) : null,
            party.Entity is { } entity ? EntityParticularsOf(entity, today) : null,
            party.Role == nameof(PartyRole.Related) ? Standing(party, holderKind) : null);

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

    /// <summary>Due-diligence-entities R13: the particulars of an entity of the body, once the validator has passed
    /// them.</summary>
    public static EntityParticulars EntityParticularsOf(DueDiligenceEntityBody entity, DateOnly today)
    {
        TryParseDay(entity.FormedOn, out var formedOn);
        return EntityParticulars.Create(
            entity.LegalName,
            entity.LegalForm,
            entity.Country,
            entity.RegistrationNumber,
            formedOn,
            entity.Address is { } address ? Address.Create(address.Lines, address.Country) : null,
            entity.Structure,
            entity.BeneficiaryClasses,
            entity.CharitableObjects,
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
                Names<ExaminedSource>(enhanced.Examines)!,
                enhanced.RiskMitigated);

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
        var today = DateOnly.FromDateTime(at.UtcDateTime);
        var holderKind = DueDiligenceBodies.HolderKindOf(request.HolderKind)!.Value;
        var parties = request.Parties!.Select(party => DueDiligenceBodies.Entry(party!, holderKind, today)).ToList();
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
            if (parties.Any(party => party.Id is not null))
            {
                throw PartiesRefused();
            }

            record = DueDiligenceRecord.Open(customer.TenantId!.Value, customer.Id, holderKind, by, at);
            record.Prepare(holderKind, parties, relationship, by, at, enhanced);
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


            // Due-diligence-entities R6: the kind changes only before a decision and before any evidence of the
            // Customer party.
            var withEvidence = await PartiesWithEvidenceAsync(record, cancellationToken);
            if (record.KindChangeRefusal(holderKind, withEvidence.Contains(record.CustomerParty.PublicId)) is { } kindRefusal)
            {
                throw new Common.Exceptions.ValidationException(
                    [new ValidationFailure(nameof(SaveCustomerDueDiligenceCommand.HolderKind), kindRefusal)]);
            }

            try
            {
                record.Prepare(holderKind, parties, relationship, by, at, enhanced, withEvidence);
            }
            catch (Domain.Exceptions.DomainException)
            {
                throw PartiesRefused();
            }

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

    /// <summary>Due-diligence-entities R6, R9: the PublicIds of the parties of <paramref name="record"/> that have a
    /// document, removed or not, a verification or a screening.</summary>
    private async Task<IReadOnlyCollection<Guid>> PartiesWithEvidenceAsync(
        DueDiligenceRecord record, CancellationToken cancellationToken)
    {
        var ids = record.Parties.Select(party => party.Id).ToList();
        var withEvidence = await db.IdentityDocuments.IgnoreQueryFilters().Where(row => ids.Contains(row.PartyId))
            .Select(row => row.PartyId)
            .Union(db.IdentityVerifications.IgnoreQueryFilters().Where(row => ids.Contains(row.PartyId)).Select(row => row.PartyId))
            .Union(db.DueDiligenceScreenings.IgnoreQueryFilters().Where(row => ids.Contains(row.PartyId)).Select(row => row.PartyId))
            .ToListAsync(cancellationToken);
        return record.Parties.Where(party => withEvidence.Contains(party.Id)).Select(party => party.PublicId).ToHashSet();
    }

    private static Common.Exceptions.ValidationException PartiesRefused() =>
        new([new ValidationFailure(
            nameof(SaveCustomerDueDiligenceCommand.Parties), SaveCustomerDueDiligenceCommandValidator.PartiesMessage)]);
}
