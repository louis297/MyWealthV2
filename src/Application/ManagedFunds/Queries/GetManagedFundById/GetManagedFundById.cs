using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Queries.GetManagedFundById;

/// <summary>Managed funds R8: one fund with its accounts, its bank accounts and its safekeeping accounts.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetManagedFundByIdQuery(Guid Id) : IRequest<ManagedFundDetailDto>;

public class GetManagedFundByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<GetManagedFundByIdQuery, ManagedFundDetailDto>
{
    public async Task<ManagedFundDetailDto> Handle(GetManagedFundByIdQuery request, CancellationToken cancellationToken)
    {
        // R1: a SystemAdmin has no Tenant and reads the fund of any Tenant.
        var readsEveryTenant = currentUser.Role == UserRole.SystemAdmin;
        var tenantId = currentUser.TenantId;
        var row = await (
                      from fund in db.ManagedFunds.AsNoTracking()
                      join tenant in db.Tenants.AsNoTracking() on fund.TenantId equals tenant.Id
                      where fund.PublicId == request.Id && (readsEveryTenant || fund.TenantId == tenantId)
                      select new { fund, tenant.PublicId })
                  .SingleOrDefaultAsync(cancellationToken)
                  ?? throw new NotFoundException("Managed fund", request.Id);
        return await ManagedFundReader.DetailAsync(db, row.fund, row.PublicId, UnitPricingSettingsRules.Today(time), cancellationToken);
    }
}
