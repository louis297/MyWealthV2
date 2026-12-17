using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Account-monitoring §6: the alerts of a Customer, the suspicion records and the alerts they name, the state of
/// the check and the monitoring settings of a Tenant, and the kind MonitoringAlert of a review reason (script 0090).</summary>
[Parallelizable]
public class AccountMonitoringSchemaTests
{
    private const string Script = "0090_account_monitoring.sql";

    [Test]
    public void SchemaDirectory_Includes0090Script()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(Script);
    }

    [Test]
    public async Task AnAlertByHand_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {AlertByHand()}
            SELECT COUNT(*) FROM [MonitoringAlerts] WHERE [Id] = @alert AND [Rule] = 5;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AnAlertOfEachSubject_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {RuleAlert(rule: "0", subject: "0, @a_buy, NULL, NULL")}
            {RuleAlert(rule: "3", subject: "1, NULL, @withdrawal, NULL")}
            {RuleAlert(rule: "4", subject: "2, NULL, NULL, @transfer")}
            SELECT COUNT(*) FROM [MonitoringAlerts] WHERE [CustomerId] = @a_customer;
            """)).ShouldBe(3);
    }

    [Test]
    public async Task TwoAlertsOfOneCustomerRuleAndKey_AreRefused()
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync($"""
            {World()}
            {RuleAlert(key: "N'7'")}
            {RuleAlert(key: "N'7'")}
            """));

        exception.Number.ShouldBeOneOf(2601, 2627);
        exception.Message.ShouldContain("UX_MonitoringAlerts_CustomerId_Rule_FactKey");
    }

    [Test]
    public async Task OneKeyOfTwoRules_AndTwoAlertsByHand_Insert()
    {
        (await RunAsync($"""
            {World()}
            {RuleAlert(rule: "2", key: "N'7'", subject: "1, NULL, @withdrawal, NULL")}
            {RuleAlert(rule: "3", key: "N'7'", subject: "1, NULL, @withdrawal, NULL")}
            {AlertByHand()}
            {AlertByHand()}
            SELECT COUNT(*) FROM [MonitoringAlerts] WHERE [CustomerId] = @a_customer;
            """)).ShouldBe(4);
    }

    [Test]
    public async Task ARuleOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(rule: "6")}", "CK_MonitoringAlerts_Rule");
    }

    [Test]
    public async Task ABandOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(band: "3")}", "CK_MonitoringAlerts_Band");
    }

    [Test]
    public async Task ASubjectInTheColumnOfAnotherKind_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(subject: "1, @a_buy, NULL, NULL")}", "CK_MonitoringAlerts_Subject");
    }

    [Test]
    public async Task AnAlertByHandWithAKey_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{AlertByHand(key: "N'7'")}", "CK_MonitoringAlerts_RaisedBy");
    }

    [Test]
    public async Task AnAlertOfARuleWithAPerson_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(person: "@a_adviser, N'Adviser', N'A note.'")}", "CK_MonitoringAlerts_RaisedBy");
    }

    [Test]
    public async Task AnAlertOfARuleWithoutADetail_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(detail: "NULL")}", "CK_MonitoringAlerts_RaisedBy");
    }

    [Test]
    public async Task AClosedAlert_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {RuleAlert(closed: "1, 0, SYSDATETIMEOFFSET(), @a_adviser, N'Admin', N'Explained.'")}
            SELECT COUNT(*) FROM [MonitoringAlerts] WHERE [Id] = @alert AND [Status] = 1;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AClosedAlertWithoutWho_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(closed: "1, 0, SYSDATETIMEOFFSET(), NULL, NULL, N'Explained.'")}",
            "CK_MonitoringAlerts_Closed");
    }

    [Test]
    public async Task AnOpenAlertWithAnOutcome_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(closed: "0, 1, NULL, NULL, NULL, NULL")}", "CK_MonitoringAlerts_Closed");
    }

    [Test]
    public async Task AnOutcomeOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{RuleAlert(closed: "1, 2, SYSDATETIMEOFFSET(), @a_adviser, N'Admin', N'Note.'")}",
            "CK_MonitoringAlerts_Outcome");
    }

    [Test]
    public async Task AReportedRecordThatNamesAnAlert_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {AlertByHand()}
            {Record(decision: "1, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), '2027-03-08', N'SAMPLE-0001', NULL")}
            INSERT INTO [SuspicionRecordAlerts] ([SuspicionRecordId], [AlertId], [TenantId]) VALUES (@record, @alert, @a_tenant);
            SELECT COUNT(*) FROM [SuspicionRecordAlerts] WHERE [SuspicionRecordId] = @record;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task ANotReportedRecord_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {Record(decision: "2, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), NULL, NULL, N'No grounds.'")}
            SELECT COUNT(*) FROM [SuspicionRecords] WHERE [Id] = @record AND [Status] = 2;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AStatusOutOfItsRange_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Record(decision: "3, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), NULL, NULL, N'Note.'")}",
            "CK_SuspicionRecords_Status");
    }

    [Test]
    public async Task AReportedRecordWithoutAReference_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Record(decision: "1, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), '2027-03-08', NULL, NULL")}",
            "CK_SuspicionRecords_Reported");
    }

    [Test]
    public async Task AReportBeforeTheSuspicion_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Record(decision: "1, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), '2027-03-04', N'SAMPLE-0001', NULL")}",
            "CK_SuspicionRecords_Reported");
    }

    [Test]
    public async Task ANotReportedRecordWithAReference_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Record(decision: "2, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), NULL, N'SAMPLE-0001', N'Note.'")}",
            "CK_SuspicionRecords_Reported");
    }

    [Test]
    public async Task ANotReportedRecordWithoutANote_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Record(decision: "2, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), NULL, NULL, NULL")}",
            "CK_SuspicionRecords_NotReported");
    }

    [Test]
    public async Task ADecidedRecordWithoutWho_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Record(decision: "2, NULL, NULL, SYSDATETIMEOFFSET(), NULL, NULL, N'Note.'")}",
            "CK_SuspicionRecords_Decided");
    }

    [Test]
    public async Task AnOpenRecordWithADecision_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{Record(decision: "0, @a_adviser, N'Admin', SYSDATETIMEOFFSET(), NULL, NULL, NULL")}",
            "CK_SuspicionRecords_Decided");
    }

    [Test]
    public async Task AReviewReasonOfTheKindMonitoringAlert_WithItsAlert_Inserts()
    {
        (await RunAsync($"""
            {World()}
            {RuleAlert()}
            {ReviewReason(kind: "7", alert: "@alert")}
            SELECT COUNT(*) FROM [DueDiligenceReviewReasons] WHERE [AlertId] = @alert AND [Kind] = 7;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task AReviewReasonOfTheKindMonitoringAlert_WithoutAnAlert_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{ReviewReason(kind: "7", alert: "NULL")}", "CK_DueDiligenceReviewReasons_Detail");
    }

    [Test]
    public async Task AReviewReasonOfAnotherKind_WithAnAlert_ViolatesTheCheck()
    {
        await ShouldViolate($"""
            {World()}
            {RuleAlert()}
            {ReviewReason(kind: "5", alert: "@alert", riskRating: "N'Low'")}
            """, "CK_DueDiligenceReviewReasons_Detail");
    }

    [Test]
    public async Task AReviewReasonOfTheKind9_ViolatesTheCheck()
    {
        await ShouldViolate($"{World()}{ReviewReason(kind: "9", alert: "NULL")}", "CK_DueDiligenceReviewReasons_Kind");
    }

    [TestCase("[InAndOutPercent] = 0", "CK_TenantMonitoringSettings_InAndOutPercent")]
    [TestCase("[InAndOutPercent] = 101", "CK_TenantMonitoringSettings_InAndOutPercent")]
    [TestCase("[ExpectedDepositsPercentLow] = 99", "CK_TenantMonitoringSettings_ExpectedDepositsPercent")]
    [TestCase("[ExpectedDepositsPercentHigh] = 1001", "CK_TenantMonitoringSettings_ExpectedDepositsPercent")]
    [TestCase("[InAndOutDaysMedium] = 0", "CK_TenantMonitoringSettings_InAndOutDays")]
    [TestCase("[NewPayeeDaysHigh] = 91", "CK_TenantMonitoringSettings_NewPayeeDays")]
    public async Task ASettingOutOfItsLimits_ViolatesTheCheck(string assignment, string constraint)
    {
        await ShouldViolate($"""
            {World()}
            {Settings()}
            UPDATE [TenantMonitoringSettings] SET {assignment} WHERE [TenantId] = @a_tenant;
            """, constraint);
    }

    [Test]
    public async Task SettingsAtTheirLimits_Insert()
    {
        (await RunAsync($"""
            {World()}
            {Settings()}
            UPDATE [TenantMonitoringSettings]
            SET [ExpectedDepositsPercentLow] = 100, [ExpectedDepositsPercentHigh] = 1000, [InAndOutDaysLow] = 1,
                [InAndOutDaysHigh] = 90, [InAndOutPercent] = 100, [NewPayeeDaysLow] = 1, [NewPayeeDaysHigh] = 90
            WHERE [TenantId] = @a_tenant;
            SELECT COUNT(*) FROM [TenantMonitoringSettings] WHERE [TenantId] = @a_tenant;
            """)).ShouldBe(1);
    }

    [Test]
    public async Task TheTenantsTheScriptMet_GetTheStartingSettingsAndACheckedThrough_AndANewOneGetsNeither()
    {
        await using var db = await ScratchSchemaDatabase.CreateAsync("AccountMonitoringTenants");
        await db.ApplyBeforeAsync(Script);
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("a", "monitored"));
        var before = DateTimeOffset.UtcNow.AddMinutes(-1);
        await db.ApplyAllAsync();
        await db.ExecuteAsync(ScratchSchemaDatabase.TenantRows("b", "later"));

        var settings = await db.ReadAsync("""
            SELECT t.[Code], s.[RulePayerName], s.[RuleExpectedDeposits], s.[RuleInAndOut], s.[RuleNewPayee], s.[RuleOwnerChange],
                   s.[ExpectedDepositsPercentLow], s.[ExpectedDepositsPercentMedium], s.[ExpectedDepositsPercentHigh],
                   s.[InAndOutDaysLow], s.[InAndOutDaysMedium], s.[InAndOutDaysHigh], s.[InAndOutPercent],
                   s.[NewPayeeDaysLow], s.[NewPayeeDaysMedium], s.[NewPayeeDaysHigh]
            FROM [Tenants] t JOIN [TenantMonitoringSettings] s ON s.[TenantId] = t.[Id];
            """);
        settings.Count.ShouldBe(1);
        settings[0].ShouldBe(new object[] { "monitored", true, true, true, true, true, 200, 150, 100, 7, 14, 30, 50, 7, 14, 30 });

        var states = await db.ReadAsync("""
            SELECT t.[Code], s.[CheckedThrough] FROM [Tenants] t JOIN [MonitoringCheckStates] s ON s.[TenantId] = t.[Id];
            """);
        states.Count.ShouldBe(1);
        states[0][0].ShouldBe("monitored");
        ((DateTimeOffset)states[0][1]).ShouldBeGreaterThan(before);
    }

    private static async Task ShouldViolate(string statement, string constraint)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunAsync(statement));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(constraint);
    }

    /// <summary>A tenant (<c>@a_*</c>) with a nominated bank account of its Customer, a withdrawal to it
    /// (<c>@withdrawal</c>), an in-kind transfer of its brokerage account (<c>@transfer</c>), and a due diligence record
    /// with a submission (<c>@ddrecord</c>, <c>@ddsubmission</c>).</summary>
    private static string World() => ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12]) + """
        INSERT INTO [NominatedBankAccounts]
            ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey],
             [Status], [AddedByUserId], [AddedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'C Ngata', N'0601', N'0601', 0, @a_adviser,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @nba int = SCOPE_IDENTITY();
        INSERT INTO [Withdrawals]
            ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
             [RequestedByUserId], [RequestedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_bank, @nba, 300, 'USD', N'REF', 0, @a_adviser, SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @withdrawal int = SCOPE_IDENTITY();
        INSERT INTO [InKindTransfers]
            ([PublicId], [TenantId], [AccountId], [InstrumentId], [Direction], [Quantity], [Currency], [ChangesBeneficialOwner],
             [CounterpartyName], [CounterpartyAccount], [CounterpartyHolderName], [Status], [RequestedByUserId], [RequestedAt],
             [Attempts], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_brokerage, @a_instrument, 1, 4, 'USD', 1,
                N'Harbour Brokers', N'HB-0044172', N'S Rivers', 0, @a_adviser, SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @transfer int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
        VALUES (@a_tenant, @a_customer, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @ddrecord int = SCOPE_IDENTITY();
        INSERT INTO [DueDiligenceSubmissions] ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, @ddrecord, 1, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @ddsubmission int = SCOPE_IDENTITY();
        DECLARE @alert int;
        DECLARE @record int;

        """;

    /// <summary>An alert the check wrote for the Customer of the world, in <c>@alert</c>. <paramref name="subject"/> is the
    /// kind and the three subject columns; <paramref name="person"/> who raised it, the name and the note;
    /// <paramref name="closed"/> the status, the outcome, when, who, the name and the note of the closing.</summary>
    private static string RuleAlert(
        string rule = "0",
        string key = "NULL",
        string subject = "0, @a_buy, NULL, NULL",
        string band = "0",
        string detail = "N'{}'",
        string person = "NULL, NULL, NULL",
        string closed = "0, NULL, NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [MonitoringAlerts]
            ([PublicId], [TenantId], [CustomerId], [AccountId], [Rule], [FactKey], [SubjectKind], [SubjectTransactionId],
             [SubjectWithdrawalId], [SubjectInKindTransferId], [Band], [DetailJson], [RaisedAt], [RaisedByUserId],
             [RaisedByName], [Note], [Status], [Outcome], [ClosedAt], [ClosedByUserId], [ClosedByName], [ClosingNote],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, @a_bank, {rule}, {(key == "NULL" ? "CONVERT(nvarchar(100), NEWID())" : key)},
                {subject}, {band}, {detail}, SYSDATETIMEOFFSET(), {person}, {closed}, SYSDATETIMEOFFSET(), N'test');
        SET @alert = SCOPE_IDENTITY();

        """;

    /// <summary>An alert the Adviser of the world raised by hand, in <c>@alert</c>.</summary>
    private static string AlertByHand(string key = "NULL") => $"""
        INSERT INTO [MonitoringAlerts]
            ([PublicId], [TenantId], [CustomerId], [AccountId], [Rule], [FactKey], [RaisedAt], [RaisedByUserId], [RaisedByName],
             [Note], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, NULL, 5, {key}, SYSDATETIMEOFFSET(), @a_adviser, N'Adviser',
                N'Asked how to pay in cash.', 0, SYSDATETIMEOFFSET(), N'test');
        SET @alert = SCOPE_IDENTITY();

        """;

    /// <summary>A suspicion record of the Customer of the world formed on 5 March 2027, in <c>@record</c>.
    /// <paramref name="decision"/> is the status, who decided, the name, when, the day of the report, the reference and
    /// the note.</summary>
    private static string Record(string decision = "0, NULL, NULL, NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [SuspicionRecords]
            ([PublicId], [TenantId], [CustomerId], [FormedOn], [Grounds], [OpenedByUserId], [OpenedByName], [OpenedAt],
             [Status], [DecidedByUserId], [DecidedByName], [DecidedAt], [ReportedOn], [Reference], [DecisionNote],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, '2027-03-05', N'Sample grounds.', @a_adviser, N'Admin', SYSDATETIMEOFFSET(),
                {decision}, SYSDATETIMEOFFSET(), N'test');
        SET @record = SCOPE_IDENTITY();

        """;

    /// <summary>A review reason the check or a closing wrote on the record of the world.</summary>
    private static string ReviewReason(string kind, string alert, string riskRating = "NULL") => $"""
        INSERT INTO [DueDiligenceReviewReasons]
            ([PublicId], [TenantId], [RecordId], [Kind], [FactKey], [SubmissionId], [RaisedAt], [RiskRatingName], [AlertId],
             [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @ddrecord, {kind}, N'key', @ddsubmission, SYSDATETIMEOFFSET(), {riskRating}, {alert}, 0,
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>The starting settings of the tenant of the world (a Tenant inserted after the script has none).</summary>
    private static string Settings() => """
        INSERT INTO [TenantMonitoringSettings]
            ([TenantId], [RulePayerName], [RuleExpectedDeposits], [RuleInAndOut], [RuleNewPayee], [RuleOwnerChange],
             [ExpectedDepositsPercentLow], [ExpectedDepositsPercentMedium], [ExpectedDepositsPercentHigh],
             [InAndOutDaysLow], [InAndOutDaysMedium], [InAndOutDaysHigh], [InAndOutPercent],
             [NewPayeeDaysLow], [NewPayeeDaysMedium], [NewPayeeDaysHigh])
        VALUES (@a_tenant, 1, 1, 1, 1, 1, 200, 150, 100, 7, 14, 30, 50, 7, 14, 30);

        """;

    /// <summary>Runs <paramref name="statement"/> on the schema test database, then rolls back.</summary>
    private static async Task<object?> RunAsync(string statement)
    {
        await using var connection = new SqlConnection(SchemaDatabaseSetup.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = statement;
            return await command.ExecuteScalarAsync();
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }
}
