using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Reports.AdviserBalances;
using MyWealthV2.Application.Reports.BankReconciliation;
using MyWealthV2.Application.Reports.CustodianReconciliation;
using MyWealthV2.Application.Reports.CustomerAdviceDocument;
using MyWealthV2.Application.Reports.DueDiligenceRegister;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.CustomerPricingErrorNotice;
using MyWealthV2.Application.Reports.CustomerStatement;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Application.Reports.CustomerUnitConfirmation;
using MyWealthV2.Application.Reports.CustomerTransactions;
using MyWealthV2.Application.Reports.FeeIncome;
using MyWealthV2.Application.Reports.FundExitNotice;
using MyWealthV2.Application.Reports.FundPricingError;
using MyWealthV2.Application.Reports.FundsUnderManagement;
using MyWealthV2.Application.Reports.FundTaxReturn;
using MyWealthV2.Application.Reports.FundTaxStatement;
using MyWealthV2.Application.Reports.FundUpdate;
using MyWealthV2.Application.Reports.LimitBreach;
using MyWealthV2.Application.Reports.Tax.CustomerFif;
using MyWealthV2.Application.Reports.Tax.CustomerIncomeSummary;

namespace MyWealthV2.Application.Reports;

/// <summary>
/// The catalog reports and the report job. Each report registers its <see cref="IReportRequests"/> (webapi) and its
/// <see cref="IReportGenerator"/> (worker). Called from the Infrastructure composition, which both hosts share: the
/// worker does not call <c>AddApplicationServices</c>.
/// </summary>
public static class ReportServices
{
    public static IServiceCollection AddReports(this IServiceCollection services)
    {
        services.AddScoped<IReportRequests, CustomerTransactionsReportRequests>();
        services.AddScoped<IReportGenerator, CustomerTransactionsReportGenerator>();

        services.AddScoped<IReportRequests, AdviserBalancesReportRequests>();
        services.AddScoped<IReportGenerator, AdviserBalancesReportGenerator>();

        services.AddScoped<IReportRequests, BankReconciliationReportRequests>();
        services.AddScoped<IReportGenerator, BankReconciliationReportGenerator>();

        services.AddScoped<IReportRequests, CustomerAdviceDocumentReportRequests>();
        services.AddScoped<IReportGenerator, CustomerAdviceDocumentReportGenerator>();
        services.AddScoped<AdviceDocumentSourceReader>();

        services.AddScoped<IReportRequests, CustomerFifReportRequests>();
        services.AddScoped<IReportGenerator, CustomerFifReportGenerator>();

        services.AddScoped<IReportRequests, CustomerIncomeSummaryReportRequests>();
        services.AddScoped<IReportGenerator, CustomerIncomeSummaryReportGenerator>();

        services.AddScoped<IReportRequests, CustomerPerformanceReportRequests>();
        services.AddScoped<IReportGenerator, CustomerPerformanceReportGenerator>();

        services.AddScoped<IReportRequests, CustomerPricingErrorNoticeReportRequests>();
        services.AddScoped<IReportGenerator, CustomerPricingErrorNoticeReportGenerator>();
        services.AddScoped<PricingErrorNoticeSourceReader>();

        services.AddScoped<IReportRequests, CustomerStatementReportRequests>();
        services.AddScoped<IReportGenerator, CustomerStatementReportGenerator>();
        services.AddScoped<CustomerStatementSourceReader>();

        services.AddScoped<IReportRequests, FundExitNoticeReportRequests>();
        services.AddScoped<IReportGenerator, FundExitNoticeReportGenerator>();
        services.AddScoped<FundExitNoticeSourceReader>();

        services.AddScoped<IReportRequests, FundTaxReturnReportRequests>();
        services.AddScoped<IReportGenerator, FundTaxReturnReportGenerator>();
        services.AddScoped<FundTaxReturnSourceReader>();
        services.AddScoped<IReportRequests, FundUpdateReportRequests>();
        services.AddScoped<IReportGenerator, FundUpdateReportGenerator>();
        services.AddScoped<FundUpdateSourceReader>();
        services.AddScoped<IReportRequests, LimitBreachReportRequests>();
        services.AddScoped<IReportGenerator, LimitBreachReportGenerator>();
        services.AddScoped<LimitBreachSourceReader>();

        services.AddScoped<IReportRequests, FundTaxStatementReportRequests>();
        services.AddScoped<IReportGenerator, FundTaxStatementReportGenerator>();
        services.AddScoped<FundTaxStatementSourceReader>();

        services.AddScoped<IReportRequests, CustomerTradeConfirmationReportRequests>();
        services.AddScoped<IReportGenerator, CustomerTradeConfirmationReportGenerator>();
        services.AddScoped<TradeConfirmationSourceReader>();

        services.AddScoped<IReportRequests, CustomerUnitConfirmationReportRequests>();
        services.AddScoped<IReportGenerator, CustomerUnitConfirmationReportGenerator>();
        services.AddScoped<UnitConfirmationSourceReader>();

        services.AddScoped<IReportRequests, FundsUnderManagementReportRequests>();
        services.AddScoped<IReportGenerator, FundsUnderManagementReportGenerator>();

        services.AddScoped<IReportRequests, FeeIncomeReportRequests>();
        services.AddScoped<IReportGenerator, FeeIncomeReportGenerator>();

        services.AddScoped<IReportRequests, PricingErrorReportRequests>();
        services.AddScoped<IReportGenerator, PricingErrorReportGenerator>();
        services.AddScoped<PricingErrorReportSourceReader>();

        services.AddScoped<IReportRequests, CustodianReconciliationReportRequests>();
        services.AddScoped<IReportGenerator, CustodianReconciliationReportGenerator>();
        services.AddScoped<IReportRequests, DueDiligenceRegisterReportRequests>();
        services.AddScoped<DueDiligenceRegisterReader>();
        services.AddScoped<IReportGenerator, DueDiligenceRegisterReportGenerator>();

        services.AddScoped<IReportRequestsRegistry, ReportRequestsRegistry>();
        services.AddScoped<IReportGeneratorRegistry, ReportGeneratorRegistry>();
        services.AddScoped<ReportJob>();
        services.AddScoped<ReportEventExecutions>();
        services.AddScoped<BatchCustomers>();
        services.AddScoped<PeriodBatches>();
        services.AddScoped<ReportBatchRunner>();
        return services;
    }
}
