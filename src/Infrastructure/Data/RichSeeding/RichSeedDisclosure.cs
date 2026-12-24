using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Disclosure;
using MyWealthV2.Domain.Disclosure;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-demo-seed R42: the disclosure of the demo firm, each part written through the commands of the feature by the person who
/// writes it in the product: two versions of the disclosure statement by the SystemAdmin, a statement about every Adviser by the
/// demo TenantAdmin, and disclosure lines of the first three Customers of the Custodial accounts by their Adviser. Every text is
/// invented and says so (roadmap P10).
/// </summary>
public static class RichSeedDisclosure
{
    /// <summary>How every text of the statement starts.</summary>
    public const string Sample = "Sample text of a made-up firm.";

    public const string WithdrawalNote = "Sample data: recorded under the wrong customer.";

    public const string ChangeNote = "Sample data: an invented change of the fee text.";

    public const string MeetingNote = "Sample data: an invented meeting.";

    private static readonly IReadOnlyList<(DisclosureSection Section, string Text)> FirstVersion =
    [
        (DisclosureSection.Products, "We give advice on the model portfolios of our own firm, which hold listed shares and funds. We give no advice on the products of another provider."),
        (DisclosureSection.Limits, "We give no advice on insurance, loans, property or tax."),
        (DisclosureSection.Fees, "We charge no fee for the advice itself. We charge an advisory fee on the money you hold with us, at the rates shown with this text."),
        (DisclosureSection.Conflicts, "We earn our advisory fee only on money that is held with us, so we earn more when you bring more. We write down in each advice how your interests came first."),
        (DisclosureSection.Complaints, "Tell your adviser, or write to complaints@firm.example. We answer within 20 working days. If you do not agree with our answer, you can go to our dispute resolution scheme, which costs you nothing."),
        (DisclosureSection.Duties, "We and our advisers must put your interests first, act with care, diligence and skill, and meet the standards of the code of conduct.")
    ];

    private const string FeesOfTheSecondVersion =
        "We charge no fee for the advice itself. We charge an advisory fee on the money you hold with us, at the rates shown with this text, and we take it each month from the account it is for.";

    private static readonly DisclosureSection[] FirstStage =
        [DisclosureSection.Products, DisclosureSection.Limits, DisclosureSection.Fees, DisclosureSection.Conflicts];

    private static readonly DisclosureSection[] SecondStage = [DisclosureSection.Complaints, DisclosureSection.Duties];

    public static async Task RunAsync(
        IServiceProvider services,
        IReadOnlyList<RichSeedCustodial.OpenedAccount> accounts,
        RichSeedPeopleDirectory directory,
        CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        var systemAdmin = await RichSeedClose.SystemAdminAsync(services, cancellationToken);
        var tenantAdmin = directory[DevelopmentIdentitySeeder.TenantAdminEmail];
        var (tenant, advisers) = await FirmAsync(services, cancellationToken);

        await actor.SendAsync(systemAdmin, new WriteDisclosureStatementCommand
        {
            Replaces = 0,
            Sections = Sections(FirstVersion),
            MaterialChanges = []
        }.For(tenant), cancellationToken);
        foreach (var adviser in advisers)
        {
            await actor.SendAsync(
                tenantAdmin,
                new WriteAdviserStatementCommand { Replaces = 0, FinancialAdviser = true, Material = true }.For(adviser),
                cancellationToken);
        }

        // The second Customer was given everything, stage by stage, and then the text of the fees changed.
        var second = new Writer(services, actor, directory, accounts[1]);
        var scope = await second.RecordAsync(1, FirstStage, withAdviser: true, AdviceChannel.Email, inWriting: true, note: null, cancellationToken);
        await second.RecordAsync(1, SecondStage, withAdviser: false, AdviceChannel.Email, inWriting: true, note: null, cancellationToken);
        await second.AcknowledgeAsync(scope, cancellationToken);

        // The first Customer has a line that was recorded by mistake and withdrawn, and no other.
        var first = new Writer(services, actor, directory, accounts[0]);
        var mistaken = await first.RecordAsync(
            1, [DisclosureSection.Products], withAdviser: false, AdviceChannel.Email, inWriting: true, note: null, cancellationToken);
        await first.WithdrawAsync(mistaken, cancellationToken);

        await actor.SendAsync(systemAdmin, new WriteDisclosureStatementCommand
        {
            Replaces = 1,
            Sections = Sections(FirstVersion.Select(row => row.Section == DisclosureSection.Fees ? (row.Section, FeesOfTheSecondVersion) : row)),
            MaterialChanges = [nameof(DisclosureSection.Fees)],
            ChangeNote = ChangeNote
        }.For(tenant), cancellationToken);

        // The third was told everything at a meeting, by the second version.
        var third = new Writer(services, actor, directory, accounts[2]);
        await third.RecordAsync(
            2, [.. FirstStage, .. SecondStage], withAdviser: true, AdviceChannel.InPerson, inWriting: false, MeetingNote, cancellationToken);
    }

    private static List<DisclosureSectionBody?> Sections(IEnumerable<(DisclosureSection Section, string Text)> texts) =>
        [.. texts.Select(row => new DisclosureSectionBody { Section = row.Section.ToString(), Text = $"{Sample} {row.Text}" })];

    /// <summary>The demo Tenant and every Adviser of it, in the order they were created.</summary>
    private static async Task<(Guid Tenant, IReadOnlyList<Guid> Advisers)> FirmAsync(
        IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var tenant = await db.Tenants.AsNoTracking()
            .SingleAsync(row => row.Code == DevelopmentIdentitySeeder.DemoTenantCode, cancellationToken);
        var advisers = await db.DomainUsers.AsNoTracking()
            .Where(person => person.TenantId == tenant.Id && person.Role == UserRole.Adviser)
            .OrderBy(person => person.Id)
            .Select(person => person.PublicId)
            .ToListAsync(cancellationToken);
        return (tenant.PublicId, advisers);
    }

    /// <summary>What the Adviser of one Customer records.</summary>
    private sealed class Writer(
        IServiceProvider services, IRichSeedActor actor, RichSeedPeopleDirectory directory, RichSeedCustodial.OpenedAccount account)
    {
        private readonly Guid _customer = directory[account.CustomerEmail];
        private readonly Guid _adviser = directory[account.AdviserEmail];

        public Task<Guid> RecordAsync(
            int version,
            IEnumerable<DisclosureSection> sections,
            bool withAdviser,
            AdviceChannel channel,
            bool inWriting,
            string? note,
            CancellationToken cancellationToken) =>
            actor.SendAsync(_adviser, new RecordDisclosureLineCommand
            {
                GivenOn = Today(),
                Channel = channel.ToString(),
                InWriting = inWriting,
                WrittenOffered = inWriting ? null : true,
                StatementVersion = version,
                Sections = [.. sections.Select(section => section.ToString())],
                AdviserId = withAdviser ? _adviser : null,
                AdviserVersion = withAdviser ? 1 : null,
                Note = note
            }.For(_customer), cancellationToken);

        public Task AcknowledgeAsync(Guid line, CancellationToken cancellationToken) =>
            actor.SendAsync(
                _adviser,
                new AcknowledgeDisclosureLineCommand { AcknowledgedOn = Today(), Channel = nameof(AdviceChannel.Email) }.For(_customer, line),
                cancellationToken);

        public Task WithdrawAsync(Guid line, CancellationToken cancellationToken) =>
            actor.SendAsync(_adviser, new WithdrawDisclosureLineCommand { Note = WithdrawalNote }.For(_customer, line), cancellationToken);

        /// <summary>
        /// The day in New Zealand on which a line is recorded, and not the day the run began: a run that goes past midnight there
        /// writes the statement on the next day, and no line may name a version before the day it was written (advice-disclosure
        /// R18).
        /// </summary>
        private string Today() =>
            DisclosureDays.Of(services.GetRequiredService<TimeProvider>().GetUtcNow())
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
