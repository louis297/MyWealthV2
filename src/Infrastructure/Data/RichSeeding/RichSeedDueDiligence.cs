using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.DueDiligence;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Due-diligence-decision §9.1: the due diligence records of the rich seed's Customers, written through the commands by
/// the people the flow names. The Customer's Adviser writes the record, records a passport and a verification of it,
/// and submits; the demo TenantAdmin approves. Every person, document and number is invented (roadmap P12).
/// </summary>
public static class RichSeedDueDiligence
{
    private const string Purpose = "Long-term savings in a managed portfolio.";
    private const string SourceOfFunds = "Salary and savings.";
    private const string ExpectedActivity = "A first deposit, then a deposit each quarter.";

    /// <summary>The Customers the seed opens a Custodial account for: those of rich-demo-seed R19, and the two of the
    /// firm work, in that order, each once.</summary>
    public static IReadOnlyList<PlannedCustomer> CustodialCustomers(RichSeedSettings settings, PeoplePlan people)
    {
        var active = people.Customers.Where(customer => !customer.Disabled).ToList();
        return Enumerable.Range(0, RichSeedCustodial.AccountCount(settings))
            .Concat([3, 4])
            .Select(index => active[index % active.Count])
            .Distinct()
            .ToList();
    }

    /// <summary>The states of a record seeded on the active Customers without a Custodial account, in order.</summary>
    public static IReadOnlyList<string> OtherStateOrder { get; } = ["None", "InPreparation", "Ready", "Submitted", "Declined"];

    public static IReadOnlyList<(PlannedCustomer Customer, string State)> OtherStates(RichSeedSettings settings, PeoplePlan people) =>
        throw new NotImplementedException();

    public static (PlannedCustomer InPreparation, PlannedCustomer Submitted) ChangeCustomers(RichSeedSettings settings, PeoplePlan people) =>
        throw new NotImplementedException();

    public static (PlannedCustomer Restricted, PlannedCustomer Lifted) RestrictedCustomers(RichSeedSettings settings, PeoplePlan people) =>
        throw new NotImplementedException();

    /// <summary>Approves a record for each Customer of <see cref="CustodialCustomers"/>: mostly Low, some Medium, one
    /// High.</summary>
    public static async Task RunAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        PeoplePlan people,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var customers = CustodialCustomers(settings, people);
        for (var index = 0; index < customers.Count; index++)
        {
            var rating = index == 2 ? "High" : index % 4 == 3 ? "Medium" : "Low";
            await ApproveAsync(services, settings, directory, customers[index], rating, cancellationToken);
        }
    }

    /// <summary>A record of <paramref name="customer"/> written, verified, submitted by their Adviser and approved by the
    /// demo TenantAdmin with <paramref name="rating"/>.</summary>
    public static async Task ApproveAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        string rating,
        CancellationToken cancellationToken)
    {
        await PrepareAsync(services, settings, directory, customer, complete: true, verify: true, cancellationToken);
        await SubmitAsync(services, directory, customer, cancellationToken);
        var actor = services.GetRequiredService<IRichSeedActor>();
        var customerId = directory[customer.Email];
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        await actor.SendAsync(tenantAdmin, new ApproveDueDiligenceCommand
        {
            CustomerId = customerId,
            Level = "Standard",
            RiskRating = rating,
            RiskRatingReason = rating switch
            {
                "High" => "Source of funds from overseas; deposits larger than the stated purpose suggests.",
                "Medium" => "Self-employed; deposits vary from month to month.",
                _ => "New Zealand resident, salary earner, deposits as expected for the stated purpose."
            },
            RowVersion = await RowVersionAsync(actor, tenantAdmin, customerId, cancellationToken)
        }, cancellationToken);
    }

    /// <summary>The first write of a record by the Customer's Adviser: complete, or without the purpose; with a
    /// passport and a verification of the name and the date of birth when <paramref name="verify"/>.</summary>
    public static async Task PrepareAsync(
        IServiceProvider services,
        RichSeedSettings settings,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        bool complete,
        bool verify,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var adviser = directory[customer.AdviserEmail];
        var customerId = directory[customer.Email];
        var number = customer.Email.Split('@')[0].Replace("rich-customer-", "", StringComparison.Ordinal);
        var random = RichSeedRandom.For(settings.Seed, "due-diligence", int.Parse(number));
        var (firstName, familyName) = Split(customer.Name);
        await actor.SendAsync(adviser, new SaveCustomerDueDiligenceCommand
        {
            Path = customerId,
            HolderKind = "Individual",
            Parties =
            [
                new DueDiligencePartyBody
                {
                    Role = "Customer",
                    Person = new DueDiligencePersonBody
                    {
                        FirstName = firstName,
                        FamilyName = familyName,
                        DateOfBirth = new DateOnly(1950, 1, 1).AddDays(random.Next(365 * 50)).ToString("yyyy-MM-dd"),
                        Address = new DueDiligenceAddressBody
                        {
                            Lines = [$"{random.Next(1, 200)} Example Street", "Wellington 6011"],
                            Country = "NZ"
                        }
                    }
                }
            ],
            Relationship = new DueDiligenceRelationshipBody
            {
                Purpose = complete ? Purpose : null,
                SourceOfFunds = SourceOfFunds,
                ExpectedActivity = ExpectedActivity
            },
            RowVersion = null
        }, cancellationToken);

        if (!verify)
        {
            return;
        }

        var item = await actor.SendAsync(adviser, new GetCustomerDueDiligenceQuery(customerId), cancellationToken);
        var partyId = item.Parties[0].Id;
        var today = services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var passport = await actor.SendAsync(adviser, new RecordIdentityDocumentCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Type = "Passport",
            IssuingCountry = "NZ",
            Number = $"RS{number}{random.Next(1000, 9999)}",
            IssueDate = "2022-05-04",
            ExpiryDate = "2032-05-04"
        }, cancellationToken);
        await actor.SendAsync(adviser, new RecordIdentityVerificationCommand
        {
            CustomerId = customerId,
            PartyId = partyId,
            Verifies = ["Name", "DateOfBirth"],
            Method = "InPerson",
            Documents = [passport],
            VerifiedOn = today.ToString("yyyy-MM-dd"),
            RowVersion = item.RowVersion
        }, cancellationToken);
    }

    /// <summary>The Customer's Adviser submits the record.</summary>
    public static async Task SubmitAsync(
        IServiceProvider services,
        RichSeedPeopleDirectory directory,
        PlannedCustomer customer,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var adviser = directory[customer.AdviserEmail];
        var customerId = directory[customer.Email];
        await actor.SendAsync(adviser, new SubmitDueDiligenceCommand
        {
            CustomerId = customerId,
            RowVersion = await RowVersionAsync(actor, adviser, customerId, cancellationToken)
        }, cancellationToken);
    }

    public static async Task<string?> RowVersionAsync(
        IRichSeedActor actor, Guid person, Guid customerId, CancellationToken cancellationToken) =>
        (await actor.SendAsync(person, new GetCustomerDueDiligenceQuery(customerId), cancellationToken)).RowVersion;

    /// <summary>The first word as the first name and the rest as the family name; a name of one word is a family
    /// name.</summary>
    private static (string? FirstName, string FamilyName) Split(string name)
    {
        var space = name.IndexOf(' ', StringComparison.Ordinal);
        return space < 0 ? (null, name) : (name[..space], name[(space + 1)..]);
    }
}
