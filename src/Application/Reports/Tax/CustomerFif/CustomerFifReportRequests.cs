using System.Text.Json;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Valuations;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.Tax.CustomerFif;

/// <summary>
/// The request side of the FIF Report (fif-report R6–R8): a Customer inside the caller's scope whose tax residency is
/// New Zealand.
/// </summary>
public sealed class CustomerFifReportRequests(IApplicationDbContext db, TimeProvider time) : IReportRequests
{
    public string Code => CustomerFifBinder.Code;

    public async Task<ReportRequestBinding> BindManualAsync(
        JsonElement parameters,
        ReportCaller caller,
        CancellationToken cancellationToken)
    {
        var binding = CustomerFifBinder.Bind(parameters, LedgerDay.Of(time.GetUtcNow()));
        var customer = await CustomerReportScope.EnsureCustomerAsync(db, caller, binding.CustomerId, cancellationToken);
        if (await CustomerFifBinder.ResidencyAsync(db, caller.TenantId, customer.Id, cancellationToken)
            != TaxResidency.NewZealand)
        {
            throw new ValidationException([
                new ValidationFailure("customerId", CustomerFifBinder.OverseasMessage)
            ]);
        }

        // Due-diligence-entities R39: after the residency, the kind of holder.
        if (await CustomerFifBinder.IsNotOnePersonAsync(db, customer.Id, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure("customerId", CustomerFifBinder.OnePersonMessage)
            ]);
        }

        return new ReportRequestBinding(binding.SnapshotJson);
    }
}
