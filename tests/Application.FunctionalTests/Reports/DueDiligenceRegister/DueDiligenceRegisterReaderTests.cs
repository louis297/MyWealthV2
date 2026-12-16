using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.NominatedBankAccounts;
using MyWealthV2.Application.FunctionalTests.Users;
using MyWealthV2.Application.Reports.DueDiligenceRegister;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;

namespace MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;

/// <summary>Due-diligence-file-and-register R36 to R41: the lines and the counts of the register reader.</summary>
[Parallelizable]
public class DueDiligenceRegisterReaderTests : TestBase
{
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    private static DateOnly Today => DateOnly.FromDateTime(Now.UtcDateTime);

    private static async Task<DueDiligenceRegisterRead> ReadAsync(Tenant tenant, DateOnly? to = null, DateTimeOffset? now = null)
    {
        using var scope = FunctionalTestSetup.WebApiServices.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<DueDiligenceRegisterReader>();
        return await reader.ReadAsync(tenant.Id, to, now ?? Now, CancellationToken.None);
    }

    private static RegisterLine LineOf(DueDiligenceRegisterRead read, User customer)
    {
        read.Lines.Select(line => line.CustomerId).ShouldContain(customer.PublicId);
        return read.Lines.Single(line => line.CustomerId == customer.PublicId);
    }

    private static async Task SqlAsync(FormattableString sql)
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(sql);
    }

    private static Task SetCreatedAsync(User user, DateTimeOffset created) =>
        SqlAsync($"UPDATE [Users] SET [Created] = {created} WHERE [Id] = {user.Id}");

    private static Task SetCountryAsync(User customer, string country) =>
        SqlAsync($"""
            UPDATE p SET [AddressCountry] = {country}
            FROM [DueDiligencePersonParticulars] p
            JOIN [DueDiligenceSubmissions] s ON s.[Id] = p.[SubmissionId]
            JOIN [DueDiligenceRecords] r ON r.[Id] = s.[RecordId]
            WHERE r.[CustomerId] = {customer.Id}
            """);

    [Test]
    public async Task EveryCustomerOfTheTenant_HasOneLine_InTheOrderOfTheName_ADisabledOneAndOneWithNoRecordAmongThem()
    {
        var world = await NominatedWorld.CreateAsync();
        var zed = await TestApp.CreatePersonAsync(UserRole.Customer, "ada zed", "zed@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        await BankFeedHttp.SetCustomerDisabledAsync(zed.Id, disabled: true);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        var south = await NominatedWorld.CreateAsync("South Advisory", "south-advisory");

        var read = await ReadAsync(world.Tenant);

        read.TenantName.ShouldBe("North Advisory");
        read.Lines.Select(line => line.Name).ShouldBe(["ada zed", world.Customer.Name, "Olga Other"]);
        LineOf(read, zed).UserStatus.ShouldBe("Disabled");
        var olga = LineOf(read, world.OtherCustomer);
        (olga.RecordStatus, olga.HolderKind, olga.LegalName, olga.Approved, olga.Review).ShouldBe(("None", null, null, null, null));
        olga.Marks.ShouldBe(new RegisterMarks(false, false, "NotKnown", null));
        olga.Adviser.ShouldBe("Bob Adviser");
        (await ReadAsync(south.Tenant)).Lines.Select(line => line.CustomerId).ShouldNotContain(world.Customer.PublicId);
    }

    [Test]
    public async Task TheLineOfAnApprovedRecord_HasItsApprovalReviewScreeningAndMarks()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await AccountHttp.OpenAccountAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var line = LineOf(await ReadAsync(world.Tenant), world.Customer);

        line.HolderKind.ShouldBe("Individual");
        line.LegalName.ShouldBe("Jordan Fixture");
        line.RecordStatus.ShouldBe("Approved");
        line.Change.ShouldBeNull();
        line.Approved.ShouldNotBeNull();
        (line.Approved.Submission, line.Approved.On, line.Approved.Level, line.Approved.RiskRatingName, line.Approved.RiskRatingBand, line.Approved.FirstOn)
            .ShouldBe((1, Today, "Standard", "Low", "Low", Today));
        line.Review.ShouldNotBeNull();
        (line.Review.LastReviewedOn, line.Review.NextReviewOn, line.Review.Due, line.Review.Overdue).ShouldBe((Today, (DateOnly?)null, false, false));
        line.Screening.ShouldBe(new RegisterScreening(false, 0));
        line.Marks.ShouldBe(new RegisterMarks(false, false, "NewZealand", null));
        (line.Restricted, line.OpenAlerts, line.HasAccount, line.FirstAccountOn, line.Relationship).ShouldBe((false, 0, true, (DateOnly?)Today, null));
    }

    [Test]
    public async Task ASecondApproval_IsTheApprovedSubmission_AndTheFirstIsFirstOn()
    {
        var (world, _, _) = await DecisionHttp.ApprovedWorldAsync();
        await SqlAsync($"""
            UPDATE s SET [DecidedAt] = {Now.AddDays(-400)}
            FROM [DueDiligenceSubmissions] s JOIN [DueDiligenceRecords] r ON r.[Id] = s.[RecordId]
            WHERE r.[CustomerId] = {world.Customer.Id} AND s.[Number] = 1
            """);
        await DecisionHttp.StartAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.SubmitAsync(world.AdviserToken.AccessToken, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId, "Medium");

        var line = LineOf(await ReadAsync(world.Tenant), world.Customer);

        line.Approved.ShouldNotBeNull();
        (line.Approved.Submission, line.Approved.On, line.Approved.RiskRatingName, line.Approved.FirstOn)
            .ShouldBe((2, Today, "Medium", DateOnly.FromDateTime(Now.AddDays(-400).UtcDateTime)));
    }

    [Test]
    public async Task ARecordDue_IsOverdue_AfterTheDaysOfTheSetting()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await ReviewHttp.AddAsync(world.Customer.PublicId, ReviewHttp.RatingNotOnList());
        var raised = (await ReviewHttp.StoredAsync(world.Customer.PublicId)).Single().RaisedAt;

        var due = LineOf(await ReadAsync(world.Tenant, now: raised.AddDays(30)), world.Customer).Review;
        var overdue = LineOf(await ReadAsync(world.Tenant, now: raised.AddDays(31)), world.Customer).Review;

        due.ShouldNotBeNull();
        (due.Due, due.Overdue, due.DueDays).ShouldBe((true, false, (int?)30));
        due.DueSince.ShouldBe(raised);
        overdue.ShouldNotBeNull();
        (overdue.Due, overdue.Overdue, overdue.DueDays).ShouldBe((true, true, (int?)31));
    }

    [Test]
    public async Task TheMarks_AreReadFromAMatch_ACircumstance_ATrust_AndTheAddress()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var pep = world.Customer;
        var circumstance = world.OtherCustomer;
        var trust = await TestApp.CreatePersonAsync(UserRole.Customer, "Tui Trust", "tui@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        var abroad = await TestApp.CreatePersonAsync(UserRole.Customer, "Ari Abroad", "ari@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        foreach (var customer in new[] { pep, circumstance, trust, abroad })
        {
            await DueDiligenceFixture.ApproveAsync(customer.PublicId);
        }

        var party = EvidenceHttp.PartyIdOf(await DueDiligenceHttp.GetAsync(admin, pep.PublicId));
        await ScreeningHttp.OwnSearchAsync(admin, pep.PublicId, party, [ScreeningHttp.Entry()]);
        await SqlAsync($"UPDATE [DueDiligenceScreeningHits] SET [Status] = {(int)ScreeningHitStatus.Match} WHERE [PartyId] IN (SELECT [Id] FROM [DueDiligenceParties] WHERE [RecordId] = (SELECT [Id] FROM [DueDiligenceRecords] WHERE [CustomerId] = {pep.Id}))");
        await SqlAsync($"""
            UPDATE s SET [Level] = 1, [EnhancedReason] = N'Sample reason.', [CircumstancePoliticallyExposedPerson] = 1,
                [CircumstancePersonalAssetVehicle] = 1, [ExaminesSourceOfWealth] = 1
            FROM [DueDiligenceSubmissions] s JOIN [DueDiligenceRecords] r ON r.[Id] = s.[RecordId]
            WHERE r.[CustomerId] = {circumstance.Id}
            """);
        await DueDiligenceFixture.SetHolderKindAsync(trust.PublicId, HolderKind.Trust);
        await SetCountryAsync(abroad, "AU");

        var read = await ReadAsync(world.Tenant);

        LineOf(read, pep).Marks.ShouldBe(new RegisterMarks(true, false, "NewZealand", null));
        LineOf(read, circumstance).Marks.ShouldBe(new RegisterMarks(true, true, "NewZealand", null));
        LineOf(read, circumstance).Approved!.Level.ShouldBe("Enhanced");
        LineOf(read, trust).Marks.ShouldBe(new RegisterMarks(false, true, "NewZealand", null));
        LineOf(read, trust).HolderKind.ShouldBe("Trust");
        LineOf(read, abroad).Marks.ShouldBe(new RegisterMarks(false, false, "Overseas", "AU"));
        LineOf(read, pep).Screening.HitsToDecide.ShouldBe(0);
    }

    [Test]
    public async Task TheYear_CountsTheCustomersFromTheirCreationToTheirEnd_AndTheCountsOfNow()
    {
        var world = await NominatedWorld.CreateAsync();
        var admin = world.TenantAdmin.AccessToken;
        var to = new DateOnly(2026, 6, 30);
        var yearAt = new DateTimeOffset(2026, 7, 1, 2, 0, 0, TimeSpan.Zero);
        var later = await TestApp.CreatePersonAsync(UserRole.Customer, "Lee Later", "lee@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        var gone = await TestApp.CreatePersonAsync(UserRole.Customer, "Gus Gone", "gus@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        var left = await TestApp.CreatePersonAsync(UserRole.Customer, "Liv Left", "liv@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        var back = await TestApp.CreatePersonAsync(UserRole.Customer, "Bea Back", "bea@north.example", "Password1!", world.Tenant.Id, world.Adviser.Id);
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await AccountHttp.OpenAccountAsync(admin, world.OtherCustomer.PublicId);
        foreach (var customer in new[] { world.Customer, world.OtherCustomer, gone, left, back })
        {
            await SetCreatedAsync(customer, new DateTimeOffset(2024, 1, 10, 0, 0, 0, TimeSpan.Zero));
        }

        await SetCreatedAsync(later, new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero));
        await SqlAsync($"UPDATE s SET [DecidedAt] = {new DateTimeOffset(2025, 3, 1, 0, 0, 0, TimeSpan.Zero)} FROM [DueDiligenceSubmissions] s JOIN [DueDiligenceRecords] r ON r.[Id] = s.[RecordId] WHERE r.[CustomerId] = {world.Customer.Id}");
        await SqlAsync($"UPDATE [Accounts] SET [Created] = {new DateTimeOffset(2025, 2, 1, 0, 0, 0, TimeSpan.Zero)} WHERE [CustomerId] = {world.OtherCustomer.Id}");
        await RelationshipFixture.EndAsync(admin, gone.PublicId, new DateOnly(2025, 6, 1));
        await RelationshipFixture.EndAsync(admin, left.PublicId, new DateOnly(2026, 2, 1));
        var withdrawn = await RelationshipFixture.EndAsync(admin, back.PublicId, new DateOnly(2025, 1, 1));
        await RelationshipHttp.WithdrawAsync(admin, back.PublicId, withdrawn);

        var read = await ReadAsync(world.Tenant, to, yearAt);

        (read.From, read.To).ShouldBe((new DateOnly(2025, 7, 1), to));
        var year = read.Year;
        (year.InYear, year.ApprovedByTo, year.AccountWithoutApproval, year.Neither).ShouldBe((4, 1, 1, 2));
        year.AtEnd.ShouldBe(3);
        year.Kinds.Select(kind => (kind.Kind, kind.Count)).ShouldBe([
            ("IndividualNewZealand", 1), ("IndividualOverseas", 0), ("EntityNewZealand", 0), ("EntityOverseas", 0), ("NotKnown", 2)
        ]);
        year.Kinds.Select(kind => kind.Percent).ShouldBe([33.3m, 0m, 0m, 0m, 66.7m]);
        year.Kinds.Sum(kind => kind.Percent).ShouldBe(100.0m);
        (year.Created, year.Ended).ShouldBe((0, 1));

        var now = read.Now;
        now.Customers.ShouldBe(6);
        now.ByStatus.ShouldBe([("None", 5), ("InPreparation", 0), ("Submitted", 0), ("Declined", 0), ("Approved", 1)]);
        now.Approved.ShouldContain(("Standard", "Low", 1));
        now.Approved.Sum(cell => cell.Count).ShouldBe(1);
        (now.Ended, now.KeptPast, now.NoNextReview).ShouldBe((2, 0, 1));
        LineOf(read, left).Relationship.ShouldBe(new RegisterRelationship(new DateOnly(2026, 2, 1), new DateOnly(2031, 2, 1)));
        LineOf(read, back).Relationship.ShouldBeNull();
    }

    [Test]
    public async Task WithoutTo_TheYearEndsTheDayBeforeTheRead_AndATenantWithNoCustomerHasNoLine()
    {
        var tenant = await TestApp.CreateTenantAsync("Empty Advisory", "empty-advisory");

        var read = await ReadAsync(tenant, now: new DateTimeOffset(2027, 7, 1, 2, 0, 0, TimeSpan.Zero));

        (read.From, read.To).ShouldBe((new DateOnly(2026, 7, 1), new DateOnly(2027, 6, 30)));
        read.Lines.ShouldBeEmpty();
        read.Now.Customers.ShouldBe(0);
        read.Year.Kinds.ShouldAllBe(kind => kind.Percent == 0m);
    }

    [Test]
    public async Task AnAlertOpenAndTheAlertsOfTheYear_AreCounted_AndARestrictionMarksTheLine()
    {
        var world = await NominatedWorld.CreateAsync();
        await DueDiligenceFixture.ApproveAsync(world.Customer.PublicId);
        await AccountMonitoring.MonitoringHttp.RaisedAsync(world.AdviserToken.AccessToken, world.Customer.PublicId, "Sample note.");
        await RestrictionHttp.RestrictAsync(world.TenantAdmin.AccessToken, world.Customer.PublicId);

        var read = await ReadAsync(world.Tenant, Today, Now);

        var line = LineOf(read, world.Customer);
        (line.OpenAlerts, line.Restricted).ShouldBe((1, true));
        (read.Year.AlertsRaised, read.Year.AlertsOpen, read.Year.AlertsExplained, read.Year.AlertsUnexplained).ShouldBe((1, 1, 0, 0));
        (read.Now.WithOpenAlert, read.Now.Restricted).ShouldBe((1, 1));
    }
}
