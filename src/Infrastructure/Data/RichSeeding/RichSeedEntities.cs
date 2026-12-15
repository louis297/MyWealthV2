using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWealthV2.Application.Accounts.Commands.CreateAccount;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Application.Interest.TaxProfiles;
using MyWealthV2.Application.Users.Commands.CreateCustomer;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Due-diligence-entities §9.1: the rich seed's company and trusts. After the records of its people, the seed adds three
/// Customers through the commands: a family trust approved at the enhanced level with the statement of R27 and one
/// Custodial account; a company approved at the standard level with a tax profile that chose no rate; and a trust in
/// preparation, whose beneficial owner lacks a date of birth and that names nobody who holds the login. Every person and
/// every entity is invented, each name says that it is an example, and each document is a generated placeholder.
/// </summary>
public static partial class RichSeedDueDiligence
{
    private const string Sample = "Sample data: ";

    /// <summary>
    /// Writes the three records once: nothing when a rich-seed record already has a kind other than <c>Individual</c>.
    /// A Customer of <see cref="EntityCustomers"/> that is not on the database is created first, with
    /// <paramref name="password"/>, or with a password nobody knows when it is null (a top-up run reads none). Returns the
    /// number of records written.
    /// </summary>
    public static async Task<int> EntitiesAsync(IServiceProvider services, string? password, CancellationToken cancellationToken)
    {
        Guid tenantAdmin;
        Guid adviser;
        var customers = new List<Guid>();
        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var demo = await db.Tenants.AsNoTracking()
                .Where(tenant => tenant.Code == DevelopmentIdentitySeeder.DemoTenantCode)
                .Select(tenant => (int?)tenant.Id)
                .SingleOrDefaultAsync(cancellationToken);
            if (demo is null)
            {
                return 0;
            }

            if (await db.DueDiligenceRecords.IgnoreQueryFilters().AnyAsync(record =>
                    record.HolderKind != HolderKind.Individual
                    && db.DomainUsers.Any(person => person.Id == record.CustomerId && person.Email.StartsWith("rich-")),
                    cancellationToken))
            {
                return 0;
            }

            var people = await db.DomainUsers.AsNoTracking().IgnoreQueryFilters()
                .Where(person => person.TenantId == demo)
                .Select(person => new { person.Email, person.PublicId })
                .ToListAsync(cancellationToken);
            tenantAdmin = people.Single(person => person.Email == DevelopmentIdentitySeeder.TenantAdminEmail).PublicId;
            adviser = people.Single(person => person.Email == DevelopmentIdentitySeeder.AdviserEmail).PublicId;
            foreach (var planned in EntityCustomers)
            {
                customers.Add(people.FirstOrDefault(person => person.Email == planned.Email)?.PublicId ?? Guid.Empty);
            }
        }

        var actor = services.GetRequiredService<IRichSeedActor>();
        for (var index = 0; index < EntityCustomers.Count; index++)
        {
            if (customers[index] == Guid.Empty)
            {
                customers[index] = await actor.SendAsync(tenantAdmin, new CreateCustomerCommand
                {
                    Name = EntityCustomers[index].Name,
                    Email = EntityCustomers[index].Email,
                    Password = password ?? UnknownPassword(),
                    AdviserId = adviser
                }, cancellationToken);
            }
        }

        await TrustAsync(services, actor, tenantAdmin, adviser, customers[0], cancellationToken);
        await CompanyAsync(services, actor, tenantAdmin, adviser, customers[1], cancellationToken);
        await TrustInPreparationAsync(actor, adviser, customers[2], cancellationToken);
        return EntityCustomers.Count;
    }

    /// <summary>The family trust: two trustees who are its settlors and its beneficial owners, one of whom acts for it
    /// and holds the login, a trustee company, and a described class of beneficiaries; approved at the enhanced level
    /// with the statement of R27, and given one Custodial account.</summary>
    private static async Task TrustAsync(
        IServiceProvider services, IRichSeedActor actor, Guid tenantAdmin, Guid adviser, Guid customerId,
        CancellationToken cancellationToken)
    {
        await actor.SendAsync(adviser, new SaveCustomerDueDiligenceCommand
        {
            Path = customerId,
            HolderKind = nameof(HolderKind.Trust),
            Parties =
            [
                new DueDiligencePartyBody
                {
                    Role = nameof(PartyRole.Customer),
                    Entity = new DueDiligenceEntityBody
                    {
                        LegalName = EntityCustomers[0].Name,
                        LegalForm = "Discretionary family trust",
                        Country = "NZ",
                        FormedOn = "2015-06-02",
                        Address = EntityAddress("18 Example Road", "Karori", "Wellington 6012"),
                        Structure = Sample + "two trustees who decide together, and an independent trustee company. The settlors may appoint and remove trustees.",
                        BeneficiaryClasses = Sample + "the children and grandchildren of the settlors."
                    }
                },
                Person("Robin", "Example-Harper", "1971-09-04", ["Trustee", "Settlor"], ["Control"],
                    Sample + "trustee under the deed. Gives instructions for the trust.", holdsLogin: true),
                Person("Jamie", "Example-Harper", "1973-01-20", ["Trustee", "Settlor"], ["Control"], authority: null, holdsLogin: false),
                new DueDiligencePartyBody
                {
                    Role = nameof(PartyRole.Related),
                    Entity = new DueDiligenceEntityBody { LegalName = "Example Trustees Limited" },
                    Positions = ["Trustee"],
                    Note = Sample + "an independent trustee company that acts on the direction of the other two."
                }
            ],
            Relationship = new DueDiligenceRelationshipBody
            {
                Purpose = "Long-term investment of the trust fund in a managed portfolio.",
                SourceOfFunds = Sample + "the sale of a rental property the trust owned.",
                SourceOfWealth = Sample + "settled by the settlors from the sale of their business.",
                ExpectedActivity = "One deposit, then little."
            },
            Enhanced = new DueDiligenceEnhancedBody
            {
                Circumstances = [nameof(EnhancedCircumstance.PersonalAssetVehicle)],
                Reason = "The customer is a trust.",
                Examines = [nameof(ExaminedSource.SourceOfWealth)],
                RiskMitigated = Sample + "a family trust of two New Zealand residents. The deed and the identity of both settlors were seen."
            },
            RowVersion = null
        }, cancellationToken);

        var parties = (await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken)).Parties;
        var deed = await DocumentAsync(services, actor, adviser, customerId, parties[0].Id, nameof(IdentityDocumentType.TrustDeed),
            "Sample trust deed of 2 June 2015", cancellationToken);
        await VerifyAsync(services, actor, adviser, customerId, parties[0].Id, ["Name", "Structure"], "Other", [deed],
            Sample + "the deed shows two trustees and a trustee company.", cancellationToken);
        foreach (var person in new[] { parties[1].Id, parties[2].Id })
        {
            await PassportAsync(services, actor, adviser, customerId, person, cancellationToken);
        }

        await VerifyAsync(services, actor, adviser, customerId, parties[1].Id, ["Authority"], "Other", [],
            Sample + "the deed names the trustee.", cancellationToken);
        await SubmitAndApproveAsync(services, actor, tenantAdmin, adviser, customerId, [parties[1].Id, parties[2].Id], "Medium",
            "A family trust of two New Zealand residents, with one asset sold through a law firm.", cancellationToken);

        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!await db.Accounts.IgnoreQueryFilters().AnyAsync(account =>
                account.CustodyMode == CustodyMode.Custodial
                && db.DomainUsers.Any(person => person.Id == account.CustomerId && person.PublicId == customerId),
                cancellationToken))
        {
            await actor.SendAsync(adviser, new CreateAccountCommand
            {
                CustomerId = customerId,
                Name = "Example trust portfolio",
                Type = nameof(AccountType.Brokerage),
                CustodyMode = nameof(CustodyMode.Custodial),
                Currency = "NZD"
            }, cancellationToken);
        }
    }

    /// <summary>The company: one director who owns it, acts for it and holds the login; a tax profile that chose no RWT
    /// rate; approved at the standard level.</summary>
    private static async Task CompanyAsync(
        IServiceProvider services, IRichSeedActor actor, Guid tenantAdmin, Guid adviser, Guid customerId,
        CancellationToken cancellationToken)
    {
        var profile = await actor.SendAsync(tenantAdmin, new GetCustomerTaxProfileQuery(customerId), cancellationToken);
        await actor.SendAsync(tenantAdmin, new SetCustomerTaxProfileCommand
        {
            Path = customerId,
            TaxResidency = nameof(TaxResidency.NewZealand),
            IrdNumberHeld = true,
            RwtRatePercent = null,
            RowVersion = profile.RowVersion
        }, cancellationToken);
        await actor.SendAsync(adviser, new SaveCustomerDueDiligenceCommand
        {
            Path = customerId,
            HolderKind = nameof(HolderKind.Company),
            Parties =
            [
                new DueDiligencePartyBody
                {
                    Role = nameof(PartyRole.Customer),
                    Entity = new DueDiligenceEntityBody
                    {
                        LegalName = EntityCustomers[1].Name,
                        LegalForm = "New Zealand limited company",
                        Country = "NZ",
                        RegistrationNumber = "EX-0001",
                        FormedOn = "2004-05-01",
                        Address = EntityAddress("4 Example Lane", "Petone", "Lower Hutt 5012"),
                        Structure = Sample + "one director, who holds every share."
                    }
                },
                Person("Lee", "Example-Carter", "1980-02-03", ["Director", "Shareholder"], ["Ownership", "Control"],
                    Sample + "sole director.", holdsLogin: true)
            ],
            Relationship = new DueDiligenceRelationshipBody
            {
                Purpose = "Investment of the company's surplus cash.",
                SourceOfFunds = Sample + "retained profits of a joinery business.",
                ExpectedActivity = "A deposit each quarter."
            },
            RowVersion = null
        }, cancellationToken);

        var parties = (await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken)).Parties;
        var extract = await DocumentAsync(services, actor, adviser, customerId, parties[0].Id, nameof(IdentityDocumentType.RegisterExtract),
            "Sample extract of the register of companies", cancellationToken);
        await VerifyAsync(services, actor, adviser, customerId, parties[0].Id, ["Name", "Structure"], "Other", [extract],
            Sample + "the extract shows one director and one shareholder.", cancellationToken);
        await PassportAsync(services, actor, adviser, customerId, parties[1].Id, cancellationToken);
        await VerifyAsync(services, actor, adviser, customerId, parties[1].Id, ["Authority"], "Other", [],
            Sample + "the extract names the director.", cancellationToken);
        await SubmitAndApproveAsync(services, actor, tenantAdmin, adviser, customerId, [parties[1].Id], "Low",
            "A small New Zealand company with one owner, who is its director.", cancellationToken);
    }

    /// <summary>The trust in preparation: a beneficial owner with no date of birth, and nobody who holds the login.</summary>
    private static Task TrustInPreparationAsync(IRichSeedActor actor, Guid adviser, Guid customerId, CancellationToken cancellationToken) =>
        actor.SendAsync(adviser, new SaveCustomerDueDiligenceCommand
        {
            Path = customerId,
            HolderKind = nameof(HolderKind.Trust),
            Parties =
            [
                new DueDiligencePartyBody
                {
                    Role = nameof(PartyRole.Customer),
                    Entity = new DueDiligenceEntityBody
                    {
                        LegalName = EntityCustomers[2].Name,
                        LegalForm = "Discretionary family trust",
                        Country = "NZ",
                        Address = EntityAddress("7 Sample Street", "Rotorua 3010")
                    }
                },
                Person("Aroha", "Example-Ngata", dateOfBirth: null, ["Trustee"], ["Control"], authority: null, holdsLogin: false)
            ],
            Relationship = new DueDiligenceRelationshipBody { Purpose = "Savings for the family." },
            RowVersion = null
        }, cancellationToken);

    private static DueDiligencePartyBody Person(
        string firstName, string familyName, string? dateOfBirth, List<string?> positions, List<string?> owner, string? authority,
        bool holdsLogin) => new()
    {
        Role = nameof(PartyRole.Related),
        Person = new DueDiligencePersonBody
        {
            FirstName = firstName,
            FamilyName = familyName,
            DateOfBirth = dateOfBirth,
            Address = dateOfBirth is null ? null : EntityAddress("18 Example Road", "Karori", "Wellington 6012")
        },
        Positions = positions,
        BeneficialOwner = owner,
        ActsOnBehalf = authority is not null,
        Authority = authority,
        HoldsLogin = holdsLogin
    };

    private static DueDiligenceAddressBody EntityAddress(params string[] lines) => new() { Lines = [.. lines], Country = "NZ" };

    private static async Task<Guid> DocumentAsync(
        IServiceProvider services, IRichSeedActor actor, Guid adviser, Guid customerId, Guid partyId, string type,
        string description, CancellationToken cancellationToken) =>
        await RecordSupportingAsync(services, actor, adviser, customerId, partyId, new RecordIdentityDocumentCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Type = type,
            Description = description
        }, cancellationToken);

    /// <summary>A sample passport of a person and a verification of the name and the date of birth from it, in person.</summary>
    private static async Task PassportAsync(
        IServiceProvider services, IRichSeedActor actor, Guid adviser, Guid customerId, Guid partyId, CancellationToken cancellationToken)
    {
        var passport = await RecordSupportingAsync(services, actor, adviser, customerId, partyId, new RecordIdentityDocumentCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Type = nameof(IdentityDocumentType.Passport),
            IssuingCountry = "NZ",
            Number = $"RE{partyId.ToString("N")[..6].ToUpperInvariant()}",
            IssueDate = "2022-05-04",
            ExpiryDate = "2032-05-04"
        }, cancellationToken);
        await VerifyAsync(services, actor, adviser, customerId, partyId, ["Name", "DateOfBirth"], "InPerson", [passport], note: null, cancellationToken);
    }

    private static async Task VerifyAsync(
        IServiceProvider services, IRichSeedActor actor, Guid adviser, Guid customerId, Guid partyId, List<string?> verifies, string method, List<Guid> documents,
        string? note, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime)
            .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        await actor.SendAsync(adviser, new RecordIdentityVerificationCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Verifies = verifies,
            Method = method,
            Documents = documents,
            VerifiedOn = today,
            Note = note,
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
    }

    /// <summary>The Adviser submits; the demo TenantAdmin records an own search of each person under due diligence, as
    /// no worker answers during a seed, and approves at the level the record was prepared at.</summary>
    private static async Task SubmitAndApproveAsync(
        IServiceProvider services, IRichSeedActor actor, Guid tenantAdmin, Guid adviser, Guid customerId, Guid[] persons, string rating,
        string reason, CancellationToken cancellationToken)
    {
        await actor.SendAsync(adviser, new SubmitDueDiligenceCommand
        {
            CustomerId = customerId,
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
        var rowVersion = await RowVersionAsync(actor, tenantAdmin, customerId, cancellationToken);
        foreach (var person in persons)
        {
            await OwnSearchAsync(services, tenantAdmin, customerId, person, rowVersion, [], cancellationToken);
        }

        var item = await actor.SendAsync(tenantAdmin, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        await actor.SendAsync(tenantAdmin, new ApproveDueDiligenceCommand
        {
            CustomerId = customerId,
            Level = item.Level,
            RiskRating = rating,
            RiskRatingReason = reason,
            RowVersion = item.RowVersion
        }, cancellationToken);
    }

    /// <summary>A password nobody knows, for a Customer a top-up run adds: the top-up reads no password.</summary>
    private static string UnknownPassword() => $"Rs!{Convert.ToBase64String(RandomNumberGenerator.GetBytes(18))}a1";
}
