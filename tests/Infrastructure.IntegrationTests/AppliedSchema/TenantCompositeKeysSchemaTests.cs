using Microsoft.Data.SqlClient;
using MyWealthV2.Schema;
using Shouldly;

namespace MyWealthV2.Infrastructure.IntegrationTests.AppliedSchema;

/// <summary>Tenant composite keys B2: the database rejects a reference to another tenant's row (script 0028).</summary>
[Parallelizable]
public class TenantCompositeKeysSchemaTests
{
    private const string TenantCompositeKeysScript = "0028_tenant_composite_keys.sql";

    private const string EmptyJson = "{}";

    /// <summary>Script 0088 keys the particulars of a person to their party in the submission too; a row of the other
    /// tenant breaks both keys, and this turns the second off inside the rolled-back test so that the tenant key is the
    /// one that answers.</summary>
    private const string WithoutSubmissionPartyKey = """
        ALTER TABLE [DueDiligencePersonParticulars]
            NOCHECK CONSTRAINT [FK_DueDiligencePersonParticulars_DueDiligenceSubmissionParties_SubmissionId_PartyId];

        """;

    /// <summary>
    /// One case per tenant composite FK. <c>{p}</c> is the prefix of the tenant that owns the parent row;
    /// the child row always belongs to tenant <c>a</c>.
    /// </summary>
    private static readonly (string ForeignKey, string Parent, string Statement)[] CompositeKeys =
    [
        ("FK_Users_Users_TenantId_AdviserId", "Users", """
            INSERT INTO [AspNetUsers] ([Id], [EmailConfirmed], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnabled], [AccessFailedCount])
            VALUES (@identity, 1, 0, 0, 0, 0);
            INSERT INTO [Users] ([PublicId], [TenantId], [Name], [Email], [Role], [Status], [AdviserId], [IdentityUserId], [Created], [LastModified])
            VALUES (NEWID(), @a_tenant, N'New customer', N'new@a.example', 3, 1, @{p}_adviser, @identity, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET());
            """),
        ("FK_Accounts_Users_TenantId_CustomerId", "Users", """
            INSERT INTO [Accounts] ([PublicId], [TenantId], [CustomerId], [Name], [Type], [CustodyMode], [Status], [Currency], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_customer, N'New', 0, 0, 0, 'NZD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_Holdings_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [Holdings] ([PublicId], [TenantId], [AccountId], [InstrumentId], [Quantity], [CostAmount], [CostCurrency], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_brokerage, @a_instrument, 1, 10, 'USD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_Holdings_Instruments_TenantId_InstrumentId", "Instruments", """
            INSERT INTO [Holdings] ([PublicId], [TenantId], [AccountId], [InstrumentId], [Quantity], [CostAmount], [CostCurrency], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_brokerage, @{p}_instrument, 1, 10, 'USD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_Transactions_Transactions_TenantId_OriginalTransactionId", "Transactions", """
            INSERT INTO [Transactions] ([PublicId], [TenantId], [Type], [SourceKind], [BookedAt], [OriginalTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, 5, 0, SYSDATETIMEOFFSET(), @{p}_buy, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_Transactions_Transactions_TenantId_ReversedByTransactionId", "Transactions", """
            UPDATE [Transactions] SET [ReversedByTransactionId] = @{p}_fx WHERE [Id] = @a_buy;
            """),
        ("FK_TransactionCashLegs_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionCashLegs] ([TenantId], [TransactionId], [AccountId], [Amount], [Currency], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_buy, @a_bank, 1, 'USD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionCashLegs_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [TransactionCashLegs] ([TenantId], [TransactionId], [AccountId], [Amount], [Currency], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_buy, @{p}_bank, 1, 'USD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionSecurityLegs_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionSecurityLegs] ([TenantId], [TransactionId], [AccountId], [InstrumentId], [Quantity], [CostAmount], [CostCurrency], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_fx, @a_brokerage, @a_instrument, 1, 10, 'USD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionSecurityLegs_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [TransactionSecurityLegs] ([TenantId], [TransactionId], [AccountId], [InstrumentId], [Quantity], [CostAmount], [CostCurrency], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_fx, @{p}_brokerage, @a_instrument, 1, 10, 'USD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionSecurityLegs_Instruments_TenantId_InstrumentId", "Instruments", """
            INSERT INTO [TransactionSecurityLegs] ([TenantId], [TransactionId], [AccountId], [InstrumentId], [Quantity], [CostAmount], [CostCurrency], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_fx, @a_brokerage, @{p}_instrument, 1, 10, 'USD', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionFxDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionFxDetails] ([TenantId], [TransactionId], [BaseCurrency], [QuoteCurrency], [Rate], [RateAsOfDate], [RateSource])
            VALUES (@a_tenant, @{p}_buy, 'NZD', 'USD', 0.5, '2026-11-12', N'Frankfurter');
            """),
        ("FK_TransactionAdjustmentDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionAdjustmentDetails] ([TransactionId], [TenantId], [Reason])
            VALUES (@{p}_buy, @a_tenant, 0);
            """),
        ("FK_BankStatementLines_Accounts_TenantId_MatchedAccountId", "Accounts", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchedAccountId], [MatchedTransactionId], [MatchMethod], [MatchedAt], [LastActionByUserId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, SCOPE_IDENTITY(), N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-20', 0, 5, 'USD',
                    SYSDATETIMEOFFSET(), 1, @{p}_bank, @a_buy, 0, SYSDATETIMEOFFSET(), NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_BankStatementLines_Transactions_TenantId_MatchedTransactionId", "Transactions", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchedAccountId], [MatchedTransactionId], [MatchMethod], [MatchedAt], [LastActionByUserId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, SCOPE_IDENTITY(), N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-20', 0, 5, 'USD',
                    SYSDATETIMEOFFSET(), 1, @a_bank, @{p}_buy, 0, SYSDATETIMEOFFSET(), NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_BankStatementLines_Users_TenantId_LastActionByUserId", "Users", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchedAccountId], [MatchedTransactionId], [MatchMethod], [MatchedAt], [LastActionByUserId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, SCOPE_IDENTITY(), N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-20', 0, 5, 'USD',
                    SYSDATETIMEOFFSET(), 0, NULL, NULL, NULL, NULL, @{p}_adviser, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionBankReceiptDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionBankReceiptDetails] ([TransactionId], [TenantId], [ValueDate])
            VALUES (@{p}_buy, @a_tenant, '2026-11-20');
            """),
        ("FK_TradeFeeBands_TradeFeeSchedules_TenantId_TradeFeeScheduleId", "TradeFeeSchedules", """
            INSERT INTO [TradeFeeBands] ([TenantId], [TradeFeeScheduleId], [FromAmount], [RatePercent])
            VALUES (@a_tenant, @{p}_feeschedule, 1000, 0.3);
            """),
        ("FK_TransactionFeeDetails_TransactionCashLegs_TenantId_CashLegId", "TransactionCashLegs", """
            INSERT INTO [TransactionFeeDetails] ([CashLegId], [TenantId], [TransactionId], [Kind], [TradeFeeScheduleId], [BasisAmount], [FeeAmount], [Currency])
            VALUES (@{p}_feeleg, @a_tenant, @a_buy, 0, @a_feeschedule, 10, 10, 'USD');
            """),
        ("FK_TransactionFeeDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionFeeDetails] ([CashLegId], [TenantId], [TransactionId], [Kind], [TradeFeeScheduleId], [BasisAmount], [FeeAmount], [Currency])
            VALUES (@a_feeleg, @a_tenant, @{p}_buy, 0, @a_feeschedule, 10, 10, 'USD');
            """),
        ("FK_TransactionFeeDetails_TradeFeeSchedules_TenantId_TradeFeeScheduleId", "TradeFeeSchedules", """
            INSERT INTO [TransactionFeeDetails] ([CashLegId], [TenantId], [TransactionId], [Kind], [TradeFeeScheduleId], [BasisAmount], [FeeAmount], [Currency])
            VALUES (@a_feeleg, @a_tenant, @a_buy, 0, @{p}_feeschedule, 10, 10, 'USD');
            """),
        ("FK_PortfolioLines_Portfolios_TenantId_PortfolioId", "Portfolios", """
            INSERT INTO [PortfolioLines] ([TenantId], [PortfolioId], [InstrumentId], [TargetWeight], [SortOrder])
            VALUES (@a_tenant, @{p}_portfolio, @a_instrument, 10, 1);
            """),
        ("FK_PortfolioLines_Instruments_TenantId_InstrumentId", "Instruments", """
            INSERT INTO [PortfolioLines] ([TenantId], [PortfolioId], [InstrumentId], [TargetWeight], [SortOrder])
            VALUES (@a_tenant, @a_portfolio, @{p}_instrument, 10, 1);
            """),
        ("FK_AccountPortfolioAssignments_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [AccountPortfolioAssignments] ([PublicId], [TenantId], [AccountId], [PortfolioId], [Status], [AssignedAt], [AssignedBy], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_brokerage, @a_portfolio, 0, SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_AccountPortfolioAssignments_Portfolios_TenantId_PortfolioId", "Portfolios", """
            INSERT INTO [AccountPortfolioAssignments] ([PublicId], [TenantId], [AccountId], [PortfolioId], [Status], [AssignedAt], [AssignedBy], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_brokerage, @{p}_portfolio, 0, SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_NominatedBankAccounts_Users_TenantId_CustomerId", "Users", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [ReviewedByUserId], [ReviewedAt], [ReviewNote], [RemovedByUserId], [RemovedAt], [RemovedNote], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0,
                    @a_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_NominatedBankAccounts_Users_TenantId_AddedByUserId", "Users", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [ReviewedByUserId], [ReviewedAt], [ReviewNote], [RemovedByUserId], [RemovedAt], [RemovedNote], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0,
                    @{p}_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_NominatedBankAccounts_Users_TenantId_ReviewedByUserId", "Users", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [ReviewedByUserId], [ReviewedAt], [ReviewNote], [RemovedByUserId], [RemovedAt], [RemovedNote], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 1,
                    @a_adviser, SYSDATETIMEOFFSET(), @{p}_adviser, SYSDATETIMEOFFSET(), N'Checked', NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_NominatedBankAccounts_Users_TenantId_RemovedByUserId", "Users", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [ReviewedByUserId], [ReviewedAt], [ReviewNote], [RemovedByUserId], [RemovedAt], [RemovedNote], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 3,
                    @a_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, @{p}_adviser, SYSDATETIMEOFFSET(), N'Gone', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_Withdrawals_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_bank, @nba, 300, 'USD', N'REF', 0, @a_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            """),
        ("FK_Withdrawals_NominatedBankAccounts_TenantId_NominatedBankAccountId", "NominatedBankAccounts", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @{p}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, @nba, 300, 'USD', N'REF', 0, @a_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            """),
        ("FK_Withdrawals_Users_TenantId_RequestedByUserId", "Users", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, @nba, 300, 'USD', N'REF', 0, @{p}_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            """),
        ("FK_Withdrawals_Users_TenantId_DecisionByUserId", "Users", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, @nba, 300, 'USD', N'REF', 1, @a_adviser, SYSDATETIMEOFFSET(), 0, @{p}_adviser, SYSDATETIMEOFFSET(), NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            """),
        ("FK_Withdrawals_Transactions_TenantId_PayoutTransactionId", "Transactions", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, @nba, 300, 'USD', N'REF', 3, @a_adviser, SYSDATETIMEOFFSET(), 0, @a_adviser, SYSDATETIMEOFFSET(), @{p}_buy, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            """),
        ("FK_Withdrawals_Transactions_TenantId_ReturnTransactionId", "Transactions", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, @nba, 300, 'USD', N'REF', 7, @a_adviser, SYSDATETIMEOFFSET(), 0, @a_adviser, SYSDATETIMEOFFSET(), @a_buy, @{p}_fx, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            """),
        ("FK_OutgoingPayments_Withdrawals_TenantId_WithdrawalId", "Withdrawals", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @cma int = SCOPE_IDENTITY();
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @{p}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_bank, @nba, 300, 'USD', N'REF', 0, @{p}_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            INSERT INTO [OutgoingPayments]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [Kind], [InstructionPublicId], [WithdrawalId], [Amount], [Currency], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', 0, NEWID(), @w, 300, 'USD', 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_OutgoingPayments_BankStatementLines_TenantId_ReturnOfLineId", "BankStatementLines", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @cma int = SCOPE_IDENTITY();
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @{p}_tenant, 'NZD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @pcma int = SCOPE_IDENTITY();
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @pcma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-21', 0, 5, 'USD',
                    SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @returned int = SCOPE_IDENTITY();
            INSERT INTO [OutgoingPayments]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [Kind], [InstructionPublicId], [ReturnOfLineId], [Amount], [Currency], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', 1, NEWID(), @returned, 5, 'USD', 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionPaymentDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionPaymentDetails] ([TransactionId], [TenantId], [ValueDate])
            VALUES (@{p}_buy, @a_tenant, '2026-11-20');
            """),
        ("FK_BankStatementLines_BankStatementLines_TenantId_RelatedLineId", "BankStatementLines", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @cma int = SCOPE_IDENTITY();
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @{p}_tenant, 'NZD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @pcma int = SCOPE_IDENTITY();
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [RelatedLineId], [WithdrawalId], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @pcma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-20', 1, 5, 'USD',
                    SYSDATETIMEOFFSET(), 0, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @returned int = SCOPE_IDENTITY();
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [RelatedLineId], [WithdrawalId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-20', 1, 5, 'USD',
                    SYSDATETIMEOFFSET(), 0, @returned, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @line int = SCOPE_IDENTITY();
            """),
        ("FK_BankStatementLines_Withdrawals_TenantId_WithdrawalId", "Withdrawals", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @cma int = SCOPE_IDENTITY();
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @{p}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @nba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [PayoutTransactionId], [ReturnTransactionId], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_bank, @nba, 300, 'USD', N'REF', 0, @{p}_adviser, SYSDATETIMEOFFSET(), NULL, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [RelatedLineId], [WithdrawalId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-20', 1, 5, 'USD',
                    SYSDATETIMEOFFSET(), 0, NULL, @w, SYSDATETIMEOFFSET(), N'test');
            DECLARE @line int = SCOPE_IDENTITY();
            """),
        ("FK_BankReconciliations_Users_TenantId_RanByUserId", "Users", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @cma int = SCOPE_IDENTITY();
            INSERT INTO [BankReconciliations]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Currency], [Trigger], [RanAt], [RanByUserId], [Status], [CustodialCash],
                 [BreakCount], [BreakTotal], [TimingCount], [TimingTotal], [KnownCount], [KnownTotal], [ReservedCash],
                 [PaymentsInFlightCount], [PaymentsInFlightAmount], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, 'USD', 1, SYSDATETIMEOFFSET(), @{p}_adviser, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @rec int = SCOPE_IDENTITY();
            """),
        ("FK_BankReconciliationItems_BankReconciliations_TenantId_ReconciliationId", "BankReconciliations", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @{p}_tenant, 'NZD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @pcma int = SCOPE_IDENTITY();
            INSERT INTO [BankReconciliations]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Currency], [Trigger], [RanAt], [RanByUserId], [Status], [CustodialCash],
                 [BreakCount], [BreakTotal], [TimingCount], [TimingTotal], [KnownCount], [KnownTotal], [ReservedCash],
                 [PaymentsInFlightCount], [PaymentsInFlightAmount], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @pcma, 'USD', 0, SYSDATETIMEOFFSET(), NULL, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @rec int = SCOPE_IDENTITY();
            INSERT INTO [BankReconciliationItems] ([TenantId], [ReconciliationId], [Position], [Kind], [Class], [Amount], [Count])
            VALUES (@a_tenant, @rec, 1, 0, 0, 5, 1);
            """),
        ("FK_BankReconciliationItems_BankStatementLines_TenantId_StatementLineId", "BankStatementLines", """
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @a_tenant, 'USD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @cma int = SCOPE_IDENTITY();
            INSERT INTO [BankReconciliations]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Currency], [Trigger], [RanAt], [RanByUserId], [Status], [CustodialCash],
                 [BreakCount], [BreakTotal], [TimingCount], [TimingTotal], [KnownCount], [KnownTotal], [ReservedCash],
                 [PaymentsInFlightCount], [PaymentsInFlightAmount], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, 'USD', 0, SYSDATETIMEOFFSET(), NULL, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @rec int = SCOPE_IDENTITY();
            INSERT INTO [ClientMoneyAccounts]
                ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
            VALUES (NEWID(), @{p}_tenant, 'NZD', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
            DECLARE @pcma int = SCOPE_IDENTITY();
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @pcma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-21', 0, 5, 'USD',
                    SYSDATETIMEOFFSET(), 2, SYSDATETIMEOFFSET(), N'test');
            DECLARE @line int = SCOPE_IDENTITY();
            INSERT INTO [BankReconciliationItems]
                ([TenantId], [ReconciliationId], [Position], [Kind], [Class], [Amount], [Count], [StatementLineId], [Direction], [ValueDate], [LineStatus])
            VALUES (@a_tenant, @rec, 1, 2, 0, 5, 1, @line, 0, '2026-11-21', 2);
            """),
        ("FK_AccountClosures_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency], [CashBalanceAtRequest],
                 [PayoutAmount], [NominatedBankAccountId], [WithdrawalId], [WriteOffAmount], [WriteOffTransactionId], [CompletedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_bank, 1, N'Moving', @a_adviser, SYSDATETIMEOFFSET(), 'USD', 0,
                    0, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_AccountClosures_Users_TenantId_RequestedByUserId", "Users", """
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency], [CashBalanceAtRequest],
                 [PayoutAmount], [NominatedBankAccountId], [WithdrawalId], [WriteOffAmount], [WriteOffTransactionId], [CompletedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, 1, N'Moving', @{p}_adviser, SYSDATETIMEOFFSET(), 'USD', 0,
                    0, NULL, NULL, NULL, NULL, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_AccountClosures_NominatedBankAccounts_TenantId_NominatedBankAccountId", "NominatedBankAccounts", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @anba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, @anba, 300, 'USD', N'REF', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @w int = SCOPE_IDENTITY();
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_customer, 'USD', N'ANZ', N'J Smith', N'0602', N'0602', 0, @{p}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @pnba int = SCOPE_IDENTITY();
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency], [CashBalanceAtRequest],
                 [PayoutAmount], [NominatedBankAccountId], [WithdrawalId], [WriteOffAmount], [WriteOffTransactionId], [CompletedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, 0, N'Moving', @a_adviser, SYSDATETIMEOFFSET(), 'USD', 300,
                    300, @pnba, @w, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_AccountClosures_Withdrawals_TenantId_WithdrawalId", "Withdrawals", """
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_customer, 'USD', N'ANZ', N'J Smith', N'0601', N'0601', 0, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @anba int = SCOPE_IDENTITY();
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey], [Status],
                 [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_customer, 'USD', N'ANZ', N'J Smith', N'0602', N'0602', 0, @{p}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @pnba int = SCOPE_IDENTITY();
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_bank, @pnba, 300, 'USD', N'REF', 0, @{p}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @pw int = SCOPE_IDENTITY();
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency], [CashBalanceAtRequest],
                 [PayoutAmount], [NominatedBankAccountId], [WithdrawalId], [WriteOffAmount], [WriteOffTransactionId], [CompletedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, 0, N'Moving', @a_adviser, SYSDATETIMEOFFSET(), 'USD', 300,
                    300, @anba, @pw, NULL, NULL, NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_AccountClosures_Transactions_TenantId_WriteOffTransactionId", "Transactions", """
            INSERT INTO [AccountClosures]
                ([PublicId], [TenantId], [AccountId], [Status], [Memo], [RequestedByUserId], [RequestedAt], [Currency], [CashBalanceAtRequest],
                 [PayoutAmount], [NominatedBankAccountId], [WithdrawalId], [WriteOffAmount], [WriteOffTransactionId], [CompletedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_bank, 1, N'Moving', @a_adviser, SYSDATETIMEOFFSET(), 'USD', 0.004,
                    0, NULL, NULL, 0.004, @{p}_buy, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_CustomerTaxProfiles_Users_TenantId_UserId", "Users", """
            INSERT INTO [CustomerTaxProfiles]
                ([UserId], [TenantId], [TaxResidency], [IrdNumberHeld], [RwtRatePercent], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@{p}_customer, @a_tenant, 0, 0, NULL, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_CustomerTaxProfiles_Users_TenantId_UpdatedByUserId", "Users", """
            INSERT INTO [CustomerTaxProfiles]
                ([UserId], [TenantId], [TaxResidency], [IrdNumberHeld], [RwtRatePercent], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@a_customer, @a_tenant, 0, 0, NULL, @{p}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_CustomerTaxProfiles_Users_TenantId_IrdNumberStoredByUserId", "Users", """
            INSERT INTO [CustomerTaxProfiles]
                ([UserId], [TenantId], [TaxResidency], [IrdNumberHeld], [RwtRatePercent], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy],
                 [IrdNumber], [IrdNumberStoredByUserId], [IrdNumberStoredAt])
            VALUES (@a_customer, @a_tenant, 0, 1, NULL, @a_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test',
                    '035901981', @{p}_adviser, SYSDATETIMEOFFSET());
            """),
        ("FK_InterestRateBands_InterestRateSchedules_TenantId_InterestRateScheduleId", "InterestRateSchedules", """
            INSERT INTO [InterestRateSchedules] ([PublicId], [TenantId], [Currency], [EffectiveFrom], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, 'USD', '2026-12-01', SYSDATETIMEOFFSET(), N'test');
            DECLARE @{p}_rate int = SCOPE_IDENTITY();
            INSERT INTO [InterestRateBands] ([TenantId], [InterestRateScheduleId], [FromAmount], [RatePercent])
            VALUES (@a_tenant, @{p}_rate, 0, 3);
            """),
        ("FK_InterestAccruals_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [InterestRateSchedules] ([PublicId], [TenantId], [Currency], [EffectiveFrom], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, 'USD', '2026-12-01', SYSDATETIMEOFFSET(), N'test');
            DECLARE @rate int = SCOPE_IDENTITY();
            INSERT INTO [InterestAccruals] ([TenantId], [AccountId], [AccrualDate], [Balance], [InterestRateScheduleId], [EffectiveRatePercent], [Amount])
            VALUES (@a_tenant, @{p}_bank, '2026-12-01', 5000, @rate, 3, 0.41095890);
            """),
        ("FK_InterestAccruals_InterestRateSchedules_TenantId_InterestRateScheduleId", "InterestRateSchedules", """
            INSERT INTO [InterestRateSchedules] ([PublicId], [TenantId], [Currency], [EffectiveFrom], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, 'USD', '2026-12-01', SYSDATETIMEOFFSET(), N'test');
            DECLARE @{p}_rate int = SCOPE_IDENTITY();
            INSERT INTO [InterestAccruals] ([TenantId], [AccountId], [AccrualDate], [Balance], [InterestRateScheduleId], [EffectiveRatePercent], [Amount])
            VALUES (@a_tenant, @a_bank, '2026-12-01', 5000, @{p}_rate, 3, 0.41095890);
            """),
        ("FK_InterestAccruals_Transactions_TenantId_PostedTransactionId", "Transactions", """
            INSERT INTO [InterestRateSchedules] ([PublicId], [TenantId], [Currency], [EffectiveFrom], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, 'USD', '2026-12-01', SYSDATETIMEOFFSET(), N'test');
            DECLARE @rate int = SCOPE_IDENTITY();
            INSERT INTO [InterestAccruals]
                ([TenantId], [AccountId], [AccrualDate], [Balance], [InterestRateScheduleId], [EffectiveRatePercent], [Amount], [PostedTransactionId])
            VALUES (@a_tenant, @a_bank, '2026-12-01', 5000, @rate, 3, 0.41095890, @{p}_buy);
            """),
        ("FK_InterestRuns_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [InterestRuns]
                ([PublicId], [TenantId], [AsOfDate], [Trigger], [RanByUserId], [AccountId], [StartedAt], [AccountsProcessed],
                 [AccountsFailed], [PostingCount], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, '2026-12-31', 2, @a_adviser, @{p}_bank, SYSDATETIMEOFFSET(), 1, 0, 1, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_TransactionTaxDetails_TransactionCashLegs_TenantId_CashLegId", "TransactionCashLegs", """
            INSERT INTO [TransactionCashLegs] ([TenantId], [TransactionId], [AccountId], [Role], [Amount], [Currency], [Created], [CreatedBy])
            VALUES (@{p}_tenant, @{p}_buy, @{p}_bank, 2, -2.16, 'USD', SYSDATETIMEOFFSET(), N'test');
            DECLARE @taxleg int = SCOPE_IDENTITY();
            INSERT INTO [TransactionTaxDetails] ([CashLegId], [TenantId], [TransactionId], [Kind], [RatePercent], [BasisAmount], [TaxAmount], [Currency])
            VALUES (@taxleg, @a_tenant, @a_buy, 0, 17.5, 12.33, 2.16, 'USD');
            """),
        ("FK_TransactionTaxDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionCashLegs] ([TenantId], [TransactionId], [AccountId], [Role], [Amount], [Currency], [Created], [CreatedBy])
            VALUES (@a_tenant, @a_buy, @a_bank, 2, -2.16, 'USD', SYSDATETIMEOFFSET(), N'test');
            DECLARE @taxleg int = SCOPE_IDENTITY();
            INSERT INTO [TransactionTaxDetails] ([CashLegId], [TenantId], [TransactionId], [Kind], [RatePercent], [BasisAmount], [TaxAmount], [Currency])
            VALUES (@taxleg, @a_tenant, @{p}_buy, 0, 17.5, 12.33, 2.16, 'USD');
            """),
        ("FK_TransactionInterestDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionInterestDetails] ([TransactionId], [TenantId], [PeriodFrom], [PeriodTo], [Days], [AccruedAmount], [GrossAmount])
            VALUES (@{p}_buy, @a_tenant, '2026-12-01', '2026-12-31', 31, 12.32876700, 12.33);
            """),
        ("FK_CorporateActions_Instruments_TenantId_InstrumentId", "Instruments", """
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_instrument, 0, 2, 1, '2026-12-01', 0, 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_CorporateActions_Users_TenantId_EffectiveByUserId", "Users", """
            INSERT INTO [CorporateActions]
                ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [EffectiveByUserId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), @{p}_adviser, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_CorporateActions_Users_TenantId_CancelledByUserId", "Users", """
            INSERT INTO [CorporateActions]
                ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [CancelledAt], [CancelledByUserId], [CancelNote], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_instrument, 0, 2, 1, '2026-12-01', 0, 3, SYSDATETIMEOFFSET(), @{p}_adviser, N'No', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_CorporateActionEntitlements_CorporateActions_TenantId_CorporateActionId", "CorporateActions", """
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{p}_action int = SCOPE_IDENTITY();
            INSERT INTO [CorporateActionEntitlements] ([TenantId], [CorporateActionId], [AccountId], [Status])
            VALUES (@a_tenant, @{p}_action, @a_brokerage, 0);
            """),
        ("FK_CorporateActionEntitlements_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @action int = SCOPE_IDENTITY();
            INSERT INTO [CorporateActionEntitlements] ([TenantId], [CorporateActionId], [AccountId], [Status])
            VALUES (@a_tenant, @action, @{p}_brokerage, 0);
            """),
        ("FK_CorporateActionEntitlements_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @action int = SCOPE_IDENTITY();
            INSERT INTO [CorporateActionEntitlements]
                ([TenantId], [CorporateActionId], [AccountId], [Status], [QuantityBefore], [QuantityAfter], [TransactionId], [PostedAt])
            VALUES (@a_tenant, @action, @a_brokerage, 1, 1, 2, @{p}_buy, SYSDATETIMEOFFSET());
            """),
        ("FK_TransactionCorporateActionDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionCorporateActionDetails] ([TransactionId], [TenantId], [Kind], [RatioNew], [RatioHeld], [ExDate], [QuantityBefore], [QuantityAfter])
            VALUES (@{p}_buy, @a_tenant, 0, 2, 1, '2026-12-01', 1, 2);
            """),
        ("FK_Orders_Accounts_TenantId_AccountId", "Accounts", OrderRow(account: "@{p}_brokerage")),
        ("FK_Orders_Instruments_TenantId_InstrumentId", "Instruments", OrderRow(instrument: "@{p}_instrument")),
        ("FK_Orders_TradeFeeSchedules_TenantId_TradeFeeScheduleId", "TradeFeeSchedules", OrderRow(schedule: "@{p}_feeschedule")),
        ("FK_Orders_Users_TenantId_PlacedByUserId", "Users", OrderRow(placedBy: "@{p}_adviser")),
        ("FK_Orders_Users_TenantId_CancelRequestedByUserId", "Users", OrderRow(cancelledBy: "@{p}_adviser")),
        ("FK_OrderFills_Orders_TenantId_OrderId", "Orders", OrderRow(tenant: "@{p}_tenant", account: "@{p}_brokerage",
            instrument: "@{p}_instrument", placedBy: "@{p}_adviser") + """
            DECLARE @order int = SCOPE_IDENTITY();
            INSERT INTO [ExecutionReports] ([PublicId], [Connection], [OutsideId], [Kind], [ReceivedAt], [Status])
            VALUES (NEWID(), N'simulator', CONVERT(nvarchar(100), NEWID()), 0, SYSDATETIMEOFFSET(), 0);
            INSERT INTO [OrderFills] ([PublicId], [TenantId], [OrderId], [ExecutionReportId], [Quantity], [Price], [TradeDate], [SettlementDate], [Status])
            VALUES (NEWID(), @a_tenant, @order, SCOPE_IDENTITY(), 4, 100, '2026-11-23', '2026-11-25', 0);
            """),
        ("FK_OrderFills_Transactions_TenantId_TransactionId", "Transactions", OrderRow() + """
            DECLARE @order int = SCOPE_IDENTITY();
            INSERT INTO [ExecutionReports] ([PublicId], [Connection], [OutsideId], [Kind], [ReceivedAt], [Status])
            VALUES (NEWID(), N'simulator', CONVERT(nvarchar(100), NEWID()), 0, SYSDATETIMEOFFSET(), 0);
            INSERT INTO [OrderFills]
                ([PublicId], [TenantId], [OrderId], [ExecutionReportId], [Quantity], [Price], [TradeDate], [SettlementDate], [Status],
                 [TransactionId], [NetCash], [PostedAt])
            VALUES (NEWID(), @a_tenant, @order, SCOPE_IDENTITY(), 4, 100, '2026-11-23', '2026-11-25', 1, @{p}_buy, -400, SYSDATETIMEOFFSET());
            """),
        ("FK_TransactionExecutionDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionExecutionDetails] ([TransactionId], [TenantId], [FillPublicId], [Price], [TradeDate], [SettlementDate])
            VALUES (@{p}_buy, @a_tenant, NEWID(), 100, '2026-11-23', '2026-11-25');
            """),
        ("FK_TradeSettlements_ClientMoneyAccounts_TenantId_ClientMoneyAccountId", "ClientMoneyAccounts",
            ClientMoney("@{p}_tenant", "pcma") + Report() + Settlement("@a_tenant", "@pcma")),
        ("FK_TradeSettlements_Users_TenantId_SetAsideByUserId", "Users",
            ClientMoney("@a_tenant", "cma") + Report() + Settlement("@a_tenant", "@cma", setAsideBy: "@{p}_adviser")),
        ("FK_Orders_ClientMoneyAccounts_TenantId_ClientMoneyAccountId", "ClientMoneyAccounts",
            ClientMoney("@{p}_tenant", "pcma") + OrderRow() + """
            UPDATE [Orders] SET [ClientMoneyAccountId] = @pcma, [SettlementAccountNumber] = N'SIM' WHERE [Id] = SCOPE_IDENTITY();
            """),
        ("FK_OrderFills_TradeSettlements_TenantId_TradeSettlementId", "TradeSettlements",
            ClientMoney("@{p}_tenant", "pcma") + Report() + Settlement("@{p}_tenant", "@pcma") + """
            DECLARE @pts int = SCOPE_IDENTITY();
            """ + OrderRow() + """
            DECLARE @order int = SCOPE_IDENTITY();
            """ + Report() + """
            INSERT INTO [OrderFills] ([PublicId], [TenantId], [OrderId], [ExecutionReportId], [Quantity], [Price], [TradeDate], [SettlementDate], [Status], [TradeSettlementId])
            VALUES (NEWID(), @a_tenant, @order, SCOPE_IDENTITY(), 4, 100, '2026-11-23', '2026-11-25', 0, @pts);
            """),
        ("FK_OrderFills_Transactions_TenantId_ReversalTransactionId", "Transactions",
            BrokenFill(outcome: "0", reversal: "@{p}_buy", holdReason: "NULL", resolvedBy: "NULL")),
        ("FK_OrderFills_Users_TenantId_BreakResolvedByUserId", "Users",
            BrokenFill(outcome: "3", reversal: "NULL", holdReason: "1", resolvedBy: "@{p}_adviser")),
        ("FK_OutgoingPayments_TradeSettlements_TenantId_TradeSettlementId", "TradeSettlements",
            ClientMoney("@a_tenant", "cma") + ClientMoney("@{p}_tenant", "pcma", "NZD") + Report() + Settlement("@{p}_tenant", "@pcma") + """
            DECLARE @pts int = SCOPE_IDENTITY();
            INSERT INTO [OutgoingPayments]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [Kind], [InstructionPublicId], [TradeSettlementId], [Amount], [Currency], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', 2, NEWID(), @pts, 5, 'USD', 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_BankStatementLines_TradeSettlements_TenantId_TradeSettlementId", "TradeSettlements",
            ClientMoney("@a_tenant", "cma") + ClientMoney("@{p}_tenant", "pcma", "NZD") + Report() + Settlement("@{p}_tenant", "@pcma") + """
            DECLARE @pts int = SCOPE_IDENTITY();
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchMethod], [MatchedAt], [TradeSettlementId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-25', 1, 5, 'USD',
                    SYSDATETIMEOFFSET(), 1, 5, SYSDATETIMEOFFSET(), @pts, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_Rebalances_Accounts_TenantId_AccountId", "Accounts", Assignment("a") + RebalanceRow(account: "@{p}_brokerage")),
        ("FK_Rebalances_Portfolios_TenantId_PortfolioId", "Portfolios", Assignment("a") + RebalanceRow(portfolio: "@{p}_portfolio")),
        ("FK_Rebalances_AccountPortfolioAssignments_TenantId_AssignmentId", "AccountPortfolioAssignments",
            Assignment("{p}") + RebalanceRow(assignment: "@{p}_assignment")),
        ("FK_Rebalances_Users_TenantId_ProposedByUserId", "Users", Assignment("a") + RebalanceRow(proposedBy: "@{p}_adviser")),
        ("FK_Rebalances_Users_TenantId_ConfirmedByUserId", "Users", Assignment("a") + RebalanceRow(confirmedBy: "@{p}_adviser")),
        ("FK_Rebalances_Users_TenantId_CancelRequestedByUserId", "Users", Assignment("a") + RebalanceRow(cancelledBy: "@{p}_adviser")),
        ("FK_RebalanceTargets_Rebalances_TenantId_RebalanceId", "Rebalances", Assignment("{p}") + RebalanceRow(
            tenant: "@{p}_tenant", account: "@{p}_brokerage", portfolio: "@{p}_portfolio", assignment: "@{p}_assignment",
            proposedBy: "NULL") + """
            INSERT INTO [RebalanceTargets] ([TenantId], [RebalanceId], [InstrumentId], [TargetWeight], [SortOrder])
            VALUES (@a_tenant, SCOPE_IDENTITY(), @a_instrument, 100, 0);
            """),
        ("FK_RebalanceTargets_Instruments_TenantId_InstrumentId", "Instruments", Assignment("a") + RebalanceRow() + """
            INSERT INTO [RebalanceTargets] ([TenantId], [RebalanceId], [InstrumentId], [TargetWeight], [SortOrder])
            VALUES (@a_tenant, SCOPE_IDENTITY(), @{p}_instrument, 100, 0);
            """),
        ("FK_RebalanceLines_Rebalances_TenantId_RebalanceId", "Rebalances", Assignment("{p}") + RebalanceRow(
            tenant: "@{p}_tenant", account: "@{p}_brokerage", portfolio: "@{p}_portfolio", assignment: "@{p}_assignment",
            proposedBy: "NULL") + """
            INSERT INTO [RebalanceLines] ([TenantId], [RebalanceId], [InstrumentId], [Quantity], [Weight], [Currency])
            VALUES (@a_tenant, SCOPE_IDENTITY(), @a_instrument, 1, 10, 'USD');
            """),
        ("FK_RebalanceLines_Instruments_TenantId_InstrumentId", "Instruments", Assignment("a") + RebalanceRow() + """
            INSERT INTO [RebalanceLines] ([TenantId], [RebalanceId], [InstrumentId], [Quantity], [Weight], [Currency])
            VALUES (@a_tenant, SCOPE_IDENTITY(), @{p}_instrument, 1, 10, 'USD');
            """),
        ("FK_Orders_Rebalances_TenantId_RebalanceId", "Rebalances", Assignment("{p}") + RebalanceRow(
            tenant: "@{p}_tenant", account: "@{p}_brokerage", portfolio: "@{p}_portfolio", assignment: "@{p}_assignment",
            proposedBy: "NULL") + """
            DECLARE @prebalance int = SCOPE_IDENTITY();
            """ + OrderRow() + """
            UPDATE [Orders] SET [RebalanceId] = @prebalance WHERE [Id] = SCOPE_IDENTITY();
            """),
        ("FK_MigrationBatches_Users_TenantId_SubmittedByUserId", "Users", BatchRow(status: "1", submittedBy: "@{p}_adviser")),
        ("FK_MigrationBatches_Users_TenantId_ReturnedByUserId", "Users", BatchRow(returnedBy: "@{p}_adviser")),
        ("FK_MigrationBatches_Users_TenantId_PostedByUserId", "Users",
            BatchRow(status: "2", submittedBy: "@a_adviser", postedBy: "@{p}_customer")),
        ("FK_MigrationBatches_Users_TenantId_CancelledByUserId", "Users", BatchRow(status: "3", cancelledBy: "@{p}_adviser")),
        ("FK_MigrationBatchControlTotals_MigrationBatches_TenantId_MigrationBatchId", "MigrationBatches",
            BatchRow(tenant: "@{p}_tenant") + """
            INSERT INTO [MigrationBatchControlTotals] ([TenantId], [MigrationBatchId], [Kind], [Currency], [Amount])
            VALUES (@a_tenant, @pbatch, 0, 'USD', 1);
            """),
        ("FK_MigrationBatchControlTotals_Instruments_TenantId_InstrumentId", "Instruments", BatchRow() + """
            INSERT INTO [MigrationBatchControlTotals] ([TenantId], [MigrationBatchId], [Kind], [InstrumentId], [Amount])
            VALUES (@a_tenant, @pbatch, 1, @{p}_instrument, 1);
            """),
        ("FK_MigrationBatchEntries_MigrationBatches_TenantId_MigrationBatchId", "MigrationBatches",
            BatchRow(tenant: "@{p}_tenant") + EntryRow(batch: "@pbatch")),
        ("FK_MigrationBatchEntries_Accounts_TenantId_AccountId", "Accounts", BatchRow() + EntryRow(account: "@{p}_brokerage")),
        ("FK_MigrationBatchEntries_Transactions_TenantId_OpeningTransactionId", "Transactions",
            BatchRow() + EntryRow(opening: "@{p}_buy")),
        ("FK_MigrationBatchEntries_Transactions_TenantId_OpeningHoldingsTransactionId", "Transactions",
            BatchRow() + EntryRow(openingHoldings: "@{p}_buy")),
        ("FK_MigrationBatchHoldings_MigrationBatchEntries_TenantId_MigrationBatchEntryId", "MigrationBatchEntries",
            BatchRow(tenant: "@{p}_tenant") + EntryRow(tenant: "@{p}_tenant", account: "@{p}_brokerage") + """
            INSERT INTO [MigrationBatchHoldings] ([TenantId], [MigrationBatchEntryId], [InstrumentId], [Quantity], [Cost])
            VALUES (@a_tenant, @pentry, @a_instrument, 1, 1);
            """),
        ("FK_MigrationBatchHoldings_Instruments_TenantId_InstrumentId", "Instruments", BatchRow() + EntryRow() + """
            INSERT INTO [MigrationBatchHoldings] ([TenantId], [MigrationBatchEntryId], [InstrumentId], [Quantity], [Cost])
            VALUES (@a_tenant, @pentry, @{p}_instrument, 1, 1);
            """),
        ("FK_TransactionMigrationDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionMigrationDetails] ([TransactionId], [TenantId], [AsOfDate], [PreviousProvider])
            VALUES (@{p}_buy, @a_tenant, '2026-11-20', N'Acme Wealth');
            """),
        ("FK_BankStatementLines_MigrationBatches_TenantId_MigrationBatchId", "MigrationBatches",
            ClientMoney("@a_tenant", "cma") + BatchRow(tenant: "@{p}_tenant") + """
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchMethod], [MatchedAt], [MigrationBatchId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-23', 0, 5, 'USD',
                    SYSDATETIMEOFFSET(), 1, 6, SYSDATETIMEOFFSET(), @pbatch, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_CustodianFeedCursors_SafekeepingAccounts_TenantId_SafekeepingAccountId", "SafekeepingAccounts",
            SafekeepingRow("{p}") + """
            INSERT INTO [CustodianFeedCursors] ([SafekeepingAccountId], [TenantId]) VALUES (@{p}_safekeeping, @a_tenant);
            """),
        ("FK_CustodianPositions_SafekeepingAccounts_TenantId_SafekeepingAccountId", "SafekeepingAccounts",
            SafekeepingRow("{p}") + """
            INSERT INTO [CustodianPositions] ([TenantId], [SafekeepingAccountId], [Symbol], [Quantity])
            VALUES (@a_tenant, @{p}_safekeeping, N'VTI', 1);
            """),
        ("FK_InKindTransfers_Accounts_TenantId_AccountId", "Accounts", TransferRow(account: "@{p}_brokerage")),
        ("FK_InKindTransfers_Instruments_TenantId_InstrumentId", "Instruments", TransferRow(instrument: "@{p}_instrument")),
        ("FK_InKindTransfers_SafekeepingAccounts_TenantId_SafekeepingAccountId", "SafekeepingAccounts",
            SafekeepingRow("{p}") + TransferRow(status: "1", safekeeping: "@{p}_safekeeping", decidedBy: "@a_customer")),
        ("FK_InKindTransfers_Transactions_TenantId_TransactionId", "Transactions",
            SafekeepingRow("a") + TransferRow(status: "3", safekeeping: "@a_safekeeping", decidedBy: "@a_customer", transaction: "@{p}_buy")),
        ("FK_InKindTransfers_Users_TenantId_RequestedByUserId", "Users", TransferRow(requestedBy: "@{p}_adviser")),
        ("FK_InKindTransfers_Users_TenantId_DecisionByUserId", "Users", TransferRow(status: "4", decidedBy: "@{p}_customer")),
        ("FK_InKindTransfers_Users_TenantId_SetAsideByUserId", "Users",
            SafekeepingRow("a") + TransferRow(status: "7", safekeeping: "@a_safekeeping", decidedBy: "@a_customer", setAsideBy: "@{p}_customer")),
        ("FK_CustodyMovements_SafekeepingAccounts_TenantId_SafekeepingAccountId", "SafekeepingAccounts",
            SafekeepingRow("{p}") + MovementRow(safekeeping: "@{p}_safekeeping")),
        ("FK_CustodyMovements_Instruments_TenantId_InstrumentId", "Instruments",
            SafekeepingRow("a") + MovementRow(instrument: "@{p}_instrument")),
        ("FK_CustodyMovements_Accounts_TenantId_AccountId", "Accounts",
            SafekeepingRow("a") + TransferRow() + MovementRow(method: "0", account: "@{p}_brokerage", transaction: "@a_buy", transfer: "@transfer")),
        ("FK_CustodyMovements_Transactions_TenantId_TransactionId", "Transactions",
            SafekeepingRow("a") + TransferRow() + MovementRow(method: "0", account: "@a_brokerage", transaction: "@{p}_buy", transfer: "@transfer")),
        ("FK_CustodyMovements_InKindTransfers_TenantId_InKindTransferId", "InKindTransfers",
            SafekeepingRow("a") + TransferRow(tenant: "@{p}_tenant", account: "@{p}_brokerage", instrument: "@{p}_instrument", requestedBy: "@{p}_adviser")
            + MovementRow(method: "0", account: "@a_brokerage", transaction: "@a_buy", transfer: "@transfer")),
        ("FK_CustodyMovements_OrderFills_TenantId_OrderFillId", "OrderFills",
            SafekeepingRow("a") + FillRow("{p}") + MovementRow(method: "1", fill: "@{p}_fill")),
        ("FK_CustodyMovements_CorporateActions_TenantId_CorporateActionId", "CorporateActions", SafekeepingRow("a") + """
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @paction int = SCOPE_IDENTITY();
            """ + MovementRow(method: "2", corporateAction: "@paction")),
        ("FK_CustodyMovements_Users_TenantId_LastActionByUserId", "Users",
            SafekeepingRow("a") + MovementRow(status: "3", lastActionBy: "@{p}_customer")),
        ("FK_TransactionInKindTransferDetails_Transactions_TenantId_TransactionId", "Transactions", """
            INSERT INTO [TransactionInKindTransferDetails]
                ([TransactionId], [TenantId], [TransferPublicId], [CounterpartyName], [CounterpartyAccountMasked], [ChangesBeneficialOwner],
                 [SettlementDate], [CustodianReference])
            VALUES (@{p}_buy, @a_tenant, NEWID(), N'Harbour Brokers', N'****4172', 0, '2026-11-24', N'w-M1');
            """),
        ("FK_Orders_SafekeepingAccounts_TenantId_SafekeepingAccountId", "SafekeepingAccounts", SafekeepingRow("{p}") + OrderRow() + """
            UPDATE [Orders] SET [SafekeepingAccountId] = @{p}_safekeeping, [SafekeepingAccountNumber] = N'SK-1' WHERE [Id] = SCOPE_IDENTITY();
            """),
        ("FK_CustodianReconciliations_SafekeepingAccounts_TenantId_SafekeepingAccountId", "SafekeepingAccounts",
            SafekeepingRow("{p}") + CustodianRunRow(safekeeping: "@{p}_safekeeping")),
        ("FK_CustodianReconciliations_Users_TenantId_RanByUserId", "Users",
            SafekeepingRow("a") + CustodianRunRow(ranBy: "@{p}_adviser")),
        ("FK_CustodianReconciliationLines_CustodianReconciliations_TenantId_ReconciliationId", "CustodianReconciliations",
            SafekeepingRow("{p}") + CustodianRunRow(tenant: "@{p}_tenant", safekeeping: "@{p}_safekeeping") + """
            INSERT INTO [CustodianReconciliationLines]
                ([TenantId], [ReconciliationId], [Position], [Symbol], [CustodianQuantity], [PlatformQuantity], [Difference],
                 [NotProcessed], [UnsettledTrades], [Suspense], [UnbookedFills], [Unexplained], [Class])
            VALUES (@a_tenant, @crun, 1, N'VTI', 0, 0, 0, 0, 0, 0, 0, 0, 2);
            """),
        ("FK_CustodianReconciliationLines_Instruments_TenantId_InstrumentId", "Instruments",
            SafekeepingRow("a") + CustodianRunRow() + """
            INSERT INTO [CustodianReconciliationLines]
                ([TenantId], [ReconciliationId], [Position], [Symbol], [InstrumentId], [CustodianQuantity], [PlatformQuantity], [Difference],
                 [NotProcessed], [UnsettledTrades], [Suspense], [UnbookedFills], [Unexplained], [Class])
            VALUES (@a_tenant, @crun, 1, N'VTI', @{p}_instrument, 0, 0, 0, 0, 0, 0, 0, 0, 2);
            """),
        ("FK_CorporateActions_BankStatementLines_TenantId_ReceiptLineId", "BankStatementLines",
            ClientMoney("@{p}_tenant", "pcma") + """
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [UnmatchedReason], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @pcma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-30', 0, 103, 'USD',
                    SYSDATETIMEOFFSET(), 2, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @pline int = SCOPE_IDENTITY();
            """ + DividendRow(receiptLine: "@pline")),
        ("FK_CorporateActions_SafekeepingAccounts_TenantId_SafekeepingAccountId", "SafekeepingAccounts",
            SafekeepingRow("{p}") + DividendRow(safekeeping: "@{p}_safekeeping")),
        ("FK_CorporateActions_CustodyMovements_TenantId_SharesMovementId", "CustodyMovements", SafekeepingRow("{p}") + """
            INSERT INTO [CustodyMovements]
                ([PublicId], [TenantId], [SafekeepingAccountId], [Connection], [OutsideId], [Direction], [Kind], [Symbol], [Currency],
                 [Quantity], [SettlementDate], [ReceivedAt], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_safekeeping, N'simulator', CONVERT(nvarchar(100), NEWID()), 0, 0, N'VTI', 'USD',
                    2.68, '2026-11-30', SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @pmovement int = SCOPE_IDENTITY();
            """ + DividendRow(movement: "@pmovement")),
        ("FK_CorporateActions_Users_TenantId_ReleasedByUserId", "Users", DividendRow(releasedBy: "@{p}_adviser")),
        ("FK_CorporateActions_Users_TenantId_EndProposedByUserId", "Users", DividendRow() + EndedDividend("@{p}_adviser", "@a_customer")),
        ("FK_CorporateActions_Users_TenantId_EndedByUserId", "Users", DividendRow() + EndedDividend("@a_adviser", "@{p}_customer")),
        ("FK_TransactionDividendDetails_Transactions_TenantId_TransactionId", "Transactions", DividendDetailRow(transaction: "@{p}_buy")),
        ("FK_TransactionDividendDetails_Instruments_TenantId_InstrumentId", "Instruments", DividendDetailRow(instrument: "@{p}_instrument")),
        ("FK_Accounts_Users_TenantId_ReinvestDividendsChangedByUserId", "Users", """
            UPDATE [Accounts] SET [ReinvestDividendsChangedByUserId] = @{p}_adviser, [ReinvestDividendsChangedAt] = SYSDATETIMEOFFSET()
            WHERE [Id] = @a_brokerage;
            """),
        ("FK_BankStatementLines_CorporateActions_TenantId_CorporateActionId", "CorporateActions",
            ClientMoney("@a_tenant", "cma") + DividendRow(tenant: "@{p}_tenant", instrument: "@{p}_instrument") + """
            DECLARE @pdividend int = SCOPE_IDENTITY();
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchMethod], [MatchedAt], [CorporateActionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-30', 0, 103, 'USD',
                    SYSDATETIMEOFFSET(), 1, 7, SYSDATETIMEOFFSET(), @pdividend, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_ReportExecutions_ReportSchedules_TenantId_ScheduleId", "ReportSchedules", """
            INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [ScheduleId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
            VALUES (NEWID(), @report, @{p}_schedule, @a_tenant, N'Scheduled', N'Queued', N'{}', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_ReportExecutions_Users_TenantId_TriggeredByUserId", "Users", """
            INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [TriggeredByUserId], [Created], [CreatedBy])
            VALUES (NEWID(), @report, @a_tenant, N'Manual', N'Queued', N'{}', @{p}_adviser, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_ReportBatches_ReportSchedules_TenantId_ScheduleId", "ReportSchedules",
            ReportBatchRow(schedule: "@{p}_schedule", triggeredBy: "NULL")),
        ("FK_ReportBatches_Users_TenantId_TriggeredByUserId", "Users", ReportBatchRow(triggeredBy: "@{p}_adviser")),
        ("FK_ReportBatchItems_ReportBatches_TenantId_BatchId", "ReportBatches",
            ReportBatchRow(tenant: "@{p}_tenant", triggeredBy: "@{p}_adviser") + ReportExecutionRow() + ReportBatchItemRow()),
        ("FK_ReportBatchItems_Users_TenantId_CustomerId", "Users",
            ReportBatchRow() + ReportExecutionRow() + ReportBatchItemRow(customer: "@{p}_customer")),
        ("FK_ReportBatchItems_ReportExecutions_TenantId_ExecutionId", "ReportExecutions",
            ReportBatchRow() + ReportExecutionRow(tenant: "@{p}_tenant") + ReportBatchItemRow()),
        ("FK_CustomerAutomaticReports_Users_TenantId_CustomerId", "Users", """
            INSERT INTO [CustomerAutomaticReports] ([TenantId], [CustomerId], [ReportId], [Enabled], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_customer, @report, 1, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_AdjustmentRequests_Accounts_TenantId_AccountId", "Accounts", AdjustmentRequestRow(account: "@{p}_brokerage")),
        ("FK_AdjustmentRequests_Instruments_TenantId_InstrumentId", "Instruments",
            AdjustmentRequestRow(instrument: "@{p}_instrument")),
        ("FK_AdjustmentRequests_Transactions_TenantId_TransactionId", "Transactions",
            AdjustmentRequestRow(status: "1", decidedBy: "@a_customer", transaction: "@{p}_buy")),
        ("FK_AdjustmentRequests_Users_TenantId_RequestedByUserId", "Users", AdjustmentRequestRow(requestedBy: "@{p}_adviser")),
        ("FK_AdjustmentRequests_Users_TenantId_DecisionByUserId", "Users",
            AdjustmentRequestRow(status: "2", decidedBy: "@{p}_customer")),
        ("FK_StoredValuations_Accounts_TenantId_AccountId", "Accounts",
            ValuationRunRow("a") + StoredValuationRow(account: "@{p}_brokerage")),
        ("FK_StoredValuations_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            ValuationRunRow("{p}") + StoredValuationRow(run: "@{p}_vrun")),
        ("FK_StoredValuationLines_StoredValuations_TenantId_StoredValuationId", "StoredValuations",
            ValuationRunRow("{p}") + StoredValuationRow(tenant: "@{p}_tenant", account: "@{p}_brokerage", run: "@{p}_vrun")
            + StoredValuationLineRow()),
        ("FK_StoredValuationLines_Instruments_TenantId_InstrumentId", "Instruments",
            ValuationRunRow("a") + StoredValuationRow() + StoredValuationLineRow(instrument: "@{p}_instrument")),
        ("FK_InstrumentFifTreatments_Instruments_TenantId_InstrumentId", "Instruments", """
            INSERT INTO [InstrumentFifTreatments] ([TenantId], [InstrumentId], [TaxYear], [Treatment], [Note], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_instrument, 2027, 4, NULL, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_InstrumentAssetCategories_Instruments_TenantId_InstrumentId", "Instruments", """
            INSERT INTO [InstrumentAssetCategories] ([TenantId], [InstrumentId], [Category], [Percent], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_instrument, 5, 100, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_PortfolioSuitedProfiles_Portfolios_TenantId_PortfolioId", "Portfolios", """
            INSERT INTO [PortfolioSuitedProfiles] ([TenantId], [PortfolioId], [Name], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_portfolio, N'Balanced', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_Portfolios_Users_TenantId_PurposeStatedByUserId", "Users", """
            UPDATE [Portfolios] SET [PurposeStatedByUserId] = @{p}_adviser, [PurposeStatedByName] = N'Adviser',
                [PurposeStatedAt] = SYSDATETIMEOFFSET()
            WHERE [Id] = @a_portfolio;
            """),
        ("FK_LedgerReplays_Accounts_TenantId_AccountId", "Accounts", LedgerReplayRow(account: "@{p}_brokerage")),
        ("FK_LedgerReplays_Instruments_TenantId_InstrumentId", "Instruments", LedgerReplayRow(instrument: "@{p}_instrument")),
        ("FK_LedgerReplayLegs_LedgerReplays_TenantId_LedgerReplayId", "LedgerReplays",
            LedgerReplayRow("{p}", "@{p}_tenant", "@{p}_brokerage", "@{p}_instrument") + LedgerReplayLegRow(replay: "@{p}_replay")),
        ("FK_LedgerReplayLegs_Transactions_TenantId_TransactionId", "Transactions",
            LedgerReplayRow() + LedgerReplayLegRow(transaction: "@{p}_buy")),
        ("FK_LedgerReplays_Transactions_TenantId_CauseTransactionId", "Transactions",
            LedgerReplayRow(cause: "1", causeTransaction: "@{p}_buy")),
        ("FK_CloseDateChanges_Users_TenantId_ChangedByUserId", "Users", CloseDateChangeRow(person: "@{p}_adviser")),
        ("FK_AdvisoryFeeBands_AdvisoryFeeSchedules_TenantId_AdvisoryFeeScheduleId", "AdvisoryFeeSchedules",
            AdvisoryFeeScheduleRow("{p}") + """
            INSERT INTO [AdvisoryFeeBands] ([TenantId], [AdvisoryFeeScheduleId], [FromAmount], [RatePercent])
            VALUES (@a_tenant, @{p}_afschedule, 0, 1);
            """),
        ("FK_AdvisoryFeeAccruals_Accounts_TenantId_AccountId", "Accounts",
            AdvisoryFeeScheduleRow("a") + AdvisoryFeeRunRow("a") + ValuationRunRow("a") + StoredValuationRow()
            + AdvisoryFeeAccrualRow(account: "@{p}_brokerage")),
        ("FK_AdvisoryFeeAccruals_StoredValuations_TenantId_StoredValuationId", "StoredValuations",
            AdvisoryFeeScheduleRow("a") + AdvisoryFeeRunRow("a") + ValuationRunRow("{p}")
            + StoredValuationRow(tenant: "@{p}_tenant", account: "@{p}_brokerage", run: "@{p}_vrun") + AdvisoryFeeAccrualRow()),
        ("FK_AdvisoryFeeAccruals_AdvisoryFeeSchedules_TenantId_AdvisoryFeeScheduleId", "AdvisoryFeeSchedules",
            AdvisoryFeeScheduleRow("{p}") + AdvisoryFeeRunRow("a") + ValuationRunRow("a") + StoredValuationRow()
            + AdvisoryFeeAccrualRow(schedule: "@{p}_afschedule")),
        ("FK_AdvisoryFeeAccruals_AdvisoryFeeRuns_TenantId_AdvisoryFeeRunId", "AdvisoryFeeRuns",
            AdvisoryFeeScheduleRow("a") + AdvisoryFeeRunRow("{p}") + ValuationRunRow("a") + StoredValuationRow()
            + AdvisoryFeeAccrualRow(run: "@{p}_afrun")),
        ("FK_AdvisoryFeeRuns_Accounts_TenantId_AccountId", "Accounts", """
            INSERT INTO [AdvisoryFeeRuns]
                ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [AccountId], [StartedAt], [AccountsProcessed],
                 [AccountsFailed], [DaysAccrued], [DaysIncomplete], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, '2026-11-24', 2, @a_adviser, @{p}_brokerage, SYSDATETIMEOFFSET(), 1, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_AdvisoryFeeCharges_Accounts_TenantId_AccountId", "Accounts",
            AdvisoryFeeChargeRunRow("a") + AdvisoryFeeChargeRow(account: "@{p}_brokerage")),
        ("FK_AdvisoryFeeCharges_AdvisoryFeeRuns_TenantId_AdvisoryFeeRunId", "AdvisoryFeeRuns",
            AdvisoryFeeChargeRunRow("{p}") + AdvisoryFeeChargeRow(run: "@{p}_crun")),
        ("FK_AdvisoryFeeAccruals_AdvisoryFeeCharges_TenantId_AdvisoryFeeChargeId", "AdvisoryFeeCharges",
            AdvisoryFeeScheduleRow("a") + AdvisoryFeeRunRow("a") + ValuationRunRow("a") + StoredValuationRow()
            + AdvisoryFeeChargeRunRow("{p}")
            + AdvisoryFeeChargeRow(tenant: "@{p}_tenant", account: "@{p}_brokerage", run: "@{p}_crun")
            + AdvisoryFeeAccrualRow(charge: "@acharge")),
        ("FK_TransactionFeeDetails_AdvisoryFeeCharges_TenantId_AdvisoryFeeChargeId", "AdvisoryFeeCharges",
            AdvisoryFeeChargeRunRow("{p}")
            + AdvisoryFeeChargeRow(tenant: "@{p}_tenant", account: "@{p}_brokerage", run: "@{p}_crun") + """
            INSERT INTO [TransactionFeeDetails]
                ([CashLegId], [TenantId], [TransactionId], [Kind], [TradeFeeScheduleId], [AdvisoryFeeChargeId], [BasisAmount], [FeeAmount], [Currency])
            VALUES (@a_feeleg, @a_tenant, @a_buy, 1, NULL, @acharge, 1000, 0.85, 'USD');
            """),
        ("FK_FactFinds_Users_TenantId_CustomerId", "Users", """
            INSERT INTO [FactFinds] ([TenantId], [CustomerId], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_customer, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_FactFindVersions_FactFinds_TenantId_FactFindId", "FactFinds",
            FactFindRows() + FactFindVersionRow(factFind: "@{p}_factfind")),
        ("FK_FactFindVersions_Users_TenantId_UpdatedByUserId", "Users",
            FactFindRows() + FactFindVersionRow(updatedBy: "@{p}_adviser")),
        ("FK_FactFindLines_FactFindVersions_TenantId_VersionId", "FactFindVersions", FactFindRows() + """
            INSERT INTO [FactFindLines] ([TenantId], [VersionId], [Position], [Kind], [Name], [Amount], [Currency])
            VALUES (@a_tenant, @{p}_ffversion, 0, 0, N'Salary', 95000, 'NZD');
            """),
        ("FK_FactFindGoals_FactFinds_TenantId_FactFindId", "FactFinds", FactFindRows() + """
            INSERT INTO [FactFindGoals] ([PublicId], [TenantId], [FactFindId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_factfind, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_FactFindVersionGoals_FactFindVersions_TenantId_VersionId", "FactFindVersions",
            FactFindRows() + FactFindVersionGoalRow(version: "@{p}_ffversion")),
        ("FK_FactFindVersionGoals_FactFindGoals_TenantId_GoalId", "FactFindGoals",
            FactFindRows() + FactFindVersionGoalRow(goal: "@{p}_ffgoal")),
        ("FK_RiskQuestionnaireProfiles_RiskQuestionnaireVersions_TenantId_VersionId", "RiskQuestionnaireVersions", RiskProfileRows() + """
            INSERT INTO [RiskQuestionnaireProfiles] ([TenantId], [VersionId], [Position], [Name])
            VALUES (@a_tenant, @{p}_rqversion, 5, N'Other');
            """),
        ("FK_RiskQuestionnaireQuestions_RiskQuestionnaireVersions_TenantId_VersionId", "RiskQuestionnaireVersions", RiskProfileRows() + """
            INSERT INTO [RiskQuestionnaireQuestions] ([TenantId], [VersionId], [Number], [Kind], [Text])
            VALUES (@a_tenant, @{p}_rqversion, 5, 0, N'What?');
            """),
        ("FK_RiskQuestionnaireAnswers_RiskQuestionnaireQuestions_TenantId_QuestionId", "RiskQuestionnaireQuestions", RiskProfileRows() + """
            INSERT INTO [RiskQuestionnaireAnswers] ([TenantId], [QuestionId], [Number], [Text], [Score])
            VALUES (@a_tenant, @{p}_rqquestion, 5, N'That.', 1);
            """),
        ("FK_RiskQuestionnaireAnswers_RiskQuestionnaireProfiles_TenantId_CeilingProfileId", "RiskQuestionnaireProfiles", RiskProfileRows() + """
            INSERT INTO [RiskQuestionnaireAnswers] ([TenantId], [QuestionId], [Number], [Text], [CeilingProfileId])
            VALUES (@a_tenant, @a_rqquestion, 5, N'That.', @{p}_rqprofile);
            """),
        ("FK_RiskProfileAssessments_Users_TenantId_CustomerId", "Users",
            RiskProfileRows() + RiskProfileAssessmentRow(customer: "@{p}_customer")),
        ("FK_RiskProfileAssessments_Users_TenantId_RecordedByUserId", "Users",
            RiskProfileRows() + RiskProfileAssessmentRow(recordedBy: "@{p}_adviser")),
        ("FK_RiskProfileAssessments_Users_TenantId_WithdrawnByUserId", "Users",
            RiskProfileRows() + RiskProfileAssessmentRow(withdrawnBy: "@{p}_adviser")),
        ("FK_RiskProfileAssessments_RiskQuestionnaireVersions_TenantId_VersionId", "RiskQuestionnaireVersions",
            RiskProfileRows() + RiskProfileAssessmentRow(version: "@{p}_rqversion")),
        ("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_ScoreProfileId", "RiskQuestionnaireProfiles",
            RiskProfileRows() + RiskProfileAssessmentRow(scoreProfile: "@{p}_rqprofile")),
        ("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_CeilingProfileId", "RiskQuestionnaireProfiles",
            RiskProfileRows() + RiskProfileAssessmentRow(ceiling: "@{p}_rqprofile")),
        ("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_WorkedOutProfileId", "RiskQuestionnaireProfiles",
            RiskProfileRows() + RiskProfileAssessmentRow(workedOut: "@{p}_rqprofile")),
        ("FK_RiskProfileAssessments_RiskQuestionnaireProfiles_TenantId_ProfileId", "RiskQuestionnaireProfiles",
            RiskProfileRows() + RiskProfileAssessmentRow(profile: "@{p}_rqprofile")),
        ("FK_RiskProfileAssessmentAnswers_RiskProfileAssessments_TenantId_AssessmentId", "RiskProfileAssessments", RiskProfileRows() + """
            INSERT INTO [RiskProfileAssessmentAnswers] ([AssessmentId], [QuestionId], [AnswerId], [TenantId])
            VALUES (@{p}_rpassessment, @a_rqquestion, @a_rqanswer, @a_tenant);
            """),
        ("FK_RiskProfileAssessmentAnswers_RiskQuestionnaireQuestions_TenantId_QuestionId", "RiskQuestionnaireQuestions", RiskProfileRows() + """
            INSERT INTO [RiskProfileAssessmentAnswers] ([AssessmentId], [QuestionId], [AnswerId], [TenantId])
            VALUES (@a_rpassessment, @{p}_rqquestion, @a_rqanswer, @a_tenant);
            """),
        ("FK_RiskProfileAssessmentAnswers_RiskQuestionnaireAnswers_TenantId_AnswerId", "RiskQuestionnaireAnswers", RiskProfileRows() + """
            INSERT INTO [RiskProfileAssessmentAnswers] ([AssessmentId], [QuestionId], [AnswerId], [TenantId])
            VALUES (@a_rpassessment, @a_rqquestion, @{p}_rqanswer, @a_tenant);
            """),
        ("FK_AdviceRecords_Users_TenantId_CustomerId", "Users", AdviceRows() + AdviceRecordRow(customer: "@{p}_customer")),
        ("FK_AdviceRecords_Users_TenantId_UpdatedByUserId", "Users", AdviceRows() + AdviceRecordRow(updatedBy: "@{p}_adviser")),
        ("FK_AdviceRecords_Users_TenantId_GivenByUserId", "Users", AdviceRows() + AdviceRecordRow(1, givenBy: "@{p}_adviser")),
        ("FK_AdviceRecords_Users_TenantId_AdviserUserId", "Users", AdviceRows() + AdviceRecordRow(1, adviser: "@{p}_adviser")),
        ("FK_AdviceRecords_Users_TenantId_WithdrawnByUserId", "Users", AdviceRows() + AdviceRecordRow(2, withdrawnBy: "@{p}_adviser")),
        ("FK_AdviceRecords_AdviceRecords_TenantId_ReplacesAdviceRecordId", "AdviceRecords",
            AdviceRows() + AdviceRecordRow(replaces: "@{p}_advice")),
        ("FK_AdviceRecords_FactFindVersions_TenantId_FactFindVersionId", "FactFindVersions",
            AdviceRows() + AdviceRecordRow(1, factFindVersion: "@{p}_ffversion")),
        ("FK_AdviceRecords_RiskProfileAssessments_TenantId_AssessmentId", "RiskProfileAssessments",
            AdviceRows() + AdviceRecordRow(1, assessment: "@{p}_rpassessment")),
        ("FK_AdviceRecommendations_AdviceRecords_TenantId_AdviceRecordId", "AdviceRecords",
            AdviceRows() + AdviceRecommendationRow(record: "@{p}_advice")),
        ("FK_AdviceRecommendations_Accounts_TenantId_AccountId", "Accounts",
            AdviceRows() + AdviceRecommendationRow(account: "@{p}_brokerage")),
        ("FK_AdviceRecommendations_Portfolios_TenantId_PortfolioId", "Portfolios",
            AdviceRows() + AdviceRecommendationRow(portfolio: "@{p}_portfolio")),
        ("FK_AdviceRecommendations_Portfolios_TenantId_HeldPortfolioId", "Portfolios",
            AdviceRows() + AdviceRecommendationRow(heldPortfolio: "@{p}_portfolio")),
        ("FK_AdviceRecommendationGoals_AdviceRecommendations_TenantId_RecommendationId", "AdviceRecommendations", AdviceRows() + """
            INSERT INTO [AdviceRecommendationGoals] ([RecommendationId], [GoalId], [TenantId])
            VALUES (@{p}_recommendation, @a_ffgoal, @a_tenant);
            """),
        ("FK_AdviceRecommendationGoals_FactFindGoals_TenantId_GoalId", "FactFindGoals", AdviceRows() + """
            INSERT INTO [AdviceRecommendationGoals] ([RecommendationId], [GoalId], [TenantId])
            VALUES (@a_recommendation, @{p}_ffgoal, @a_tenant);
            """),
        ("FK_AdviceDecisions_AdviceRecords_TenantId_AdviceRecordId", "AdviceRecords",
            AdviceRows() + AdviceDecisionRow(record: "@{p}_advice")),
        ("FK_AdviceDecisions_Users_TenantId_RecordedByUserId", "Users",
            AdviceRows() + AdviceDecisionRow(recordedBy: "@{p}_adviser")),
        ("FK_AssignmentAdviceLinks_AccountPortfolioAssignments_TenantId_AssignmentId", "AccountPortfolioAssignments",
            Assignment("{p}") + AssignmentAdviceLinkRow(assignment: "@{p}_assignment")),
        ("FK_AssignmentAdviceLinks_AdviceRecommendations_TenantId_RecommendationId", "AdviceRecommendations",
            AdviceRows() + Assignment("a") + AssignmentAdviceLinkRow(recommendation: "@{p}_recommendation")),
        ("FK_AssignmentAdviceLinks_Users_TenantId_LinkedByUserId", "Users",
            Assignment("a") + AssignmentAdviceLinkRow(linkedBy: "@{p}_adviser")),
        ("FK_Orders_AdviceRecords_TenantId_AdviceRecordId", "AdviceRecords", AdviceRows() + OrderRow() + """
            UPDATE [Orders] SET [AdviceRecordId] = @{p}_advice WHERE [Id] = SCOPE_IDENTITY();
            """),
        ("FK_DisclosureStatementSections_DisclosureStatementVersions_TenantId_VersionId", "DisclosureStatementVersions", DisclosureRows() + """
            INSERT INTO [DisclosureStatementSections] ([TenantId], [VersionId], [Section], [Text], [ChangedIn])
            VALUES (@a_tenant, @{p}_statement, 0, N'We give advice on our own model portfolios.', 1);
            """),
        ("FK_AdviserStatementVersions_Users_TenantId_AdviserId", "Users", AdviserStatementRow(adviser: "@{p}_adviser")),
        ("FK_AdviserStatementVersions_Users_TenantId_WrittenByUserId", "Users", AdviserStatementRow(writtenBy: "@{p}_adviser")),
        ("FK_DisclosureLines_Users_TenantId_CustomerId", "Users", DisclosureRows() + DisclosureLineRow(customer: "@{p}_customer")),
        ("FK_DisclosureLines_Users_TenantId_RecordedByUserId", "Users", DisclosureRows() + DisclosureLineRow(recordedBy: "@{p}_adviser")),
        ("FK_DisclosureLines_Users_TenantId_AcknowledgedByUserId", "Users",
            DisclosureRows() + DisclosureLineRow(acknowledgedBy: "@{p}_adviser")),
        ("FK_DisclosureLines_Users_TenantId_WithdrawnByUserId", "Users", DisclosureRows() + DisclosureLineRow(withdrawnBy: "@{p}_adviser")),
        ("FK_DisclosureLines_DisclosureStatementVersions_TenantId_StatementVersionId", "DisclosureStatementVersions",
            DisclosureRows() + DisclosureLineRow(statement: "@{p}_statement")),
        ("FK_DisclosureLines_AdviserStatementVersions_TenantId_AdviserStatementVersionId", "AdviserStatementVersions",
            DisclosureRows() + DisclosureLineRow(adviserStatement: "@{p}_adviserstatement")),
        ("FK_DisclosureLineSections_DisclosureLines_TenantId_LineId", "DisclosureLines", DisclosureRows() + """
            INSERT INTO [DisclosureLineSections] ([LineId], [Section], [TenantId]) VALUES (@{p}_disclosure, 0, @a_tenant);
            """),
        ("FK_ProjectionAssumptionReturns_ProjectionAssumptionVersions_TenantId_VersionId", "ProjectionAssumptionVersions",
            ProjectionRows() + """
            INSERT INTO [ProjectionAssumptionReturns] ([VersionId], [Position], [TenantId], [ProfileName], [ReturnPercent])
            VALUES (@{p}_assumptions, 0, @a_tenant, N'Growth', 4.5);
            """),
        ("FK_AdviceProjections_AdviceRecords_TenantId_AdviceRecordId", "AdviceRecords",
            ProjectionRows() + "DELETE FROM [AdviceProjections];\n" + AdviceProjectionRow(record: "@{p}_advice")),
        ("FK_AdviceProjections_FactFindGoals_TenantId_GoalId", "FactFindGoals",
            ProjectionRows() + "DELETE FROM [AdviceProjections];\n" + AdviceProjectionRow(goal: "@{p}_ffgoal")),
        ("FK_AdviceProjections_ProjectionAssumptionVersions_TenantId_AssumptionsVersionId", "ProjectionAssumptionVersions",
            ProjectionRows() + "DELETE FROM [AdviceProjections];\n" + AdviceProjectionRow(assumptions: "@{p}_assumptions")),
        ("FK_AdviceProjectionAccounts_AdviceProjections_TenantId_ProjectionId", "AdviceProjections", ProjectionRows() + """
            INSERT INTO [AdviceProjectionAccounts] ([ProjectionId], [AccountId], [TenantId], [AdviceRecordId])
            VALUES (@{p}_projection, @a_brokerage, @a_tenant, @a_advice);
            """),
        ("FK_AdviceProjectionAccounts_Accounts_TenantId_AccountId", "Accounts", ProjectionRows() + """
            INSERT INTO [AdviceProjectionAccounts] ([ProjectionId], [AccountId], [TenantId], [AdviceRecordId])
            VALUES (@a_projection, @{p}_brokerage, @a_tenant, @a_advice);
            """),
        ("FK_AdviceReviewDecisions_Users_TenantId_CustomerId", "Users", AdviceReviewDecisionRow(customer: "@{p}_customer")),
        ("FK_AdviceReviewDecisions_Users_TenantId_DecidedByUserId", "Users", AdviceReviewDecisionRow(decidedBy: "@{p}_adviser")),
        ("FK_AdviceReviewDecisions_FactFindVersions_TenantId_FactFindVersionId", "FactFindVersions",
            FactFindRows() + AdviceReviewDecisionRow(factFindVersion: "@{p}_ffversion")),
        ("FK_AdviceReviewDecisions_RiskProfileAssessments_TenantId_AssessmentId", "RiskProfileAssessments",
            RiskProfileRows() + AdviceReviewDecisionRow(assessment: "@{p}_rpassessment")),
        ("FK_AdviceReviewReasons_Users_TenantId_CustomerId", "Users", AdviceReviewReasonRow(customer: "@{p}_customer")),
        ("FK_AdviceReviewReasons_Users_TenantId_RaisedByUserId", "Users", AdviceReviewReasonRow(raisedBy: "@{p}_adviser")),
        ("FK_AdviceReviewReasons_AdviceRecords_TenantId_AdviceRecordId", "AdviceRecords",
            AdviceRows() + AdviceReviewReasonRow(kind: 1, record: "@{p}_advice")),
        ("FK_AdviceReviewReasons_AccountPortfolioAssignments_TenantId_AssignmentId", "AccountPortfolioAssignments",
            Assignment("{p}") + AdviceReviewReasonRow(kind: 7, assignment: "@{p}_assignment")),
        ("FK_AdviceReviewReasons_AdviceRecords_TenantId_ClosedByAdviceRecordId", "AdviceRecords",
            AdviceRows() + AdviceReviewReasonRow(closedByRecord: "@{p}_advice")),
        ("FK_AdviceReviewReasons_AdviceReviewDecisions_TenantId_ClosedByDecisionId", "AdviceReviewDecisions",
            AdviceReviewDecisionRow() + "DECLARE @a_noadvice int = SCOPE_IDENTITY();\n"
            + AdviceReviewDecisionRow().Replace("@a_", "@b_", StringComparison.Ordinal)
            + "DECLARE @b_noadvice int = SCOPE_IDENTITY();\n" + AdviceReviewReasonRow(closedByDecision: "@{p}_noadvice")),
        ("FK_AdviceReviewChecks_Users_TenantId_CustomerId", "Users", """
            INSERT INTO [AdviceReviewChecks] ([CustomerId], [TenantId], [CheckedAt])
            VALUES (@{p}_customer, @a_tenant, SYSDATETIMEOFFSET());
            """),
        ("FK_DueDiligenceRecords_Users_TenantId_CustomerId", "Users", """
            INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
            VALUES (@a_tenant, @{p}_customer, 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_DueDiligenceSubmissions_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            DueDiligenceRecordRows() + DueDiligenceSubmissionRow(record: "@{p}_ddrecord")),
        ("FK_DueDiligenceSubmissions_Users_TenantId_UpdatedByUserId", "Users",
            DueDiligenceRecordRows() + DueDiligenceSubmissionRow(updatedBy: "@{p}_adviser")),
        ("FK_DueDiligenceSubmissions_Users_TenantId_SubmittedByUserId", "Users",
            DueDiligenceRecordRows() + DueDiligenceDecidedSubmissionRow(status: 1, submittedBy: "@{p}_adviser")),
        ("FK_DueDiligenceSubmissions_Users_TenantId_ReturnedByUserId", "Users",
            DueDiligenceRecordRows() + DueDiligenceDecidedSubmissionRow(status: 0, returnedBy: "@{p}_adviser")),
        ("FK_DueDiligenceSubmissions_Users_TenantId_DecidedByUserId", "Users",
            DueDiligenceRecordRows() + DueDiligenceDecidedSubmissionRow(status: 3, decidedBy: "@{p}_adviser")),
        ("FK_DueDiligenceSubmissions_Users_TenantId_AdviserUserId", "Users",
            DueDiligenceRecordRows() + DueDiligenceDecidedSubmissionRow(status: 3, adviser: "@{p}_adviser")),
        ("FK_DueDiligenceSubmissions_Users_TenantId_DiscardedByUserId", "Users",
            DueDiligenceRecordRows() + DueDiligenceDecidedSubmissionRow(status: 4, discardedBy: "@{p}_adviser")),
        ("FK_DueDiligenceSubmissionVerifications_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            EvidenceRows() + DueDiligenceSubmissionVerificationRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceSubmissionVerifications_DueDiligenceVerifications_TenantId_VerificationId", "DueDiligenceVerifications",
            EvidenceRows() + DueDiligenceSubmissionVerificationRow(verification: "@{p}_ddverification")),
        ("FK_CustomerRestrictions_Users_TenantId_CustomerId", "Users", CustomerRestrictionRow(customer: "@{p}_customer")),
        ("FK_CustomerRestrictions_Users_TenantId_SetByUserId", "Users", CustomerRestrictionRow(setBy: "@{p}_adviser")),
        ("FK_CustomerRestrictions_Users_TenantId_LiftedByUserId", "Users", CustomerRestrictionRow(liftedBy: "@{p}_adviser")),
        ("FK_BusinessRelationshipEnds_Users_TenantId_CustomerId", "Users", RelationshipEndRow(customer: "@{p}_customer")),
        ("FK_BusinessRelationshipEnds_Users_TenantId_RecordedByUserId", "Users", RelationshipEndRow(recordedBy: "@{p}_adviser")),
        ("FK_BusinessRelationshipEnds_Users_TenantId_WithdrawnByUserId", "Users", RelationshipEndRow(withdrawnBy: "@{p}_adviser")),
        ("FK_DueDiligenceFileExports_Users_TenantId_CustomerId", "Users", FileExportRow(customer: "@{p}_customer")),
        ("FK_DueDiligenceFileExports_Users_TenantId_MadeByUserId", "Users", FileExportRow(madeBy: "@{p}_adviser")),
        ("FK_DueDiligenceParties_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            DueDiligenceRecordRows() + """
            INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_ddrecord, 0, 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_DueDiligenceSubmissionParties_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            DueDiligenceRows() + DueDiligenceSubmissionPartyRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceSubmissionParties_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            DueDiligenceRows() + DueDiligenceSubmissionPartyRow(party: "@{p}_ddrelated")),
        ("FK_DueDiligenceEntityParticulars_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            DueDiligenceRows() + DueDiligenceEntityParticularsRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceEntityParticulars_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            DueDiligenceRows() + DueDiligenceEntityParticularsRow(party: "@{p}_ddparty")),
        ("FK_DueDiligencePersonParticulars_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            DueDiligenceRows() + WithoutSubmissionPartyKey + DueDiligenceParticularsRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligencePersonParticulars_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            DueDiligenceRows() + WithoutSubmissionPartyKey + DueDiligenceParticularsRow(party: "@{p}_ddparty")),
        ("FK_DueDiligenceDocuments_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            EvidenceRows() + DueDiligenceDocumentRow(party: "@{p}_ddparty")),
        ("FK_DueDiligenceDocuments_Users_TenantId_RecordedByUserId", "Users",
            EvidenceRows() + DueDiligenceDocumentRow(recordedBy: "@{p}_adviser")),
        ("FK_DueDiligenceDocuments_Users_TenantId_RemovedByUserId", "Users",
            EvidenceRows() + DueDiligenceDocumentRow(removedBy: "@{p}_adviser")),
        ("FK_DueDiligenceDocumentFiles_DueDiligenceDocuments_TenantId_DocumentId", "DueDiligenceDocuments",
            EvidenceRows() + DueDiligenceFileRow(document: "@{p}_dddocument")),
        ("FK_DueDiligenceDocumentFiles_Users_TenantId_UploadedByUserId", "Users",
            EvidenceRows() + DueDiligenceFileRow(uploadedBy: "@{p}_adviser")),
        ("FK_DueDiligenceDocumentFiles_Users_TenantId_RemovedByUserId", "Users",
            EvidenceRows() + DueDiligenceFileRow(removedBy: "@{p}_adviser")),
        ("FK_DueDiligenceVerifications_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            EvidenceRows() + DueDiligenceVerificationRow(party: "@{p}_ddparty", submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceVerifications_Users_TenantId_VerifiedByUserId", "Users",
            EvidenceRows() + DueDiligenceVerificationRow(verifiedBy: "@{p}_adviser")),
        ("FK_DueDiligenceVerifications_Users_TenantId_WithdrawnByUserId", "Users",
            EvidenceRows() + DueDiligenceVerificationRow(withdrawnBy: "@{p}_adviser")),
        ("FK_DueDiligenceVerificationDocuments_DueDiligenceVerifications_TenantId_VerificationId", "DueDiligenceVerifications",
            EvidenceRows() + DueDiligenceVerificationDocumentRow(verification: "@{p}_ddverification")),
        ("FK_DueDiligenceVerificationDocuments_DueDiligenceDocuments_TenantId_DocumentId", "DueDiligenceDocuments",
            EvidenceRows() + DueDiligenceVerificationDocumentRow(document: "@{p}_dddocument")),
        ("FK_DueDiligenceDocumentReads_DueDiligenceDocuments_TenantId_DocumentId", "DueDiligenceDocuments",
            EvidenceRows() + DueDiligenceDocumentReadRow(document: "@{p}_dddocument")),
        ("FK_DueDiligenceDocumentReads_DueDiligenceDocumentFiles_TenantId_FileId", "DueDiligenceDocumentFiles",
            EvidenceRows() + DueDiligenceDocumentReadRow(file: "@{p}_ddfile")),
        ("FK_DueDiligenceDocumentReads_Users_TenantId_ReadByUserId", "Users",
            EvidenceRows() + DueDiligenceDocumentReadRow(readBy: "@{p}_adviser")),
        ("FK_DueDiligenceScreenings_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            ScreeningRows() + DueDiligenceScreeningRow(record: "@{p}_ddrecord")),
        ("FK_DueDiligenceScreenings_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            ScreeningRows() + DueDiligenceScreeningRow(party: "@{p}_ddparty")),
        ("FK_DueDiligenceScreenings_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            ScreeningRows() + DueDiligenceScreeningRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceScreenings_Users_TenantId_RequestedByUserId", "Users",
            ScreeningRows() + DueDiligenceScreeningRow(requestedBy: "@{p}_adviser")),
        ("FK_DueDiligenceScreeningHits_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            ScreeningRows() + DueDiligenceScreeningHitRow(record: "@{p}_ddrecord")),
        ("FK_DueDiligenceScreeningHits_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            ScreeningRows() + DueDiligenceScreeningHitRow(party: "@{p}_ddparty")),
        ("FK_DueDiligenceScreeningHits_DueDiligenceScreenings_TenantId_LatestScreeningId", "DueDiligenceScreenings",
            ScreeningRows() + DueDiligenceScreeningHitRow(screening: "@{p}_ddscreening")),
        ("FK_DueDiligenceScreeningHits_CustomerRestrictions_TenantId_RestrictionId", "CustomerRestrictions",
            ScreeningRows() + DueDiligenceScreeningHitRow(restriction: "@{p}_restriction")),
        ("FK_DueDiligenceScreeningResults_DueDiligenceScreenings_TenantId_ScreeningId", "DueDiligenceScreenings",
            ScreeningRows() + DueDiligenceScreeningResultRow(screening: "@{p}_ddscreening")),
        ("FK_DueDiligenceScreeningResults_DueDiligenceScreeningHits_TenantId_HitId", "DueDiligenceScreeningHits",
            ScreeningRows() + DueDiligenceScreeningResultRow(hit: "@{p}_ddhit")),
        ("FK_DueDiligenceScreeningHitActions_DueDiligenceScreeningHits_TenantId_HitId", "DueDiligenceScreeningHits",
            ScreeningRows() + DueDiligenceScreeningHitActionRow(hit: "@{p}_ddhit")),
        ("FK_DueDiligenceScreeningHitActions_Users_TenantId_ByUserId", "Users",
            ScreeningRows() + DueDiligenceScreeningHitActionRow(by: "@{p}_adviser")),
        ("FK_DueDiligenceNoUpdateDecisions_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            ReviewRows() + DueDiligenceNoUpdateDecisionRow(record: "@{p}_ddrecord")),
        ("FK_DueDiligenceNoUpdateDecisions_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            ReviewRows() + DueDiligenceNoUpdateDecisionRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceNoUpdateDecisions_Users_TenantId_DecidedByUserId", "Users",
            ReviewRows() + DueDiligenceNoUpdateDecisionRow(decidedBy: "@{p}_adviser")),
        ("FK_DueDiligenceReviewReasons_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            ReviewRows() + DueDiligenceReviewReasonRow(record: "@{p}_ddrecord")),
        ("FK_DueDiligenceReviewReasons_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            ReviewRows() + DueDiligenceReviewReasonRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceReviewReasons_Users_TenantId_RaisedByUserId", "Users",
            ReviewRows() + DueDiligenceReviewReasonRow(raisedBy: "@{p}_adviser")),
        ("FK_DueDiligenceReviewReasons_DueDiligenceSubmissions_TenantId_ClosedBySubmissionId", "DueDiligenceSubmissions",
            ReviewRows() + DueDiligenceReviewReasonRow(closed: "0, SYSDATETIMEOFFSET(), @a_adviser, N'Admin', @{p}_ddsubmission, NULL")),
        ("FK_DueDiligenceReviewReasons_Users_TenantId_ClosedByUserId", "Users",
            ReviewRows() + DueDiligenceReviewReasonRow(closed: "0, SYSDATETIMEOFFSET(), @{p}_adviser, N'Admin', @a_ddsubmission, NULL")),
        ("FK_DueDiligenceReviewReasons_DueDiligenceNoUpdateDecisions_TenantId_ClosedByDecisionId", "DueDiligenceNoUpdateDecisions",
            ReviewRows() + DueDiligenceReviewReasonRow(closed: "1, SYSDATETIMEOFFSET(), @a_adviser, N'Admin', NULL, @{p}_dddecision")),
        ("FK_DueDiligenceReviewReasons_NominatedBankAccounts_TenantId_NominatedBankAccountId", "NominatedBankAccounts",
            ReviewRows() + DueDiligenceReviewReasonDetailRow(2, "[NominatedBankAccountId]", "@{p}_nba")),
        ("FK_DueDiligenceReviewReasons_DueDiligenceScreeningHits_TenantId_HitId", "DueDiligenceScreeningHits",
            ReviewRows() + DueDiligenceReviewReasonDetailRow(3, "[HitId]", "@{p}_ddhit")),
        ("FK_DueDiligenceReviewReasons_DueDiligenceVerifications_TenantId_VerificationId", "DueDiligenceVerifications",
            ReviewRows() + DueDiligenceReviewReasonDetailRow(4, "[VerificationId]", "@{p}_ddverification")),
        ("FK_DueDiligenceSubmissionReviewReasons_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            ReviewRows() + DueDiligenceSubmissionReviewReasonRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceSubmissionReviewReasons_DueDiligenceReviewReasons_TenantId_ReasonId", "DueDiligenceReviewReasons",
            ReviewRows() + DueDiligenceSubmissionReviewReasonRow(reason: "@{p}_ddreason")),
        ("FK_DueDiligenceReviewChecks_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            ReviewRows() + DueDiligenceReviewCheckRow(record: "@{p}_ddrecord")),
        ("FK_DueDiligenceIdentityChecks_DueDiligenceRecords_TenantId_RecordId", "DueDiligenceRecords",
            IdentityCheckRows() + DueDiligenceIdentityCheckRow(record: "@{p}_ddrecord")),
        ("FK_DueDiligenceIdentityChecks_DueDiligenceParties_TenantId_PartyId", "DueDiligenceParties",
            IdentityCheckRows() + DueDiligenceIdentityCheckRow(party: "@{p}_ddparty")),
        ("FK_DueDiligenceIdentityChecks_DueDiligenceSubmissions_TenantId_SubmissionId", "DueDiligenceSubmissions",
            IdentityCheckRows() + DueDiligenceIdentityCheckRow(submission: "@{p}_ddsubmission")),
        ("FK_DueDiligenceIdentityChecks_DueDiligenceDocuments_TenantId_DocumentId", "DueDiligenceDocuments",
            IdentityCheckRows() + DueDiligenceIdentityCheckRow(document: "@{p}_dddocument")),
        ("FK_DueDiligenceIdentityChecks_Users_TenantId_RequestedByUserId", "Users",
            IdentityCheckRows() + DueDiligenceIdentityCheckRow(requestedBy: "@{p}_adviser")),
        ("FK_DueDiligenceIdentityChecks_Users_TenantId_CancelledByUserId", "Users",
            IdentityCheckRows() + DueDiligenceIdentityCheckRow(cancelledBy: "@{p}_adviser")),
        ("FK_DueDiligenceIdentityCheckResults_DueDiligenceIdentityChecks_TenantId_IdentityCheckId", "DueDiligenceIdentityChecks",
            IdentityCheckRows() + DueDiligenceIdentityCheckResultRow(check: "@{p}_ddcheck")),
        ("FK_DueDiligenceVerificationIdentityChecks_DueDiligenceVerifications_TenantId_VerificationId", "DueDiligenceVerifications",
            IdentityCheckRows() + DueDiligenceVerificationIdentityCheckRow(verification: "@{p}_ddverification")),
        ("FK_DueDiligenceVerificationIdentityChecks_DueDiligenceIdentityChecks_TenantId_IdentityCheckId", "DueDiligenceIdentityChecks",
            IdentityCheckRows() + DueDiligenceVerificationIdentityCheckRow(check: "@{p}_ddcheck")),
        ("FK_DueDiligenceVerifications_Users_TenantId_LinkCompletedByUserId", "Users",
            IdentityCheckRows() + DueDiligenceLinkedVerificationRow(completedBy: "@{p}_adviser")),
        ("FK_DueDiligenceVerifications_Transactions_TenantId_LinkReceiptTransactionId", "Transactions",
            IdentityCheckRows() + DueDiligenceLinkedVerificationRow(receipt: "@{p}_buy")),
        ("FK_MonitoringAlerts_Users_TenantId_CustomerId", "Users",
            MonitoringRows() + MonitoringAlertRow(customer: "@{p}_customer")),
        ("FK_MonitoringAlerts_Users_TenantId_RaisedByUserId", "Users",
            MonitoringRows() + MonitoringAlertByHandRow(raisedBy: "@{p}_adviser")),
        ("FK_MonitoringAlerts_Users_TenantId_ClosedByUserId", "Users",
            MonitoringRows() + MonitoringAlertRow(closedBy: "@{p}_adviser")),
        ("FK_MonitoringAlerts_Accounts_TenantId_AccountId", "Accounts",
            MonitoringRows() + MonitoringAlertRow(account: "@{p}_bank")),
        ("FK_MonitoringAlerts_Transactions_TenantId_SubjectTransactionId", "Transactions",
            MonitoringRows() + MonitoringAlertRow(subject: "0, @{p}_buy, NULL, NULL")),
        ("FK_MonitoringAlerts_Withdrawals_TenantId_SubjectWithdrawalId", "Withdrawals",
            MonitoringRows() + MonitoringAlertRow(subject: "1, NULL, @{p}_withdrawal, NULL")),
        ("FK_MonitoringAlerts_InKindTransfers_TenantId_SubjectInKindTransferId", "InKindTransfers",
            MonitoringRows() + MonitoringAlertRow(subject: "2, NULL, NULL, @{p}_transfer")),
        ("FK_SuspicionRecords_Users_TenantId_CustomerId", "Users",
            MonitoringRows() + SuspicionRecordRow(customer: "@{p}_customer")),
        ("FK_SuspicionRecords_Users_TenantId_OpenedByUserId", "Users",
            MonitoringRows() + SuspicionRecordRow(openedBy: "@{p}_adviser")),
        ("FK_SuspicionRecords_Users_TenantId_DecidedByUserId", "Users",
            MonitoringRows() + SuspicionRecordRow(decidedBy: "@{p}_adviser")),
        ("FK_SuspicionRecordAlerts_SuspicionRecords_TenantId_SuspicionRecordId", "SuspicionRecords",
            MonitoringRows() + SuspicionRecordAlertRow(record: "@{p}_suspicion")),
        ("FK_SuspicionRecordAlerts_MonitoringAlerts_TenantId_AlertId", "MonitoringAlerts",
            MonitoringRows() + SuspicionRecordAlertRow(alert: "@{p}_alert")),
        ("FK_DueDiligenceReviewReasons_MonitoringAlerts_TenantId_AlertId", "MonitoringAlerts",
            MonitoringRows() + DueDiligenceReviewReasonDetailRow(7, "[AlertId]", "@{p}_alert")),
        ("FK_RelianceArrangements_Users_TenantId_CreatedByUserId", "Users", RelianceArrangementRow(createdBy: "@{p}_adviser")),
        ("FK_RelianceArrangements_Users_TenantId_EndedByUserId", "Users", RelianceArrangementRow(endedBy: "@{p}_adviser")),
        ("FK_DueDiligenceVerifications_RelianceArrangements_TenantId_RelianceArrangementId", "RelianceArrangements",
            EvidenceRows() + RelianceArrangementRows() + RelianceVerificationRow(arrangement: "@{p}_arrangement")),
        ("FK_DueDiligenceVerifications_Users_TenantId_RecordsRequestedByUserId", "Users",
            EvidenceRows() + RelianceArrangementRows() + RelianceVerificationRow(requestedBy: "@{p}_adviser")),
        ("FK_DueDiligenceVerifications_Users_TenantId_RecordsReceivedByUserId", "Users",
            EvidenceRows() + RelianceArrangementRows() + RelianceVerificationRow(receivedBy: "@{p}_adviser")),
        ("FK_DueDiligenceReviewReasons_RelianceArrangements_TenantId_RelianceArrangementId", "RelianceArrangements",
            ReviewRows() + RelianceArrangementRows() + DueDiligenceReviewReasonDetailRow(
                8, "[VerificationId], [RelianceArrangementId]", "@a_ddverification, @{p}_arrangement")),
        ("FK_DueDiligenceFileExports_RelianceArrangements_TenantId_RelianceArrangementId", "RelianceArrangements",
            RelianceArrangementRows() + FileExportRow(reliance: "1, @{p}_arrangement, N'Harbour Trustees Limited'")),
        ("FK_Accounts_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds", ManagedFundRow("{p}") + """
            INSERT INTO [Accounts]
                ([PublicId], [TenantId], [ManagedFundId], [Name], [Type], [CustodyMode], [Status], [Currency], [DepositReference], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @{p}_fund, N'Fund NZD', 2, 1, 0, 'NZD', 'K7M3Q9PXB', SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_ClientMoneyAccounts_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + ClientMoney("@a_tenant", "cma") + """
            UPDATE [ClientMoneyAccounts] SET [ManagedFundId] = @{p}_fund WHERE [Id] = @cma;
            """),
        ("FK_SafekeepingAccounts_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + SafekeepingRow("a") + """
            UPDATE [SafekeepingAccounts] SET [ManagedFundId] = @{p}_fund WHERE [Id] = @a_safekeeping;
            """),
        ("FK_CorporateActionEntitlements_BankStatementLines_TenantId_ReceiptLineId", "BankStatementLines",
            ClientMoney("@{p}_tenant", "pcma") + """
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @pcma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-25', 0, 72, 'USD',
                    SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @pline int = SCOPE_IDENTITY();
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @a_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @action int = SCOPE_IDENTITY();
            INSERT INTO [CorporateActionEntitlements]
                ([TenantId], [CorporateActionId], [AccountId], [Status], [ReceiptLineId], [ReceivedAmount])
            VALUES (@a_tenant, @action, @a_brokerage, 0, @pline, 72);
            """),
        ("FK_FundValuations_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + ValuationRunRow("a") + FundValuationRow(fund: "@{p}_fund")),
        ("FK_FundValuations_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            ManagedFundRow("a") + ValuationRunRow("{p}") + FundValuationRow(run: "@{p}_vrun")),
        ("FK_FundValuationLines_FundValuations_TenantId_FundValuationId", "FundValuations",
            ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundValuationRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun")
            + (ValuationRunRow("a") + StoredValuationRow()).Replace("@a_vrun", "@own_vrun", StringComparison.Ordinal) + FundValuationLineRow()),
        ("FK_FundValuationLines_Accounts_TenantId_AccountId", "Accounts",
            ManagedFundRow("a") + ValuationRunRow("a") + FundValuationRow() + StoredValuationRow() + FundValuationLineRow("@{p}_brokerage")),
        ("FK_FundValuationLines_StoredValuations_TenantId_StoredValuationId", "StoredValuations",
            ManagedFundRow("a") + (ValuationRunRow("a") + FundValuationRow()).Replace("@a_vrun", "@own_vrun", StringComparison.Ordinal)
            + ValuationRunRow("{p}") + StoredValuationRow("@{p}_tenant", "@{p}_brokerage", "@{p}_vrun") + FundValuationLineRow()),
        ("FK_FundValuationLines_CorporateActionEntitlements_TenantId_CorporateActionEntitlementId", "CorporateActionEntitlements",
            ManagedFundRow("a") + ValuationRunRow("a") + FundValuationRow() + """
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @action int = SCOPE_IDENTITY();
            INSERT INTO [CorporateActionEntitlements] ([TenantId], [CorporateActionId], [AccountId], [Status])
            VALUES (@{p}_tenant, @action, @{p}_brokerage, 0);
            DECLARE @entitlement bigint = SCOPE_IDENTITY();

            """ + FundValuationLineRow(kind: 1, stored: "NULL", entitlement: "@entitlement")),
        ("FK_Instruments_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + "UPDATE [Instruments] SET [ManagedFundId] = @{p}_fund WHERE [Id] = @a_instrument;"),
        ("FK_UnitPricingSettings_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + UnitPricingSettingsRow(fund: "@{p}_fund")),
        ("FK_UnitRegisterLines_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnFundRow() + ManagedFundRow("{p}") + DealingInstructionRow() + UnitRegisterLineRow(fund: "@{p}_fund")),
        ("FK_UnitRegisterLines_Accounts_TenantId_AccountId", "Accounts",
            OwnFundRow() + DealingInstructionRow() + UnitRegisterLineRow(account: "@{p}_brokerage")),
        ("FK_UnitRegisterLines_DealingInstructions_TenantId_DealingInstructionId", "DealingInstructions",
            OwnFundRow() + ManagedFundRow("{p}")
            + DealingInstructionRow("@{p}_tenant", "@{p}_fund", "@{p}_brokerage", "@{p}_adviser") + UnitRegisterLineRow()),
        ("FK_UnitRegisterLines_Transactions_TenantId_TransactionId", "Transactions",
            OwnFundRow() + DealingInstructionRow() + UnitRegisterLineRow(transaction: "@{p}_buy")),
        ("FK_DealingInstructions_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + DealingInstructionRow(fund: "@{p}_fund")),
        ("FK_DealingInstructions_Accounts_TenantId_AccountId", "Accounts",
            OwnFundRow() + DealingInstructionRow(account: "@{p}_brokerage")),
        ("FK_DealingInstructions_Users_TenantId_EnteredByUserId", "Users",
            OwnFundRow() + DealingInstructionRow(enteredBy: "@{p}_adviser")),
        ("FK_DealingInstructions_Users_TenantId_CancelledByUserId", "Users", OwnFundRow() + DealingInstructionRow() + """
            UPDATE [DealingInstructions] SET [Status] = 2, [CancelledByUserId] = @{p}_adviser, [CancelledAt] = SYSDATETIMEOFFSET()
            WHERE [Id] = @instruction;
            """),
        ("FK_DealingInstructions_Transactions_TenantId_TransactionId", "Transactions",
            OwnFundRow() + DealingInstructionRow() + UnitRegisterLineRow() + Dealt("@{p}_buy", "NULL")),
        ("FK_DealingInstructions_DealingSettlements_TenantId_DealingSettlementId", "DealingSettlements",
            OwnFundRow() + ManagedFundRow("{p}") + DealingSettlementRow("@{p}_tenant", "@{p}_fund") + DealingInstructionRow() + UnitRegisterLineRow()
            + Dealt("@a_buy", "@dsettlement")),
        ("FK_DealingSettlements_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + DealingSettlementRow(fund: "@{p}_fund")),
        ("FK_DealingSettlements_ClientMoneyAccounts_TenantId_ClientMoneyAccountId", "ClientMoneyAccounts",
            OwnFundRow() + ClientMoney("@{p}_tenant", "pcma", "NZD") + DealingSettlementRow(clientMoney: "@pcma")),
        ("FK_DealingSettlements_ClientMoneyAccounts_TenantId_FundBankAccountId", "ClientMoneyAccounts",
            OwnFundRow() + ClientMoney("@{p}_tenant", "pcma", "NZD") + DealingSettlementRow(fundBank: "@pcma")),
        ("FK_TransactionUnitDealingDetails_Transactions_TenantId_TransactionId", "Transactions",
            OwnFundRow() + UnitDealingDetailRow("@{p}_buy", "@own_fund")),
        ("FK_TransactionUnitDealingDetails_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + UnitDealingDetailRow("@a_buy", "@{p}_fund")),
        ("FK_FundValuationLines_DealingSettlements_TenantId_DealingSettlementId", "DealingSettlements",
            OwnUnitRows() + ManagedFundRow("{p}") + DealingSettlementRow("@{p}_tenant", "@{p}_fund") + """
            INSERT INTO [FundValuationLines]
                ([TenantId], [FundValuationId], [Kind], [AccountId], [DealingSettlementId], [Currency], [Amount], [Status], [Value])
            VALUES (@a_tenant, @own_fvaluation, 2, @a_brokerage, @dsettlement, 'NZD', 5, 0, 5);
            """),
        ("FK_OutgoingPayments_DealingSettlements_TenantId_DealingSettlementId", "DealingSettlements",
            ClientMoney("@a_tenant", "cma") + ManagedFundRow("{p}") + DealingSettlementRow("@{p}_tenant", "@{p}_fund") + """
            INSERT INTO [OutgoingPayments]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [Kind], [InstructionPublicId], [DealingSettlementId], [Amount], [Currency], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', 3, NEWID(), @dsettlement, 5, 'NZD', 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_BankStatementLines_DealingSettlements_TenantId_DealingSettlementId", "DealingSettlements",
            ClientMoney("@a_tenant", "cma") + ManagedFundRow("{p}") + DealingSettlementRow("@{p}_tenant", "@{p}_fund") + """
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchMethod], [MatchedAt], [DealingSettlementId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-25', 1, 5, 'NZD',
                    SYSDATETIMEOFFSET(), 1, 9, SYSDATETIMEOFFSET(), @dsettlement, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_UnitPrices_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnUnitRows() + ManagedFundRow("{p}") + UnitPriceRow(fund: "@{p}_fund")),
        ("FK_UnitPrices_FundValuations_TenantId_FundValuationId", "FundValuations",
            OwnUnitRows() + ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundValuationRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun")
            + UnitPriceRow(valuation: "@fvaluation")),
        ("FK_UnitPrices_UnitPricingSettings_TenantId_UnitPricingSettingsId", "UnitPricingSettings",
            OwnUnitRows() + ManagedFundRow("{p}") + UnitPricingSettingsRow("@{p}_tenant", "@{p}_fund") + UnitPriceRow(settings: "@usettings")),
        ("FK_UnitPrices_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            OwnUnitRows() + ValuationRunRow("{p}") + UnitPriceRow(run: "@{p}_vrun")),
        ("FK_UnitPrices_Users_TenantId_StatedByUserId", "Users", OwnUnitRows() + UnitPriceRow() + """
            UPDATE [UnitPrices] SET [StatedNetAssetValue] = 1, [StatedPrice] = 1, [StatedReason] = N'Note', [StatedByUserId] = @{p}_adviser,
                [StatedAt] = SYSDATETIMEOFFSET()
            WHERE [ManagedFundId] = @own_fund;
            """),
        ("FK_UnitPrices_Users_TenantId_DecidedByUserId", "Users", OwnUnitRows() + UnitPriceRow() + """
            UPDATE [UnitPrices] SET [Status] = 2, [DecisionKind] = 2, [DecisionReason] = N'Note', [DecidedByUserId] = @{p}_adviser,
                [DecidedAt] = SYSDATETIMEOFFSET()
            WHERE [ManagedFundId] = @own_fund;
            """),
        ("FK_ManagementFeeRates_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + ManagementFeeRateRow(fund: "@{p}_fund")),
        ("FK_FundExpenses_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + FundExpenseRow(fund: "@{p}_fund")),
        ("FK_FundExpenses_Users_TenantId_EnteredByUserId", "Users", OwnFundRow() + FundExpenseRow(enteredBy: "@{p}_adviser")),
        ("FK_FundExpenses_Users_TenantId_ApprovedByUserId", "Users", OwnFundRow() + FundExpenseRow() + """
            UPDATE [FundExpenses] SET [Status] = 1, [ApprovedByUserId] = @{p}_customer, [ApprovedAt] = SYSDATETIMEOFFSET() WHERE [Id] = @fexpense;
            """),
        ("FK_FundExpenses_Users_TenantId_StoppedByUserId", "Users", OwnFundRow() + FundExpenseRow() + """
            UPDATE [FundExpenses]
            SET [Status] = 1, [ApprovedByUserId] = @a_customer, [ApprovedAt] = SYSDATETIMEOFFSET(), [LastDay] = '2027-03-05',
                [StoppedByUserId] = @{p}_adviser, [StoppedAt] = SYSDATETIMEOFFSET(), [StopReason] = N'Ended'
            WHERE [Id] = @fexpense;
            """),
        ("FK_FundChargeAccruals_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnUnitRows() + ManagedFundRow("{p}") + ManagementFeeRateRow() + FundChargeAccrualRow(fund: "@{p}_fund")),
        ("FK_FundChargeAccruals_FundValuations_TenantId_FundValuationId", "FundValuations",
            OwnUnitRows() + ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundValuationRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun")
            + ManagementFeeRateRow() + FundChargeAccrualRow(valuation: "@fvaluation")),
        ("FK_FundChargeAccruals_ManagementFeeRates_TenantId_ManagementFeeRateId", "ManagementFeeRates",
            OwnUnitRows() + ManagedFundRow("{p}") + ManagementFeeRateRow("@{p}_tenant", "@{p}_fund") + FundChargeAccrualRow()),
        ("FK_FundChargeAccruals_FundExpenses_TenantId_FundExpenseId", "FundExpenses",
            OwnUnitRows() + ManagedFundRow("{p}") + FundExpenseRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser")
            + FundChargeAccrualRow(source: "1, @fexpense, NULL, NULL, NULL")),
        ("FK_FundChargePayments_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnUnitRows() + ManagedFundRow("{p}") + FundChargePaymentRow(fund: "@{p}_fund")),
        ("FK_FundChargePayments_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            OwnFundRow() + ValuationRunRow("{p}") + FundChargePaymentRow(run: "@{p}_vrun")),
        ("FK_FundChargePayments_FundExpenses_TenantId_FundExpenseId", "FundExpenses",
            OwnUnitRows() + ManagedFundRow("{p}") + FundExpenseRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + FundChargePaymentRow()
            + AsAnExpense("@a_adviser")),
        ("FK_FundChargePayments_Users_TenantId_RequestedByUserId", "Users",
            OwnUnitRows() + FundExpenseRow() + FundChargePaymentRow() + AsAnExpense("@{p}_adviser")),
        ("FK_FundChargePayments_ClientMoneyAccounts_TenantId_FundBankAccountId", "ClientMoneyAccounts",
            OwnUnitRows() + ClientMoney("@{p}_tenant", "pcma", "NZD") + FundChargePaymentRow(fundBank: "@pcma")),
        ("FK_FundChargePayments_FirmBankAccounts_TenantId_FirmBankAccountId", "FirmBankAccounts",
            OwnUnitRows() + FirmBankAccountRow("@{p}_tenant") + FundChargePaymentRow(firmBank: "@firmbank")),
        ("FK_FundChargePayments_Transactions_TenantId_FeeTransactionId", "Transactions",
            OwnUnitRows() + ClientMoney("@a_tenant", "cma", "NZD") + FirmBankAccountRow() + FundChargePaymentRow(fundBank: "@cma", firmBank: "@firmbank") + """
            UPDATE [FundChargePayments] SET [Status] = 3, [Failure] = NULL, [PaidAt] = SYSDATETIMEOFFSET(), [FeeTransactionId] = @{p}_buy WHERE [Id] = @fcpayment;
            """),
        ("FK_FundValuationLines_FundExpenses_TenantId_FundExpenseId", "FundExpenses",
            OwnUnitRows() + ManagedFundRow("{p}") + FundExpenseRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + """
            INSERT INTO [FundValuationLines] ([TenantId], [FundValuationId], [Kind], [FundExpenseId], [Currency], [Amount], [Status], [Value])
            VALUES (@a_tenant, @own_fvaluation, 5, @fexpense, 'NZD', 5, 0, 5);
            """),
        ("FK_TransactionFeeDetails_FundChargePayments_TenantId_FundChargePaymentId", "FundChargePayments",
            OtherFundChargePaymentRows() + """
            INSERT INTO [TransactionFeeDetails]
                ([CashLegId], [TenantId], [TransactionId], [Kind], [FundChargePaymentId], [BasisAmount], [FeeAmount], [Currency])
            VALUES (@a_feeleg, @a_tenant, @a_buy, 2, @fcpayment, 1000, 5, 'NZD');
            """),
        ("FK_OutgoingPayments_FundChargePayments_TenantId_FundChargePaymentId", "FundChargePayments",
            ClientMoney("@a_tenant", "cma") + OtherFundChargePaymentRows() + """
            INSERT INTO [OutgoingPayments]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [Kind], [InstructionPublicId], [FundChargePaymentId], [Amount], [Currency], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', 4, NEWID(), @fcpayment, 5, 'NZD', 0, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_PricingErrors_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + PricingErrorRow(fund: "@{p}_fund")),
        ("FK_PricingErrors_Users_TenantId_EnteredByUserId", "Users", OwnFundRow() + PricingErrorRow(enteredBy: "@{p}_adviser")),
        ("FK_PricingErrors_Users_TenantId_ProposedByUserId", "Users", OwnFundRow() + PricingErrorRow() + ProposedAndApproved("@{p}_adviser", "@a_customer")),
        ("FK_PricingErrors_Users_TenantId_ApprovedByUserId", "Users", OwnFundRow() + PricingErrorRow() + ProposedAndApproved("@a_adviser", "@{p}_customer")),
        ("FK_PricingErrors_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            OwnFundRow() + ValuationRunRow("{p}") + PricingErrorRow() + ProposedAndApproved("@a_adviser", "@a_customer") + """
            UPDATE [PricingErrors] SET [Status] = 3, [AppliedDay] = '2027-06-21', [AppliedAt] = SYSDATETIMEOFFSET(), [ValuationRunId] = @{p}_vrun WHERE [Id] = @perror;
            """),
        ("FK_PricingErrors_Transactions_TenantId_FirmPaymentTransactionId", "Transactions",
            OwnUnitRows() + PricingErrorRow() + ProposedAndApproved("@a_adviser", "@a_customer") + """
            UPDATE [PricingErrors]
            SET [Status] = 3, [AppliedDay] = '2027-06-21', [AppliedAt] = SYSDATETIMEOFFSET(), [ValuationRunId] = @own_vrun, [FirmPaymentAmount] = 5,
                [FirmPaymentStatus] = 2, [FirmPaymentReceivedAt] = SYSDATETIMEOFFSET(), [FirmPaymentTransactionId] = @{p}_buy
            WHERE [Id] = @perror;
            """),
        ("FK_PricingErrorDays_PricingErrors_TenantId_PricingErrorId", "PricingErrors",
            OwnUnitRows() + ManagedFundRow("{p}") + UnitPriceRow() + ThePrice() + PricingErrorRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + PricingErrorDayRow()),
        ("FK_PricingErrorDays_UnitPrices_TenantId_UnitPriceId", "UnitPrices", OwnUnitRows() + PricingErrorRow() + OtherUnitPriceRows() + PricingErrorDayRow()),
        ("FK_PricingErrorCompensationLines_PricingErrors_TenantId_PricingErrorId", "PricingErrors",
            ManagedFundRow("{p}") + PricingErrorRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + CompensationLineRow()),
        ("FK_PricingErrorCompensationLines_Accounts_TenantId_AccountId", "Accounts",
            OwnFundRow() + PricingErrorRow() + CompensationLineRow(account: "@{p}_brokerage")),
        ("FK_PricingErrorCompensationLines_Transactions_TenantId_TransactionId", "Transactions",
            OwnFundRow() + PricingErrorRow() + CompensationLineRow() + Remedied("1, [TransactionId] = @{p}_buy")),
        ("FK_PricingErrorCompensationLines_DealingSettlements_TenantId_DealingSettlementId", "DealingSettlements",
            OwnFundRow() + ManagedFundRow("{p}") + DealingSettlementRow("@{p}_tenant", "@{p}_fund") + PricingErrorRow() + CompensationLineRow()
            + Remedied("1, [TransactionId] = @a_buy, [DealingSettlementId] = @dsettlement")),
        ("FK_PricingErrorCompensationLines_Users_TenantId_PaidOutsideByUserId", "Users",
            OwnFundRow() + PricingErrorRow() + CompensationLineRow()
            + Remedied("2, [PaidOutsideOn] = '2027-06-25', [PaidOutsideNote] = N'Paid', [PaidOutsideAt] = SYSDATETIMEOFFSET(), [PaidOutsideByUserId] = @{p}_adviser")),
        ("FK_PricingErrorDeals_PricingErrors_TenantId_PricingErrorId", "PricingErrors",
            OwnDealOfAnErrorRows() + ManagedFundRow("{p}") + OtherPricingErrorRow() + PricingErrorDealRow(error: "@perror")),
        ("FK_PricingErrorDeals_PricingErrorDays_TenantId_PricingErrorDayId", "PricingErrorDays",
            OwnDealOfAnErrorRows() + OtherUnitPriceRows() + OtherPricingErrorRow() + PricingErrorDayRow("@{p}_tenant") + PricingErrorDealRow(day: "@pday")),
        ("FK_PricingErrorDeals_DealingInstructions_TenantId_DealingInstructionId", "DealingInstructions",
            OwnDealOfAnErrorRows() + ManagedFundRow("{p}") + DealingInstructionRow("@{p}_tenant", "@{p}_fund", "@{p}_brokerage", "@{p}_adviser")
            + PricingErrorDealRow(instruction: "@instruction")),
        ("FK_PricingErrorDeals_PricingErrorCompensationLines_TenantId_CompensationLineId", "PricingErrorCompensationLines",
            OwnDealOfAnErrorRows() + ManagedFundRow("{p}") + OtherPricingErrorRow() + CompensationLineRow("@{p}_tenant", "@{p}_brokerage")
            + PricingErrorDealRow(line: "@pline")),
        ("FK_UnitRegisterLines_PricingErrorCompensationLines_TenantId_PricingErrorCompensationLineId", "PricingErrorCompensationLines",
            OwnFundRow() + ManagedFundRow("{p}") + OtherPricingErrorRow() + CompensationLineRow("@{p}_tenant", "@{p}_brokerage") + """
            INSERT INTO [UnitRegisterLines]
                ([PublicId], [TenantId], [ManagedFundId], [AccountId], [EffectiveDate], [Kind], [Units], [RecordedAt], [Reason], [PricingErrorCompensationLineId], [TransactionId])
            VALUES (NEWID(), @a_tenant, @own_fund, @a_brokerage, '2027-06-21', 0, 10, SYSDATETIMEOFFSET(), 2, @pline, @a_buy);
            """),
        ("FK_FundValuationLines_PricingErrors_TenantId_PricingErrorId", "PricingErrors",
            OwnUnitRows() + ManagedFundRow("{p}") + OtherPricingErrorRow() + """
            INSERT INTO [FundValuationLines] ([TenantId], [FundValuationId], [Kind], [AccountId], [PricingErrorId], [Currency], [Amount], [Status], [Value])
            VALUES (@a_tenant, @own_fvaluation, 6, @a_brokerage, @perror, 'NZD', 5, 0, 5);
            """),
        ("FK_BankStatementLines_PricingErrors_TenantId_PricingErrorId", "PricingErrors",
            ClientMoney("@a_tenant", "cma") + ManagedFundRow("{p}") + OtherPricingErrorRow() + """
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchMethod], [MatchedAt], [PricingErrorId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-25', 0, 5, 'NZD',
                    SYSDATETIMEOFFSET(), 1, 11, SYSDATETIMEOFFSET(), @perror, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_BankStatementLines_FundChargePayments_TenantId_FundChargePaymentId", "FundChargePayments",
            ClientMoney("@a_tenant", "cma") + OtherFundChargePaymentRows() + """
            INSERT INTO [BankStatementLines]
                ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
                 [ReceivedAt], [Status], [MatchMethod], [MatchedAt], [MatchedAccountId], [MatchedTransactionId], [FundChargePaymentId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, @cma, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-25', 1, 5, 'NZD',
                    SYSDATETIMEOFFSET(), 1, 10, SYSDATETIMEOFFSET(), @a_brokerage, @a_buy, @fcpayment, SYSDATETIMEOFFSET(), N'test');
            """),
        ("FK_FundTaxSettings_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ManagedFundRow("{p}") + FundTaxSettingsRow(fund: "@{p}_fund")),
        ("FK_FundTaxSettings_Users_TenantId_StatedByUserId", "Users", OwnFundRow() + FundTaxSettingsRow(statedBy: "@{p}_adviser")),
        ("FK_FundIncomes_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnUnitRows() + ManagedFundRow("{p}") + FundIncomeRow(fund: "@{p}_fund")),
        ("FK_FundIncomes_FundValuations_TenantId_FundValuationId", "FundValuations",
            OwnUnitRows() + OtherFundValuationRows() + FundIncomeRow(valuation: "@fvaluation")),
        ("FK_FundIncomes_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            OwnUnitRows() + ValuationRunRow("{p}") + FundIncomeRow(run: "@{p}_vrun")),
        ("FK_FundIncomeLines_FundIncomes_TenantId_FundIncomeId", "FundIncomes",
            OtherFundValuationRows() + FundIncomeRow("@{p}_tenant", "@{p}_fund", "@fvaluation", "@{p}_vrun") + FundIncomeLineRow()),
        ("FK_FundIncomeLines_Accounts_TenantId_AccountId", "Accounts",
            OwnUnitRows() + FundIncomeRow() + FundIncomeLineRow(account: "@{p}_brokerage")),
        ("FK_FundIncomeLines_Transactions_TenantId_TransactionId", "Transactions",
            OwnUnitRows() + FundIncomeRow() + FundIncomeLineRow("[TransactionId]", "@{p}_buy")),
        ("FK_FundIncomeLines_Instruments_TenantId_InstrumentId", "Instruments",
            OwnUnitRows() + FundIncomeRow() + FundIncomeLineRow(
                "[TransactionId], [InstrumentId], [Treatment], [Reason]", "@a_buy, @{p}_instrument, 4, 0", kind: 3, status: 2)),
        ("FK_FundIncomeLines_StoredValuationLines_TenantId_StoredValuationLineId", "StoredValuationLines",
            OwnUnitRows() + FundIncomeRow() + ValuationRunRow("{p}") + StoredValuationRow("@{p}_tenant", "@{p}_brokerage", "@{p}_vrun")
            + StoredValuationLineRow("@{p}_instrument").Replace("(@a_tenant", "(@{p}_tenant", StringComparison.Ordinal)
            + "DECLARE @svline bigint = SCOPE_IDENTITY();\n"
            + FundIncomeLineRow("[StoredValuationLineId], [InstrumentId], [Treatment], [Quantity]", "@svline, @a_instrument, 4, 1", kind: 0)),
        ("FK_FundIncomeLines_CorporateActionEntitlements_TenantId_CorporateActionEntitlementId", "CorporateActionEntitlements",
            OwnUnitRows() + FundIncomeRow() + """
            INSERT INTO [CorporateActions] ([PublicId], [TenantId], [InstrumentId], [Kind], [RatioNew], [RatioHeld], [ExDate], [Origin], [Status], [EffectiveAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{p}_tenant, @{p}_instrument, 0, 2, 1, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @action int = SCOPE_IDENTITY();
            INSERT INTO [CorporateActionEntitlements] ([TenantId], [CorporateActionId], [AccountId], [Status])
            VALUES (@{p}_tenant, @action, @{p}_brokerage, 0);
            DECLARE @entitlement bigint = SCOPE_IDENTITY();

            """ + FundIncomeLineRow("[CorporateActionEntitlementId], [InstrumentId], [Treatment], [ExDay]", "@entitlement, @a_instrument, 4, '2026-11-24'", kind: 1)),
        ("FK_FundIncomeLines_FundChargeAccruals_TenantId_FundChargeAccrualId", "FundChargeAccruals",
            OwnUnitRows() + FundIncomeRow() + OtherFundValuationRows() + ManagementFeeRateRow("@{p}_tenant", "@{p}_fund")
            + FundChargeAccrualRow("@{p}_fund", "@fvaluation").Replace("(@a_tenant", "(@{p}_tenant", StringComparison.Ordinal)
            + "DECLARE @accrual bigint = SCOPE_IDENTITY();\n" + FundIncomeLineRow("[FundChargeAccrualId]", "@accrual", account: "NULL", kind: 4, status: 1)),
        ("FK_CustomerInvestorRateNotices_Users_TenantId_UserId", "Users", InvestorRateNoticeRow(customer: "@{p}_customer")),
        ("FK_CustomerInvestorRateNotices_Users_TenantId_RecordedByUserId", "Users", InvestorRateNoticeRow(recordedBy: "@{p}_adviser")),
        ("FK_FundAttributions_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnUnitRows() + FundIncomeRow() + ManagedFundRow("{p}") + FundAttributionRow(fund: "@{p}_fund")),
        ("FK_FundAttributions_FundIncomes_TenantId_FundIncomeId", "FundIncomes",
            OwnUnitRows() + OtherFundValuationRows() + FundIncomeRow("@{p}_tenant", "@{p}_fund", "@fvaluation", "@{p}_vrun") + FundAttributionRow()),
        ("FK_FundAttributions_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            OwnUnitRows() + FundIncomeRow() + ValuationRunRow("{p}") + FundAttributionRow(run: "@{p}_vrun")),
        ("FK_FundAttributionLines_FundAttributions_TenantId_FundAttributionId", "FundAttributions",
            OtherFundValuationRows() + FundIncomeRow("@{p}_tenant", "@{p}_fund", "@fvaluation", "@{p}_vrun")
            + FundAttributionRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun") + FundAttributionLineRow()),
        ("FK_FundAttributionLines_Accounts_TenantId_AccountId", "Accounts",
            OwnUnitRows() + FundIncomeRow() + FundAttributionRow() + FundAttributionLineRow("@{p}_brokerage")),
        ("FK_FundTaxQuarters_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnUnitRows() + ManagedFundRow("{p}") + FundTaxQuarterRow(fund: "@{p}_fund")),
        ("FK_FundTaxQuarters_ValuationRuns_TenantId_WorkedOutRunId", "ValuationRuns",
            OwnUnitRows() + ValuationRunRow("{p}") + FundTaxQuarterRow(run: "@{p}_vrun")),
        ("FK_FundTaxQuarters_ValuationRuns_TenantId_AppliedRunId", "ValuationRuns",
            OwnUnitRows() + ValuationRunRow("{p}") + FundTaxQuarterRow() + AppliedQuarter("@{p}_vrun")),
        ("FK_FundTaxQuarters_Users_TenantId_ReleasedByUserId", "Users", OwnUnitRows() + FundTaxQuarterRow() + """
            UPDATE [FundTaxQuarters]
            SET [Complete] = 0, [ReleaseReason] = N'Note', [ReleasedByUserId] = @{p}_adviser, [ReleasedAt] = SYSDATETIMEOFFSET() WHERE [Id] = @tquarter;
            """),
        ("FK_FundTaxPayments_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            ClientMoney("@a_tenant", "cma") + StatementLineRow() + ManagedFundRow("{p}") + FundTaxPaymentRow(fund: "@{p}_fund")),
        ("FK_FundTaxPayments_BankStatementLines_TenantId_StatementLineId", "BankStatementLines",
            OwnFundRow() + ClientMoney("@{p}_tenant", "cma") + StatementLineRow("@{p}_tenant") + FundTaxPaymentRow()),
        ("FK_FundTaxPayments_Transactions_TenantId_TransactionId", "Transactions",
            OwnFundRow() + ClientMoney("@a_tenant", "cma") + StatementLineRow() + FundTaxPaymentRow(transaction: "@{p}_buy")),
        ("FK_FundTaxPayments_Users_TenantId_RecordedByUserId", "Users",
            OwnFundRow() + ClientMoney("@a_tenant", "cma") + StatementLineRow() + FundTaxPaymentRow(recordedBy: "@{p}_adviser")),
        ("FK_FundTaxPaymentParts_FundTaxPayments_TenantId_FundTaxPaymentId", "FundTaxPayments",
            OwnUnitRows() + FundTaxQuarterRow() + OtherFundTaxPaymentRows() + FundTaxPaymentPartRow()),
        ("FK_FundTaxPaymentParts_FundTaxQuarters_TenantId_FundTaxQuarterId", "FundTaxQuarters",
            OwnFundRow() + ClientMoney("@a_tenant", "cma") + StatementLineRow() + FundTaxPaymentRow() + OtherFundTaxLineRows() + FundTaxPaymentPartRow()),
        ("FK_FundTaxLines_FundTaxQuarters_TenantId_FundTaxQuarterId", "FundTaxQuarters",
            OtherFundValuationRows() + FundTaxQuarterRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun") + FundTaxLineRow()),
        ("FK_FundTaxLines_Accounts_TenantId_AccountId", "Accounts",
            OwnUnitRows() + FundTaxQuarterRow() + FundTaxLineRow(account: "@{p}_brokerage")),
        ("FK_FundTaxLines_Users_TenantId_CustomerUserId", "Users",
            OwnUnitRows() + FundTaxQuarterRow() + FundTaxLineRow(customer: "@{p}_customer")),
        ("FK_FundTaxLines_CustomerInvestorRateNotices_TenantId_InvestorRateNoticeId", "CustomerInvestorRateNotices",
            OwnUnitRows() + FundTaxQuarterRow() + InvestorRateNoticeRow("@{p}_tenant", "@{p}_customer", "@{p}_adviser") + FundTaxLineRow(rate: "0, @rnotice")),
        ("FK_FundTaxLines_Transactions_TenantId_TransactionId", "Transactions", OwnUnitRows() + FundTaxQuarterRow() + FundTaxLineRow() + """
            UPDATE [FundTaxLines]
            SET [Outcome] = 0, [AppliedRatePercent] = 28, [Price] = 1, [HeldBefore] = 10, [Units] = 1, [Amount] = 1, [TransactionId] = @{p}_buy,
                [AppliedAt] = SYSDATETIMEOFFSET()
            WHERE [Id] = @tline;
            """),
        ("FK_UnitRegisterLines_FundTaxLines_TenantId_FundTaxLineId", "FundTaxLines", OwnUnitRows() + OtherFundTaxLineRows() + """
            INSERT INTO [UnitRegisterLines]
                ([PublicId], [TenantId], [ManagedFundId], [AccountId], [EffectiveDate], [Kind], [Units], [RecordedAt], [Reason], [FundTaxLineId], [TransactionId])
            VALUES (NEWID(), @a_tenant, @own_fund, @a_brokerage, '2028-01-03', 1, 10, SYSDATETIMEOFFSET(), 3, @tline, @a_buy);
            """),
        ("FK_FundValuationLines_FundTaxQuarters_TenantId_FundTaxQuarterId", "FundTaxQuarters", OwnUnitRows() + OtherFundTaxLineRows() + """
            INSERT INTO [FundValuationLines] ([TenantId], [FundValuationId], [Kind], [AccountId], [FundTaxQuarterId], [Currency], [Amount], [Status], [Value])
            VALUES (@a_tenant, @own_fvaluation, 8, @a_brokerage, @tquarter, 'NZD', 5, 0, 5);
            """),
        ("FK_BankStatementLines_FundTaxPayments_TenantId_FundTaxPaymentId", "FundTaxPayments",
            OtherFundTaxPaymentRows() + ClientMoney("@a_tenant", "own_cma", "NZD") + StatementLineRow(bank: "@own_cma", variable: "own_sline") + """
            UPDATE [BankStatementLines]
            SET [Status] = 1, [MatchMethod] = 12, [MatchedAt] = SYSDATETIMEOFFSET(), [MatchedAccountId] = @a_brokerage, [MatchedTransactionId] = @a_buy,
                [FundTaxPaymentId] = @tpayment
            WHERE [Id] = @own_sline;
            """),
        ("FK_PricingErrorDeals_FundTaxLines_TenantId_FundTaxLineId", "FundTaxLines",
            OwnDealOfAnErrorRows() + OtherFundTaxLineRows() + """
            INSERT INTO [PricingErrorDeals]
                ([TenantId], [PricingErrorId], [PricingErrorDayId], [Kind], [FundTaxLineId], [CompensationLineId], [HeldBefore], [Units], [Amount],
                 [CorrectUnits], [CorrectAmount], [UnitsShort], [CashShort], [LossUnits], [Loss])
            VALUES (@a_tenant, @own_perror, @own_pday, 1, @tline, @own_pline, 0, 10, 11.06, 15, 11.06, 5, 0, 5, 5.5);
            """),
        ("FK_InlandRevenueFiles_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnFundRow() + ManagedFundRow("{p}") + InlandRevenueFileRow(fund: "@{p}_fund")),
        ("FK_InlandRevenueFiles_FundTaxQuarters_TenantId_FundTaxQuarterId", "FundTaxQuarters",
            OwnFundRow() + OtherFundTaxLineRows() + InlandRevenueFileRow(quarter: "0, @tquarter")),
        ("FK_InlandRevenueFiles_Users_TenantId_MadeByUserId", "Users", OwnFundRow() + InlandRevenueFileRow(madeBy: "@{p}_adviser")),
        ("FK_FundUpdateSettings_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnFundRow() + ManagedFundRow("{p}") + FundUpdateSettingsRow(fund: "@{p}_fund")),
        ("FK_FundUpdateSettings_Users_TenantId_UpdatedByUserId", "Users", OwnFundRow() + FundUpdateSettingsRow(by: "@{p}_adviser")),
        ("FK_FundKeyPersonnel_FundUpdateSettings_TenantId_FundUpdateSettingsId", "FundUpdateSettings",
            ManagedFundRow("{p}") + FundUpdateSettingsRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + """
            INSERT INTO [FundKeyPersonnel] ([TenantId], [FundUpdateSettingsId], [Position], [Name], [Title], [PositionSince])
            VALUES (@a_tenant, @fusettings, 1, N'Rua Example', N'Officer', '2026-10-01');
            """),
        ("FK_FundTargetInvestmentMixes_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnFundRow() + ManagedFundRow("{p}") + FundTargetInvestmentMixRow(fund: "@{p}_fund")),
        ("FK_FundTargetInvestmentMixes_Users_TenantId_CreatedByUserId", "Users", OwnFundRow() + FundTargetInvestmentMixRow(by: "@{p}_adviser")),
        ("FK_FundTargetInvestmentMixRows_FundTargetInvestmentMixes_TenantId_FundTargetInvestmentMixId", "FundTargetInvestmentMixes",
            ManagedFundRow("{p}") + FundTargetInvestmentMixRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + """
            INSERT INTO [FundTargetInvestmentMixRows] ([TenantId], [FundTargetInvestmentMixId], [Category], [PercentValue])
            VALUES (@a_tenant, @tmix, 1, 100);
            """),
        ("FK_FundUpdateReleases_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnFundRow() + ManagedFundRow("{p}") + ReportExecutionRow() + FundUpdateReleaseRow(fund: "@{p}_fund")),
        ("FK_FundUpdateReleases_ReportExecutions_TenantId_ReportExecutionId", "ReportExecutions",
            OwnFundRow() + ReportExecutionRow("@{p}_tenant") + FundUpdateReleaseRow()),
        ("FK_FundUpdateReleases_Users_TenantId_ReleasedByUserId", "Users",
            OwnFundRow() + ReportExecutionRow() + FundUpdateReleaseRow(by: "@{p}_adviser")),
        ("FK_FundUpdateReleases_Users_TenantId_WithdrawnByUserId", "Users",
            OwnFundRow() + ReportExecutionRow() + FundUpdateReleaseRow(withdrawal: "N'Wrong', @{p}_adviser, N'Adviser', SYSDATETIMEOFFSET()")),
        ("FK_FundLimitChecks_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnUnitRows() + ManagedFundRow("{p}") + FundLimitCheckRow(fund: "@{p}_fund")),
        ("FK_FundLimitChecks_FundTargetInvestmentMixes_TenantId_FundTargetInvestmentMixId", "FundTargetInvestmentMixes",
            OwnUnitRows() + ManagedFundRow("{p}") + FundTargetInvestmentMixRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + FundLimitCheckRow(mix: "@tmix")),
        ("FK_FundLimitChecks_ValuationRuns_TenantId_ValuationRunId", "ValuationRuns",
            OwnUnitRows() + ValuationRunRow("{p}") + FundLimitCheckRow(run: "@{p}_vrun")),
        ("FK_FundLimitCheckLines_FundLimitChecks_TenantId_FundLimitCheckId", "FundLimitChecks",
            ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundLimitCheckRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun") + FundLimitCheckLineRow()),
        ("FK_FundLimitCheckLines_FundLimitBreaches_TenantId_FundLimitBreachId", "FundLimitBreaches",
            OwnUnitRows() + FundLimitCheckRow() + ManagedFundRow("{p}") + FundLimitBreachRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser")
            + FundLimitCheckLineRow("@lbreach")),
        ("FK_FundLimitBreaches_ManagedFunds_TenantId_ManagedFundId", "ManagedFunds",
            OwnFundRow() + ManagedFundRow("{p}") + FundLimitBreachRow(fund: "@{p}_fund")),
        ("FK_FundLimitBreaches_Users_TenantId_RecordedByUserId", "Users", OwnFundRow() + FundLimitBreachRow(by: "@{p}_adviser")),
        ("FK_FundLimitBreaches_Users_TenantId_WithdrawnByUserId", "Users", OwnFundRow() + FundLimitBreachRow() + """
            UPDATE [FundLimitBreaches] SET [Status] = 2, [WithdrawnReason] = N'Wrong', [WithdrawnByUserId] = @{p}_adviser, [WithdrawnByName] = N'Adviser',
                [WithdrawnAt] = SYSDATETIMEOFFSET() WHERE [Id] = @lbreach;
            """),
        ("FK_FundLimitBreachAssessments_FundLimitBreaches_TenantId_FundLimitBreachId", "FundLimitBreaches",
            ManagedFundRow("{p}") + FundLimitBreachRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser") + FundLimitBreachAssessmentRow()),
        ("FK_FundLimitBreachAssessments_Users_TenantId_AssessedByUserId", "Users",
            OwnFundRow() + FundLimitBreachRow() + FundLimitBreachAssessmentRow("@{p}_adviser")),
        ("FK_FundTaxSettings_Users_TenantId_LastDayStatedByUserId", "Users", OwnFundRow() + FundTaxSettingsRow() + """
            UPDATE [FundTaxSettings] SET [MultiRatePieTo] = '2028-12-31', [LastDayStatedByUserId] = @{p}_adviser, [LastDayStatedByName] = N'Adviser',
                [LastDayStatedAt] = SYSDATETIMEOFFSET() WHERE [ManagedFundId] = @own_fund;
            """)
    ];

    /// <summary>A fund limit check with no line in <c>@lcheck</c> (script 0114).</summary>
    private static string FundLimitCheckRow(
        string tenant = "@a_tenant", string fund = "@own_fund", string run = "@own_vrun", string mix = "NULL") => $"""
        INSERT INTO [FundLimitChecks]
            ([TenantId], [ManagedFundId], [CheckDate], [UnitsOnIssue], [InvestorCount], [InvestorsAtFivePercent], [FundTargetInvestmentMixId], [Complete],
             [ValuationRunId], [CreatedAt])
        VALUES ({tenant}, {fund}, '2028-05-08', 0, 0, 0, {mix}, 1, {run}, SYSDATETIMEOFFSET());
        DECLARE @lcheck bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A line of tenant <c>a</c> on <c>@lcheck</c> that is outside (script 0114).</summary>
    private static string FundLimitCheckLineRow(string breach = "NULL") => $"""
        INSERT INTO [FundLimitCheckLines] ([TenantId], [FundLimitCheckId], [Kind], [Measured], [MinValue], [Status], [FundLimitBreachId])
        VALUES (@a_tenant, @lcheck, 1, 5, 20, 1, {breach});

        """;

    /// <summary>A recorded limit breach in <c>@lbreach</c> (script 0114).</summary>
    private static string FundLimitBreachRow(string tenant = "@a_tenant", string fund = "@own_fund", string by = "@a_adviser") => $"""
        INSERT INTO [FundLimitBreaches]
            ([PublicId], [TenantId], [ManagedFundId], [Source], [LimitGroup], [Title], [Description], [Status], [FirstDay], [FoundAt], [RecordedByUserId],
             [RecordedByName])
        VALUES (NEWID(), {tenant}, {fund}, 1, 1, N'Shareholding', N'Above 20%', 0, '2028-05-02', SYSDATETIMEOFFSET(), {by}, N'Adviser');
        DECLARE @lbreach int = SCOPE_IDENTITY();

        """;

    /// <summary>An assessment of tenant <c>a</c> of <c>@lbreach</c> (script 0114).</summary>
    private static string FundLimitBreachAssessmentRow(string by = "@a_adviser") => $"""
        INSERT INTO [FundLimitBreachAssessments]
            ([PublicId], [TenantId], [FundLimitBreachId], [Outcome], [AwareOn], [Cause], [Reason], [AssessedByUserId], [AssessedByName], [AssessedAt])
        VALUES (NEWID(), @a_tenant, @lbreach, 2, '2028-05-10', N'Cause', N'Reason', {by}, N'Adviser', SYSDATETIMEOFFSET());

        """;

    /// <summary>The settings of a fund update in <c>@fusettings</c> (script 0113).</summary>
    private static string FundUpdateSettingsRow(string tenant = "@a_tenant", string fund = "@own_fund", string by = "@a_adviser") => $"""
        INSERT INTO [FundUpdateSettings] ([TenantId], [ManagedFundId], [PreparedUnderActStated], [UpdatedByUserId], [UpdatedByName], [UpdatedAt])
        VALUES ({tenant}, {fund}, 0, {by}, N'Adviser', SYSDATETIMEOFFSET());
        DECLARE @fusettings int = SCOPE_IDENTITY();

        """;

    /// <summary>A first target investment mix with no row in <c>@tmix</c> (script 0113).</summary>
    private static string FundTargetInvestmentMixRow(string tenant = "@a_tenant", string fund = "@own_fund", string by = "@a_adviser") => $"""
        INSERT INTO [FundTargetInvestmentMixes] ([PublicId], [TenantId], [ManagedFundId], [CreatedByUserId], [CreatedAt])
        VALUES (NEWID(), {tenant}, {fund}, {by}, SYSDATETIMEOFFSET());
        DECLARE @tmix int = SCOPE_IDENTITY();

        """;

    /// <summary>A release of tenant <c>a</c> of <c>@rexecution</c> (script 0113).</summary>
    private static string FundUpdateReleaseRow(
        string fund = "@own_fund", string by = "@a_adviser", string withdrawal = "NULL, NULL, NULL, NULL") => $"""
        INSERT INTO [FundUpdateReleases]
            ([PublicId], [TenantId], [ManagedFundId], [QuarterEnd], [ReportExecutionId], [ReleasedByUserId], [ReleasedByName], [ReleasedAt],
             [WithdrawnReason], [WithdrawnByUserId], [WithdrawnByName], [WithdrawnAt])
        VALUES (NEWID(), @a_tenant, {fund}, '2028-03-31', @rexecution, {by}, N'Adviser', SYSDATETIMEOFFSET(), {withdrawal});

        """;

    /// <summary>An investor rate notice in <c>@rnotice</c> (script 0111).</summary>
    private static string InvestorRateNoticeRow(string tenant = "@a_tenant", string customer = "@a_customer", string recordedBy = "@a_adviser") => $"""
        INSERT INTO [CustomerInvestorRateNotices] ([PublicId], [TenantId], [UserId], [RatePercent], [NotifiedOn], [RecordedByUserId], [RecordedAt])
        VALUES (NEWID(), {tenant}, {customer}, 28, '2027-11-10', {recordedBy}, SYSDATETIMEOFFSET());
        DECLARE @rnotice int = SCOPE_IDENTITY();

        """;

    /// <summary>The record of an Inland Revenue file (script 0112); <paramref name="quarter"/> is the kind and the quarter.</summary>
    private static string InlandRevenueFileRow(string fund = "@own_fund", string quarter = "1, NULL", string madeBy = "@a_adviser") => $"""
        INSERT INTO [InlandRevenueFiles]
            ([PublicId], [TenantId], [ManagedFundId], [Kind], [FundTaxQuarterId], [TaxYear], [PeriodEnd], [Lines], [InvestorNumbersMissing],
             [Sha256], [MadeByUserId], [MadeByName], [MadeAt])
        VALUES (NEWID(), @a_tenant, {fund}, {quarter}, 2028, '2028-03-31', 1, 0, HASHBYTES('SHA2_256', N'file'), {madeBy}, N'Adviser',
                SYSDATETIMEOFFSET());

        """;

    /// <summary>The attribution of <c>@fincome</c> in <c>@fattribution</c> (script 0111).</summary>
    private static string FundAttributionRow(string tenant = "@a_tenant", string fund = "@own_fund", string run = "@own_vrun") => $"""
        INSERT INTO [FundAttributions]
            ([TenantId], [ManagedFundId], [AttributionDate], [TaxYear], [FundIncomeId], [UnitsOnIssue], [TaxableAmount], [AttributedAmount],
             [UnattributedAmount], [ImputationCredits], [ForeignTaxCredits], [Complete], [LineCount], [ValuationRunId], [AttributedAt])
        VALUES ({tenant}, {fund}, '2026-11-24', 2027, @fincome, 10, 0, 0, 0, 0, 0, 1, 1, {run}, SYSDATETIMEOFFSET());
        DECLARE @fattribution bigint = SCOPE_IDENTITY();

        """;

    private static string FundAttributionLineRow(string account = "@a_brokerage") => $"""
        INSERT INTO [FundAttributionLines] ([TenantId], [FundAttributionId], [AccountId], [Units], [Amount], [ImputationCredit], [ForeignTaxCredit])
        VALUES (@a_tenant, @fattribution, {account}, 10, 0, 0, 0);

        """;

    /// <summary>A tax quarter that is ready, in <c>@tquarter</c> (script 0111).</summary>
    private static string FundTaxQuarterRow(string tenant = "@a_tenant", string fund = "@own_fund", string run = "@own_vrun") => $"""
        INSERT INTO [FundTaxQuarters]
            ([PublicId], [TenantId], [ManagedFundId], [TaxYear], [Quarter], [FromDate], [ToDate], [Status], [Complete], [AttributedAmount],
             [PaymentStatus], [WorkedOutRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, 2028, 3, '2027-12-29', '2027-12-31', 1, 1, 0, 0, {run}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @tquarter int = SCOPE_IDENTITY();

        """;

    private static string AppliedQuarter(string run = "@own_vrun") => $"""
        UPDATE [FundTaxQuarters]
        SET [Status] = 2, [AppliedDay] = '2028-01-03', [Price] = 1, [AppliedAt] = SYSDATETIMEOFFSET(), [AppliedRunId] = {run}, [UnitsCancelled] = 5,
            [UnitsIssued] = 0, [TaxPayable] = 5, [PaymentStatus] = 1
        WHERE [Id] = @tquarter;

        """;

    /// <summary>A payment of the line <c>@sline</c> in <c>@tpayment</c> (script 0116).</summary>
    private static string FundTaxPaymentRow(
        string tenant = "@a_tenant", string fund = "@own_fund", string transaction = "@a_buy", string recordedBy = "@a_adviser") => $"""
        INSERT INTO [FundTaxPayments]
            ([PublicId], [TenantId], [ManagedFundId], [StatementLineId], [TransactionId], [Amount], [Difference], [RecordedByUserId], [RecordedAt])
        VALUES (NEWID(), {tenant}, {fund}, @sline, {transaction}, 5, 0, {recordedBy}, SYSDATETIMEOFFSET());
        DECLARE @tpayment int = SCOPE_IDENTITY();

        """;

    /// <summary>A payment (<c>@tpayment</c>) of the tenant that owns the parent row.</summary>
    private static string OtherFundTaxPaymentRows() =>
        ManagedFundRow("{p}") + ClientMoney("@{p}_tenant", "cma") + StatementLineRow("@{p}_tenant")
        + FundTaxPaymentRow("@{p}_tenant", "@{p}_fund", "@{p}_buy", "@{p}_adviser");

    private static string FundTaxPaymentPartRow() => """
        INSERT INTO [FundTaxPaymentParts] ([TenantId], [FundTaxPaymentId], [FundTaxQuarterId], [Amount]) VALUES (@a_tenant, @tpayment, @tquarter, 5);

        """;

    /// <summary>A line of the bank account <c>@cma</c> that nobody handled, in <c>@sline</c>.</summary>
    private static string StatementLineRow(string tenant = "@a_tenant", string bank = "@cma", string variable = "sline") => $"""
        INSERT INTO [BankStatementLines]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [OutsideId], [ValueDate], [Direction], [Amount], [Currency],
             [ReceivedAt], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {bank}, N'simulator', CONVERT(nvarchar(100), NEWID()), '2026-11-25', 1, 5, 'NZD',
                SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    /// <summary>A line of <c>@tquarter</c> in <c>@tline</c> (script 0111); <paramref name="rate"/> is the basis and the notice.</summary>
    private static string FundTaxLineRow(
        string tenant = "@a_tenant", string account = "@a_brokerage", string customer = "@a_customer", string rate = "1, NULL") => $"""
        INSERT INTO [FundTaxLines]
            ([PublicId], [TenantId], [FundTaxQuarterId], [AccountId], [CustomerUserId], [AttributedAmount], [RatePercent], [RateBasis],
             [InvestorRateNoticeId], [Tax], [ImputationCredits], [ImputationCreditsUsed], [ForeignTaxCredits], [ForeignTaxCreditsBroughtForward],
             [ForeignTaxCreditsUsed], [ForeignTaxCreditsCarriedForward], [ForeignTaxCreditsForfeited], [NetTax])
        VALUES (NEWID(), {tenant}, @tquarter, {account}, {customer}, 0, 28, {rate}, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        DECLARE @tline int = SCOPE_IDENTITY();

        """;

    /// <summary>A quarter (<c>@tquarter</c>) with a line (<c>@tline</c>), of the tenant that owns the parent row.</summary>
    private static string OtherFundTaxLineRows() =>
        ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundTaxQuarterRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun")
        + FundTaxLineRow("@{p}_tenant", "@{p}_brokerage", "@{p}_customer");

    /// <summary>The tax settings of a fund (script 0110).</summary>
    private static string FundTaxSettingsRow(string fund = "@own_fund", string statedBy = "@a_adviser") => $"""
        INSERT INTO [FundTaxSettings] ([PublicId], [TenantId], [ManagedFundId], [MultiRatePieFrom], [StatedByUserId], [StatedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {fund}, '2027-03-01', {statedBy}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A fund valuation in <c>@fvaluation</c> of a fund and a run of the tenant that owns the parent row.</summary>
    private static string OtherFundValuationRows() =>
        ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundValuationRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun");

    /// <summary>The income of a fund on a day in <c>@fincome</c> (script 0110).</summary>
    private static string FundIncomeRow(
        string tenant = "@a_tenant", string fund = "@own_fund", string valuation = "@own_fvaluation", string run = "@own_vrun") => $"""
        INSERT INTO [FundIncomes]
            ([TenantId], [ManagedFundId], [IncomeDate], [TaxYear], [DaysInTaxYear], [FundValuationId], [AssessableIncome], [Deductions], [NetAmount],
             [TaxableAmount], [NotIncomeAmount], [ImputationCredits], [ForeignTaxCredits], [Complete], [IncompleteLines], [ValuationRunId], [WorkedOutAt])
        VALUES ({tenant}, {fund}, '2026-11-24', 2027, 365, {valuation}, 0, 0, 0, 0, 0, 0, 0, 1, 0, {run}, SYSDATETIMEOFFSET());
        DECLARE @fincome bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A line of tenant <c>a</c> on <c>@fincome</c> (script 0110): an interest line of <c>@a_buy</c>, or the
    /// <paramref name="kind"/> that <paramref name="columns"/> name.</summary>
    private static string FundIncomeLineRow(
        string columns = "[TransactionId]", string values = "@a_buy", string account = "@a_brokerage", int kind = 2, int status = 0) => $"""
        INSERT INTO [FundIncomeLines] ([TenantId], [FundIncomeId], [Kind], [Status], [AccountId], [Currency], [SourceAmount], [Amount], {columns})
        VALUES (@a_tenant, @fincome, {kind}, {status}, {account}, 'NZD', 1, 1, {values});

        """;

    /// <summary>A management fee rate in <c>@frate</c> (script 0108).</summary>
    private static string ManagementFeeRateRow(string tenant = "@a_tenant", string fund = "@own_fund") => $"""
        INSERT INTO [ManagementFeeRates] ([PublicId], [TenantId], [ManagedFundId], [EffectiveFrom], [RatePercent], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, '2027-03-01', 1, SYSDATETIMEOFFSET(), N'test');
        DECLARE @frate int = SCOPE_IDENTITY();

        """;

    /// <summary>A proposed expense of ten days in <c>@fexpense</c> (script 0108).</summary>
    private static string FundExpenseRow(string tenant = "@a_tenant", string fund = "@own_fund", string enteredBy = "@a_adviser") => $"""
        INSERT INTO [FundExpenses]
            ([PublicId], [TenantId], [ManagedFundId], [Name], [Currency], [Amount], [FromDate], [ToDate], [LastDay], [DailyAmount], [Status],
             [EnteredByUserId], [EnteredAt], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, N'Audit', 'NZD', 10, '2027-03-01', '2027-03-10', '2027-03-10', 1, 0, {enteredBy}, SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @fexpense int = SCOPE_IDENTITY();

        """;

    /// <summary>An accrual row of tenant <c>a</c>; <paramref name="source"/> is the kind, the expense, the rate, the base and the
    /// rate percent (script 0108).</summary>
    private static string FundChargeAccrualRow(
        string fund = "@own_fund", string valuation = "@own_fvaluation", string source = "0, NULL, @frate, 36500, 1") => $"""
        INSERT INTO [FundChargeAccruals]
            ([TenantId], [ManagedFundId], [AccrualDate], [FundValuationId], [Amount], [Complete], [AccruedAt], [Kind], [FundExpenseId],
             [ManagementFeeRateId], [Base], [RatePercent])
        VALUES (@a_tenant, {fund}, '2027-03-01', {valuation}, 1, 1, SYSDATETIMEOFFSET(), {source});

        """;

    /// <summary>A firm bank account in <c>@firmbank</c> (script 0108).</summary>
    private static string FirmBankAccountRow(string tenant = "@a_tenant") => $"""
        INSERT INTO [FirmBankAccounts] ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, 'NZD', N'Simulator Bank', N'Firm', LEFT(CONVERT(nvarchar(36), NEWID()), 30), 1, SYSDATETIMEOFFSET(), N'test');
        DECLARE @firmbank int = SCOPE_IDENTITY();

        """;

    /// <summary>A payment of a management fee in <c>@fcpayment</c> that failed for want of a bank account, so that it may name
    /// none (script 0108).</summary>
    private static string FundChargePaymentRow(
        string tenant = "@a_tenant", string fund = "@own_fund", string run = "@own_vrun", string fundBank = "NULL", string firmBank = "NULL") => $"""
        INSERT INTO [FundChargePayments]
            ([PublicId], [TenantId], [ManagedFundId], [Kind], [PeriodFrom], [PeriodTo], [Days], [AccruedAmount], [AverageBase], [Currency], [Amount],
             [FundBankAccountId], [FirmBankAccountId], [Reference], [Status], [Failure], [ValuationRunId], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, 0, '2027-03-01', '2027-03-31', 31, 5, 1000, 'NZD', 5, {fundBank}, {firmBank}, 'FC-1', 2, 0, {run},
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @fcpayment int = SCOPE_IDENTITY();

        """;

    /// <summary>The payment of <see cref="FundChargePaymentRow"/> is of the expense of <see cref="FundExpenseRow"/>.</summary>
    private static string AsAnExpense(string requestedBy) => $"""
        UPDATE [FundChargePayments]
        SET [Kind] = 1, [FundExpenseId] = @fexpense, [AverageBase] = NULL, [ValuationRunId] = NULL, [RequestedByUserId] = {requestedBy}
        WHERE [Id] = @fcpayment;

        """;

    /// <summary>The payment of <see cref="FundChargePaymentRow"/>, of the tenant that owns the parent row.</summary>
    private static string OtherFundChargePaymentRows() =>
        ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundChargePaymentRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun");

    /// <summary>A draft of a pricing error in <c>@perror</c> (script 0109).</summary>
    private static string PricingErrorRow(string tenant = "@a_tenant", string fund = "@own_fund", string enteredBy = "@a_adviser") => $"""
        INSERT INTO [PricingErrors]
            ([PublicId], [TenantId], [ManagedFundId], [Status], [Cause], [NoticeText], [FoundOn], [FirstDay], [LastDay], [ReachesThreshold], [Currency],
             [MinimumCompensationAmount], [UnitDecimals], [FundLoss], [ManagementFeeExcess], [FirmPaymentAmount], [EnteredByUserId], [EnteredAt],
             [FirmPaymentReference], [FirmPaymentStatus], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, 0, N'Cause', N'Text', '2027-06-21', '2026-11-24', '2026-11-24', 1, 'NZD',
                0, 4, 0, 0, 0, {enteredBy}, SYSDATETIMEOFFSET(), 'PE-1', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @perror int = SCOPE_IDENTITY();

        """;

    /// <summary>The error of <see cref="PricingErrorRow"/>, of the tenant that owns the parent row, whose fund is
    /// <c>@{p}_fund</c>.</summary>
    private static string OtherPricingErrorRow() => PricingErrorRow("@{p}_tenant", "@{p}_fund", "@{p}_adviser").Replace("'PE-1'", "'PE-2'", StringComparison.Ordinal);

    private static string ProposedAndApproved(string proposedBy, string approvedBy) => $"""
        UPDATE [PricingErrors]
        SET [Status] = 2, [ProposedOutcome] = 0, [OutcomeReason] = N'Note', [ProposedByUserId] = {proposedBy}, [ProposedAt] = SYSDATETIMEOFFSET(),
            [ApprovedByUserId] = {approvedBy}, [ApprovedAt] = SYSDATETIMEOFFSET()
        WHERE [Id] = @perror;

        """;

    /// <summary>The unit price of <see cref="UnitPriceRow"/> in <c>@uprice</c>.</summary>
    private static string ThePrice() => """
        DECLARE @uprice int = (SELECT [Id] FROM [UnitPrices] WHERE [ManagedFundId] = @own_fund);

        """;

    /// <summary>A unit price in <c>@uprice</c> of a fund (<c>@{p}_fund</c>) of the tenant that owns the parent row.</summary>
    private static string OtherUnitPriceRows() =>
        ManagedFundRow("{p}") + ValuationRunRow("{p}") + FundValuationRow("@{p}_tenant", "@{p}_fund", "@{p}_vrun") + UnitPricingSettingsRow("@{p}_tenant", "@{p}_fund")
        + UnitPriceRow("@{p}_fund", "@fvaluation", "@usettings", "@{p}_vrun").Replace("NEWID(), @a_tenant", "NEWID(), @{p}_tenant", StringComparison.Ordinal)
        + "DECLARE @uprice int = SCOPE_IDENTITY();\n";

    /// <summary>A day of the error <c>@perror</c> at the price <c>@uprice</c>, in <c>@pday</c> (script 0109).</summary>
    private static string PricingErrorDayRow(string tenant = "@a_tenant") => $"""
        INSERT INTO [PricingErrorDays]
            ([TenantId], [PricingErrorId], [UnitPriceId], [PriceDate], [PublishedPrice], [Basis], [PricedNetAssetValue], [UnitsOnIssue], [PriceDecimals],
             [CorrectNetAssetValue], [CorrectPrice], [ErrorPercent], [ThresholdPercent], [ReachesThreshold], [ManagementFeeExcess], [Live])
        VALUES ({tenant}, @perror, @uprice, '2026-11-24', 1.1059, 1, 11.06, 10, 4, 11, 1.1, 0.54, 0.3, 1, 0, 1);
        DECLARE @pday int = SCOPE_IDENTITY();

        """;

    /// <summary>A line of the error <c>@perror</c> that is owed 5 units, in <c>@pline</c> (script 0109).</summary>
    private static string CompensationLineRow(string tenant = "@a_tenant", string account = "@a_brokerage") => $"""
        INSERT INTO [PricingErrorCompensationLines]
            ([PublicId], [TenantId], [PricingErrorId], [AccountId], [Position], [LossUnits], [Loss], [Units], [Amount], [BelowMinimum])
        VALUES (NEWID(), {tenant}, @perror, {account}, 0, 5, 5.5, 5, 5.5, 0);
        DECLARE @pline int = SCOPE_IDENTITY();

        """;

    /// <summary>The line <c>@pline</c> has its remedy, the first of <paramref name="remedy"/>.</summary>
    private static string Remedied(string remedy) => $"""
        UPDATE [PricingErrorCompensationLines] SET [AppliedAt] = SYSDATETIMEOFFSET(), [Remedy] = {remedy} WHERE [Id] = @pline;

        """;

    /// <summary>What a deal of a pricing error of tenant <c>a</c> names: an error (<c>@own_perror</c>), a day (<c>@own_pday</c>), a
    /// line (<c>@own_pline</c>) and an instruction (<c>@own_instruction</c>).</summary>
    private static string OwnDealOfAnErrorRows() =>
        OwnUnitRows() + (UnitPriceRow() + ThePrice() + PricingErrorRow() + PricingErrorDayRow() + CompensationLineRow() + DealingInstructionRow())
        .Replace("@uprice", "@own_uprice", StringComparison.Ordinal)
        .Replace("@perror", "@own_perror", StringComparison.Ordinal)
        .Replace("@pday", "@own_pday", StringComparison.Ordinal)
        .Replace("@pline", "@own_pline", StringComparison.Ordinal)
        .Replace("@instruction", "@own_instruction", StringComparison.Ordinal);

    private static string PricingErrorDealRow(
        string error = "@own_perror", string day = "@own_pday", string instruction = "@own_instruction", string line = "@own_pline") => $"""
        INSERT INTO [PricingErrorDeals]
            ([TenantId], [PricingErrorId], [PricingErrorDayId], [DealingInstructionId], [CompensationLineId], [HeldBefore], [Units], [Amount],
             [CorrectUnits], [CorrectAmount], [UnitsShort], [CashShort], [LossUnits], [Loss])
        VALUES (@a_tenant, {error}, {day}, {instruction}, {line}, 0, 10, 11.06, 15, 11.06, 5, 0, 5, 5.5);

        """;

    /// <summary>What a unit price of tenant <c>a</c> names: a fund (<c>@own_fund</c>), a run (<c>@own_vrun</c>), a fund
    /// valuation (<c>@own_fvaluation</c>) and a row of pricing settings (<c>@own_usettings</c>) (script 0106).</summary>
    private static string OwnUnitRows() =>
        (ManagedFundRow("a") + ValuationRunRow("a") + FundValuationRow() + UnitPricingSettingsRow())
        .Replace("N'Fund'", "N'Own fund'", StringComparison.Ordinal)
        .Replace("@a_fund", "@own_fund", StringComparison.Ordinal)
        .Replace("@a_vrun", "@own_vrun", StringComparison.Ordinal)
        .Replace("@fvaluation", "@own_fvaluation", StringComparison.Ordinal)
        .Replace("@usettings", "@own_usettings", StringComparison.Ordinal);

    /// <summary>The first row of pricing settings of a fund in <c>@usettings</c> (script 0106).</summary>
    private static string UnitPricingSettingsRow(string tenant = "@a_tenant", string fund = "@a_fund") => $"""
        INSERT INTO [UnitPricingSettings]
            ([PublicId], [TenantId], [ManagedFundId], [PricingWeekdays], [PriceDecimals], [UnitDecimals], [PriceMoveLimitPercent], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, 31, 4, 4, 5, SYSDATETIMEOFFSET(), N'test');
        DECLARE @usettings int = SCOPE_IDENTITY();

        """;

    /// <summary>A register line of tenant <c>a</c> in <c>@uline</c>, for the instruction of <see cref="DealingInstructionRow"/>
    /// (scripts 0106, 0107).</summary>
    private static string UnitRegisterLineRow(
        string fund = "@own_fund", string account = "@a_brokerage", string transaction = "@a_buy") => $"""
        INSERT INTO [UnitRegisterLines]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [EffectiveDate], [Kind], [Units], [RecordedAt], [Reason], [DealingInstructionId], [TransactionId])
        VALUES (NEWID(), @a_tenant, {fund}, {account}, '2027-02-01', 0, 10, SYSDATETIMEOFFSET(), 0, @instruction, {transaction});
        DECLARE @uline bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A fund of tenant <c>a</c> in <c>@own_fund</c>, beside the one a case makes with <see cref="ManagedFundRow"/>.</summary>
    private static string OwnFundRow() => ManagedFundRow("a")
        .Replace("N'Fund'", "N'Own fund'", StringComparison.Ordinal)
        .Replace("@a_fund", "@own_fund", StringComparison.Ordinal);

    /// <summary>An application that waits, in <c>@instruction</c> (script 0107).</summary>
    private static string DealingInstructionRow(
        string tenant = "@a_tenant", string fund = "@own_fund", string account = "@a_brokerage", string enteredBy = "@a_adviser") => $"""
        INSERT INTO [DealingInstructions]
            ([PublicId], [TenantId], [ManagedFundId], [AccountId], [Kind], [RequestedAmount], [PricingDay], [FirstPricingDay], [CutOffAt], [Status],
             [EnteredByUserId], [EnteredAt], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, {account}, 0, 10, '2027-02-01', '2027-02-01', '2027-02-02T02:00:00Z', 0, {enteredBy},
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @instruction int = SCOPE_IDENTITY();

        """;

    /// <summary>The instruction of <see cref="DealingInstructionRow"/> is dealt, on the line of
    /// <see cref="UnitRegisterLineRow"/>.</summary>
    private static string Dealt(string transaction, string settlement) => $"""
        UPDATE [DealingInstructions]
        SET [Status] = 1, [Units] = 10, [Price] = 1, [Amount] = 10, [DealtAt] = SYSDATETIMEOFFSET(), [TransactionId] = {transaction},
            [UnitRegisterLineId] = @uline, [DealingSettlementId] = {settlement}
        WHERE [Id] = @instruction;

        """;

    /// <summary>A dealing settlement in <c>@dsettlement</c> that failed for want of a bank account, so that it may name none
    /// (script 0107).</summary>
    private static string DealingSettlementRow(
        string tenant = "@a_tenant", string fund = "@own_fund", string clientMoney = "NULL", string fundBank = "NULL") => $"""
        INSERT INTO [DealingSettlements]
            ([PublicId], [TenantId], [ManagedFundId], [PricingDay], [Direction], [Currency], [Amount], [ClientMoneyAccountId], [FundBankAccountId],
             [Reference], [Status], [Failure], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {fund}, '2027-02-01', 0, 'NZD', 5, {clientMoney}, {fundBank}, 'DS-1', 3, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @dsettlement int = SCOPE_IDENTITY();

        """;

    /// <summary>A unit dealing detail of tenant <c>a</c> (script 0107).</summary>
    private static string UnitDealingDetailRow(string transaction, string fund) => $"""
        INSERT INTO [TransactionUnitDealingDetails] ([TransactionId], [TenantId], [ManagedFundId], [PricingDay], [UnitPrice], [Units])
        VALUES ({transaction}, @a_tenant, {fund}, '2027-02-01', 1, 10);

        """;

    /// <summary>A held unit price of tenant <c>a</c> on the rows of <see cref="OwnUnitRows"/> (script 0106).</summary>
    private static string UnitPriceRow(
        string fund = "@own_fund", string valuation = "@own_fvaluation", string settings = "@own_usettings", string run = "@own_vrun") => $"""
        INSERT INTO [UnitPrices]
            ([PublicId], [TenantId], [ManagedFundId], [PriceDate], [Status], [Basis], [FundValuationId], [UnitPricingSettingsId], [PriceDecimals],
             [UnitsOnIssue], [NetAssetValue], [WorkedOutPrice], [HoldReasons], [ValuationRunId], [WorkedOutAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {fund}, '2026-11-24', 0, 1, {valuation}, {settings}, 4, 10, 0, 0, 2, {run}, SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>An empty fund valuation in <c>@fvaluation</c> (script 0105); one argument names a row of the other
    /// tenant.</summary>
    private static string FundValuationRow(string tenant = "@a_tenant", string fund = "@a_fund", string run = "@a_vrun") => $"""
        INSERT INTO [FundValuations]
            ([TenantId], [ManagedFundId], [ValuationDate], [BaseCurrency], [Assets], [Liabilities], [NetAssetValue], [Complete], [IncompleteLines],
             [ValuationRunId], [ValuedAt])
        VALUES ({tenant}, {fund}, '2026-11-24', 'NZD', 0, 0, 0, 1, 0, {run}, SYSDATETIMEOFFSET());
        DECLARE @fvaluation bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A line of tenant <c>a</c> on <c>@fvaluation</c> (script 0105).</summary>
    private static string FundValuationLineRow(
        string account = "@a_brokerage", int kind = 0, string stored = "@svaluation", string entitlement = "NULL") => $"""
        INSERT INTO [FundValuationLines]
            ([TenantId], [FundValuationId], [Kind], [AccountId], [StoredValuationId], [CorporateActionEntitlementId], [Currency], [Amount], [Status], [Value])
        VALUES (@a_tenant, @fvaluation, {kind}, {account}, {stored}, {entitlement}, 'NZD', 0, 0, 0);

        """;

    /// <summary>An Open managed fund of a tenant in <c>@{prefix}_fund</c> (script 0104).</summary>
    private static string ManagedFundRow(string prefix) => $"""
        INSERT INTO [ManagedFunds] ([PublicId], [TenantId], [Name], [BaseCurrency], [StartDate], [Status], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, N'Fund', 'NZD', '2027-02-01', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_fund int = SCOPE_IDENTITY();

        """;

    /// <summary><see cref="ReviewRows"/> with, for each tenant, a withdrawal (<c>@{prefix}_withdrawal</c>), an in-kind
    /// transfer (<c>@{prefix}_transfer</c>), an alert by hand (<c>@{prefix}_alert</c>) and a suspicion record
    /// (<c>@{prefix}_suspicion</c>) of its Customer (script 0090).</summary>
    private static string MonitoringRows() =>
        ReviewRows() + string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [Withdrawals]
                ([PublicId], [TenantId], [AccountId], [NominatedBankAccountId], [Amount], [Currency], [Reference], [Status],
                 [RequestedByUserId], [RequestedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_bank, @{prefix}_nba, 300, 'USD', N'REF', 0, @{prefix}_adviser,
                    SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_withdrawal int = SCOPE_IDENTITY();
            INSERT INTO [InKindTransfers]
                ([PublicId], [TenantId], [AccountId], [InstrumentId], [Direction], [Quantity], [Currency], [ChangesBeneficialOwner],
                 [CounterpartyName], [CounterpartyAccount], [CounterpartyHolderName], [Status], [RequestedByUserId], [RequestedAt],
                 [Attempts], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_brokerage, @{prefix}_instrument, 1, 4, 'USD', 1, N'Harbour Brokers',
                    N'HB-0044172', N'J Smith', 0, @{prefix}_adviser, SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_transfer int = SCOPE_IDENTITY();
            INSERT INTO [MonitoringAlerts]
                ([PublicId], [TenantId], [CustomerId], [Rule], [RaisedAt], [RaisedByUserId], [RaisedByName], [Note], [Status],
                 [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_customer, 5, SYSDATETIMEOFFSET(), @{prefix}_adviser, N'Adviser',
                    N'A note.', 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_alert int = SCOPE_IDENTITY();
            INSERT INTO [SuspicionRecords]
                ([PublicId], [TenantId], [CustomerId], [FormedOn], [Grounds], [OpenedByUserId], [OpenedByName], [OpenedAt],
                 [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_customer, '2027-03-05', N'Sample grounds.', @{prefix}_adviser,
                    N'Admin', SYSDATETIMEOFFSET(), 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_suspicion int = SCOPE_IDENTITY();

            """));

    /// <summary>An alert the check wrote for tenant <c>a</c>; the optional columns point at the parent under test.
    /// <paramref name="subject"/> is the kind and the three subject columns. With <paramref name="closedBy"/> it is
    /// closed (script 0090).</summary>
    private static string MonitoringAlertRow(
        string customer = "@a_customer",
        string account = "@a_bank",
        string subject = "0, @a_buy, NULL, NULL",
        string closedBy = "NULL") => $"""
        INSERT INTO [MonitoringAlerts]
            ([PublicId], [TenantId], [CustomerId], [AccountId], [Rule], [FactKey], [SubjectKind], [SubjectTransactionId],
             [SubjectWithdrawalId], [SubjectInKindTransferId], [Band], [DetailJson], [RaisedAt], [Status], [Outcome],
             [ClosedAt], [ClosedByUserId], [ClosedByName], [ClosingNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, {account}, 0, N'key', {subject}, 0, N'{EmptyJson}', SYSDATETIMEOFFSET(),
                {(closedBy == "NULL" ? "0, NULL, NULL, NULL, NULL, NULL" : $"1, 0, SYSDATETIMEOFFSET(), {closedBy}, N'Admin', N'Explained.'")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>An alert raised by hand for the Customer of tenant <c>a</c> (script 0090).</summary>
    private static string MonitoringAlertByHandRow(string raisedBy) => $"""
        INSERT INTO [MonitoringAlerts]
            ([PublicId], [TenantId], [CustomerId], [Rule], [RaisedAt], [RaisedByUserId], [RaisedByName], [Note], [Status],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_customer, 5, SYSDATETIMEOFFSET(), {raisedBy}, N'Adviser', N'A note.', 0,
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A suspicion record of tenant <c>a</c>; the optional columns point at the parent under test. With
    /// <paramref name="decidedBy"/> it is decided as not reported (script 0090).</summary>
    private static string SuspicionRecordRow(
        string customer = "@a_customer", string openedBy = "@a_adviser", string decidedBy = "NULL") => $"""
        INSERT INTO [SuspicionRecords]
            ([PublicId], [TenantId], [CustomerId], [FormedOn], [Grounds], [OpenedByUserId], [OpenedByName], [OpenedAt],
             [Status], [DecidedByUserId], [DecidedByName], [DecidedAt], [DecisionNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, '2027-03-05', N'Sample grounds.', {openedBy}, N'Admin', SYSDATETIMEOFFSET(),
                {(decidedBy == "NULL" ? "0, NULL, NULL, NULL, NULL" : $"2, {decidedBy}, N'Admin', SYSDATETIMEOFFSET(), N'No grounds.'")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>An alert that a suspicion record of tenant <c>a</c> names (script 0090).</summary>
    private static string SuspicionRecordAlertRow(string record = "@a_suspicion", string alert = "@a_alert") => $"""
        INSERT INTO [SuspicionRecordAlerts] ([SuspicionRecordId], [AlertId], [TenantId]) VALUES ({record}, {alert}, @a_tenant);

        """;

    /// <summary><see cref="EvidenceRows"/> with an answered identity check of the Customer party
    /// (<c>@{prefix}_ddcheck</c>) of each tenant (script 0089).</summary>
    private static string IdentityCheckRows() =>
        EvidenceRows() + string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [DueDiligenceIdentityChecks]
                ([PublicId], [TenantId], [RecordId], [PartyId], [SubmissionId], [Status], [FamilyName], [DateOfBirth],
                 [ConsentGivenOn], [ConsentHow], [Connection], [ProviderCountry], [RequestedByUserId], [RequestedByName],
                 [RequestedAt], [AnsweredAt], [Reference], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddrecord, @{prefix}_ddparty, @{prefix}_ddsubmission, 1, N'Lee',
                    '1984-03-17', '2026-12-16', N'Signed form.', N'simulator', 'NZ', @{prefix}_adviser, N'Adviser',
                    SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'IC1', SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddcheck int = SCOPE_IDENTITY();

            """));

    /// <summary>An identity check of tenant <c>a</c>; the optional columns point at the parent under test. With
    /// <paramref name="cancelledBy"/> it is cancelled (script 0089).</summary>
    private static string DueDiligenceIdentityCheckRow(
        string record = "@a_ddrecord",
        string party = "@a_ddparty",
        string submission = "@a_ddsubmission",
        string document = "@a_dddocument",
        string requestedBy = "@a_adviser",
        string cancelledBy = "NULL") => $"""
        INSERT INTO [DueDiligenceIdentityChecks]
            ([PublicId], [TenantId], [RecordId], [PartyId], [SubmissionId], [Status], [FamilyName], [DateOfBirth],
             [DocumentId], [ConsentGivenOn], [ConsentHow], [Connection], [ProviderCountry], [RequestedByUserId],
             [RequestedByName], [RequestedAt], [CancelledByUserId], [CancelledByName], [CancelledAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {record}, {party}, {submission}, {(cancelledBy == "NULL" ? "0" : "2")}, N'Lee',
                '1984-03-17', {document}, '2026-12-16', N'Signed form.', N'simulator', 'NZ', {requestedBy}, N'Adviser',
                SYSDATETIMEOFFSET(), {cancelledBy}, {(cancelledBy == "NULL" ? "NULL, NULL" : "N'Adviser', SYSDATETIMEOFFSET()")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A result of an identity check of tenant <c>a</c> (script 0089).</summary>
    private static string DueDiligenceIdentityCheckResultRow(string check = "@a_ddcheck") => $"""
        INSERT INTO [DueDiligenceIdentityCheckResults]
            ([IdentityCheckId], [Position], [TenantId], [Source], [NameOutcome], [DateOfBirthOutcome], [DocumentOutcome])
        VALUES ({check}, 0, @a_tenant, N'Sample credit file', 0, 0, 2);

        """;

    /// <summary>An identity check a verification of tenant <c>a</c> rests on (script 0089).</summary>
    private static string DueDiligenceVerificationIdentityCheckRow(
        string verification = "@a_ddverification", string check = "@a_ddcheck") => $"""
        INSERT INTO [DueDiligenceVerificationIdentityChecks] ([VerificationId], [IdentityCheckId], [TenantId])
        VALUES ({verification}, {check}, @a_tenant);

        """;

    /// <summary>An electronic verification of tenant <c>a</c> with a link by first payment, completed with a receipt;
    /// the optional columns point at the parent under test (script 0089).</summary>
    private static string DueDiligenceLinkedVerificationRow(string completedBy = "@a_adviser", string receipt = "@a_buy") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [LinkMechanism],
             [LinkCompletedOn], [LinkCompletedByUserId], [LinkCompletedByName], [LinkCompletedAt],
             [LinkReceiptTransactionId], [LinkReceiptValueDate], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_ddparty, @a_ddsubmission, 2, 0, 1, '1984-03-17', '2026-12-16', @a_adviser,
                N'Alex Adviser', SYSDATETIMEOFFSET(), 1, '2026-12-21', {completedBy}, N'Adviser', SYSDATETIMEOFFSET(),
                {receipt}, '2026-12-21', SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary><see cref="ScreeningRows"/> with a verification (<c>@{prefix}_ddverification</c>), a nominated bank
    /// account (<c>@{prefix}_nba</c>), a no-update decision (<c>@{prefix}_dddecision</c>) and a reason a person raised
    /// (<c>@{prefix}_ddreason</c>) of each tenant (script 0087).</summary>
    private static string ReviewRows() =>
        ScreeningRows() + string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [DueDiligenceVerifications]
                ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
                 [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddparty, @{prefix}_ddsubmission, 0, 0, 1, '1984-03-17',
                    '2026-12-16', @{prefix}_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddverification int = SCOPE_IDENTITY();
            INSERT INTO [NominatedBankAccounts]
                ([PublicId], [TenantId], [CustomerId], [Currency], [BankName], [AccountName], [AccountNumber], [AccountNumberKey],
                 [Status], [AddedByUserId], [AddedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_customer, 'NZD', N'ANZ', N'J Smith', N'0601', N'0601', 0,
                    @{prefix}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_nba int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceNoUpdateDecisions]
                ([PublicId], [TenantId], [RecordId], [SubmissionId], [DecidedByUserId], [DecidedByName], [DecidedAt], [Note],
                 [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddrecord, @{prefix}_ddsubmission, @{prefix}_adviser, N'Admin',
                    SYSDATETIMEOFFSET(), N'Nothing changes.', SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_dddecision int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceReviewReasons]
                ([PublicId], [TenantId], [RecordId], [Kind], [SubmissionId], [RaisedAt], [RaisedByUserId], [RaisedByName],
                 [Note], [Status], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddrecord, 6, @{prefix}_ddsubmission, SYSDATETIMEOFFSET(),
                    @{prefix}_adviser, N'Adviser', N'A reason.', 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddreason int = SCOPE_IDENTITY();

            """));

    /// <summary>A no-update decision of tenant <c>a</c>; the optional columns point at the parent under test
    /// (script 0087).</summary>
    private static string DueDiligenceNoUpdateDecisionRow(
        string record = "@a_ddrecord", string submission = "@a_ddsubmission", string decidedBy = "@a_adviser") => $"""
        INSERT INTO [DueDiligenceNoUpdateDecisions]
            ([PublicId], [TenantId], [RecordId], [SubmissionId], [DecidedByUserId], [DecidedByName], [DecidedAt], [Note],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {record}, {submission}, {decidedBy}, N'Admin', SYSDATETIMEOFFSET(), N'Nothing changes.',
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A reason a person of tenant <c>a</c> raised; <paramref name="closed"/> is how, when, who, the name, the
    /// submission and the decision that closed it, or null for an open one (script 0087).</summary>
    private static string DueDiligenceReviewReasonRow(
        string record = "@a_ddrecord",
        string submission = "@a_ddsubmission",
        string raisedBy = "@a_adviser",
        string? closed = null) => $"""
        INSERT INTO [DueDiligenceReviewReasons]
            ([PublicId], [TenantId], [RecordId], [Kind], [SubmissionId], [RaisedAt], [RaisedByUserId], [RaisedByName], [Note],
             [Status], [ClosedHow], [ClosedAt], [ClosedByUserId], [ClosedByName], [ClosedBySubmissionId], [ClosedByDecisionId],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {record}, 6, {submission}, SYSDATETIMEOFFSET(), {raisedBy}, N'Adviser', N'A reason.',
                {(closed is null ? "0, NULL, NULL, NULL, NULL, NULL, NULL" : "1, " + closed)}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A reason the check wrote for a record of tenant <c>a</c>, of <paramref name="kind"/>, whose detail
    /// <paramref name="column"/> points at the parent under test (script 0087).</summary>
    private static string DueDiligenceReviewReasonDetailRow(int kind, string column, string value) => $"""
        INSERT INTO [DueDiligenceReviewReasons]
            ([PublicId], [TenantId], [RecordId], [Kind], [FactKey], [SubmissionId], [RaisedAt], {column}, [Status],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_ddrecord, {kind}, N'key', @a_ddsubmission, SYSDATETIMEOFFSET(), {value}, 0,
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A reason a submission of tenant <c>a</c> answers (script 0087).</summary>
    private static string DueDiligenceSubmissionReviewReasonRow(
        string submission = "@a_ddsubmission", string reason = "@a_ddreason") => $"""
        INSERT INTO [DueDiligenceSubmissionReviewReasons] ([SubmissionId], [ReasonId], [TenantId])
        VALUES ({submission}, {reason}, @a_tenant);

        """;

    /// <summary>The last check of a record of tenant <c>a</c> (script 0087).</summary>
    private static string DueDiligenceReviewCheckRow(string record = "@a_ddrecord") => $"""
        INSERT INTO [DueDiligenceReviewChecks] ([RecordId], [TenantId], [CheckedAt])
        VALUES ({record}, @a_tenant, SYSDATETIMEOFFSET());

        """;

    /// <summary><see cref="DueDiligenceRows"/> with the particulars of the Customer party, an own search of it
    /// (<c>@{prefix}_ddscreening</c>), a restriction of the Customer (<c>@{prefix}_restriction</c>) and a hit on a
    /// sanctions list marked as a match that set it (<c>@{prefix}_ddhit</c>) of each tenant (script 0086).</summary>
    private static string ScreeningRows() =>
        DueDiligenceRows() + string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FamilyName], [DateOfBirth])
            VALUES (@{prefix}_ddsubmission, @{prefix}_ddparty, @{prefix}_tenant, N'Lee', '1984-03-17');
            INSERT INTO [DueDiligenceScreenings]
                ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [AnsweredAt], [FamilyName], [DateOfBirth],
                 [SubmissionId], [RequestedAt], [RequestedByUserId], [RequestedByName], [Searched], [SearchedOn],
                 [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddrecord, @{prefix}_ddparty, 1, 1, SYSDATETIMEOFFSET(), N'Lee',
                    '1984-03-17', @{prefix}_ddsubmission, SYSDATETIMEOFFSET(), @{prefix}_adviser, N'Adviser',
                    N'Searched.', '2026-12-16', SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddscreening int = SCOPE_IDENTITY();
            INSERT INTO [CustomerRestrictions]
                ([PublicId], [TenantId], [CustomerId], [Reason], [SetByUserId], [SetByName], [SetAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_customer, N'Reason.', @{prefix}_adviser, N'Adviser',
                    SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_restriction int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceScreeningHits]
                ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [FirstSeenAt], [LastSeenAt],
                 [LatestScreeningId], [RestrictionId], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddrecord, @{prefix}_ddparty, 1, 3, SYSDATETIMEOFFSET(),
                    SYSDATETIMEOFFSET(), @{prefix}_ddscreening, @{prefix}_restriction, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddhit int = SCOPE_IDENTITY();

            """));

    /// <summary>An own search of tenant <c>a</c>; the optional columns point at the parent under test (script 0086).</summary>
    private static string DueDiligenceScreeningRow(
        string record = "@a_ddrecord",
        string party = "@a_ddparty",
        string submission = "@a_ddsubmission",
        string requestedBy = "@a_adviser") => $"""
        INSERT INTO [DueDiligenceScreenings]
            ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [AnsweredAt], [FamilyName], [DateOfBirth],
             [SubmissionId], [RequestedAt], [RequestedByUserId], [RequestedByName], [Searched], [SearchedOn],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {record}, {party}, 1, 1, SYSDATETIMEOFFSET(), N'Lee', '1984-03-17',
                {submission}, SYSDATETIMEOFFSET(), {requestedBy}, N'Adviser', N'Searched.', '2026-12-16',
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A hit on a sanctions list of tenant <c>a</c>; the optional columns point at the parent under test
    /// (script 0086).</summary>
    private static string DueDiligenceScreeningHitRow(
        string record = "@a_ddrecord",
        string party = "@a_ddparty",
        string screening = "@a_ddscreening",
        string restriction = "@a_restriction") => $"""
        INSERT INTO [DueDiligenceScreeningHits]
            ([PublicId], [TenantId], [RecordId], [PartyId], [Kind], [Status], [FirstSeenAt], [LastSeenAt],
             [LatestScreeningId], [RestrictionId], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {record}, {party}, 1, 3, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(),
                {screening}, {restriction}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A result of tenant <c>a</c>; the optional columns point at the parent under test (script 0086).</summary>
    private static string DueDiligenceScreeningResultRow(string screening = "@a_ddscreening", string hit = "@a_ddhit") => $"""
        INSERT INTO [DueDiligenceScreeningResults] ([ScreeningId], [HitId], [TenantId], [Kind], [Name], [ListName])
        VALUES ({screening}, {hit}, @a_tenant, 1, N'Lee', N'Sample list');

        """;

    /// <summary>An action on a hit of tenant <c>a</c>; the optional columns point at the parent under test (script
    /// 0086).</summary>
    private static string DueDiligenceScreeningHitActionRow(string hit = "@a_ddhit", string by = "@a_adviser") => $"""
        INSERT INTO [DueDiligenceScreeningHitActions] ([TenantId], [HitId], [Action], [ByUserId], [ByName], [At], [Note])
        VALUES (@a_tenant, {hit}, 0, {by}, N'Adviser', SYSDATETIMEOFFSET(), N'Note.');

        """;

    /// <summary><see cref="DueDiligenceRows"/> with the particulars of the Customer party, a document
    /// (<c>@{prefix}_dddocument</c>), a copy of it (<c>@{prefix}_ddfile</c>) and a verification
    /// (<c>@{prefix}_ddverification</c>) of each tenant (script 0083).</summary>
    private static string EvidenceRows() =>
        DueDiligenceRows() + string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FamilyName], [DateOfBirth])
            VALUES (@{prefix}_ddsubmission, @{prefix}_ddparty, @{prefix}_tenant, N'Lee', '1984-03-17');
            INSERT INTO [DueDiligenceDocuments]
                ([PublicId], [TenantId], [PartyId], [Type], [IssuingCountry], [Number], [NumberNormalized], [ExpiryDate],
                 [RecordedByUserId], [RecordedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddparty, 0, 'NZ', N'LM654321', N'LM654321', '2032-05-04',
                    @{prefix}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_dddocument int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceDocumentFiles]
                ([PublicId], [TenantId], [DocumentId], [ContentType], [SizeBytes], [Sha256], [StorageKey],
                 [UploadedByUserId], [UploadedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_dddocument, 'image/jpeg', 10, 0x00, CONVERT(varchar(36), NEWID()),
                    @{prefix}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddfile int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceVerifications]
                ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
                 [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddparty, @{prefix}_ddsubmission, 0, 0, 1, '1984-03-17',
                    '2026-12-16', @{prefix}_adviser, N'Alex Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddverification int = SCOPE_IDENTITY();

            """));

    /// <summary>A document of tenant <c>a</c>; the optional columns point at the parent under test. A removed one keeps
    /// no number.</summary>
    private static string DueDiligenceDocumentRow(
        string party = "@a_ddparty", string recordedBy = "@a_adviser", string removedBy = "NULL") => $"""
        INSERT INTO [DueDiligenceDocuments]
            ([PublicId], [TenantId], [PartyId], [Type], [IssuingCountry], [RecordedByUserId], [RecordedAt],
             [RemovedByUserId], [RemovedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {party}, 5, 'NZ', {recordedBy}, SYSDATETIMEOFFSET(),
                {removedBy}, {(removedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A copy of a document of tenant <c>a</c>.</summary>
    private static string DueDiligenceFileRow(
        string document = "@a_dddocument", string uploadedBy = "@a_adviser", string removedBy = "NULL") => $"""
        INSERT INTO [DueDiligenceDocumentFiles]
            ([PublicId], [TenantId], [DocumentId], [ContentType], [SizeBytes], [Sha256], [StorageKey],
             [UploadedByUserId], [UploadedAt], [RemovedByUserId], [RemovedAt], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {document}, 'image/png', 10, 0x00, CONVERT(varchar(36), NEWID()),
                {uploadedBy}, SYSDATETIMEOFFSET(), {removedBy}, {(removedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A verification of the date of birth of a party of tenant <c>a</c>.</summary>
    private static string DueDiligenceVerificationRow(
        string party = "@a_ddparty",
        string submission = "@a_ddsubmission",
        string verifiedBy = "@a_adviser",
        string withdrawnBy = "NULL") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt],
             [WithdrawnByUserId], [WithdrawnAt], [WithdrawalReason], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {party}, {submission}, 0, 0, 1, '1984-03-17', '2026-12-16', {verifiedBy},
                N'Alex Adviser', SYSDATETIMEOFFSET(), {withdrawnBy},
                {(withdrawnBy == "NULL" ? "NULL, NULL" : "SYSDATETIMEOFFSET(), N'Wrong person.'")}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A document a verification of tenant <c>a</c> rests on.</summary>
    private static string DueDiligenceVerificationDocumentRow(
        string verification = "@a_ddverification", string document = "@a_dddocument") => $"""
        INSERT INTO [DueDiligenceVerificationDocuments] ([VerificationId], [DocumentId], [TenantId])
        VALUES ({verification}, {document}, @a_tenant);

        """;

    /// <summary>A read of a copy of a document of tenant <c>a</c>.</summary>
    private static string DueDiligenceDocumentReadRow(
        string document = "@a_dddocument", string file = "@a_ddfile", string readBy = "@a_adviser") => $"""
        INSERT INTO [DueDiligenceDocumentReads] ([TenantId], [DocumentId], [FileId], [Kind], [ReadByUserId], [ReadAt])
        VALUES (@a_tenant, {document}, {file}, 1, {readBy}, SYSDATETIMEOFFSET());

        """;

    /// <summary>Version 1 of the risk questionnaire of each tenant (<c>@{prefix}_rqversion</c>) with a profile
    /// (<c>@{prefix}_rqprofile</c>), a question (<c>@{prefix}_rqquestion</c>) and an answer (<c>@{prefix}_rqanswer</c>), and an
    /// assessment of its Customer (<c>@{prefix}_rpassessment</c>; script 0095).</summary>
    private static string RiskProfileRows() =>
        string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [RiskQuestionnaireVersions] ([TenantId], [Number], [Name], [Created], [CreatedBy])
            VALUES (@{prefix}_tenant, 1, N'Starting example', SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_rqversion int = SCOPE_IDENTITY();
            INSERT INTO [RiskQuestionnaireProfiles] ([TenantId], [VersionId], [Position], [Name], [ScoreFrom])
            VALUES (@{prefix}_tenant, @{prefix}_rqversion, 0, N'Defensive', 0);
            DECLARE @{prefix}_rqprofile int = SCOPE_IDENTITY();
            INSERT INTO [RiskQuestionnaireQuestions] ([TenantId], [VersionId], [Number], [Kind], [Text])
            VALUES (@{prefix}_tenant, @{prefix}_rqversion, 1, 0, N'What?');
            DECLARE @{prefix}_rqquestion int = SCOPE_IDENTITY();
            INSERT INTO [RiskQuestionnaireAnswers] ([TenantId], [QuestionId], [Number], [Text], [Score])
            VALUES (@{prefix}_tenant, @{prefix}_rqquestion, 1, N'That.', 0);
            DECLARE @{prefix}_rqanswer int = SCOPE_IDENTITY();

            """))
        + RiskProfileAssessmentRow() + "DECLARE @a_rpassessment int = SCOPE_IDENTITY();\n"
        + RiskProfileAssessmentRow().Replace("@a_", "@b_", StringComparison.Ordinal)
        + "DECLARE @b_rpassessment int = SCOPE_IDENTITY();\n";

    /// <summary>An assessment, with the reason and the withdrawal that its CHECKs ask for.</summary>
    private static string RiskProfileAssessmentRow(
        string customer = "@a_customer",
        string version = "@a_rqversion",
        string scoreProfile = "@a_rqprofile",
        string ceiling = "NULL",
        string workedOut = "@a_rqprofile",
        string profile = "@a_rqprofile",
        string recordedBy = "@a_adviser",
        string withdrawnBy = "NULL") => $"""
        INSERT INTO [RiskProfileAssessments]
            ([PublicId], [TenantId], [CustomerId], [VersionId], [StatedOn], [Score], [ScoreProfileId], [CeilingProfileId],
             [WorkedOutProfileId], [ProfileId], [Reason], [RecordedByUserId], [RecordedAt],
             [WithdrawnByUserId], [WithdrawnAt], [WithdrawalNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, {version}, '2026-12-23', 0, {scoreProfile}, {ceiling},
                {workedOut}, {profile}, CASE WHEN {profile} <> {workedOut} THEN N'Agreed.' END, {recordedBy}, SYSDATETIMEOFFSET(),
                {withdrawnBy}, CASE WHEN {withdrawnBy} IS NOT NULL THEN SYSDATETIMEOFFSET() END,
                CASE WHEN {withdrawnBy} IS NOT NULL THEN N'Twice.' END, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A fact find (<c>@{prefix}_factfind</c>) with version 1 (<c>@{prefix}_ffversion</c>) and a goal
    /// (<c>@{prefix}_ffgoal</c>) of the Customer of each tenant (script 0094).</summary>
    private static string FactFindRows() =>
        string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [FactFinds] ([TenantId], [CustomerId], [Created], [CreatedBy])
            VALUES (@{prefix}_tenant, @{prefix}_customer, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_factfind int = SCOPE_IDENTITY();
            INSERT INTO [FactFindVersions]
                ([TenantId], [FactFindId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@{prefix}_tenant, @{prefix}_factfind, 1, @{prefix}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ffversion int = SCOPE_IDENTITY();
            INSERT INTO [FactFindGoals] ([PublicId], [TenantId], [FactFindId], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_factfind, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ffgoal int = SCOPE_IDENTITY();

            """));

    private static string FactFindVersionRow(string factFind = "@a_factfind", string updatedBy = "@a_adviser") => $"""
        INSERT INTO [FactFindVersions]
            ([TenantId], [FactFindId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, {factFind}, 2, {updatedBy}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    private static string FactFindVersionGoalRow(string version = "@a_ffversion", string goal = "@a_ffgoal") => $"""
        INSERT INTO [FactFindVersionGoals] ([VersionId], [GoalId], [TenantId], [Position], [Name], [Importance])
        VALUES ({version}, {goal}, @a_tenant, 0, N'Retire at 65', 0);

        """;

    /// <summary><see cref="FactFindRows"/> and <see cref="RiskProfileRows"/> with an advice record in preparation
    /// (<c>@{prefix}_advice</c>) and a recommendation of it for a new account (<c>@{prefix}_recommendation</c>) of the Customer
    /// of each tenant (script 0097).</summary>
    private static string AdviceRows()
    {
        var own = AdviceRecordRow() + "DECLARE @a_advice int = SCOPE_IDENTITY();\n"
            + AdviceRecommendationRow() + "DECLARE @a_recommendation int = SCOPE_IDENTITY();\n";
        return FactFindRows() + RiskProfileRows() + own + own.Replace("@a_", "@b_", StringComparison.Ordinal);
    }

    /// <summary><see cref="AdviceRows"/> with version 1 of the projection assumptions of each tenant
    /// (<c>@{prefix}_assumptions</c>) and a projection of its advice record (<c>@{prefix}_projection</c>; script 0101).</summary>
    private static string ProjectionRows()
    {
        const string assumptions = """
            INSERT INTO [ProjectionAssumptionVersions]
                ([TenantId], [Number], [InflationPercent], [ContributionGrowthPercent], [SpendingReturnPercent], [Created], [CreatedBy])
            VALUES (@a_tenant, 1, 2, 3.5, 2.5, SYSDATETIMEOFFSET(), N'test');
            DECLARE @a_assumptions int = SCOPE_IDENTITY();

            """;
        var own = assumptions + AdviceProjectionRow() + "DECLARE @a_projection int = SCOPE_IDENTITY();\n";
        return AdviceRows() + own + own.Replace("@a_", "@b_", StringComparison.Ordinal);
    }

    /// <summary>A projection of an advice record of tenant <c>a</c>, with what a give keeps when it names a version of the
    /// assumptions.</summary>
    private static string AdviceProjectionRow(
        string record = "@a_advice", string goal = "@a_ffgoal", string assumptions = "NULL") => $"""
        INSERT INTO [AdviceProjections]
            ([TenantId], [AdviceRecordId], [Position], [GoalId], [CurrencyCode], [ReturnProfile],
             [AsOf], [Years], [AssumptionsVersionId], [ReturnPercent], [InflationPercent], [ContributionGrowthPercent],
             [SpendingReturnPercent], [StartingAmount], [StartingComplete], [Projected], [Comparison], [Created], [CreatedBy])
        VALUES (@a_tenant, {record}, 0, {goal}, 'NZD', N'Growth',
                {(assumptions == "NULL" ? "NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL" : $"'2026-12-29', 25, {assumptions}, 4.5, 2, 3.5, 2.5, 50000, 1, 326000, 0")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A no-new-advice decision of tenant <c>a</c> (script 0102); one argument names a row of the other tenant.</summary>
    private static string AdviceReviewDecisionRow(
        string customer = "@a_customer",
        string decidedBy = "@a_adviser",
        string factFindVersion = "NULL",
        string assessment = "NULL") => $"""
        INSERT INTO [AdviceReviewDecisions]
            ([PublicId], [TenantId], [CustomerId], [DecidedByUserId], [DecidedByName], [DecidedAt], [Note], [FactFindVersionId],
             [AssessmentId], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, {decidedBy}, N'Adviser', SYSDATETIMEOFFSET(), N'Nothing changes.', {factFindVersion},
                {assessment}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>An advice review reason of tenant <c>a</c> (script 0102), of the kind 9 unless another is named; one argument
    /// names a row of the other tenant.</summary>
    private static string AdviceReviewReasonRow(
        int kind = 9,
        string customer = "@a_customer",
        string raisedBy = "@a_adviser",
        string record = "NULL",
        string assignment = "NULL",
        string closedByRecord = "NULL",
        string closedByDecision = "NULL")
    {
        var closed = closedByRecord != "NULL" || closedByDecision != "NULL";
        return $"""
            INSERT INTO [AdviceReviewReasons]
                ([PublicId], [TenantId], [CustomerId], [Kind], [FactKey], [RaisedAt], [RaisedByUserId], [RaisedByName], [Note],
                 [AdviceRecordId], [AssignmentId], [Status], [ClosedHow], [ClosedAt], [ClosedBy], [ClosedByName],
                 [ClosedByAdviceRecordId], [ClosedByDecisionId], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, {customer}, {kind}, {(kind == 9 ? "NULL" : "N'key'")}, SYSDATETIMEOFFSET(),
                    {(kind == 9 ? $"{raisedBy}, N'Adviser', N'A note.'" : "NULL, NULL, NULL")}, {record}, {assignment},
                    {(closed ? $"1, {(closedByRecord != "NULL" ? 0 : 3)}, SYSDATETIMEOFFSET(), N'someone', N'Adviser'" : "0, NULL, NULL, NULL, NULL")},
                    {closedByRecord}, {closedByDecision}, SYSDATETIMEOFFSET(), N'test');

            """;
    }

    /// <summary>An advice line of an assignment of tenant <c>a</c> (script 0098); one argument names a row of the other
    /// tenant.</summary>
    private static string AssignmentAdviceLinkRow(
        string assignment = "@a_assignment",
        string recommendation = "NULL",
        string linkedBy = "@a_adviser") => $"""
        INSERT INTO [AssignmentAdviceLinks]
            ([TenantId], [AssignmentId], [RecommendationId], [Note], [LinkedByUserId], [LinkedByName], [LinkedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, {assignment}, {recommendation}, N'A note.', {linkedBy}, N'Adviser', SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>Version 1 of the disclosure statement of each tenant (<c>@{prefix}_statement</c>) and of the statement of its
    /// Adviser (<c>@{prefix}_adviserstatement</c>), and a disclosure line of its Customer (<c>@{prefix}_disclosure</c>; script
    /// 0099).</summary>
    private static string DisclosureRows()
    {
        const string own = """
            INSERT INTO [DisclosureStatementVersions] ([TenantId], [Number], [Created], [CreatedBy])
            VALUES (@a_tenant, 1, SYSDATETIMEOFFSET(), N'test');
            DECLARE @a_statement int = SCOPE_IDENTITY();

            """;
        var rows = own + AdviserStatementRow() + "DECLARE @a_adviserstatement int = SCOPE_IDENTITY();\n"
            + DisclosureLineRow() + "DECLARE @a_disclosure int = SCOPE_IDENTITY();\n";
        return rows + rows.Replace("@a_", "@b_", StringComparison.Ordinal);
    }

    private static string AdviserStatementRow(string adviser = "@a_adviser", string writtenBy = "@a_adviser") => $"""
        INSERT INTO [AdviserStatementVersions]
            ([TenantId], [AdviserId], [Number], [FinancialAdviser], [ChangedIn], [WrittenByUserId], [WrittenByName], [WrittenAt],
             [Created], [CreatedBy])
        VALUES (@a_tenant, {adviser}, 1, 1, 1, {writtenBy}, N'Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A disclosure line, with the acknowledgement and the withdrawal that its CHECKs ask for.</summary>
    private static string DisclosureLineRow(
        string customer = "@a_customer",
        string statement = "@a_statement",
        string adviserStatement = "NULL",
        string recordedBy = "@a_adviser",
        string acknowledgedBy = "NULL",
        string withdrawnBy = "NULL") => $"""
        INSERT INTO [DisclosureLines]
            ([PublicId], [TenantId], [CustomerId], [GivenOn], [Channel], [InWriting], [StatementVersionId],
             [AdviserStatementVersionId], [AdviserName], [RecordedByUserId], [RecordedByName], [RecordedAt],
             [AcknowledgedOn], [AcknowledgedChannel], [AcknowledgedByUserId], [AcknowledgedByName], [AcknowledgedAt],
             [WithdrawnByUserId], [WithdrawnByName], [WithdrawnAt], [WithdrawalNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, '2026-12-23', 3, 1, {statement},
                {adviserStatement}, {(adviserStatement == "NULL" ? "NULL" : "N'Adviser'")}, {recordedBy}, N'Adviser', SYSDATETIMEOFFSET(),
                {(acknowledgedBy == "NULL" ? "NULL, NULL, NULL, NULL, NULL" : $"'2026-12-24', 3, {acknowledgedBy}, N'Adviser', SYSDATETIMEOFFSET()")},
                {(withdrawnBy == "NULL" ? "NULL, NULL, NULL, NULL" : $"{withdrawnBy}, N'Adviser', SYSDATETIMEOFFSET(), N'Twice.'")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>An advice record: 0 in preparation, 1 given or 2 withdrawn, with what its CHECKs ask for.</summary>
    private static string AdviceRecordRow(
        int status = 0,
        string customer = "@a_customer",
        string updatedBy = "@a_adviser",
        string givenBy = "@a_adviser",
        string adviser = "@a_adviser",
        string withdrawnBy = "@a_adviser",
        string replaces = "NULL",
        string factFindVersion = "NULL",
        string assessment = "NULL") => $"""
        INSERT INTO [AdviceRecords]
            ([PublicId], [TenantId], [CustomerId], [Status], [Title], [ScopeText], [ScopeExplainedOn], [ReplacesAdviceRecordId],
             [UpdatedByUserId], [UpdatedAt], [GivenOn], [GivenChannel], [GivenAt], [GivenByUserId], [GivenByName], [AdviserUserId],
             [AdviserName], [FactFindVersionId], [AssessmentId], [ProfileName], [NetWorthJson], [WithdrawnByUserId],
             [WithdrawnByName], [WithdrawnAt], [WithdrawalNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, {status}, N'Savings', N'An investment plan.', '2026-12-23', {replaces},
                {updatedBy}, SYSDATETIMEOFFSET(),
                {(status == 0 ? "NULL, NULL, NULL, NULL, NULL, NULL, NULL" : $"'2026-12-29', 3, SYSDATETIMEOFFSET(), {givenBy}, N'Adviser', {adviser}, N'Adviser'")},
                {factFindVersion}, {assessment}, {(assessment == "NULL" ? "NULL" : "N'Growth'")}, {(status == 0 ? "NULL" : $"N'{EmptyJson}'")},
                {(status == 2 ? $"{withdrawnBy}, N'Adviser', SYSDATETIMEOFFSET(), N'Twice.'" : "NULL, NULL, NULL, NULL")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    private static string AdviceRecommendationRow(
        string record = "@a_advice", string account = "NULL", string portfolio = "@a_portfolio", string heldPortfolio = "NULL") => $"""
        INSERT INTO [AdviceRecommendations]
            ([PublicId], [TenantId], [AdviceRecordId], [Position], [AccountId], [Action], [PortfolioId], [HeldPortfolioId],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {record}, (SELECT COUNT(*) FROM [AdviceRecommendations] WHERE [AdviceRecordId] = {record}),
                {account}, 0, {portfolio}, {heldPortfolio}, SYSDATETIMEOFFSET(), N'test');

        """;

    private static string AdviceDecisionRow(string record = "@a_advice", string recordedBy = "@a_adviser") => $"""
        INSERT INTO [AdviceDecisions]
            ([TenantId], [AdviceRecordId], [Outcome], [DecidedOn], [Channel], [Understanding], [RecordedByUserId],
             [RecordedByName], [RecordedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, {record}, 0, '2026-12-31', 1, N'In their own words.', {recordedBy}, N'Adviser', SYSDATETIMEOFFSET(),
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A due diligence record of the Customer of each tenant, in <c>@a_ddrecord</c> and <c>@b_ddrecord</c>
    /// (script 0082).</summary>
    private static string DueDiligenceRecordRows() =>
        string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [DueDiligenceRecords] ([TenantId], [CustomerId], [HolderKind], [Created], [CreatedBy])
            VALUES (@{prefix}_tenant, @{prefix}_customer, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddrecord int = SCOPE_IDENTITY();

            """));

    /// <summary><see cref="DueDiligenceRecordRows"/> with submission 1 (<c>@{prefix}_ddsubmission</c>) and the Customer
    /// party (<c>@{prefix}_ddparty</c>) of each record.</summary>
    private static string DueDiligenceRows() =>
        DueDiligenceRecordRows() + string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [DueDiligenceSubmissions]
                ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
            VALUES (@{prefix}_tenant, @{prefix}_ddrecord, 1, @{prefix}_adviser, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddsubmission int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddrecord, 0, 0, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_ddparty int = SCOPE_IDENTITY();
            INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId])
            VALUES (@{prefix}_ddsubmission, @{prefix}_ddparty, @{prefix}_tenant);

            """));

    /// <summary>Submission 2 of a record of tenant <c>a</c>; the optional columns point at the parent under test.</summary>
    private static string DueDiligenceSubmissionRow(string record = "@a_ddrecord", string updatedBy = "@a_adviser") => $"""
        INSERT INTO [DueDiligenceSubmissions]
            ([TenantId], [RecordId], [Number], [UpdatedByUserId], [UpdatedAt], [Created], [CreatedBy])
        VALUES (@a_tenant, {record}, 2, {updatedBy}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>Submission 2 of a record of tenant <c>a</c> in <paramref name="status"/>, with the columns that status
    /// needs; the optional columns point at the parent under test (script 0084).</summary>
    private static string DueDiligenceDecidedSubmissionRow(
        int status,
        string submittedBy = "@a_adviser",
        string returnedBy = "@a_adviser",
        string decidedBy = "@a_adviser",
        string adviser = "@a_adviser",
        string discardedBy = "@a_adviser")
    {
        var submitted = status is 1 or 2 or 3;
        var decided = status is 2 or 3;
        var returned = status == 0;
        var discarded = status == 4;
        return "INSERT INTO [DueDiligenceSubmissions]\n"
            + "    ([TenantId], [RecordId], [Number], [Status], [UpdatedByUserId], [UpdatedAt],\n"
            + "     [SubmittedByUserId], [SubmittedByName], [SubmittedAt],\n"
            + "     [ReturnedByUserId], [ReturnedByName], [ReturnedAt], [ReturnNote],\n"
            + "     [DecidedByUserId], [DecidedByName], [DecidedAt], [DecisionNote], [AdviserUserId], [AdviserName],\n"
            + "     [DiscardedByUserId], [DiscardedAt], [Created], [CreatedBy])\n"
            + $"VALUES (@a_tenant, @a_ddrecord, 2, {status}, @a_adviser, SYSDATETIMEOFFSET(),\n"
            + (submitted ? $"    {submittedBy}, N'Adviser', SYSDATETIMEOFFSET(),\n" : "    NULL, NULL, NULL,\n")
            + (returned ? $"    {returnedBy}, N'Adviser', SYSDATETIMEOFFSET(), N'Note.',\n" : "    NULL, NULL, NULL, NULL,\n")
            + (decided
                ? $"    {decidedBy}, N'Admin', SYSDATETIMEOFFSET(), N'Note.', {adviser}, N'Adviser',\n"
                : "    NULL, NULL, NULL, NULL, NULL, NULL,\n")
            + (discarded ? $"    {discardedBy}, SYSDATETIMEOFFSET(),\n" : "    NULL, NULL,\n")
            + "    SYSDATETIMEOFFSET(), N'test');\n";
    }

    /// <summary>A verification a submission of tenant <c>a</c> rests on (script 0084).</summary>
    private static string DueDiligenceSubmissionVerificationRow(
        string submission = "@a_ddsubmission", string verification = "@a_ddverification") => $"""
        INSERT INTO [DueDiligenceSubmissionVerifications] ([SubmissionId], [VerificationId], [TenantId])
        VALUES ({submission}, {verification}, @a_tenant);

        """;

    /// <summary>A lifted restriction of a Customer of tenant <c>a</c>; the optional columns point at the parent under
    /// test (script 0084).</summary>
    private static string CustomerRestrictionRow(
        string customer = "@a_customer", string setBy = "@a_adviser", string liftedBy = "@a_adviser") => $"""
        INSERT INTO [CustomerRestrictions]
            ([PublicId], [TenantId], [CustomerId], [Reason], [SetByUserId], [SetByName], [SetAt],
             [LiftedByUserId], [LiftedByName], [LiftedAt], [LiftNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, N'Reason.', {setBy}, N'Adviser', SYSDATETIMEOFFSET(),
                {liftedBy}, N'Adviser', SYSDATETIMEOFFSET(), N'Lifted.', SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A withdrawn end of the business relationship of tenant <c>a</c>; the optional columns point at the parent
    /// under test (script 0091).</summary>
    private static string RelationshipEndRow(
        string customer = "@a_customer", string recordedBy = "@a_adviser", string withdrawnBy = "@a_adviser") => $"""
        INSERT INTO [BusinessRelationshipEnds]
            ([PublicId], [TenantId], [CustomerId], [EndedOn], [Note], [RecordedByUserId], [RecordedByName], [RecordedAt],
             [WithdrawnByUserId], [WithdrawnByName], [WithdrawnAt], [WithdrawalNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {customer}, '2027-08-14', N'Ended.', {recordedBy}, N'Admin', SYSDATETIMEOFFSET(),
                {withdrawnBy}, N'Admin', SYSDATETIMEOFFSET(), N'Withdrawn.', SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A record of a file made of the Customer of tenant <c>a</c>; the optional columns point at the parent under
    /// test (script 0091).</summary>
    private static string FileExportRow(
        string customer = "@a_customer", string madeBy = "@a_adviser", string? reliance = null) => reliance is null
        ? $"""
          INSERT INTO [DueDiligenceFileExports]
              ([PublicId], [TenantId], [CustomerId], [MadeByUserId], [MadeByName], [MadeAt], [Reason], [WithCopies],
               [CopiesIncluded], [CopiesMissing], [Created], [CreatedBy])
          VALUES (NEWID(), @a_tenant, {customer}, {madeBy}, N'Admin', SYSDATETIMEOFFSET(), N'Notice.', 0, 0, 0,
                  SYSDATETIMEOFFSET(), N'test');

          """
        : $"""
          INSERT INTO [DueDiligenceFileExports]
              ([PublicId], [TenantId], [CustomerId], [MadeByUserId], [MadeByName], [MadeAt], [Reason], [WithCopies],
               [CopiesIncluded], [CopiesMissing], [Form], [RelianceArrangementId], [RelianceFirmName], [Created], [CreatedBy])
          VALUES (NEWID(), @a_tenant, {customer}, {madeBy}, N'Admin', SYSDATETIMEOFFSET(), N'Notice.', 0, 0, 0,
                  {reliance}, SYSDATETIMEOFFSET(), N'test');

          """;

    /// <summary>An inward arrangement of each tenant, in <c>@{prefix}_arrangement</c> (script 0093).</summary>
    private static string RelianceArrangementRows() =>
        string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [RelianceArrangements]
                ([PublicId], [TenantId], [Direction], [Basis], [FirmName], [Country], [AgreedOn], [Note],
                 [CreatedByUserId], [CreatedByName], [CreatedAt], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, 0, 0, N'Kauri Wealth Limited', 'NZ', '2027-03-01', N'Checked.',
                    @{prefix}_adviser, N'Morgan', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_arrangement int = SCOPE_IDENTITY();

            """));

    /// <summary>An arrangement of tenant <c>a</c>; the optional columns point at the parent under test (script
    /// 0093).</summary>
    private static string RelianceArrangementRow(string createdBy = "@a_adviser", string endedBy = "NULL") => $"""
        INSERT INTO [RelianceArrangements]
            ([PublicId], [TenantId], [Direction], [Basis], [FirmName], [Country], [AgreedOn], [Note],
             [CreatedByUserId], [CreatedByName], [CreatedAt], [EndedOn], [EndedByUserId], [EndedByName], [EndedAt],
             [EndNote], [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, 0, 0, N'Kauri Wealth Limited', 'NZ', '2027-03-01', N'Checked.',
                {createdBy}, N'Morgan', SYSDATETIMEOFFSET(),
                {(endedBy == "NULL" ? "NULL, NULL, NULL, NULL, NULL" : $"'2027-09-30', {endedBy}, N'Morgan', SYSDATETIMEOFFSET(), N'Gone.'")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A verification by reliance of a party of tenant <c>a</c> with its records requested and received; the
    /// optional columns point at the parent under test (script 0093).</summary>
    private static string RelianceVerificationRow(
        string arrangement = "@a_arrangement", string requestedBy = "@a_adviser", string receivedBy = "@a_adviser") => $"""
        INSERT INTO [DueDiligenceVerifications]
            ([PublicId], [TenantId], [PartyId], [SubmissionId], [Method], [VerifiesName], [VerifiesDateOfBirth],
             [DateOfBirth], [VerifiedOn], [VerifiedByUserId], [VerifiedByName], [RecordedAt],
             [RelianceArrangementId], [RelianceFirmName],
             [RecordsRequestedOn], [RecordsRequestedByUserId], [RecordsRequestedByName], [RecordsRequestedAt],
             [RecordsReceivedOn], [RecordsReceivedByUserId], [RecordsReceivedByName], [RecordsReceivedAt],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, @a_ddparty, @a_ddsubmission, 4, 0, 1, '1984-03-17', '2027-03-02', @a_adviser,
                N'Alex Adviser', SYSDATETIMEOFFSET(), {arrangement}, N'Kauri Wealth Limited',
                '2027-03-10', {requestedBy}, N'Alex Adviser', SYSDATETIMEOFFSET(),
                '2027-03-12', {receivedBy}, N'Alex Adviser', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A related person of the record of each tenant (<c>@{prefix}_ddrelated</c>), and a row that puts one in a
    /// submission of tenant <c>a</c>; the optional columns point at the parent under test (script 0088).</summary>
    private static string DueDiligenceSubmissionPartyRow(
        string submission = "@a_ddsubmission", string party = "@a_ddrelated") =>
        RelatedPartyRows("ddrelated", kind: 0) + $"""
        INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId], [PositionDirector])
        VALUES ({submission}, {party}, @a_tenant, 1);

        """;

    /// <summary>A related entity of the record of each tenant (<c>@{prefix}_ddentity</c>), in submission 1 of tenant
    /// <c>a</c>, and the particulars of an entity in a submission of tenant <c>a</c>; the optional columns point at the
    /// parent under test (script 0088).</summary>
    private static string DueDiligenceEntityParticularsRow(
        string submission = "@a_ddsubmission", string party = "@a_ddentity") =>
        RelatedPartyRows("ddentity", kind: 1) + $"""
        INSERT INTO [DueDiligenceSubmissionParties] ([SubmissionId], [PartyId], [TenantId], [PositionShareholder])
        VALUES (@a_ddsubmission, @a_ddentity, @a_tenant, 1);
        INSERT INTO [DueDiligenceEntityParticulars] ([SubmissionId], [PartyId], [TenantId], [LegalName])
        VALUES ({submission}, {party}, @a_tenant, N'Example Holdings Limited');

        """;

    private static string RelatedPartyRows(string name, int kind) =>
        string.Concat(new[] { "a", "b" }.Select(prefix => $"""
            INSERT INTO [DueDiligenceParties] ([PublicId], [TenantId], [RecordId], [Kind], [Role], [Created], [CreatedBy])
            VALUES (NEWID(), @{prefix}_tenant, @{prefix}_ddrecord, {kind}, 1, SYSDATETIMEOFFSET(), N'test');
            DECLARE @{prefix}_{name} int = SCOPE_IDENTITY();

            """));

    /// <summary>The particulars of a party in a submission of tenant <c>a</c>.</summary>
    private static string DueDiligenceParticularsRow(string submission = "@a_ddsubmission", string party = "@a_ddparty") => $"""
        INSERT INTO [DueDiligencePersonParticulars] ([SubmissionId], [PartyId], [TenantId], [FamilyName])
        VALUES ({submission}, {party}, @a_tenant, N'Lee');

        """;

    /// <summary>A Scheduled advisory fee run of tenant <paramref name="prefix"/> for a charge, in
    /// <c>@{prefix}_crun</c> (script 0070).</summary>
    private static string AdvisoryFeeChargeRunRow(string prefix) => $"""
        INSERT INTO [AdvisoryFeeRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysAccrued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, '2026-11-24', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_crun int = SCOPE_IDENTITY();

        """;

    /// <summary>An advisory fee charge in <c>@acharge</c> (script 0071), of tenant <c>a</c> unless
    /// <paramref name="tenant"/> names the other; one argument names a row of the other tenant.</summary>
    private static string AdvisoryFeeChargeRow(
        string tenant = "@a_tenant", string account = "@a_brokerage", string run = "@a_crun") => $"""
        INSERT INTO [AdvisoryFeeCharges]
            ([PublicId], [TenantId], [AccountId], [AdvisoryFeeRunId], [Currency], [PeriodFrom], [PeriodTo], [Days], [AverageValue],
             [AccruedAmount], [Amount], [ChargedAt], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {account}, {run}, 'NZD', '2026-10-01', '2026-10-31', 31, 1000, 0.84931506, 0.85,
                SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');
        DECLARE @acharge int = SCOPE_IDENTITY();

        """;

    /// <summary>An NZD advisory fee schedule of tenant <paramref name="prefix"/> in <c>@{prefix}_afschedule</c> (script 0070).</summary>
    private static string AdvisoryFeeScheduleRow(string prefix) => $"""
        INSERT INTO [AdvisoryFeeSchedules] ([PublicId], [TenantId], [Currency], [EffectiveFrom], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, 'NZD', '2026-01-18', SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_afschedule int = SCOPE_IDENTITY();

        """;

    /// <summary>A Scheduled advisory fee run of tenant <paramref name="prefix"/> in <c>@{prefix}_afrun</c> (script 0070).</summary>
    private static string AdvisoryFeeRunRow(string prefix) => $"""
        INSERT INTO [AdvisoryFeeRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysAccrued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, '2026-11-24', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_afrun int = SCOPE_IDENTITY();

        """;

    /// <summary>An advisory fee accrual of tenant <c>a</c> on <c>@svaluation</c> (script 0070); one argument names a row
    /// of the other tenant.</summary>
    private static string AdvisoryFeeAccrualRow(
        string account = "@a_brokerage", string schedule = "@a_afschedule", string run = "@a_afrun", string charge = "NULL") => $"""
        INSERT INTO [AdvisoryFeeAccruals]
            ([TenantId], [AccountId], [AccrualDate], [StoredValuationId], [Value], [Complete], [AdvisoryFeeScheduleId],
             [EffectiveRatePercent], [Amount], [AdvisoryFeeRunId], [AccruedAt], [AdvisoryFeeChargeId])
        VALUES (@a_tenant, {account}, '2026-11-24', @svaluation, 1000, 1, {schedule}, 1, 0.02739726, {run}, SYSDATETIMEOFFSET(), {charge});

        """;

    /// <summary>A close date change of tenant <c>a</c> by <paramref name="person"/> (script 0067).</summary>
    private static string CloseDateChangeRow(string person = "@a_adviser") => $"""
        INSERT INTO [CloseDateChanges]
            ([PublicId], [TenantId], [Kind], [ClosedThroughBefore], [ClosedThroughAfter], [Note], [ChangedByUserId], [ChangedAt],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, 0, NULL, '2026-03-31', NULL, {person}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A ledger replay record in <c>@{prefix}_replay</c> (scripts 0064, 0065); one argument names a row of the
    /// other tenant.</summary>
    private static string LedgerReplayRow(
        string prefix = "a",
        string tenant = "@a_tenant",
        string account = "@a_brokerage",
        string instrument = "@a_instrument",
        string cause = "0",
        string causeTransaction = "NULL") => $"""
        INSERT INTO [LedgerReplays]
            ([PublicId], [TenantId], [AccountId], [InstrumentId], [Cause], [RanByUserId], [CauseTransactionId], [ReplayedAt], [Quantity],
             [CostCurrency], [CostBefore], [CostAfter], [ProjectionQuantityBefore], [ProjectionCostBefore], [RestatedLegs], [Created],
             [CreatedBy])
        VALUES (NEWID(), {tenant}, {account}, {instrument}, {cause}, @a_adviser, {causeTransaction}, SYSDATETIMEOFFSET(), 1, 'USD', 20,
                10, 1, 20, 1, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_replay int = SCOPE_IDENTITY();

        """;

    /// <summary>A restated leg of tenant <c>a</c> (script 0064).</summary>
    private static string LedgerReplayLegRow(string replay = "@a_replay", string transaction = "@a_buy") => $"""
        INSERT INTO [LedgerReplayLegs] ([TenantId], [LedgerReplayId], [TransactionId], [CostBefore], [CostAfter])
        VALUES (@a_tenant, {replay}, {transaction}, -20, -10);

        """;

    /// <summary>A Scheduled valuation run of tenant <paramref name="prefix"/> in <c>@{prefix}_vrun</c> (script 0059).</summary>
    private static string ValuationRunRow(string prefix) => $"""
        INSERT INTO [ValuationRuns]
            ([PublicId], [TenantId], [ThroughDate], [Trigger], [RanByUserId], [StartedAt], [AccountsProcessed], [AccountsFailed],
             [DaysValued], [DaysIncomplete], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, '2026-11-24', 0, NULL, SYSDATETIMEOFFSET(), 0, 0, 0, 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_vrun int = SCOPE_IDENTITY();

        """;

    /// <summary>An empty stored valuation in <c>@svaluation</c> (script 0059); one argument names a row of the other
    /// tenant.</summary>
    private static string StoredValuationRow(
        string tenant = "@a_tenant", string account = "@a_brokerage", string run = "@a_vrun") => $"""
        INSERT INTO [StoredValuations]
            ([TenantId], [AccountId], [ValuationDate], [Currency], [Cash], [HoldingsValue], [Total], [Complete], [UnvaluedCount],
             [ValuationRunId], [ValuedAt])
        VALUES ({tenant}, {account}, '2026-11-24', 'NZD', 0, 0, 0, 1, 0, {run}, SYSDATETIMEOFFSET());
        DECLARE @svaluation bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A <c>NoPrice</c> line of tenant <c>a</c> on <c>@svaluation</c> (script 0059).</summary>
    private static string StoredValuationLineRow(string instrument = "@a_instrument") => $"""
        INSERT INTO [StoredValuationLines] ([TenantId], [StoredValuationId], [InstrumentId], [Quantity], [LedgerQuantity], [Status])
        VALUES (@a_tenant, @svaluation, {instrument}, 1, 1, 1);

        """;

    /// <summary>A report batch in <c>@rbatch</c> (script 0077): Manual with a person, or Scheduled with a schedule.</summary>
    private static string ReportBatchRow(
        string tenant = "@a_tenant", string schedule = "NULL", string triggeredBy = "@a_adviser") => $"""
        INSERT INTO [ReportBatches]
            ([PublicId], [TenantId], [ReportId], [ScheduleId], [TriggerKind], [ParametersJson], [TriggeredByUserId], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, @report, {schedule}, {(schedule == "NULL" ? "N'Manual'" : "N'Scheduled'")}, N'{EmptyJson}', {triggeredBy},
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @rbatch int = SCOPE_IDENTITY();

        """;

    /// <summary>A queued report execution in <c>@rexecution</c>.</summary>
    private static string ReportExecutionRow(string tenant = "@a_tenant") => $"""
        INSERT INTO [ReportExecutions] ([PublicId], [ReportId], [TenantId], [TriggerKind], [Status], [ParametersJson], [Created], [CreatedBy])
        VALUES (NEWID(), @report, {tenant}, N'Scheduled', N'Queued', N'{EmptyJson}', SYSDATETIMEOFFSET(), N'test');
        DECLARE @rexecution int = SCOPE_IDENTITY();

        """;

    /// <summary>An item of tenant <c>a</c> on <c>@rbatch</c> naming <c>@rexecution</c> (script 0077).</summary>
    private static string ReportBatchItemRow(string customer = "@a_customer") => $"""
        INSERT INTO [ReportBatchItems] ([TenantId], [BatchId], [CustomerId], [ExecutionId])
        VALUES (@a_tenant, @rbatch, {customer}, @rexecution);

        """;

    /// <summary>An adjustment request of tenant <c>a</c> (script 0058); one argument names a row of the other tenant.</summary>
    private static string AdjustmentRequestRow(
        string account = "@a_brokerage",
        string instrument = "NULL",
        string status = "0",
        string requestedBy = "@a_adviser",
        string decidedBy = "NULL",
        string transaction = "NULL") => $"""
        INSERT INTO [AdjustmentRequests]
            ([PublicId], [TenantId], [AccountId], [Reason], [Memo], [CashAmount], [InstrumentId], [QuantityChange], [CostChange],
             [Status], [RequestedByUserId], [RequestedAt], [DecisionAction], [DecisionByUserId], [DecisionAt], [TransactionId],
             [Created], [CreatedBy])
        VALUES (NEWID(), @a_tenant, {account}, 0, N'Correction', -5, {instrument},
                {(instrument == "NULL" ? "NULL" : "1")}, {(instrument == "NULL" ? "NULL" : "0")},
                {status}, {requestedBy}, SYSDATETIMEOFFSET(), {(status == "0" ? "NULL" : status)}, {decidedBy},
                {(decidedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {transaction}, SYSDATETIMEOFFSET(), N'test');

        """;

    private static readonly string[] ReplacedForeignKeys =
    [
        "FK_Users_Users_AdviserId",
        "FK_Accounts_Users_CustomerId",
        "FK_Holdings_Accounts_AccountId",
        "FK_Holdings_Instruments_InstrumentId",
        "FK_Transactions_Transactions_OriginalTransactionId",
        "FK_Transactions_Transactions_ReversedByTransactionId",
        "FK_TransactionCashLegs_Transactions_TransactionId",
        "FK_TransactionCashLegs_Accounts_AccountId",
        "FK_TransactionSecurityLegs_Transactions_TransactionId",
        "FK_TransactionSecurityLegs_Accounts_AccountId",
        "FK_TransactionSecurityLegs_Instruments_InstrumentId",
        "FK_TransactionFxDetails_Transactions_TransactionId",
        "FK_PortfolioLines_Portfolios_PortfolioId",
        "FK_PortfolioLines_Instruments_InstrumentId",
        "FK_AccountPortfolioAssignments_Accounts_AccountId",
        "FK_AccountPortfolioAssignments_Portfolios_PortfolioId",
        "FK_ReportExecutions_ReportSchedules_ScheduleId",
        "FK_ReportExecutions_Users_TriggeredByUserId"
    ];

    private static readonly string[] Parents =
        ["Users", "Accounts", "Instruments", "Transactions", "Portfolios", "ReportSchedules", "TradeFeeSchedules", "TransactionCashLegs", "NominatedBankAccounts", "Withdrawals", "BankStatementLines", "BankReconciliations", "InterestRateSchedules", "CorporateActions", "Orders", "ClientMoneyAccounts", "TradeSettlements", "AccountPortfolioAssignments", "Rebalances", "MigrationBatches", "MigrationBatchEntries", "SafekeepingAccounts", "OrderFills", "InKindTransfers", "CustodyMovements", "CustodianReconciliations", "AdjustmentRequests", "ValuationRuns", "StoredValuations", "LedgerReplays", "CloseDateChanges", "AdvisoryFeeSchedules", "AdvisoryFeeRuns", "AdvisoryFeeCharges", "ReportExecutions", "ReportBatches", "DueDiligenceRecords", "DueDiligenceSubmissions", "DueDiligenceParties", "DueDiligenceDocuments", "DueDiligenceDocumentFiles", "DueDiligenceVerifications", "DueDiligenceDocumentReads", "CustomerRestrictions", "DueDiligenceScreenings", "DueDiligenceScreeningHits", "DueDiligenceNoUpdateDecisions", "DueDiligenceReviewReasons", "DueDiligenceIdentityChecks", "MonitoringAlerts", "SuspicionRecords", "BusinessRelationshipEnds", "DueDiligenceFileExports", "RelianceArrangements", "FactFinds", "FactFindVersions", "FactFindGoals", "RiskQuestionnaireVersions", "RiskQuestionnaireProfiles", "RiskQuestionnaireQuestions", "RiskQuestionnaireAnswers", "RiskProfileAssessments", "AdviceRecords", "AdviceRecommendations", "DisclosureStatementVersions", "AdviserStatementVersions", "DisclosureLines", "ProjectionAssumptionVersions", "AdviceProjections", "AdviceReviewDecisions", "AdviceReviewReasons", "ManagedFunds", "FundValuations", "CorporateActionEntitlements", "UnitPricingSettings", "UnitPrices", "DealingInstructions", "DealingSettlements", "ManagementFeeRates", "FundExpenses", "FundChargeAccruals", "FundChargePayments", "FirmBankAccounts", "PricingErrors", "PricingErrorDays", "PricingErrorCompensationLines", "StoredValuationLines", "FundTaxSettings", "FundIncomes", "FundIncomeLines", "CustomerInvestorRateNotices", "FundAttributions", "FundTaxQuarters", "FundTaxLines", "FundTaxPayments", "InlandRevenueFiles", "FundUpdateSettings", "FundTargetInvestmentMixes", "FundUpdateReleases", "FundLimitChecks", "FundLimitBreaches"];

    /// <summary>A safekeeping account of tenant <paramref name="prefix"/> in <c>@{prefix}_safekeeping</c> (script 0055).</summary>
    /// <summary>An effective Manual dividend; the optional columns point at the parent under test.</summary>
    private static string DividendRow(
        string tenant = "@a_tenant",
        string instrument = "@a_instrument",
        string receiptLine = "NULL",
        string safekeeping = "NULL",
        string movement = "NULL",
        string releasedBy = "NULL") => $"""
        INSERT INTO [CorporateActions]
            ([PublicId], [TenantId], [InstrumentId], [Kind], [AmountPerShare], [TaxSource], [ImputationCreditPerShare],
             [ForeignTaxRatePercent], [ExDate], [Origin], [Status], [EffectiveAt], [ReceiptLineId], [ReceivedAmount],
             [ElectionStatus], [SafekeepingAccountId], [SharesMovementId], [SharesReceived], [ReleasedByUserId], [ReleasedAt],
             [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {instrument}, 3, 0.72, 0, 0, 0, '2026-12-01', 0, 1, SYSDATETIMEOFFSET(), {receiptLine},
                {(receiptLine == "NULL" ? "NULL" : "103")}, {(safekeeping == "NULL" && movement == "NULL" ? "NULL" : "2")},
                {safekeeping}, {movement}, {(movement == "NULL" ? "NULL" : "2.68")}, {releasedBy},
                {(releasedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>The dividend of <see cref="DividendRow"/>, the last row that was inserted, ended by two people (script 0115).</summary>
    private static string EndedDividend(string proposedBy, string endedBy) => $"""
        UPDATE [CorporateActions]
        SET [EndReason] = N'Cancelled', [EndProposedByUserId] = {proposedBy}, [EndProposedAt] = SYSDATETIMEOFFSET(),
            [EndedByUserId] = {endedBy}, [EndedAt] = SYSDATETIMEOFFSET()
        WHERE [Id] = SCOPE_IDENTITY();

        """;

    private static string DividendDetailRow(string transaction = "@a_buy", string instrument = "@a_instrument") => $"""
        INSERT INTO [TransactionDividendDetails]
            ([TransactionId], [TenantId], [InstrumentId], [Quantity], [AmountPerShare], [Currency], [TaxSource], [ImputationCredit], [ExDate])
        VALUES ({transaction}, @a_tenant, {instrument}, 100, 0.72, 'USD', 0, 28, '2026-12-01');

        """;

    private static string SafekeepingRow(string prefix) => $"""
        INSERT INTO [SafekeepingAccounts]
            ([PublicId], [TenantId], [Currency], [CustodianName], [AccountName], [AccountNumber], [CustodianConnection], [IsActive], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, 'USD', N'Simulator Custody', N'Nominees', N'SK-' + LEFT(CONVERT(nvarchar(36), NEWID()), 12),
                N'simulator', 0, SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_safekeeping int = SCOPE_IDENTITY();

        """;

    /// <summary>An in-kind transfer Out of tenant <c>a</c> in <c>@transfer</c> (script 0055); one argument names a row of
    /// the other tenant.</summary>
    private static string TransferRow(
        string tenant = "@a_tenant",
        string account = "@a_brokerage",
        string instrument = "@a_instrument",
        string status = "0",
        string requestedBy = "@a_adviser",
        string decidedBy = "NULL",
        string safekeeping = "NULL",
        string transaction = "NULL",
        string setAsideBy = "NULL") => $"""
        INSERT INTO [InKindTransfers]
            ([PublicId], [TenantId], [AccountId], [InstrumentId], [Direction], [Quantity], [Currency], [ChangesBeneficialOwner],
             [CounterpartyName], [CounterpartyAccount], [CounterpartyHolderName], [Status], [RequestedByUserId], [RequestedAt],
             [DecisionAction], [DecisionByUserId], [DecisionAt], [SafekeepingAccountId], [Attempts], [TransactionId], [CompletedAt],
             [SetAsideByUserId], [SetAsideAt], [SetAsideNote], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {account}, {instrument}, 1, 4, 'USD', 0,
                N'Harbour Brokers', N'HB-0044172', N'J Smith', {status}, {requestedBy}, SYSDATETIMEOFFSET(),
                {(decidedBy == "NULL" ? "NULL" : status == "4" ? "1" : "0")}, {decidedBy}, {(decidedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")},
                {safekeeping}, 1, {transaction}, {(transaction == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")},
                {setAsideBy}, {(setAsideBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {(setAsideBy == "NULL" ? "NULL" : "N'Never executed'")},
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @transfer int = SCOPE_IDENTITY();

        """;

    /// <summary>An order of tenant <paramref name="prefix"/> with one fill in <c>@{prefix}_fill</c> (scripts 0051, 0055).</summary>
    private static string FillRow(string prefix) => OrderRow(tenant: $"@{prefix}_tenant", account: $"@{prefix}_brokerage",
        instrument: $"@{prefix}_instrument", placedBy: $"@{prefix}_adviser") + $"""
        DECLARE @{prefix}_order int = SCOPE_IDENTITY();
        INSERT INTO [ExecutionReports] ([PublicId], [Connection], [OutsideId], [Kind], [ReceivedAt], [Status])
        VALUES (NEWID(), N'simulator', CONVERT(nvarchar(100), NEWID()), 0, SYSDATETIMEOFFSET(), 0);
        INSERT INTO [OrderFills] ([PublicId], [TenantId], [OrderId], [ExecutionReportId], [Quantity], [Price], [TradeDate], [SettlementDate], [Status])
        VALUES (NEWID(), @{prefix}_tenant, @{prefix}_order, SCOPE_IDENTITY(), 4, 100, '2026-11-23', '2026-11-25', 0);
        DECLARE @{prefix}_fill bigint = SCOPE_IDENTITY();

        """;

    /// <summary>A custody movement of tenant <c>a</c> on <c>@a_safekeeping</c> (script 0055); one argument names a row of
    /// the other tenant. <paramref name="method"/> sets <c>Matched</c> with that method.</summary>
    private static string MovementRow(
        string safekeeping = "@a_safekeeping",
        string instrument = "@a_instrument",
        string status = "0",
        string method = "NULL",
        string account = "NULL",
        string transaction = "NULL",
        string transfer = "NULL",
        string fill = "NULL",
        string corporateAction = "NULL",
        string lastActionBy = "NULL")
    {
        var stored = method == "NULL" ? status : "1";
        var reason = stored is "2" or "3" ? "0" : "NULL";
        return $"""
            INSERT INTO [CustodyMovements]
                ([PublicId], [TenantId], [SafekeepingAccountId], [Connection], [OutsideId], [Direction], [Kind], [Symbol], [Currency],
                 [InstrumentId], [Quantity], [SettlementDate], [ReceivedAt], [Status], [MatchMethod], [UnmatchedReason], [AccountId],
                 [TransactionId], [InKindTransferId], [OrderFillId], [CorporateActionId], [LastAction], [LastActionByUserId], [LastActionAt],
                 [LastActionNote], [Created], [CreatedBy])
            VALUES (NEWID(), @a_tenant, {safekeeping}, N'simulator', CONVERT(nvarchar(100), NEWID()), 0, 0, N'VTI', 'USD',
                    {instrument}, 4, '2026-11-24', SYSDATETIMEOFFSET(), {stored}, {method}, {reason}, {account},
                    {transaction}, {transfer}, {fill}, {corporateAction}, {(lastActionBy == "NULL" ? "NULL" : "0")}, {lastActionBy},
                    {(lastActionBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {(lastActionBy == "NULL" ? "NULL" : "N'Dealt with'")},
                    SYSDATETIMEOFFSET(), N'test');

            """;
    }

    /// <summary>A Manual custodian reconciliation run in <c>@crun</c> (script 0056).</summary>
    private static string CustodianRunRow(
        string tenant = "@a_tenant", string safekeeping = "@a_safekeeping", string ranBy = "@a_adviser") => $"""
        INSERT INTO [CustodianReconciliations]
            ([PublicId], [TenantId], [SafekeepingAccountId], [Currency], [Trigger], [RanAt], [RanByUserId], [Status], [PositionsAt],
             [BreakCount], [TimingCount], [AgreedCount], [TransfersInFlight], [FillsNotDelivered], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {safekeeping}, 'USD', 1, SYSDATETIMEOFFSET(), {ranBy}, 0, SYSDATETIMEOFFSET(), 0, 0, 1, 0, 0,
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @crun int = SCOPE_IDENTITY();

        """;

    /// <summary>An order of tenant <c>a</c> (script 0051); one argument names a row of the other tenant.</summary>
    private static string OrderRow(
        string tenant = "@a_tenant",
        string account = "@a_brokerage",
        string instrument = "@a_instrument",
        string schedule = "NULL",
        string placedBy = "@a_adviser",
        string cancelledBy = "NULL") => $"""
        INSERT INTO [Orders]
            ([PublicId], [TenantId], [AccountId], [InstrumentId], [Side], [Type], [TimeInForce], [Quantity], [Currency],
             [ReferencePrice], [ReferencePriceDate], [PriceLimit], [TradeFeeScheduleId], [Connection], [Status], [FilledQuantity],
             [PostedGross], [FeeCharged], [ReservedCash], [ReservedQuantity], [PlacedByUserId], [PlacedAt], [Attempts],
             [CancelRequestedAt], [CancelRequestedByUserId], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {account}, {instrument}, 0, 0, 0, 10, 'USD',
                100, '2026-11-23', 105, {schedule}, N'simulator', 0, 0,
                0, 0, 0, 0, {placedBy}, SYSDATETIMEOFFSET(), 0,
                {(cancelledBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {cancelledBy}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>An Active assignment of the portfolio of <c>@{prefix}_*</c> on its brokerage account, in
    /// <c>@{prefix}_assignment</c> (script 0053 gives the table its tenant key).</summary>
    private static string Assignment(string prefix) => $"""
        INSERT INTO [AccountPortfolioAssignments] ([PublicId], [TenantId], [AccountId], [PortfolioId], [Status], [AssignedAt], [AssignedBy], [Created], [CreatedBy])
        VALUES (NEWID(), @{prefix}_tenant, @{prefix}_brokerage, @{prefix}_portfolio, 0, SYSDATETIMEOFFSET(), N'test', SYSDATETIMEOFFSET(), N'test');
        DECLARE @{prefix}_assignment int = SCOPE_IDENTITY();

        """;

    /// <summary>A migration batch in <c>@pbatch</c> (script 0054); a person column names a row of the other tenant.</summary>
    private static string BatchRow(
        string tenant = "@a_tenant",
        string status = "0",
        string submittedBy = "NULL",
        string returnedBy = "NULL",
        string postedBy = "NULL",
        string cancelledBy = "NULL") => $"""
        INSERT INTO [MigrationBatches]
            ([PublicId], [TenantId], [Status], [Name], [PreviousProvider], [AsOfDate], [ControlAccountCount],
             [SubmittedByUserId], [SubmittedAt], [ReturnedByUserId], [ReturnedAt], [ReturnNote], [PostedByUserId], [PostedAt],
             [CancelledByUserId], [CancelledAt], [CancelNote], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {status}, N'Acme', N'Acme Wealth', '2026-11-20', 1,
                {submittedBy}, {(submittedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")},
                {returnedBy}, {(returnedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {(returnedBy == "NULL" ? "NULL" : "N'Note'")},
                {postedBy}, {(postedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")},
                {cancelledBy}, {(cancelledBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {(cancelledBy == "NULL" ? "NULL" : "N'Note'")},
                SYSDATETIMEOFFSET(), N'test');
        DECLARE @pbatch int = SCOPE_IDENTITY();

        """;

    /// <summary>An entry of <c>@pbatch</c> in <c>@pentry</c> (script 0054).</summary>
    private static string EntryRow(
        string tenant = "@a_tenant",
        string batch = "@pbatch",
        string account = "@a_brokerage",
        string opening = "NULL",
        string openingHoldings = "NULL") => $"""
        INSERT INTO [MigrationBatchEntries]
            ([TenantId], [MigrationBatchId], [Position], [AccountId], [CashAmount], [OpeningTransactionId], [OpeningHoldingsTransactionId])
        VALUES ({tenant}, {batch}, 0, {account}, 5, {opening}, {openingHoldings});
        DECLARE @pentry int = SCOPE_IDENTITY();

        """;

    /// <summary>A <c>Proposed</c> rebalance (script 0053).</summary>
    private static string RebalanceRow(
        string tenant = "@a_tenant",
        string account = "@a_brokerage",
        string portfolio = "@a_portfolio",
        string assignment = "@a_assignment",
        string proposedBy = "@a_adviser",
        string confirmedBy = "NULL",
        string cancelledBy = "NULL") => $"""
        INSERT INTO [Rebalances]
            ([PublicId], [TenantId], [AccountId], [PortfolioId], [AssignmentId], [Trigger], [Status], [BaseCurrency],
             [MinimumTrade], [CashResidualPercent], [Waves], [BuyWaves], [ProposedByUserId], [ProposedAt], [ExpiresAt],
             [ConfirmedByUserId], [ConfirmedAt], [CancelRequestedAt], [CancelRequestedByUserId], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {account}, {portfolio}, {assignment}, 1, 0, 'NZD',
                100, 1, 0, 0, {proposedBy}, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(),
                {confirmedBy}, {(confirmedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")},
                {(cancelledBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {cancelledBy}, SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A USD client money account of <paramref name="tenant"/> in <c>@{variable}</c> (script 0038).</summary>
    private static string ClientMoney(string tenant, string variable, string currency = "USD") => $"""
        INSERT INTO [ClientMoneyAccounts]
            ([PublicId], [TenantId], [Currency], [BankName], [AccountName], [AccountNumber], [IsActive], [Created], [CreatedBy], [BankConnection])
        VALUES (NEWID(), {tenant}, '{currency}', N'Simulator Bank', N'Trust', CONVERT(nvarchar(34), LEFT(REPLACE(CONVERT(nvarchar(36), NEWID()), N'-', N''), 30)), 1, SYSDATETIMEOFFSET(), N'test', N'simulator');
        DECLARE @{variable} int = SCOPE_IDENTITY();

        """;

    /// <summary>An execution report, platform data; its Id is <c>SCOPE_IDENTITY()</c>.</summary>
    private static string Report() => """
        INSERT INTO [ExecutionReports] ([PublicId], [Connection], [OutsideId], [Kind], [ReceivedAt], [Status])
        VALUES (NEWID(), N'simulator', CONVERT(nvarchar(100), NEWID()), 5, SYSDATETIMEOFFSET(), 0);

        """;

    /// <summary>A trade settlement (script 0052) from the report just inserted.</summary>
    private static string Settlement(string tenant, string clientMoney, string setAsideBy = "NULL") => $"""
        INSERT INTO [TradeSettlements]
            ([PublicId], [TenantId], [ClientMoneyAccountId], [Connection], [BrokerSettlementId], [Currency], [SettledDate],
             [FillCount], [NetAmount], [BrokerFillCount], [BrokerNetAmount], [BrokerSettlementAccount], [ExecutionReportId],
             [Status], [SetAsideByUserId], [SetAsideAt], [SetAsideNote], [Created], [CreatedBy])
        VALUES (NEWID(), {tenant}, {clientMoney}, N'simulator', CONVERT(nvarchar(100), NEWID()), 'USD', '2026-11-25',
                1, -5, 1, -5, N'SIM', SCOPE_IDENTITY(), {(setAsideBy == "NULL" ? "0" : "5")}, {setAsideBy},
                {(setAsideBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")}, {(setAsideBy == "NULL" ? "NULL" : "N'Note'")},
                SYSDATETIMEOFFSET(), N'test');

        """;

    /// <summary>A broken posted fill of an order of tenant <c>a</c> (script 0052).</summary>
    private static string BrokenFill(string outcome, string reversal, string holdReason, string resolvedBy) => OrderRow() + $"""
        DECLARE @order int = SCOPE_IDENTITY();
        {Report()}
        DECLARE @fillReport bigint = SCOPE_IDENTITY();
        {Report()}
        INSERT INTO [OrderFills]
            ([PublicId], [TenantId], [OrderId], [ExecutionReportId], [Quantity], [Price], [TradeDate], [SettlementDate], [Status],
             [TransactionId], [NetCash], [PostedAt], [BrokenAt], [BreakReportId], [BreakOutcome], [BreakHoldReason],
             [ReversalTransactionId], [BreakResolvedByUserId], [BreakResolvedAt], [BreakNote])
        VALUES (NEWID(), @a_tenant, @order, @fillReport, 4, 100, '2026-11-23', '2026-11-25', 2,
                @a_buy, -400, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET(), SCOPE_IDENTITY(), {outcome}, {holdReason},
                {reversal}, {resolvedBy}, {(resolvedBy == "NULL" ? "NULL" : "SYSDATETIMEOFFSET()")},
                {(resolvedBy == "NULL" ? "NULL" : "N'Corrected'")});

        """;

    private static IEnumerable<TestCaseData> CompositeKeyCases() =>
        CompositeKeys.Select(key => new TestCaseData(key.ForeignKey).SetName($"Insert_ChildPointingAtOtherTenant_IsRejected({key.ForeignKey})"));

    private static IEnumerable<TestCaseData> SameTenantCases() =>
        CompositeKeys.Select(key => new TestCaseData(key.ForeignKey).SetName($"Insert_ChildPointingAtSameTenant_IsAccepted({key.ForeignKey})"));

    [Test]
    public void SchemaDirectory_Includes0028TenantCompositeKeysScript()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(TenantCompositeKeysScript);
    }

    [TestCaseSource(nameof(CompositeKeyCases))]
    public async Task Insert_ChildPointingAtOtherTenant_IsRejected(string foreignKey)
    {
        var exception = await Should.ThrowAsync<SqlException>(() => RunInRolledBackTransaction(foreignKey, "b"));

        exception.Number.ShouldBe(547);
        exception.Message.ShouldContain(foreignKey);
    }

    [TestCaseSource(nameof(SameTenantCases))]
    public async Task Insert_ChildPointingAtSameTenant_IsAccepted(string foreignKey)
    {
        await RunInRolledBackTransaction(foreignKey, "a");
    }

    [Test]
    public async Task Apply_EveryCompositeFkHasTheExpectedColumnsParentAndRestrict()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT fk.[name], OBJECT_NAME(fk.[referenced_object_id]), fk.[delete_referential_action],
                   STRING_AGG(COL_NAME(fkc.[parent_object_id], fkc.[parent_column_id]), N',')
                       WITHIN GROUP (ORDER BY fkc.[constraint_column_id]),
                   STRING_AGG(COL_NAME(fkc.[referenced_object_id], fkc.[referenced_column_id]), N',')
                       WITHIN GROUP (ORDER BY fkc.[constraint_column_id])
            FROM sys.foreign_keys fk
            JOIN sys.foreign_key_columns fkc ON fkc.[constraint_object_id] = fk.[object_id]
            WHERE fk.[name] LIKE N'FK[_]%[_]TenantId[_]%'
            GROUP BY fk.[name], fk.[referenced_object_id], fk.[delete_referential_action]
            ORDER BY fk.[name]
            """);

        var expected = CompositeKeys
            .OrderBy(key => key.ForeignKey, StringComparer.Ordinal)
            .Select(key => (key.ForeignKey, key.Parent, (byte)0, ChildColumns(key.ForeignKey), "TenantId,Id"))
            .ToList();
        rows.Select(row => ((string)row[0], (string)row[1], (byte)row[2], (string)row[3], (string)row[4]))
            .OrderBy(row => row.Item1, StringComparer.Ordinal)
            .ShouldBe(expected);
    }

    [Test]
    public async Task Apply_EveryParentHasAUniqueTenantIdIdKey()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString, """
            SELECT kc.[name],
                   STRING_AGG(COL_NAME(ic.[object_id], ic.[column_id]), N',') WITHIN GROUP (ORDER BY ic.[key_ordinal])
            FROM sys.key_constraints kc
            JOIN sys.index_columns ic ON ic.[object_id] = kc.[parent_object_id] AND ic.[index_id] = kc.[unique_index_id]
            WHERE kc.[type] = 'UQ' AND kc.[name] LIKE N'UQ[_]%[_]TenantId[_]Id'
            GROUP BY kc.[name]
            ORDER BY kc.[name]
            """);

        rows.Select(row => ((string)row[0], (string)row[1]))
            .OrderBy(row => row.Item1, StringComparer.Ordinal)
            .ShouldBe(Parents
                .Select(parent => ($"UQ_{parent}_TenantId_Id", "TenantId,Id"))
                .OrderBy(key => key.Item1, StringComparer.Ordinal));
    }

    [Test]
    public async Task Apply_NoReplacedSingleColumnFkRemains()
    {
        var rows = await ScratchSchemaDatabase.ReadAsync(SchemaDatabaseSetup.ConnectionString,
            "SELECT [name] FROM sys.foreign_keys ORDER BY [name]");

        rows.Select(row => (string)row[0]).ShouldNotContain(name => ReplacedForeignKeys.Contains(name));
    }

    [Test]
    public async Task Apply0028_WithACrossTenantRow_ThrowsAndChangesNothing()
    {
        new FileSchemaScriptSource(ScratchSchemaDatabase.SchemaDirectory()).GetScripts()
            .Select(script => script.Name)
            .ShouldContain(TenantCompositeKeysScript);

        await using var db = await ScratchSchemaDatabase.CreateAsync("TenantCompositeKeysPrecheck");
        await db.ApplyBeforeAsync(TenantCompositeKeysScript);
        await db.ExecuteAsync(
            ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12], custodyMode: false, transactionSource: false)
            + ScratchSchemaDatabase.TenantRows("b", Guid.NewGuid().ToString("N")[..12], custodyMode: false, transactionSource: false)
            + """
              INSERT INTO [Holdings] ([PublicId], [TenantId], [AccountId], [InstrumentId], [Quantity], [CostAmount], [CostCurrency], [Created], [CreatedBy])
              VALUES (NEWID(), @a_tenant, @b_brokerage, @a_instrument, 1, 10, 'USD', SYSDATETIMEOFFSET(), N'test');
              """);

        var exception = await Should.ThrowAsync<SqlException>(db.ApplyAllAsync);

        exception.Message.ShouldContain("FK_Holdings_Accounts_TenantId_AccountId=1");
        var foreignKeys = (await db.ReadAsync("SELECT [name] FROM sys.foreign_keys"))
            .Select(row => (string)row[0])
            .ToList();
        foreignKeys.ShouldContain("FK_Holdings_Accounts_AccountId");
        foreignKeys.ShouldNotContain(name => name.Contains("_TenantId_"));
        (await db.ReadAsync("SELECT [name] FROM sys.key_constraints WHERE [name] LIKE N'UQ[_]%[_]TenantId[_]Id'"))
            .ShouldBeEmpty();
        (await db.ReadAsync($"SELECT 1 FROM [SchemaVersions] WHERE [ScriptName] = N'{TenantCompositeKeysScript}'"))
            .ShouldBeEmpty();
    }

    private static string ChildColumns(string foreignKey) =>
        "TenantId," + foreignKey[(foreignKey.LastIndexOf("_TenantId_", StringComparison.Ordinal) + "_TenantId_".Length)..];

    private static async Task RunInRolledBackTransaction(string foreignKey, string parentPrefix)
    {
        var statement = CompositeKeys.Single(key => key.ForeignKey == foreignKey).Statement
            .Replace("{p}", parentPrefix, StringComparison.Ordinal);

        await using var connection = new SqlConnection(SchemaDatabaseSetup.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = connection.BeginTransaction();
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                ScratchSchemaDatabase.TenantRows("a", Guid.NewGuid().ToString("N")[..12])
                + ScratchSchemaDatabase.TenantRows("b", Guid.NewGuid().ToString("N")[..12])
                + ScratchSchemaDatabase.FeeRows("a")
                + ScratchSchemaDatabase.FeeRows("b")
                + $"""
                   DECLARE @identity nvarchar(450) = CONVERT(nvarchar(450), NEWID());
                   DECLARE @report int = (SELECT [Id] FROM [Reports] WHERE [Code] = N'adviser-balances');
                   {statement}
                   """;
            await command.ExecuteNonQueryAsync();
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }
}
