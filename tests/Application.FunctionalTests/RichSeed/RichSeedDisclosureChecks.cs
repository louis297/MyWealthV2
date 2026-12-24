using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Disclosure;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests.RichSeed;

using static RichSeedAdviceRecordChecks;

// rich-demo-seed R42: the disclosure of the demo firm, read as a TenantAdmin of the firm reads it.
internal static class RichSeedDisclosureChecks
{
    private const string Sample = "Sample text of a made-up firm.";

    private static readonly string[] FirstStage = ["Products", "Limits", "Fees", "Conflicts"];
    private static readonly string[] SecondStage = ["Complaints", "Duties"];
    private static readonly string[] WithText = [.. FirstStage, .. SecondStage];

    internal static async Task Run_WritesTwoVersionsOfTheStatement_AndOneOfTheStatementOfEachAdviser()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var demo = await db.Tenants.AsNoTracking().SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode);

        var statement = await SendAsync(new GetDisclosureStatementQuery(demo.PublicId));
        statement.Version.ShouldBe(2);
        statement.Sections.Where(section => section.Text is not null).Select(section => section.Section).ShouldBe(WithText);
        statement.Sections.Where(section => section.Text is not null).ShouldAllBe(section => section.Text!.StartsWith(Sample));
        statement.Versions.Select(line => line.MaterialChanges).ToList()[0].ShouldBe(["Fees"]);
        statement.Versions[0].ChangeNote.ShouldBe("Sample data: an invented change of the fee text.");

        var advisers = await db.DomainUsers.AsNoTracking()
            .Where(person => person.TenantId == demo.Id && person.Role == UserRole.Adviser)
            .Select(person => person.PublicId)
            .ToListAsync();
        advisers.Count.ShouldBeGreaterThan(1);
        foreach (var adviser in advisers)
        {
            var written = await SendAsync(new GetAdviserStatementQuery(adviser));
            (written.Version, written.FinancialAdviser, written.Reliability).ShouldBe((1, true, null));
        }

        // R42: every Tenant keeps the setting off.
        (await db.Tenants.AsNoTracking().Select(row => row.AdviceNeedsDisclosure).ToListAsync()).ShouldAllBe(asks => !asks);
    }

    internal static async Task Run_LeavesACustomerWithAWithdrawnLine_OneWhoseFeesChanged_AndOneWhoWasGivenEverything()
    {
        var records = (await SendAsync(new GetAdviceRecordsQuery(PageSize: 100))).Items;
        Guid CustomerOf(Func<AdviceRecordLineDto, bool> record) => records.Where(record).ShouldHaveSingleItem().Customer.Id;

        // The three Customers of R40, in its order: advice withdrawn, a departure, and a review that replaced the first advice.
        var first = await DisclosuresOfAsync(CustomerOf(record => record.Status == nameof(AdviceRecordStatus.Withdrawn)));
        first.Sections.ShouldAllBe(section => section.State == "NotGiven");
        first.Adviser.State.ShouldBe("NotGiven");
        var mistaken = first.Lines.ShouldHaveSingleItem();
        mistaken.Withdrawn.ShouldBeTrue();
        mistaken.Sections.ShouldBe(["Products"]);
        (await LineAsync(CustomerOf(record => record.Status == nameof(AdviceRecordStatus.Withdrawn)), mistaken.Id))
            .Withdrawn!.Note.ShouldBe("Sample data: recorded under the wrong customer.");

        var second = await DisclosuresOfAsync(CustomerOf(record => record.Status == nameof(AdviceRecordStatus.InPreparation)));
        second.Sections.Where(section => section.State == "Changed").ShouldHaveSingleItem().Section.ShouldBe("Fees");
        second.Sections.Where(section => section.Section != "Fees").ShouldAllBe(section => section.State == "Given");
        (second.Adviser.State, second.NatureAndScope, second.Advice).ShouldBe(("Given", "Incomplete", "Complete"));
        second.Lines.Count.ShouldBe(2);
        second.Lines.ShouldAllBe(line => line.Channel == nameof(AdviceChannel.Email) && line.InWriting);
        var scope = second.Lines.Where(line => line.Adviser is not null).ShouldHaveSingleItem();
        scope.Sections.ShouldBe(FirstStage);
        scope.AcknowledgedOn.ShouldNotBeNull();
        var advice = second.Lines.Where(line => line.Adviser is null).ShouldHaveSingleItem();
        advice.Sections.ShouldBe(SecondStage);
        advice.AcknowledgedOn.ShouldBeNull();

        var third = await DisclosuresOfAsync(CustomerOf(record => record.Replaced));
        (third.StatementVersion, third.NatureAndScope, third.Advice).ShouldBe((2, "Complete", "Complete"));
        var told = third.Lines.ShouldHaveSingleItem();
        (told.Channel, told.InWriting, told.WrittenOffered).ShouldBe((nameof(AdviceChannel.InPerson), false, true));
        told.Sections.ShouldBe(WithText);
        told.Adviser.ShouldNotBeNull();

        // Each line is recorded by the Adviser of the Customer, and no other Customer has one.
        foreach (var read in new[] { first, second, third })
        {
            read.Lines.ShouldAllBe(line => line.RecordedBy.Id == read.Adviser.Person.Id);
        }

        (await CountsAsync()).Lines.ShouldBe(4);

        // R42: the lines are of the run day, so the advice that was given before it keeps that not all was given.
        var given = records.Where(record => record.Status != nameof(AdviceRecordStatus.InPreparation)).ToList();
        given.Count.ShouldBe(4);
        given.ShouldAllBe(record => record.Disclosure == "Incomplete");
    }

    internal static async Task<(int Statements, int AdviserStatements, int Lines)> CountsAsync()
    {
        using var scope = FunctionalTestSetup.ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return (
            await db.DisclosureStatementVersions.CountAsync(),
            await db.AdviserStatementVersions.CountAsync(),
            await db.DisclosureLines.CountAsync());
    }

    private static Task<CustomerDisclosuresDto> DisclosuresOfAsync(Guid customer) => SendAsync(new GetCustomerDisclosuresQuery(customer));

    private static Task<DisclosureLineDto> LineAsync(Guid customer, Guid line) => SendAsync(new GetCustomerDisclosureLineQuery(customer, line));
}
