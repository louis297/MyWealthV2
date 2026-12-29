using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Commands.ChangeManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.CloseManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.OpenFundAccount;
using MyWealthV2.Application.ManagedFunds.Commands.OpenManagedFund;
using MyWealthV2.Application.ManagedFunds.Commands.ReopenManagedFund;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Limits;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Application.ManagedFunds.Queries.GetManagedFundById;
using MyWealthV2.Application.ManagedFunds.Queries.GetManagedFunds;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Updates;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.ManagedFunds.Valuations.Queries.GetFundValuationByDate;
using MyWealthV2.Application.ManagedFunds.Valuations.Queries.GetFundValuations;

namespace MyWealthV2.Web.Endpoints;

/// <summary>The managed funds of a Tenant (docs/features/managed-funds.md §8), and the net asset value of each day
/// (docs/features/fund-valuation.md §8), the unit of a fund with its pricing settings (docs/features/fund-units.md §8), the
/// payments of its applications and redemptions (docs/features/fund-dealing.md R25, R44), its management fee rate and
/// expenses (docs/features/fund-charges.md §8), and its price checks and pricing errors (docs/features/fund-pricing-errors.md
/// §8).</summary>
public class ManagedFunds : IEndpointGroup
{
    public static string RoutePrefix => "/managed-funds";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetManagedFunds).RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetManagedFund, "{id}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(OpenManagedFund).RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPut(ChangeManagedFund, "{id}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(CloseManagedFund, "{id}/close").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(ReopenManagedFund, "{id}/reopen").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(OpenFundAccount, "{id}/accounts").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundValuations, "{id}/valuations").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundValuationByDate, "{id}/valuations/{date}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(SetUpFundUnit, "{id}/unit").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetUnitPricingSettings, "{id}/unit-pricing-settings").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(AddUnitPricingSettings, "{id}/unit-pricing-settings").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetUnitPricingSettingsById, "{id}/unit-pricing-settings/{settingsId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPut(ChangeUnitPricingSettings, "{id}/unit-pricing-settings/{settingsId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapDelete(DeleteUnitPricingSettings, "{id}/unit-pricing-settings/{settingsId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetUnitPrices, "{id}/unit-prices").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetUnitPriceByDate, "{id}/unit-prices/{date}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(ReleaseUnitPrice, "{id}/unit-prices/{date}/release").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(StateUnitPriceValue, "{id}/unit-prices/{date}/stated-value").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(ApproveUnitPriceStatedValue, "{id}/unit-prices/{date}/stated-value/approve").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(WithdrawUnitPriceStatedValue, "{id}/unit-prices/{date}/stated-value/withdraw").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(PassOverUnitPrice, "{id}/unit-prices/{date}/pass").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetUnitPriceChecks, "{id}/unit-price-checks").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetUnitPriceCheckByDate, "{id}/unit-price-checks/{date}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetUnitRegister, "{id}/unit-register").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetUnitRegisterLines, "{id}/unit-register/lines").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetDealingSettlements, "{id}/dealing-settlements").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetDealingSettlement, "{id}/dealing-settlements/{settlementId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(PayDealingSettlement, "{id}/dealing-settlements/{settlementId}/pay").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetManagementFeeRates, "{id}/management-fee-rates").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(AddManagementFeeRate, "{id}/management-fee-rates").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetManagementFeeRateById, "{id}/management-fee-rates/{rateId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPut(ChangeManagementFeeRate, "{id}/management-fee-rates/{rateId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapDelete(DeleteManagementFeeRate, "{id}/management-fee-rates/{rateId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundExpenses, "{id}/expenses").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(EnterFundExpense, "{id}/expenses").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundExpenseById, "{id}/expenses/{expenseId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPut(ChangeFundExpense, "{id}/expenses/{expenseId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapDelete(DeleteFundExpense, "{id}/expenses/{expenseId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(ApproveFundExpense, "{id}/expenses/{expenseId}/approve").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(StopFundExpense, "{id}/expenses/{expenseId}/stop").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(PayFundExpense, "{id}/expenses/{expenseId}/pay").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundChargeAccruals, "{id}/fund-charge-accruals").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundChargePayments, "{id}/fund-charge-payments").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundChargePayment, "{id}/fund-charge-payments/{paymentId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(PayFundChargePayment, "{id}/fund-charge-payments/{paymentId}/pay").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundTaxSettings, "{id}/tax-settings").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(StateFundTaxSettings, "{id}/tax-settings").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPut(ChangeFundTaxSettings, "{id}/tax-settings").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapDelete(DeleteFundTaxSettings, "{id}/tax-settings").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPut(SetFundIrdNumber, "{id}/tax-settings/ird-number").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPut(StateFundLastPieDay, "{id}/tax-settings/last-day").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundIncomes, "{id}/income").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundIncomeByDate, "{id}/income/{date}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundAttributions, "{id}/attributions").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundAttributionByDate, "{id}/attributions/{date}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundAttributionLines, "{id}/attributions/{date}/lines").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetUnitHolderTaxDetails, "{id}/unit-holder-tax-details").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundTaxQuarters, "{id}/tax-quarters").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundTaxQuarterById, "{id}/tax-quarters/{quarterId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundTaxLines, "{id}/tax-quarters/{quarterId}/lines").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundTaxQuarterReturn, "{id}/tax-quarters/{quarterId}/return").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundTaxYears, "{id}/tax-years").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundTaxYear, "{id}/tax-years/{taxYear}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundTaxYearUnitHolders, "{id}/tax-years/{taxYear}/unit-holders").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundUpdateSettings, "{id}/fund-update-settings").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPut(WriteFundUpdateSettings, "{id}/fund-update-settings").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundTargetInvestmentMixes, "{id}/target-investment-mixes").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(AddFundTargetInvestmentMix, "{id}/target-investment-mixes").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundTargetInvestmentMixById, "{id}/target-investment-mixes/{mixId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPut(ChangeFundTargetInvestmentMix, "{id}/target-investment-mixes/{mixId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapDelete(DeleteFundTargetInvestmentMix, "{id}/target-investment-mixes/{mixId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundReturn, "{id}/returns").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundUpdateQuarters, "{id}/fund-updates").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundUpdateFigures, "{id}/fund-updates/{quarterEnd}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(ReleaseFundUpdate, "{id}/fund-updates/{quarterEnd}/release").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(WithdrawFundUpdate, "{id}/fund-updates/{quarterEnd}/withdraw").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundLimitChecks, "{id}/limit-checks").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundLimitCheckByDate, "{id}/limit-checks/{date}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundLimitBreaches, "{id}/limit-breaches").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetFundLimitBreachById, "{id}/limit-breaches/{breachId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(RecordFundLimitBreach, "{id}/limit-breaches").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(EndFundLimitBreach, "{id}/limit-breaches/{breachId}/end").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(WithdrawFundLimitBreach, "{id}/limit-breaches/{breachId}/withdraw").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(AssessFundLimitBreach, "{id}/limit-breaches/{breachId}/assessments").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetFundPieRequirements, "{id}/pie-requirements").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(MakeInlandRevenueFile, "{id}/inland-revenue-files").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetInlandRevenueFiles, "{id}/inland-revenue-files").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(ReleaseFundTaxQuarter, "{id}/tax-quarters/{quarterId}/release").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(RecordFundTaxPayment, "{id}/tax-quarters/{quarterId}/record-payment").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(MakeFundExitNotices, "{id}/tax-quarters/{quarterId}/exit-notices").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetPricingErrors, "{id}/pricing-errors").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(RecordPricingError, "{id}/pricing-errors").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetPricingErrorById, "{id}/pricing-errors/{errorId}").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPut(ChangePricingError, "{id}/pricing-errors/{errorId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapDelete(DeletePricingError, "{id}/pricing-errors/{errorId}").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(ProposePricingError, "{id}/pricing-errors/{errorId}/propose").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(WithdrawPricingError, "{id}/pricing-errors/{errorId}/withdraw").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPost(ApprovePricingError, "{id}/pricing-errors/{errorId}/approve").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapPut(WritePricingErrorFollowUp, "{id}/pricing-errors/{errorId}/follow-up").RequireAuthorization(Policies.ManagedFundsManage);
        groupBuilder.MapGet(GetPricingErrorDeals, "{id}/pricing-errors/{errorId}/deals").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapGet(GetPricingErrorCompensationLines, "{id}/pricing-errors/{errorId}/compensation-lines").RequireAuthorization(Policies.ManagedFundsRead);
        groupBuilder.MapPost(RecordCompensationPayment, "{id}/pricing-errors/{errorId}/compensation-lines/{lineId}/record-payment").RequireAuthorization(Policies.ManagedFundsManage);
    }

    [EndpointSummary("List managed funds")]
    [EndpointDescription("Returns a paged list of the managed funds of one tenant, sorted by name. A SystemAdmin sends tenantId; every other caller must not.")]
    public static async Task<Ok<PagedList<ManagedFundDto>>> GetManagedFunds(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        Guid? tenantId = null,
        string? enabledOnly = null)
    {
        var result = await sender.Send(new GetManagedFundsQuery(page, pageSize, tenantId, enabledOnly));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get a managed fund")]
    [EndpointDescription("Returns one managed fund by PublicId, with its accounts, its bank accounts and its accounts at a custodian.")]
    public static async Task<Ok<ManagedFundDetailDto>> GetManagedFund(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetManagedFundByIdQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Open a managed fund")]
    [EndpointDescription("Opens a managed fund of the current tenant. It has no account until one is opened on it. TenantAdmin only.")]
    public static async Task<Created<CreatedManagedFundDto>> OpenManagedFund(ISender sender, OpenManagedFundCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}", new CreatedManagedFundDto(id));
    }

    [EndpointSummary("Change a managed fund")]
    [EndpointDescription("Replaces the name, the start day, the supervisor's name and the custodian's name. The start day is fixed once the fund has an account or has been valued. The base currency never changes.")]
    public static async Task<NoContent> ChangeManagedFund(ISender sender, Guid id, ChangeManagedFundCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Close a managed fund")]
    [EndpointDescription("Closes a managed fund with no Open account. Idempotent.")]
    public static async Task<NoContent> CloseManagedFund(ISender sender, Guid id, CloseManagedFundCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Reopen a managed fund")]
    [EndpointDescription("Opens a Closed managed fund again. Idempotent.")]
    public static async Task<NoContent> ReopenManagedFund(ISender sender, Guid id, ReopenManagedFundCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Open an account of a managed fund")]
    [EndpointDescription("Opens the Custodial account of the fund in one currency. The fund needs an active bank account in the currency. TenantAdmin only.")]
    public static async Task<Created<CreatedAccountDto>> OpenFundAccount(ISender sender, Guid id, OpenFundAccountCommand command)
    {
        command.FundId = id;
        var accountId = await sender.Send(command);
        return TypedResults.Created($"/accounts/{accountId}", new CreatedAccountDto(accountId));
    }

    [EndpointSummary("List the fund valuations of a managed fund")]
    [EndpointDescription("Returns a paged list of the net asset value of each day of the fund, newest first. from and to are dates (yyyy-MM-dd, inclusive); complete is true or false.")]
    public static async Task<Ok<PagedList<FundValuationSummaryDto>>> GetFundValuations(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? from = null,
        string? to = null,
        string? complete = null,
        Guid? tenantId = null)
    {
        var result = await sender.Send(new GetFundValuationsQuery(id, page, pageSize, from, to, complete, tenantId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get the fund valuation of a day")]
    [EndpointDescription("Returns the net asset value of the fund for one day (yyyy-MM-dd) with its lines: one per fund account, and one per dividend that has gone ex and is not booked. A day that is not stored is 404.")]
    public static async Task<Ok<FundValuationDto>> GetFundValuationByDate(ISender sender, Guid id, string date, Guid? tenantId = null)
    {
        var item = await sender.Send(new GetFundValuationByDateQuery(id, date, tenantId));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Set up the units of a managed fund")]
    [EndpointDescription("Creates the unit Instrument of an Open fund, with its launch price and the first row of the pricing settings. A missing setting takes its starting value. Once per fund: the symbol and the launch price never change. TenantAdmin only.")]
    public static async Task<Created<CreatedFundUnitDto>> SetUpFundUnit(ISender sender, Guid id, SetUpFundUnitCommand command)
    {
        command.FundId = id;
        var instrumentId = await sender.Send(command);
        return TypedResults.Created($"/instruments/{instrumentId}", new CreatedFundUnitDto(instrumentId));
    }

    [EndpointSummary("List the pricing settings of a managed fund")]
    [EndpointDescription("Returns every row of the pricing settings of the fund: the first row, which has no effectiveFrom, then by effectiveFrom. A fund with no unit has none.")]
    public static async Task<Ok<PagedList<UnitPricingSettingsDto>>> GetUnitPricingSettings(
        ISender sender, Guid id, int page = 1, int pageSize = 20, Guid? tenantId = null)
    {
        var result = await sender.Send(new GetUnitPricingSettingsQuery(id, page, pageSize, tenantId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Add pricing settings to a managed fund")]
    [EndpointDescription("Adds a row of pricing settings from a day after today (UTC). The body carries the whole row. TenantAdmin only.")]
    public static async Task<Created<CreatedUnitPricingSettingsDto>> AddUnitPricingSettings(
        ISender sender, Guid id, AddUnitPricingSettingsCommand command)
    {
        command.FundId = id;
        var settingsId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/unit-pricing-settings/{settingsId}", new CreatedUnitPricingSettingsDto(settingsId));
    }

    [EndpointSummary("Get one row of the pricing settings of a managed fund")]
    [EndpointDescription("Returns one row of the pricing settings by PublicId, with its state: InEffect or Pending.")]
    public static async Task<Ok<UnitPricingSettingsDto>> GetUnitPricingSettingsById(
        ISender sender, Guid id, Guid settingsId, Guid? tenantId = null)
    {
        var item = await sender.Send(new GetUnitPricingSettingsByIdQuery(id, settingsId, tenantId));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Change pending pricing settings of a managed fund")]
    [EndpointDescription("Replaces the whole of a row that has not reached its first day. A row in effect is 409 unit_pricing_settings_in_effect. TenantAdmin only.")]
    public static async Task<NoContent> ChangeUnitPricingSettings(
        ISender sender, Guid id, Guid settingsId, ChangeUnitPricingSettingsCommand command)
    {
        command.FundId = id;
        command.SettingsId = settingsId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete pending pricing settings of a managed fund")]
    [EndpointDescription("Deletes a row that has not reached its first day. A row in effect is 409 unit_pricing_settings_in_effect. TenantAdmin only.")]
    public static async Task<NoContent> DeleteUnitPricingSettings(ISender sender, Guid id, Guid settingsId, Guid? tenantId = null)
    {
        await sender.Send(new DeleteUnitPricingSettingsCommand(id, settingsId, tenantId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the unit prices of a managed fund")]
    [EndpointDescription("Returns a paged list of the unit price records of one fund, newest day first. Optional filters: status (Held, Published, NotPriced, comma-separated) and the days from and to, both inclusive.")]
    public static async Task<Ok<PagedList<UnitPriceSummaryDto>>> GetUnitPrices(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? status = null,
        string? from = null,
        string? to = null,
        Guid? tenantId = null)
    {
        var result = await sender.Send(new GetUnitPricesQuery(id, page, pageSize, status, from, to, tenantId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get the unit price of a day")]
    [EndpointDescription("Returns the unit price record of one day: the price that was worked out, why it is held, the ways out it takes now, a stated value and the decision. 404 for a day with no record.")]
    public static async Task<Ok<UnitPriceDto>> GetUnitPriceByDate(ISender sender, Guid id, string date, Guid? tenantId = null)
    {
        var item = await sender.Send(new GetUnitPriceByDateQuery(id, date, tenantId));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Check published unit prices")]
    [EndpointDescription("Works each published pricing day of a range out again as the books stand now, beside the price that was published. At most 31 days. Stores nothing.")]
    public static async Task<Ok<UnitPriceChecksDto>> GetUnitPriceChecks(
        ISender sender, Guid id, string? from = null, string? to = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetUnitPriceChecksQuery(id, from, to, tenantId)));

    [EndpointSummary("Check the unit price of a day")]
    [EndpointDescription("Returns the check of one published pricing day with every line of its net asset value, as stored and as it is now.")]
    public static async Task<Ok<UnitPriceCheckDetailDto>> GetUnitPriceCheckByDate(ISender sender, Guid id, string date, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetUnitPriceCheckByDateQuery(id, date, tenantId)));

    [EndpointSummary("Release a held unit price")]
    [EndpointDescription("Publishes the price of the day as it was worked out. Refused when the net asset value of the day is incomplete or gives no price above 0. TenantAdmin only.")]
    public static async Task<NoContent> ReleaseUnitPrice(ISender sender, Guid id, string date, ReleaseUnitPriceCommand command)
    {
        command.FundId = id;
        command.Date = date;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("State the net asset value of a held day")]
    [EndpointDescription("Puts the net asset value a person states, with its reason, on the held price of the day, in place of an earlier one. A second person approves it. TenantAdmin only.")]
    public static async Task<NoContent> StateUnitPriceValue(ISender sender, Guid id, string date, StateUnitPriceValueCommand command)
    {
        command.FundId = id;
        command.Date = date;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Approve a stated value")]
    [EndpointDescription("Publishes the price of the stated value. Refused for the person who stated it. TenantAdmin only.")]
    public static async Task<NoContent> ApproveUnitPriceStatedValue(ISender sender, Guid id, string date, ApproveUnitPriceStatedValueCommand command)
    {
        command.FundId = id;
        command.Date = date;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Withdraw a stated value")]
    [EndpointDescription("Takes the stated value off the held price of the day. TenantAdmin only.")]
    public static async Task<NoContent> WithdrawUnitPriceStatedValue(ISender sender, Guid id, string date, WithdrawUnitPriceStatedValueCommand command)
    {
        command.FundId = id;
        command.Date = date;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Pass a day over")]
    [EndpointDescription("Settles the held price of the day with no price: the day never gets one. TenantAdmin only.")]
    public static async Task<NoContent> PassOverUnitPrice(ISender sender, Guid id, string date, PassOverUnitPriceCommand command)
    {
        command.FundId = id;
        command.Date = date;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Get the unit register of a managed fund")]
    [EndpointDescription("Returns a paged list of the accounts that have units of the fund, sorted by customer name, with the units on issue. With date, the register at the end of that day.")]
    public static async Task<Ok<UnitRegisterDto>> GetUnitRegister(
        ISender sender, Guid id, int page = 1, int pageSize = 20, string? date = null, Guid? tenantId = null)
    {
        var result = await sender.Send(new GetUnitRegisterQuery(id, page, pageSize, date, tenantId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("List the lines of the unit register of a managed fund")]
    [EndpointDescription("Returns a paged list of the issues and cancellations of units, newest day first. Optional filters: accountId and the days from and to, both inclusive.")]
    public static async Task<Ok<PagedList<UnitRegisterLineDto>>> GetUnitRegisterLines(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        Guid? accountId = null,
        string? from = null,
        string? to = null,
        Guid? tenantId = null)
    {
        var result = await sender.Send(new GetUnitRegisterLinesQuery(id, page, pageSize, accountId, from, to, tenantId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("List the dealing settlements of a managed fund")]
    [EndpointDescription("Returns the payments between the client money account and the fund bank account for the applications and the redemptions of each pricing day, newest first (R44).")]
    public static async Task<Ok<PagedList<DealingSettlementDto>>> GetDealingSettlements(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? status = null,
        string? direction = null,
        bool? open = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetDealingSettlementsQuery(id, page, pageSize, status, direction, open, tenantId)));

    [EndpointSummary("Get a dealing settlement")]
    [EndpointDescription("Returns one dealing settlement with its two bank accounts, its instructions and its payments (R44).")]
    public static async Task<Ok<DealingSettlementDetailDto>> GetDealingSettlement(
        ISender sender, Guid id, Guid settlementId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetDealingSettlementByIdQuery(id, settlementId, tenantId)));

    [EndpointSummary("Pay a dealing settlement")]
    [EndpointDescription("Stores the payment of a settlement that waits for the cash of the fund, or whose payment failed (R25).")]
    public static async Task<NoContent> PayDealingSettlement(ISender sender, Guid id, Guid settlementId, PayDealingSettlementCommand command)
    {
        command.FundId = id;
        command.SettlementId = settlementId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the management fee rates of a managed fund")]
    [EndpointDescription("Returns every rate of the fund by effectiveFrom. The rate of a day is the row with the latest effectiveFrom on or before it (fund-charges R4, R36).")]
    public static async Task<Ok<PagedList<ManagementFeeRateDto>>> GetManagementFeeRates(
        ISender sender, Guid id, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetManagementFeeRatesQuery(id, page, pageSize, tenantId)));

    [EndpointSummary("Add a management fee rate to a managed fund")]
    [EndpointDescription("Adds a rate per year, in percent, from a day after today (UTC). A rate of 0 stops the fee. TenantAdmin only (R5).")]
    public static async Task<Created<CreatedManagementFeeRateDto>> AddManagementFeeRate(
        ISender sender, Guid id, AddManagementFeeRateCommand command)
    {
        command.FundId = id;
        var rateId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/management-fee-rates/{rateId}", new CreatedManagementFeeRateDto(rateId));
    }

    [EndpointSummary("Get a management fee rate of a managed fund")]
    [EndpointDescription("Returns one rate by PublicId, with its state: InEffect or Pending (R36).")]
    public static async Task<Ok<ManagementFeeRateDto>> GetManagementFeeRateById(
        ISender sender, Guid id, Guid rateId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetManagementFeeRateByIdQuery(id, rateId, tenantId)));

    [EndpointSummary("Change a pending management fee rate of a managed fund")]
    [EndpointDescription("Replaces both fields of a rate that has not reached its first day. A rate in effect is 409 management_fee_rate_in_effect. TenantAdmin only (R5).")]
    public static async Task<NoContent> ChangeManagementFeeRate(
        ISender sender, Guid id, Guid rateId, ChangeManagementFeeRateCommand command)
    {
        command.FundId = id;
        command.RateId = rateId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete a pending management fee rate of a managed fund")]
    [EndpointDescription("Deletes a rate that has not reached its first day. A rate in effect is 409 management_fee_rate_in_effect. TenantAdmin only (R5).")]
    public static async Task<NoContent> DeleteManagementFeeRate(ISender sender, Guid id, Guid rateId, Guid? tenantId = null)
    {
        await sender.Send(new DeleteManagementFeeRateCommand(id, rateId, tenantId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the expenses of a managed fund")]
    [EndpointDescription("Returns the expenses of the fund, the latest first day first, each with what it has accrued, what was paid and what a request to pay would pay now. Optional filter: status (Proposed, Approved, comma-separated) (R37).")]
    public static async Task<Ok<PagedList<FundExpenseDto>>> GetFundExpenses(
        ISender sender, Guid id, int page = 1, int pageSize = 20, string? status = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundExpensesQuery(id, page, pageSize, status, tenantId)));

    [EndpointSummary("Enter an expense of a managed fund")]
    [EndpointDescription("Enters an amount for a period of at most 366 days that starts after today (UTC). It accrues nothing until a second person approves it. TenantAdmin only (R7, R8).")]
    public static async Task<Created<CreatedFundExpenseDto>> EnterFundExpense(ISender sender, Guid id, EnterFundExpenseCommand command)
    {
        command.FundId = id;
        var expenseId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/expenses/{expenseId}", new CreatedFundExpenseDto(expenseId));
    }

    [EndpointSummary("Get an expense of a managed fund")]
    [EndpointDescription("Returns one expense by PublicId (R37).")]
    public static async Task<Ok<FundExpenseDto>> GetFundExpenseById(ISender sender, Guid id, Guid expenseId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundExpenseByIdQuery(id, expenseId, tenantId)));

    [EndpointSummary("Change a proposed expense of a managed fund")]
    [EndpointDescription("Replaces the whole of an expense that is not approved. The caller becomes the person who entered it. TenantAdmin only (R8).")]
    public static async Task<NoContent> ChangeFundExpense(ISender sender, Guid id, Guid expenseId, ChangeFundExpenseCommand command)
    {
        command.FundId = id;
        command.ExpenseId = expenseId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete a proposed expense of a managed fund")]
    [EndpointDescription("Deletes an expense that is not approved. TenantAdmin only (R8).")]
    public static async Task<NoContent> DeleteFundExpense(ISender sender, Guid id, Guid expenseId, Guid? tenantId = null)
    {
        await sender.Send(new DeleteFundExpenseCommand(id, expenseId, tenantId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Approve an expense of a managed fund")]
    [EndpointDescription("Approves a proposed expense before its first day. Refused for the person who entered it. TenantAdmin only (R9).")]
    public static async Task<NoContent> ApproveFundExpense(ISender sender, Guid id, Guid expenseId, ApproveFundExpenseCommand command)
    {
        command.FundId = id;
        command.ExpenseId = expenseId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Stop an expense of a managed fund")]
    [EndpointDescription("Brings the last day of an approved expense forward, to today (UTC) at the earliest. Its daily amount does not change. TenantAdmin only (R10).")]
    public static async Task<NoContent> StopFundExpense(ISender sender, Guid id, Guid expenseId, StopFundExpenseCommand command)
    {
        command.FundId = id;
        command.ExpenseId = expenseId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List what the charges of a managed fund accrued")]
    [EndpointDescription("Returns one row per charge and day, newest day first: the management fee with its base and its rate, then the expenses by name. Optional filters: kind (ManagementFee or Expense), fundExpenseId, complete, and the days from and to, both inclusive (R38).")]
    public static async Task<Ok<PagedList<FundChargeAccrualDto>>> GetFundChargeAccruals(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? kind = null,
        Guid? fundExpenseId = null,
        bool? complete = null,
        string? from = null,
        string? to = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(
            new GetFundChargeAccrualsQuery(id, page, pageSize, kind, fundExpenseId, complete, from, to, tenantId)));

    [EndpointSummary("Pay what an expense of a managed fund has accrued")]
    [EndpointDescription("Stores the payment of what the expense has accrued through the last day the fund is valued for and was not paid, to the bank account of the firm. It takes no amount. 400 when nothing is accrued and unpaid (R25).")]
    public static async Task<Created<CreatedFundChargePaymentDto>> PayFundExpense(
        ISender sender, Guid id, Guid expenseId, Guid? tenantId = null)
    {
        var paymentId = await sender.Send(new PayFundExpenseCommand(id, expenseId, tenantId));
        return TypedResults.Created($"/managed-funds/{id}/fund-charge-payments/{paymentId}", new CreatedFundChargePaymentDto(paymentId));
    }

    [EndpointSummary("List the payments of the charges of a managed fund")]
    [EndpointDescription("Returns the payments from the fund to the firm, the latest last day first. Optional filters: kind (ManagementFee or Expense), fundExpenseId, status (one or more names, comma-separated) and open=true, those that are not Paid (R39).")]
    public static async Task<Ok<PagedList<FundChargePaymentDto>>> GetFundChargePayments(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? kind = null,
        Guid? fundExpenseId = null,
        string? status = null,
        bool? open = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(
            new GetFundChargePaymentsQuery(id, page, pageSize, kind, fundExpenseId, status, open, tenantId)));

    [EndpointSummary("Get a payment of a charge of a managed fund")]
    [EndpointDescription("Returns the payment with the two bank accounts, who asked for it, its Transaction and what was sent to the bank (R39).")]
    public static async Task<Ok<FundChargePaymentDetailDto>> GetFundChargePayment(
        ISender sender, Guid id, Guid paymentId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundChargePaymentByIdQuery(id, paymentId, tenantId)));

    [EndpointSummary("Pay a fund charge payment again")]
    [EndpointDescription("Starts a payment that waits for the cash of the fund or that failed. 400 when the fund account cannot pay it, or it is Paid or being paid (R26).")]
    public static async Task<NoContent> PayFundChargePayment(ISender sender, Guid id, Guid paymentId, PayFundChargePaymentCommand command)
    {
        command.FundId = id;
        command.PaymentId = paymentId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Get the tax settings of a managed fund")]
    [EndpointDescription("Returns the day from which the firm states that the fund is a multi-rate PIE, the last day its income is worked out for, and the instruments that its income waits for. A fund with none is 404 (fund-income R4, R28).")]
    public static async Task<Ok<FundTaxSettingsDto>> GetFundTaxSettings(ISender sender, Guid id, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxSettingsQuery(id, tenantId)));

    [EndpointSummary("State the tax settings of a managed fund")]
    [EndpointDescription("States the day from which the fund is a multi-rate PIE: after today (UTC) and not before the start day of the fund, for a fund in NZD. A fund has at most one record. TenantAdmin only (fund-income R5).")]
    public static async Task<Created<CreatedFundTaxSettingsDto>> StateFundTaxSettings(ISender sender, Guid id, StateFundTaxSettingsCommand command)
    {
        command.FundId = id;
        var settingsId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/tax-settings", new CreatedFundTaxSettingsDto(settingsId));
    }

    [EndpointSummary("Change the pending tax settings of a managed fund")]
    [EndpointDescription("States another day in the place of one that has not come. Settings in effect are 409 fund_tax_settings_in_effect. TenantAdmin only (fund-income R5).")]
    public static async Task<NoContent> ChangeFundTaxSettings(ISender sender, Guid id, ChangeFundTaxSettingsCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Set the IRD number of a managed fund")]
    [EndpointDescription("Writes the number on the tax settings of the fund, pending or in effect, or removes it with null. It must pass the check digit. TenantAdmin only (fund-tax-statements R7).")]
    public static async Task<NoContent> SetFundIrdNumber(ISender sender, Guid id, SetFundIrdNumberCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the limit checks of a managed fund")]
    [EndpointDescription("Returns a paged list of the stored fund limit checks, the latest day first, with how many limits were outside their range. Filters: from, to (yyyy-MM-dd) and outsideOnly (fund-limits R31).")]
    public static async Task<Ok<PagedList<FundLimitCheckSummaryDto>>> GetFundLimitChecks(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? from = null,
        string? to = null,
        string? outsideOnly = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundLimitChecksQuery(id, page, pageSize, from, to, outsideOnly, tenantId)));

    [EndpointSummary("Get the limit check of a managed fund on one day")]
    [EndpointDescription("Returns a line for each limit of the day, with the breach of one that was outside, and the customers who held 5% of the units or more. A day that is not checked is 404 (fund-limits R31).")]
    public static async Task<Ok<FundLimitCheckDto>> GetFundLimitCheckByDate(ISender sender, Guid id, string date, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundLimitCheckByDateQuery(id, date, tenantId)));

    [EndpointSummary("List the limit breaches of a managed fund")]
    [EndpointDescription("Returns a paged list of the limit breaches, the open ones first, then the latest first day first. Filters: status, group and source (comma-separated), assessed, and from and to, which keep the breaches that were outside on a day of the period (fund-limits R32).")]
    public static async Task<Ok<PagedList<FundLimitBreachSummaryDto>>> GetFundLimitBreaches(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? status = null,
        string? group = null,
        string? source = null,
        string? assessed = null,
        string? from = null,
        string? to = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundLimitBreachesQuery(id, page, pageSize, status, group, source, assessed, from, to, tenantId)));

    [EndpointSummary("Get a limit breach of a managed fund")]
    [EndpointDescription("Returns one limit breach with everything the firm said of it, the newest first (fund-limits R32).")]
    public static async Task<Ok<FundLimitBreachDto>> GetFundLimitBreachById(ISender sender, Guid id, Guid breachId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundLimitBreachByIdQuery(id, breachId, tenantId)));

    [EndpointSummary("Record a limit breach of a managed fund")]
    [EndpointDescription("Puts a breach on the list that the platform does not measure. TenantAdmin only (fund-limits R17).")]
    public static async Task<Created<CreatedFundLimitBreachDto>> RecordFundLimitBreach(ISender sender, Guid id, RecordFundLimitBreachCommand command)
    {
        command.FundId = id;
        var breachId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/limit-breaches/{breachId}", new CreatedFundLimitBreachDto(breachId));
    }

    [EndpointSummary("End a recorded limit breach")]
    [EndpointDescription("Writes the last day of a breach that a person recorded. A measured breach is ended by a check only. TenantAdmin only (fund-limits R17).")]
    public static async Task<NoContent> EndFundLimitBreach(ISender sender, Guid id, Guid breachId, EndFundLimitBreachCommand command)
    {
        (command.FundId, command.BreachId) = (id, breachId);
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Withdraw a recorded limit breach")]
    [EndpointDescription("Keeps a breach that was recorded by mistake, with the reason, and counts it nowhere. TenantAdmin only (fund-limits R17).")]
    public static async Task<NoContent> WithdrawFundLimitBreach(ISender sender, Guid id, Guid breachId, WithdrawFundLimitBreachCommand command)
    {
        (command.FundId, command.BreachId) = (id, breachId);
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Assess a limit breach of a managed fund")]
    [EndpointDescription("Adds what the firm says of a breach beside every earlier assessment: Material or NotMaterial for a limit of the investment policy, RequirementNotMet or ExceptionApplies for a requirement of a PIE. TenantAdmin only (fund-limits R18).")]
    public static async Task<Created<CreatedFundLimitBreachAssessmentDto>> AssessFundLimitBreach(
        ISender sender, Guid id, Guid breachId, AssessFundLimitBreachCommand command)
    {
        (command.FundId, command.BreachId) = (id, breachId);
        var assessmentId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/limit-breaches/{breachId}", new CreatedFundLimitBreachAssessmentDto(assessmentId));
    }

    [EndpointSummary("List the quarter ends of a managed fund that is a multi-rate PIE")]
    [EndpointDescription("Returns a paged list of the quarter ends, the latest first, with the state of each requirement: whether it was met, and whether a failure of the quarter end before was put right. It changes nothing: whether the fund is still a PIE, the firm decides (fund-limits R20 to R23, R33).")]
    public static async Task<Ok<PagedList<PieQuarterEndDto>>> GetFundPieRequirements(
        ISender sender, Guid id, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundPieRequirementsQuery(id, page, pageSize, tenantId)));

    [EndpointSummary("State the last day on which a managed fund is a multi-rate PIE")]
    [EndpointDescription("Writes multiRatePieTo, today or later, or takes it away with null. After that day the fund has no more taxed income, and every write of its tax settings except the IRD number is 409 fund_tax_settings_ended. TenantAdmin only (fund-limits R24).")]
    public static async Task<NoContent> StateFundLastPieDay(ISender sender, Guid id, StateFundLastPieDayCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete the pending tax settings of a managed fund")]
    [EndpointDescription("Deletes the settings of a day that has not come. Settings in effect are 409 fund_tax_settings_in_effect. TenantAdmin only (fund-income R5).")]
    public static async Task<NoContent> DeleteFundTaxSettings(ISender sender, Guid id, Guid? tenantId = null)
    {
        await sender.Send(new DeleteFundTaxSettingsCommand(id, tenantId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the income of a managed fund by day")]
    [EndpointDescription("Returns a paged list of the stored fund incomes, newest day first: what the fund earned on each day as the platform works it out for tax, in NZD. Filters: from, to, taxYear, complete (fund-income R29).")]
    public static async Task<Ok<PagedList<FundIncomeSummaryDto>>> GetFundIncomes(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? from = null,
        string? to = null,
        string? taxYear = null,
        string? complete = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundIncomesQuery(id, page, pageSize, from, to, taxYear, complete, tenantId)));

    [EndpointSummary("Get the income of a managed fund on one day")]
    [EndpointDescription("Returns the stored fund income of one day with its lines, each with the figure it read and why it is or is not income. A day that is not worked out is 404 (fund-income R30).")]
    public static async Task<Ok<FundIncomeDto>> GetFundIncomeByDate(ISender sender, Guid id, string date, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundIncomeByDateQuery(id, date, tenantId)));

    [EndpointSummary("List the attributions of the income of a managed fund by day")]
    [EndpointDescription("Returns a paged list of the stored fund attributions, newest day first: how the income of each day was shared among the unit holders, in NZD. Filters: from, to, taxYear, complete (fund-tax R39).")]
    public static async Task<Ok<PagedList<FundAttributionSummaryDto>>> GetFundAttributions(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? from = null,
        string? to = null,
        string? taxYear = null,
        string? complete = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundAttributionsQuery(id, page, pageSize, from, to, taxYear, complete, tenantId)));

    [EndpointSummary("Get the attribution of the income of a managed fund on one day")]
    [EndpointDescription("Returns the stored fund attribution of one day. A day that is not attributed is 404 (fund-tax R39).")]
    public static async Task<Ok<FundAttributionDto>> GetFundAttributionByDate(ISender sender, Guid id, string date, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundAttributionByDateQuery(id, date, tenantId)));

    [EndpointSummary("List the lines of the attribution of one day")]
    [EndpointDescription("Returns a paged list of what each account was attributed on one day, by customer and account. Filter: accountId (fund-tax R39).")]
    public static async Task<Ok<PagedList<FundAttributionLineDto>>> GetFundAttributionLines(
        ISender sender, Guid id, string date, int page = 1, int pageSize = 20, Guid? accountId = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundAttributionLinesQuery(id, date, page, pageSize, accountId, tenantId)));

    [EndpointSummary("List the unit holders of a managed fund for tax")]
    [EndpointDescription("Returns a paged list of the accounts that hold units, by customer and account, with the rate a quarter would use now, whether an IRD number is overdue, whether the customer told the firm their rate in this tax year, and whether their IRD number is stored. Filters: basis (comma-separated), irdNumberOverdue, rateNotifiedInTaxYear, irdNumberHeld and irdNumberStored (fund-tax R38, fund-tax-statements R45).")]
    public static async Task<Ok<PagedList<UnitHolderTaxDetailsDto>>> GetUnitHolderTaxDetails(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? basis = null,
        string? irdNumberOverdue = null,
        string? rateNotifiedInTaxYear = null,
        string? irdNumberHeld = null,
        string? irdNumberStored = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetUnitHolderTaxDetailsQuery(
            id, page, pageSize, basis, irdNumberOverdue, rateNotifiedInTaxYear, irdNumberHeld, irdNumberStored, tenantId)));

    [EndpointSummary("List the tax quarters of a managed fund")]
    [EndpointDescription("Returns a paged list of the fund tax quarters, the latest first: the tax of the unit holders for each quarter, in NZD. Filters: status (comma-separated), taxYear, and open for those that are not applied or whose payment is due (fund-tax R40).")]
    public static async Task<Ok<PagedList<FundTaxQuarterSummaryDto>>> GetFundTaxQuarters(
        ISender sender, Guid id, int page = 1, int pageSize = 20, string? status = null, string? taxYear = null, bool? open = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxQuartersQuery(id, page, pageSize, status, taxYear, open, tenantId)));

    [EndpointSummary("Get a tax quarter of a managed fund")]
    [EndpointDescription("Returns one fund tax quarter with its totals, its days that are not complete, its release and its payment (fund-tax R40).")]
    public static async Task<Ok<FundTaxQuarterDto>> GetFundTaxQuarterById(ISender sender, Guid id, Guid quarterId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxQuarterByIdQuery(id, quarterId, tenantId)));

    [EndpointSummary("List the tax lines of a quarter")]
    [EndpointDescription("Returns a paged list of the tax of each account for the quarter, by customer and account. Filters: accountId, and outcome and basis (each comma-separated) (fund-tax R40).")]
    public static async Task<Ok<PagedList<FundTaxLineDto>>> GetFundTaxLines(
        ISender sender,
        Guid id,
        Guid quarterId,
        int page = 1,
        int pageSize = 20,
        Guid? accountId = null,
        string? outcome = null,
        string? basis = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxLinesQuery(id, quarterId, page, pageSize, accountId, outcome, basis, tenantId)));

    [EndpointSummary("Get the return figures of a tax quarter")]
    [EndpointDescription("Returns the figures of a quarter that is applied under the names of Inland Revenue's periodic return, in NZD. 404 until the quarter is applied (fund-tax-statements R27, R46).")]
    public static async Task<Ok<FundTaxQuarterReturnDto>> GetFundTaxQuarterReturn(ISender sender, Guid id, Guid quarterId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxQuarterReturnQuery(id, quarterId, tenantId)));

    [EndpointSummary("List the tax years of a managed fund")]
    [EndpointDescription("Returns a paged list of the tax years in which the fund has a tax quarter, the latest first, with the figures of the quarters that are applied, in NZD (fund-tax-statements R47).")]
    public static async Task<Ok<PagedList<FundTaxYearSummaryDto>>> GetFundTaxYears(
        ISender sender, Guid id, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxYearsQuery(id, page, pageSize, tenantId)));

    [EndpointSummary("Get a tax year of a managed fund")]
    [EndpointDescription("Returns the sums over the unit holders of the fund for a tax year, under the names of Inland Revenue's annual reconciliation, in NZD. Until its last quarter is applied they are those of the year so far (fund-tax-statements R30, R47).")]
    public static async Task<Ok<FundTaxYearDto>> GetFundTaxYear(ISender sender, Guid id, string taxYear, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxYearQuery(id, taxYear, tenantId)));

    [EndpointSummary("List the unit holders of a tax year")]
    [EndpointDescription("Returns a paged list of the tax of each unit holder for the tax year, by customer and account, with the holder as a certificate names them; the IRD number is masked. Filters: accountId, and missing for those who lack one of IrdNumber, Address and DateOfBirth (comma-separated) (fund-tax-statements R12, R47).")]
    public static async Task<Ok<PagedList<FundTaxYearUnitHolderDto>>> GetFundTaxYearUnitHolders(
        ISender sender,
        Guid id,
        string taxYear,
        int page = 1,
        int pageSize = 20,
        Guid? accountId = null,
        string? missing = null,
        Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTaxYearUnitHoldersQuery(id, taxYear, page, pageSize, accountId, missing, tenantId)));

    [EndpointSummary("Make a file for Inland Revenue")]
    [EndpointDescription("Returns the return of an applied quarter, or the annual reconciliation or the investor certificates of a final tax year, as a file in Inland Revenue's layout, and records that it was made. The certificates name the unit holders with their IRD numbers. The platform files nothing. TenantAdmin only (fund-tax-statements R33 to R39).")]
    public static async Task<IResult> MakeInlandRevenueFile(ISender sender, HttpResponse response, Guid id, MakeInlandRevenueFileCommand command)
    {
        command.FundId = id;
        var file = await sender.Send(command);
        response.Headers.CacheControl = "no-store";
        response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(file.Content, file.ContentType, file.FileName);
    }

    [EndpointSummary("List the files made for Inland Revenue")]
    [EndpointDescription("Returns a paged list of the files that were made of the fund, the newest first: what each held, its hash, who made it and when. It does not say that a file was filed. Filters: kind (comma-separated) and taxYear (fund-tax-statements R39).")]
    public static async Task<Ok<PagedList<InlandRevenueFileDto>>> GetInlandRevenueFiles(
        ISender sender, Guid id, int page = 1, int pageSize = 20, string? kind = null, string? taxYear = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetInlandRevenueFilesQuery(id, page, pageSize, kind, taxYear, tenantId)));

    [EndpointSummary("Release a held tax quarter")]
    [EndpointDescription("Has a quarter with a day that is not complete applied as it was worked out, with a reason. The next run applies it. TenantAdmin only (fund-tax R18).")]
    public static async Task<NoContent> ReleaseFundTaxQuarter(ISender sender, Guid id, Guid quarterId, ReleaseFundTaxQuarterCommand command)
    {
        command.FundId = id;
        command.QuarterId = quarterId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Record the payment of the tax of a quarter")]
    [EndpointDescription("Joins the line of the fund's bank account that paid Inland Revenue, or that is its refund, to the quarter, and posts it on the fund's account. TenantAdmin only (fund-tax R29).")]
    public static async Task<NoContent> RecordFundTaxPayment(ISender sender, Guid id, Guid quarterId, RecordFundTaxPaymentCommand command)
    {
        command.FundId = id;
        command.QuarterId = quarterId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Make the exit notices of a tax quarter")]
    [EndpointDescription("Has a Fund Exit Notice made for each unit holder who had left when the tax of the quarter was applied and who has none: for a quarter that was applied before the notices existed or while the report was not granted. TenantAdmin only (fund-tax-statements R26).")]
    public static async Task<NoContent> MakeFundExitNotices(ISender sender, Guid id, Guid quarterId)
    {
        await sender.Send(new MakeFundExitNoticesOfQuarterCommand(id, quarterId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("List pricing errors")]
    [EndpointDescription("Returns a paged list of the pricing errors of a managed fund, the latest last day first. Optional filters: status (comma-separated) and open.")]
    public static async Task<Ok<PagedList<PricingErrorSummaryDto>>> GetPricingErrors(
        ISender sender, Guid id, int page = 1, int pageSize = 20, string? status = null, bool? open = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetPricingErrorsQuery(id, page, pageSize, status, open, tenantId)));

    [EndpointSummary("Record a pricing error")]
    [EndpointDescription("Records as a draft that the published unit price of one or more days was wrong, with the net asset value each day should have had, and works out who was affected and by how much. TenantAdmin only.")]
    public static async Task<Created<CreatedPricingErrorDto>> RecordPricingError(ISender sender, Guid id, RecordPricingErrorCommand command)
    {
        command.FundId = id;
        var errorId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/pricing-errors/{errorId}", new CreatedPricingErrorDto(errorId));
    }

    [EndpointSummary("Get a pricing error")]
    [EndpointDescription("Returns one pricing error with its days, its totals, what the firm pays and the people who decided.")]
    public static async Task<Ok<PricingErrorDto>> GetPricingErrorById(ISender sender, Guid id, Guid errorId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetPricingErrorByIdQuery(id, errorId, tenantId)));

    [EndpointSummary("Change a pricing error")]
    [EndpointDescription("Replaces the whole of a draft and works it out again. TenantAdmin only.")]
    public static async Task<NoContent> ChangePricingError(ISender sender, Guid id, Guid errorId, ChangePricingErrorCommand command)
    {
        command.FundId = id;
        command.ErrorId = errorId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete a pricing error")]
    [EndpointDescription("Deletes a draft. TenantAdmin only.")]
    public static async Task<NoContent> DeletePricingError(ISender sender, Guid id, Guid errorId, Guid? tenantId = null)
    {
        await sender.Send(new DeletePricingErrorCommand(id, errorId, tenantId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("Propose the outcome of a pricing error")]
    [EndpointDescription("Says that a draft is Material or NotMaterial, with a reason. A second person approves it. TenantAdmin only.")]
    public static async Task<NoContent> ProposePricingError(ISender sender, Guid id, Guid errorId, ProposePricingErrorCommand command)
    {
        command.FundId = id;
        command.ErrorId = errorId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Withdraw the proposed outcome of a pricing error")]
    [EndpointDescription("Drops the proposal, so that the pricing error is a draft again. TenantAdmin only.")]
    public static async Task<NoContent> WithdrawPricingError(ISender sender, Guid id, Guid errorId, WithdrawPricingErrorCommand command)
    {
        command.FundId = id;
        command.ErrorId = errorId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Approve the outcome of a pricing error")]
    [EndpointDescription("Approves what another person proposed. The next valuation run applies a material error. TenantAdmin only.")]
    public static async Task<NoContent> ApprovePricingError(ISender sender, Guid id, Guid errorId, ApprovePricingErrorCommand command)
    {
        command.FundId = id;
        command.ErrorId = errorId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Write the follow-up of a pricing error")]
    [EndpointDescription("Replaces the day the cause was put right and what the firm did so that it does not happen again. TenantAdmin only.")]
    public static async Task<NoContent> WritePricingErrorFollowUp(ISender sender, Guid id, Guid errorId, WritePricingErrorFollowUpCommand command)
    {
        command.FundId = id;
        command.ErrorId = errorId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the deals of a pricing error")]
    [EndpointDescription("Returns a paged list of the instructions that were dealt at a price of the pricing error, as dealt and at the correct price.")]
    public static async Task<Ok<PagedList<PricingErrorDealDto>>> GetPricingErrorDeals(
        ISender sender, Guid id, Guid errorId, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetPricingErrorDealsQuery(id, errorId, page, pageSize, tenantId)));

    [EndpointSummary("List the compensation lines of a pricing error")]
    [EndpointDescription("Returns a paged list of what each account is owed, or gained, by the pricing error, sorted by the name of the customer.")]
    public static async Task<Ok<PagedList<PricingErrorCompensationLineDto>>> GetPricingErrorCompensationLines(
        ISender sender, Guid id, Guid errorId, int page = 1, int pageSize = 20, string? position = null, string? remedy = null,
        bool? belowMinimum = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(
            new GetPricingErrorCompensationLinesQuery(id, errorId, page, pageSize, position, remedy, belowMinimum, tenantId)));

    [EndpointSummary("Record a compensation paid outside the platform")]
    [EndpointDescription("Records the day and a note of the payment that the firm made by itself to a unit holder whose account takes no posting. TenantAdmin only.")]
    public static async Task<NoContent> RecordCompensationPayment(
        ISender sender, Guid id, Guid errorId, Guid lineId, RecordCompensationPaymentCommand command)
    {
        command.FundId = id;
        command.ErrorId = errorId;
        command.LineId = lineId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Read the return of a managed fund")]
    [EndpointDescription("Returns the change of the published unit price from the day before from to the end of to, before tax and after the tax of a unit holder at 28%. Defaults to the time since the first price day, and to is at most the last day the fund is dealt for. The answer has the day each price is of, and the pricing errors of those days. Status NoPrice and no figure for a fund with no return yet (fund-update R9 to R15, R44).")]
    public static async Task<Ok<FundReturnDto>> GetFundReturn(
        ISender sender, Guid id, string? from = null, string? to = null, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundReturnQuery(id, from, to, tenantId)));

    [EndpointSummary("Get the fund update settings of a managed fund")]
    [EndpointDescription("Returns the firm's own texts for the fund update of the fund, with the key personnel and the risk category that the firm states. A fund with no settings yet has an empty record with no rowVersion (fund-update R4, R46).")]
    public static async Task<Ok<FundUpdateSettingsDto>> GetFundUpdateSettings(ISender sender, Guid id, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundUpdateSettingsQuery(id, tenantId)));

    [EndpointSummary("Write the fund update settings of a managed fund")]
    [EndpointDescription("Replaces the whole record: what the body leaves out is empty. The first write of a fund takes no rowVersion. TenantAdmin only (fund-update R4 to R6).")]
    public static async Task<NoContent> WriteFundUpdateSettings(ISender sender, Guid id, WriteFundUpdateSettingsCommand command)
    {
        command.FundId = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the target investment mixes of a managed fund")]
    [EndpointDescription("Returns every target investment mix of the fund: the first row, which has no effectiveFrom, then by effectiveFrom, each with its state: InEffect or Pending (fund-update R7, R46).")]
    public static async Task<Ok<PagedList<FundTargetInvestmentMixDto>>> GetFundTargetInvestmentMixes(
        ISender sender, Guid id, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTargetInvestmentMixesQuery(id, page, pageSize, tenantId)));

    [EndpointSummary("Add a target investment mix to a managed fund")]
    [EndpointDescription("Adds what the fund aims to hold: a whole percentage per asset category, adding up to 100. The first one of a fund takes no effectiveFrom; every other needs a day after today (UTC). TenantAdmin only (fund-update R7, R8).")]
    public static async Task<Created<CreatedFundTargetInvestmentMixDto>> AddFundTargetInvestmentMix(
        ISender sender, Guid id, AddFundTargetInvestmentMixCommand command)
    {
        command.FundId = id;
        var mixId = await sender.Send(command);
        return TypedResults.Created($"/managed-funds/{id}/target-investment-mixes/{mixId}", new CreatedFundTargetInvestmentMixDto(mixId));
    }

    [EndpointSummary("Get one target investment mix of a managed fund")]
    [EndpointDescription("Returns one target investment mix by PublicId, with its state: InEffect or Pending (fund-update R46).")]
    public static async Task<Ok<FundTargetInvestmentMixDto>> GetFundTargetInvestmentMixById(ISender sender, Guid id, Guid mixId, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundTargetInvestmentMixByIdQuery(id, mixId, tenantId)));

    [EndpointSummary("Change a pending target investment mix of a managed fund")]
    [EndpointDescription("Replaces the whole of a mix that has not reached its first day. One in effect is 409 target_investment_mix_in_effect. TenantAdmin only (fund-update R8).")]
    public static async Task<NoContent> ChangeFundTargetInvestmentMix(
        ISender sender, Guid id, Guid mixId, ChangeFundTargetInvestmentMixCommand command)
    {
        command.FundId = id;
        command.MixId = mixId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Delete a pending target investment mix of a managed fund")]
    [EndpointDescription("Deletes a mix that has not reached its first day. One in effect is 409 target_investment_mix_in_effect. TenantAdmin only (fund-update R8).")]
    public static async Task<NoContent> DeleteFundTargetInvestmentMix(ISender sender, Guid id, Guid mixId, Guid? tenantId = null)
    {
        await sender.Send(new DeleteFundTargetInvestmentMixCommand(id, mixId, tenantId));
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the quarter ends of a managed fund")]
    [EndpointDescription("Returns a paged list of the quarter ends that have come since the fund had its first price, the latest first: whether the figures of each can be read, and what it waits for: NoPrice, NotDealt or NotAttributed (fund-update R16, R45).")]
    public static async Task<Ok<PagedList<FundUpdateQuarterDto>>> GetFundUpdateQuarters(
        ISender sender, Guid id, int page = 1, int pageSize = 20, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundUpdateQuartersQuery(id, page, pageSize, tenantId)));

    [EndpointSummary("Read the figures of a managed fund at a quarter end")]
    [EndpointDescription("Returns what a fund update prints: the value of the fund, its returns before and after tax, its fund charges, what it invests in, its largest assets and its risk indicator, with the notes that apply and what is not stated yet. Worked out on the read. A quarter end that is not ready has its reason and no figure (fund-update R17 to R29, R45).")]
    public static async Task<Ok<FundUpdateDto>> GetFundUpdateFigures(ISender sender, Guid id, string quarterEnd, Guid? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetFundUpdateFiguresQuery(id, quarterEnd, tenantId)));

    [EndpointSummary("Release the fund update of a quarter")]
    [EndpointDescription("Makes a finished execution of the Fund Update the fund update of the quarter, which an Adviser and a Customer read under /dealing-funds. It replaces the one released before; the same execution again changes nothing. TenantAdmin only (fund-update R40).")]
    public static async Task<NoContent> ReleaseFundUpdate(ISender sender, Guid id, string quarterEnd, ReleaseFundUpdateCommand command)
    {
        command.FundId = id;
        command.QuarterEnd = quarterEnd;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Withdraw the released fund update of a quarter")]
    [EndpointDescription("Ends the current release, with a reason. It is kept, and nobody reads the document under /dealing-funds until the next release. TenantAdmin only (fund-update R41).")]
    public static async Task<NoContent> WithdrawFundUpdate(ISender sender, Guid id, string quarterEnd, WithdrawFundUpdateCommand command)
    {
        command.FundId = id;
        command.QuarterEnd = quarterEnd;
        await sender.Send(command);
        return TypedResults.NoContent();
    }
}
