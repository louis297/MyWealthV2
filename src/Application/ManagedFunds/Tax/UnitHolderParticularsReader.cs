using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R12: unit holders as a read, a document and a file name them, as they are now.</summary>
internal static class UnitHolderParticularsReader
{
    /// <summary>The particulars of each of <paramref name="customers"/>, all of one Tenant, by the id of the Customer.</summary>
    public static async Task<IReadOnlyDictionary<int, UnitHolderParticulars>> ReadAsync(
        IApplicationDbContext db, int tenantId, IEnumerable<User> customers, CancellationToken cancellationToken)
    {
        var people = customers.DistinctBy(customer => customer.Id).ToList();
        var ids = people.Select(customer => customer.Id).ToList();
        var records = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTrackingWithIdentityResolution()
            .Include(record => record.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(record => record.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .Where(record => record.TenantId == tenantId && ids.Contains(record.CustomerId))
            .ToDictionaryAsync(record => record.CustomerId, cancellationToken);
        var numbers = await db.CustomerTaxProfiles.IgnoreQueryFilters().AsNoTracking()
            .Where(profile => profile.TenantId == tenantId && ids.Contains(profile.UserId) && profile.IrdNumber != null)
            .ToDictionaryAsync(profile => profile.UserId, profile => profile.IrdNumber, cancellationToken);
        return people.ToDictionary(
            customer => customer.Id,
            customer =>
            {
                var record = records.GetValueOrDefault(customer.Id);
                return UnitHolderParticulars.From(
                    customer.Name, customer.Email, record?.ApprovedSubmission?.PartyParticularsOf(record.CustomerParty),
                    numbers.GetValueOrDefault(customer.Id));
            });
    }

    /// <summary>R47: the holder on a read, with the IRD number masked (R6).</summary>
    public static UnitHolderDto Item(UnitHolderParticulars holder) => new(
        holder.Name, holder.IrdNumber?.Masked(), holder.DateOfBirth, holder.AddressLines, holder.Country, holder.Email,
        [.. holder.Missing.Select(particular => particular.ToString())]);
}
