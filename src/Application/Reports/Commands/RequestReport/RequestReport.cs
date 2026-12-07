using System.Text;
using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Performance;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

using MyWealthV2.Domain.Valuations;
using MyWealthV2.Application.Reports.AdviserBalances;
using MyWealthV2.Application.Reports.BankReconciliation;
using MyWealthV2.Application.Reports.CustomerPerformance;
using MyWealthV2.Application.Reports.CustomerTransactions;
using MyWealthV2.Application.Reports.Tax.CustomerFif;
using MyWealthV2.Application.Reports.Tax.CustomerIncomeSummary;

namespace MyWealthV2.Application.Reports.Commands.RequestReport;

[Authorize(Policy = Policies.ReportsCustomerCreate + "," + Policies.ReportsBookCreate + "," + Policies.ReportsTenantCreate)]
public class RequestReportCommand : IRequest<Guid>
{
    public Guid ReportId { get; set; }

    public JsonElement Parameters { get; set; }

    public string? Cron { get; set; }

    public bool? IsActive { get; set; }
}

public class RequestReportCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    IReportScheduler scheduler,
    TimeProvider time,
    ICustomerPerformance performance)
    : IRequestHandler<RequestReportCommand, Guid>
{
    public const int MaxParametersBytes = 8 * 1024;

    public async Task<Guid> Handle(RequestReportCommand request, CancellationToken cancellationToken)
    {
        if (request.Parameters.ValueKind != JsonValueKind.Object)
        {
            throw new ValidationException([
                new ValidationFailure("parameters", "parameters must be an object.")
            ]);
        }

        if (Encoding.UTF8.GetByteCount(request.Parameters.GetRawText()) > MaxParametersBytes)
        {
            throw new ValidationException([
                new ValidationFailure("parameters", "parameters must be 8 KB or smaller.")
            ]);
        }

        var role = currentUser.Role ?? throw new UnauthorizedAccessException();
        var tenantId = currentUser.TenantId ?? throw new ForbiddenAccessException();
        var report = await db.Reports.AsNoTracking()
                         .SingleOrDefaultAsync(row => row.PublicId == request.ReportId, cancellationToken)
                     ?? throw new NotFoundException("Report", request.ReportId);

        var granted = await db.TenantReports.AsNoTracking()
            .AnyAsync(row => row.TenantId == tenantId && row.ReportId == report.Id, cancellationToken);
        var allowsManual = TenantReportGrantDto.ParseTriggers(report.AllowedTriggers)
            .Contains("manual", StringComparer.Ordinal);
        if (!report.IsActive || !granted || !allowsManual)
        {
            throw new NotFoundException("Report", report.PublicId);
        }

        var createPolicy = ReportScopes.CreatePolicy(report.Scope);
        if (!RolePermissions.Has(role, createPolicy))
        {
            throw new ForbiddenAccessException();
        }

        string snapshotJson;
        DateTimeOffset? asOf = null;
        if (report.Code == CustomerTransactionsBinder.Code)
        {
            var binding = CustomerTransactionsBinder.Bind(request.Parameters);
            await EnsureCustomerInScopeAsync(binding.CustomerId, tenantId, role, cancellationToken);
            snapshotJson = binding.SnapshotJson;
        }
        else if (report.Code == CustomerFifBinder.Code)
        {
            var binding = CustomerFifBinder.Bind(request.Parameters, LedgerDay.Of(time.GetUtcNow()));
            var customer = await EnsureCustomerInScopeAsync(binding.CustomerId, tenantId, role, cancellationToken);
            if (await CustomerFifBinder.ResidencyAsync(db, tenantId, customer.Id, cancellationToken) != TaxResidency.NewZealand)
            {
                throw new ValidationException([
                    new ValidationFailure("customerId", CustomerFifBinder.OverseasMessage)
                ]);
            }

            snapshotJson = binding.SnapshotJson;
        }
        else if (report.Code == CustomerIncomeSummaryBinder.Code)
        {
            // Income-summary R16, R19: the scope of a Customer report; the tax residency is not read.
            var binding = CustomerIncomeSummaryBinder.Bind(request.Parameters, LedgerDay.Of(time.GetUtcNow()));
            await EnsureCustomerInScopeAsync(binding.CustomerId, tenantId, role, cancellationToken);
            snapshotJson = binding.SnapshotJson;
        }
        else if (report.Code == CustomerPerformanceBinder.Code)
        {
            // Performance-report R7, R11: the scope of a Customer report, then the period checked against the Customer
            // as the read would check it, so that a refusal is a message at the form and not a Failed execution.
            var binding = CustomerPerformanceBinder.Bind(request.Parameters, LedgerDay.Of(time.GetUtcNow()));
            var customer = await EnsureCustomerInScopeAsync(binding.CustomerId, tenantId, role, cancellationToken);
            var period = await performance.PeriodAsync(customer, binding.From, binding.To, cancellationToken);
            CustomerPerformanceBinder.EnsurePeriod(period);
            snapshotJson = binding.SnapshotJson;
        }
        else if (report.Code == BankReconciliationBinder.Code)
        {
            var binding = BankReconciliationBinder.Bind(request.Parameters);
            await BankReconciliationBinder.EnsureScopeAsync(db, tenantId, binding, cancellationToken);
            snapshotJson = binding.SnapshotJson;
        }
        else if (report.Code == AdviserBalancesBinder.Code)
        {
            var binding = AdviserBalancesBinder.Bind(
                request.Parameters,
                role,
                currentUser.PublicId,
                AdviserBalancesBindMode.Request(ValuationRules.LastFinalDay(LedgerDay.Of(time.GetUtcNow()))));
            await AdviserReportScope.EnsureAsync(
                db, tenantId, binding.AdviserId, role, currentUser.PublicId, cancellationToken);
            snapshotJson = binding.SnapshotJson;
            asOf = time.GetUtcNow();
        }
        else
        {
            throw new NotFoundException("Report", report.PublicId);
        }

        var execution = ReportExecution.Queue(
            tenantId,
            report.Id,
            "Manual",
            snapshotJson,
            currentUser.Person?.Id,
            asOf);
        db.ReportExecutions.Add(execution);
        await db.SaveChangesAsync(cancellationToken);
        scheduler.Enqueue(execution.PublicId);
        return execution.PublicId;
    }

    private async Task<User> EnsureCustomerInScopeAsync(
        Guid customerId,
        int tenantId,
        UserRole role,
        CancellationToken cancellationToken)
    {
        var customer = await db.Users.AsNoTracking()
                           .SingleOrDefaultAsync(
                               row => row.PublicId == customerId
                                      && row.TenantId == tenantId
                                      && row.Role == UserRole.Customer,
                               cancellationToken)
                       ?? throw new NotFoundException("Customer", customerId);

        CustomerReportScope.Ensure(customer, role, currentUser);
        return customer;
    }
}
