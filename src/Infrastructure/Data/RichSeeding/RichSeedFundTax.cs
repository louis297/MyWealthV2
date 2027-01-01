using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Users.Commands.CreateCustomer;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// Rich-seed-fund-tax (docs/features/rich-seed-fund-tax.md): the tax, a pricing error, the fund update and the limits of the fund of
/// <see cref="RichSeedManagedFund"/>, through the commands and by the people the flows name (rich-demo-seed R24). What a run stores is
/// written by the runs of <see cref="RichSeedClose"/>. Every person, number and text is invented and says so, and every IRD number is an
/// example that Inland Revenue publishes.
/// </summary>
public static class RichSeedFundTax
{
    /// <summary>R4: the twenty Customers, created by the demo TenantAdmin with <paramref name="password"/>, each with an approved due
    /// diligence record, before their accounts are opened.</summary>
    public static async Task InvestorsAsync(
        IServiceProvider services, RichSeedSettings settings, RichSeedPeopleDirectory directory, string password, CancellationToken cancellationToken)
    {
        var actor = services.GetRequiredService<IRichSeedActor>();
        foreach (var customer in RichSeedFundTaxPlan.Investors.Select(investor => investor.Customer))
        {
            directory.Add(customer.Email, await actor.SendAsync(directory[DevelopmentIdentitySeeder.TenantAdminEmail], new CreateCustomerCommand
            {
                Name = customer.Name,
                Email = customer.Email,
                Password = password,
                AdviserId = directory[customer.AdviserEmail]
            }, cancellationToken));
            await RichSeedDueDiligence.ApproveAsync(services, settings, directory, customer, cancellationToken);
        }
    }
}
