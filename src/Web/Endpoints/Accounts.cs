using MyWealthV2.Application.AdvisoryFees.Accruals;
using MyWealthV2.Application.AdvisoryFees.Charges;
using Microsoft.AspNetCore.Authorization;
using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Accounts.Commands.CloseAccount;
using MyWealthV2.Application.Accounts.Commands.CreateAccount;
using MyWealthV2.Application.Accounts.Commands.ReopenAccount;
using MyWealthV2.Application.Accounts.Commands.SetDividendReinvestment;
using MyWealthV2.Application.Accounts.Commands.UpdateAccount;
using MyWealthV2.Application.Accounts.Queries.GetAccountById;
using MyWealthV2.Application.Accounts.Queries.GetAccountCashBalance;
using MyWealthV2.Application.Accounts.Queries.GetAccounts;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Interest.Accruals;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.Common.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using MyWealthV2.Application.Accounts.Queries.GetAccountHoldings;
using MyWealthV2.Application.Accounts.Queries.GetDepositInstructions;
using MyWealthV2.Application.Performance;
using MyWealthV2.Application.Performance.Queries.GetAccountPerformance;
using MyWealthV2.Application.Portfolios;
using MyWealthV2.Application.Portfolios.Commands.AssignPortfolio;
using MyWealthV2.Application.Portfolios.Commands.LinkAssignmentAdvice;
using MyWealthV2.Application.Portfolios.Commands.RebalanceAccount;
using MyWealthV2.Application.Portfolios.Commands.UnassignPortfolio;
using MyWealthV2.Application.Portfolios.Queries.GetAccountPortfolio;
using MyWealthV2.Application.Portfolios.Queries.GetAccountPortfolioAssignments;
using MyWealthV2.Web.Infrastructure;

using MyWealthV2.Application.Rebalances;
using MyWealthV2.Application.Valuations;
using MyWealthV2.Application.Valuations.Queries.GetAccountValuation;
using MyWealthV2.Application.Valuations.Queries.GetStoredValuations;

namespace MyWealthV2.Web.Endpoints;

public class Accounts : IEndpointGroup
{
    public static string RoutePrefix => "/accounts";

    public static void Map(RouteGroupBuilder groupBuilder)
    {
        groupBuilder.MapGet(GetAccounts).RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetCashBalance, "{id}/cash-balance").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAccount, "{id}").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapPost(CreateAccount).RequireAuthorization(Policies.AccountsCreate);
        groupBuilder.MapPut(UpdateAccount, "{id}").RequireAuthorization(Policies.AccountsManage);
        groupBuilder.MapPut(SetDividendReinvestment, "{accountId:guid}/dividend-reinvestment").RequireAuthorization(Policies.AccountsManage);
        groupBuilder.MapPost(CloseAccount, "{id}/close").RequireAuthorization(Policies.AccountsManage);
        groupBuilder.MapPost(ReopenAccount, "{id}/reopen").RequireAuthorization(Policies.AccountsManage);
        groupBuilder.MapGet(GetHoldings, "{id}/holdings").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetValuation, "{id}/valuation").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetStoredValuations, "{id}/valuations").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetStoredValuation, "{id}/valuations/{date}").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetPerformance, "{id}/performance").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAccountPortfolio, "{id}/portfolio").RequireAuthorization(ReadPortfolio);
        groupBuilder.MapGet(GetDepositInstructions, "{id}/deposit-instructions").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAccountFundTaxLines, "{id:guid}/fund-tax-lines").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAccountFundTaxSummaries, "{id:guid}/fund-tax-summaries").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetInterestAccruals, "{id:guid}/interest-accruals").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAdvisoryFeeAccruals, "{id:guid}/advisory-fee-accruals").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAccountAdvisoryFeeSchedule, "{id:guid}/advisory-fee-schedule").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAdvisoryFeeCharges, "{accountId:guid}/advisory-fee-charges").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapGet(GetAdvisoryFeeCharge, "{accountId:guid}/advisory-fee-charges/{id:guid}").RequireAuthorization(Policies.AccountsRead);
        groupBuilder.MapPost(WaiveAdvisoryFeeCharge, "{accountId:guid}/advisory-fee-charges/{id:guid}/waive")
            .RequireAuthorization(Policies.AdvisoryFeeChargesWaive);
        groupBuilder.MapPost(AssignPortfolio, "{id}/portfolio").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(LinkAssignmentAdvice, "{id:guid}/portfolio/advice").RequireAuthorization(Policies.AdviceManage);
        groupBuilder.MapGet(GetAccountPortfolioAssignments, "{id:guid}/portfolio/assignments").RequireAuthorization(ReadAssignments);
        groupBuilder.MapDelete(UnassignPortfolio, "{id}/portfolio").RequireAuthorization(Policies.TransactionsCreate);
        groupBuilder.MapPost(RebalanceAccount, "{id}/rebalance").RequireAuthorization(Policies.TransactionsCreate);
    }

    private static readonly AuthorizationPolicy ReadPortfolio = new AuthorizationPolicyBuilder()
        .AddRequirements(new AnyPermissionRequirement(Policies.PortfoliosRead, Policies.AccountsRead))
        .Build();

    private static readonly AuthorizationPolicy ReadAssignments = new AuthorizationPolicyBuilder()
        .AddRequirements(new AnyPermissionRequirement(Policies.PortfoliosRead, Policies.AdviceRead))
        .Build();

    [EndpointSummary("List accounts")]
    [EndpointDescription("Returns a paged list of the accounts of customers in one tenant. With managedFundId, the accounts of that fund and no other.")]
    public static async Task<Ok<PagedList<AccountDto>>> GetAccounts(
        ISender sender,
        int page = 1,
        int pageSize = 20,
        string? enabledOnly = null,
        string? search = null,
        Guid? tenantId = null,
        Guid? customerId = null,
        string? type = null,
        string? custodyMode = null,
        string? depositReference = null,
        string? hasUnpaidAdvisoryFee = null,
        string? status = null,
        Guid? managedFundId = null)
    {
        var result = await sender.Send(new GetAccountsQuery(
            page, pageSize, enabledOnly, search, tenantId, customerId, type, custodyMode, depositReference, hasUnpaidAdvisoryFee,
            status, managedFundId));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get an account cash balance")]
    [EndpointDescription("Returns the computed cash sum for one account.")]
    public static async Task<Ok<AccountCashBalanceDto>> GetCashBalance(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetAccountCashBalanceQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Get deposit instructions")]
    [EndpointDescription("Returns where to pay in to an Open Custodial account, and the reference to quote.")]
    public static async Task<Ok<DepositInstructionsDto>> GetDepositInstructions(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetDepositInstructionsQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("List an account's daily interest accruals")]
    [EndpointDescription("The account's daily accrual rows, newest day first, with filters from, to, transactionId and posted.")]
    public static async Task<Ok<PagedList<InterestAccrualDto>>> GetInterestAccruals(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        DateOnly? from = null,
        DateOnly? to = null,
        Guid? transactionId = null,
        bool? posted = null) =>
        TypedResults.Ok(await sender.Send(new GetInterestAccrualsQuery(id, page, pageSize, from, to, transactionId, posted)));

    [EndpointSummary("Get an account")]
    [EndpointDescription("Returns one account by PublicId.")]
    public static async Task<Ok<AccountDto>> GetAccount(ISender sender, Guid id)
    {
        var item = await sender.Send(new GetAccountByIdQuery(id));
        return TypedResults.Ok(item);
    }

    [EndpointSummary("Create an account")]
    [EndpointDescription("Opens an account under a Customer in the current tenant, or in a chosen tenant for SystemAdmin.")]
    public static async Task<Created<CreatedAccountDto>> CreateAccount(
        ISender sender,
        CreateAccountCommand command)
    {
        var id = await sender.Send(command);
        return TypedResults.Created($"/accounts/{id}", new CreatedAccountDto(id));
    }

    [EndpointSummary("Rename an account")]
    [EndpointDescription("Updates the account display name. Type, custody mode and currency cannot change.")]
    public static async Task<NoContent> UpdateAccount(ISender sender, Guid id, UpdateAccountCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Set the dividend reinvestment election")]
    [EndpointDescription("Sets whether a Custodial account reinvests dividends that offer a reinvestment plan.")]
    public static async Task<NoContent> SetDividendReinvestment(
        ISender sender,
        Guid accountId,
        SetAccountDividendReinvestmentCommand command)
    {
        command.AccountId = accountId;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Close an account")]
    [EndpointDescription("Closes an account. Idempotent.")]
    public static async Task<NoContent> CloseAccount(ISender sender, Guid id, CloseAccountCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Reopen an account")]
    [EndpointDescription("Reopens an account. Idempotent.")]
    public static async Task<NoContent> ReopenAccount(ISender sender, Guid id, ReopenAccountCommand command)
    {
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Get all holdings")]
    [EndpointDescription("Get all holdings for an account")]
    public static async Task<Ok<AccountHoldingsDto>> GetHoldings(ISender sender, Guid id)
    {
        var result = await sender.Send(new GetAccountHoldingsQuery(id));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Get the valuation of an account for a day")]
    [EndpointDescription("What the account was worth at the end of one UTC day (date=yyyy-MM-dd, required, not after today): the cash and each holding of that day at the stored price and FX rate as of the day. A holding that cannot be valued has a status and no value, and complete is false.")]
    public static async Task<Ok<AccountValuationDto>> GetValuation(ISender sender, Guid id, string? date = null) =>
        TypedResults.Ok(await sender.Send(new GetAccountValuationQuery(id, date)));

    [EndpointSummary("Get the performance of an account")]
    [EndpointDescription("The time-weighted and money-weighted return of a Custodial account over a period of days, net and gross of the advisory fee, with the amounts, the external flows and each day, from the stored valuations and the ledger. from and to are optional dates, up to the last day the account is valued for.")]
    public static async Task<Ok<AccountPerformanceDto>> GetPerformance(ISender sender, Guid id, string? from = null, string? to = null) =>
        TypedResults.Ok(await sender.Send(new GetAccountPerformanceQuery(id, from, to)));

    [EndpointSummary("List the stored valuations of an account")]
    [EndpointDescription("The value of a Custodial account on each day the valuation run stored, newest day first. Filters from, to and complete.")]
    public static async Task<Ok<PagedList<StoredValuationSummaryDto>>> GetStoredValuations(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? from = null,
        string? to = null,
        bool? complete = null) =>
        TypedResults.Ok(await sender.Send(new GetStoredValuationsQuery(id, page, pageSize, from, to, complete)));

    [EndpointSummary("List the advisory fee accruals of an account")]
    [EndpointDescription("The advisory fee each day accrued on the stored value of a Custodial account, newest day first, with the value, its complete mark, the schedule and the effective rate. Filters from, to and complete. Nothing is posted.")]
    public static async Task<Ok<PagedList<AdvisoryFeeAccrualDto>>> GetAdvisoryFeeAccruals(
        ISender sender,
        Guid id,
        int page = 1,
        int pageSize = 20,
        string? from = null,
        string? to = null,
        bool? complete = null,
        string? billed = null,
        Guid? chargeId = null) =>
        TypedResults.Ok(await sender.Send(new GetAdvisoryFeeAccrualsQuery(id, page, pageSize, from, to, complete, billed, chargeId)));

    [EndpointSummary("Get the advisory fee rates of an account")]
    [EndpointDescription("The advisory fee schedule that applies to the account today and the pending rows of its currency, by first day. An External account pays no advisory fee.")]
    public static async Task<Ok<AccountAdvisoryFeeScheduleDto>> GetAccountAdvisoryFeeSchedule(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetAccountAdvisoryFeeScheduleQuery(id)));

    [EndpointSummary("List the advisory fee charges of an account")]
    [EndpointDescription("What the account was billed for each run of complete months, the latest period first, with what was collected, waived and is unpaid. Filters unpaid, from and to on the period's last day.")]
    public static async Task<Ok<PagedList<AdvisoryFeeChargeDto>>> GetAdvisoryFeeCharges(
        ISender sender,
        Guid accountId,
        int page = 1,
        int pageSize = 20,
        string? unpaid = null,
        string? from = null,
        string? to = null,
        string? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetAdvisoryFeeChargesQuery(accountId, page, pageSize, unpaid, from, to, tenantId)));

    [EndpointSummary("Get an advisory fee charge of an account")]
    [EndpointDescription("One charge with the Fee Transactions that collected it and its waiver. A Customer sees no note and no person of a waiver.")]
    public static async Task<Ok<AdvisoryFeeChargeDto>> GetAdvisoryFeeCharge(ISender sender, Guid accountId, Guid id, string? tenantId = null) =>
        TypedResults.Ok(await sender.Send(new GetAdvisoryFeeChargeByIdQuery(accountId, id, tenantId)));

    [EndpointSummary("Waive the unpaid part of an advisory fee charge")]
    [EndpointDescription("A TenantAdmin gives up all that is unpaid of one charge, with a note. No Transaction is written: the unpaid fee was never in the ledger. Available cash rises by the amount waived.")]
    public static async Task<NoContent> WaiveAdvisoryFeeCharge(
        ISender sender,
        Guid accountId,
        Guid id,
        WaiveAdvisoryFeeChargeCommand command)
    {
        command.AccountId = accountId;
        command.Id = id;
        await sender.Send(command);
        return TypedResults.NoContent();
    }

    [EndpointSummary("Get the stored valuation of an account for a day")]
    [EndpointDescription("The valuation the valuation run stored for one day, with the price and rate each line used, the run and when it was stored.")]
    public static async Task<Ok<StoredValuationDto>> GetStoredValuation(ISender sender, Guid id, string date) =>
        TypedResults.Ok(await sender.Send(new GetStoredValuationQuery(id, date)));

    [EndpointSummary("Get the account portfolio")]
    [EndpointDescription("Returns the active portfolio assignment, the last rebalance status and the advice it follows: the whole advice link for a person of the firm who reads advice, and for a customer only the advice record the portfolio follows (advice-assignments R18, R20).")]
    public static async Task<Ok<AccountPortfolioDto>> GetAccountPortfolio(ISender sender, Guid id)
    {
        var result = await sender.Send(new GetAccountPortfolioQuery(id));
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Assign a portfolio")]
    [EndpointDescription("Assigns one portfolio to an open Custodial account and proposes a rebalance of it (rebalances R10). It may name the recommendation of an advice record it follows, or a note; a firm may ask for one (advice-assignments R8, R13).")]
    public static async Task<Ok<RebalanceProposalDto>> AssignPortfolio(
        ISender sender,
        Guid id,
        AssignPortfolioCommand command)
    {
        command.AccountId = id;
        var result = await sender.Send(command);
        return TypedResults.Ok(result);
    }

    [EndpointSummary("Name the advice an assignment follows")]
    [EndpointDescription("Adds a line to the active portfolio assignment: a recommendation of an advice record, a note, or both. It trades nothing (advice-assignments R9).")]
    public static async Task<NoContent> LinkAssignmentAdvice(ISender sender, Guid id, LinkAssignmentAdviceCommand command)
    {
        await sender.Send(command.For(id));
        return TypedResults.NoContent();
    }

    [EndpointSummary("List the portfolio assignments of an account")]
    [EndpointDescription("Returns every assignment the account had, the active one first, with who assigned and removed it and the advice it follows (advice-assignments R19).")]
    public static async Task<Ok<IReadOnlyList<PortfolioAssignmentDto>>> GetAccountPortfolioAssignments(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new GetAccountPortfolioAssignmentsQuery(id)));

    [EndpointSummary("Unassign a portfolio")]
    [EndpointDescription("Removes the active portfolio assignment and leaves holdings unchanged.")]
    public static async Task<NoContent> UnassignPortfolio(ISender sender, Guid id)
    {
        await sender.Send(new UnassignPortfolioCommand { AccountId = id });
        return TypedResults.NoContent();
    }

    [EndpointSummary("Propose a rebalance of an account")]
    [EndpointDescription("Proposes a rebalance of the account towards its portfolio's targets. Nothing is traded until a person confirms it at POST /rebalances/{id}/confirm (rebalances R10).")]
    public static async Task<Ok<RebalanceProposalDto>> RebalanceAccount(ISender sender, Guid id) =>
        TypedResults.Ok(await sender.Send(new RebalanceAccountCommand { AccountId = id }));

    [EndpointSummary("List what an account was taxed on by managed funds")]
    [EndpointDescription("Returns a paged list of the tax lines of the account in the quarters that are applied, the latest quarter first (fund-tax R41).")]
    public static async Task<Ok<PagedList<AccountFundTaxLineDto>>> GetAccountFundTaxLines(ISender sender, Guid id, int page = 1, int pageSize = 20) =>
        TypedResults.Ok(await sender.Send(new GetAccountFundTaxLinesQuery(id, page, pageSize)));

    [EndpointSummary("List the tax summaries of an account")]
    [EndpointDescription("Returns a paged list of what managed funds attributed to the account and paid for it, one entry per tax year and fund, the latest year first, in NZD, each with its tax lines. Filter: taxYear (fund-tax-statements R49).")]
    public static async Task<Ok<PagedList<AccountFundTaxSummaryDto>>> GetAccountFundTaxSummaries(
        ISender sender, Guid id, int page = 1, int pageSize = 20, string? taxYear = null) =>
        TypedResults.Ok(await sender.Send(new GetAccountFundTaxSummariesQuery(id, page, pageSize, taxYear)));
}
