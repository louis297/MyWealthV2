using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Infrastructure.Data;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Application.FunctionalTests;

[SetUpFixture]
public class FunctionalTestSetup
{
    internal static IServiceScopeFactory ScopeFactory => Current.ScopeFactory;
    internal static IServiceProvider WebApiServices => Current.WebApi.Services;
    internal static HttpClient WebClient => Current.WebClient;
    internal static HttpMessageHandler WebApiHandler => Current.WebApiHandler;
    internal static OpenIdConnectTestClient Oidc => Current.Oidc;
    internal static OpenIdConnectTestClient BackOfficeOidc => Current.BackOfficeOidc;
    internal static IdentityFactory Identity => Current.Identity;
    internal static DatabaseResetter? DbResetter => _default is null ? null : Current.DbResetter;
    internal static string ConnectionString => Current.ConnectionString;

    private static TestEnvironment? _default;
    private static TestEnvironmentPool? _pool;
    private static DistributedApplication? _app;

    // The environment the calling test runs against: the one its [Parallelizable] fixture leased,
    // or the default environment that all other fixtures share one at a time.
    private static TestEnvironment Current =>
        TestBase.CurrentFixture?.Environment
        ?? _default
        ?? throw new InvalidOperationException("The functional test environment has not started.");

    internal static Task<TestEnvironment> LeaseEnvironmentAsync() =>
        _pool!.LeaseAsync(CancellationToken.None);

    internal static void ReturnEnvironment(TestEnvironment environment) => _pool!.Return(environment);

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var cancellationToken = cts.Token;

        var builder = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.TestAppHost>(
                args: [],
                configureBuilder: (options, _) =>
                {
                    options.DisableDashboard = true;
                });

        builder.Configuration["ASPIRE_ALLOW_UNSECURED_TRANSPORT"] = "true";

        _app = await builder
            .BuildAsync(cancellationToken)
            .WaitAsync(cancellationToken);

        await _app
            .StartAsync(cancellationToken)
            .WaitAsync(cancellationToken);

        await _app.ResourceNotifications.WaitForResourceHealthyAsync(
            Services.TestDatabase, cancellationToken);

        var connectionString = (await _app.GetConnectionStringAsync(Services.TestDatabase))!;
        _default = await TestEnvironment.CreateAsync(connectionString, cancellationToken);
        _pool = new TestEnvironmentPool(connectionString);
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (_pool is not null) await _pool.DisposeAsync();
        if (_default is not null) await _default.DisposeAsync();
        if (_app is not null) await _app.DisposeAsync();
    }

    internal static async Task ReseedAsync()
    {
        using var scope = ScopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO [Currencies] ([Code], [Name], [DecimalPlaces], [IsActive]) VALUES
                ('AUD', N'Australian Dollar', 2, 1),
                ('EUR', N'Euro', 2, 1),
                ('GBP', N'Pound Sterling', 2, 1),
                ('JPY', N'Japanese Yen', 0, 1),
                ('NZD', N'New Zealand Dollar', 2, 1),
                ('USD', N'United States Dollar', 2, 1)
            """);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO [Reports] ([PublicId], [Code], [Name], [Function], [Scope], [AllowedTriggers], [IsActive]) VALUES
                ('5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22', N'adviser-balances', N'Adviser Balances Report', N'Point-in-time cash and holding lines for an adviser''s customers.', N'Book', N'["manual","scheduled"]', 1),
                ('8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11', N'customer-transactions', N'Customer Transactions Report', N'Transactions in a date range for one customer.', N'Customer', N'["manual","scheduled"]', 1),
                ('3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33', N'bank-reconciliation', N'Bank reconciliation', N'A stored bank reconciliation of one client money account: the bank balance, the Custodial cash and the items between them.', N'Tenant', N'["manual","scheduled"]', 1),
                ('b84d2f17-5c3a-4e69-9a0d-7f1c6e2b3d45', N'customer-advice-document', N'Advice Document', N'The advice a firm gave a Customer, as a document: what it covers, each recommendation with its reasons and risks, what it rests on, what it costs and the firm''s disclosure.', N'Customer', N'["event"]', 1),
                ('9c4e2a17-5b3d-4f68-8e1a-2d7c6b0f3a59', N'customer-unit-confirmation', N'Unit Confirmation', N'A confirmation of each issue and each redemption of units of the firm''s managed fund for a Customer.', N'Customer', N'["event"]', 1),
                ('70938645-6afd-4381-b5cb-5844f6a2d5b5', N'customer-pricing-error-notice', N'Pricing Error Notice', N'A notice to a Customer of a pricing error of the firm''s managed fund, with what was done to put it right.', N'Customer', N'["event"]', 1),
                ('259619e7-bf90-40ae-be83-931f0a9a27fb', N'pricing-error-report', N'Pricing Error Report', N'One pricing error of a managed fund of the firm: its cause, its size, who was affected and what was done.', N'Tenant', N'["manual"]', 1),
                ('31083fa9-e73d-4366-bdb1-1bf4709e8575', N'customer-fund-exit-notice', N'Fund Exit Notice', N'A notice to a Customer who left a managed fund of the firm of the income of the quarter that the fund did not tax.', N'Customer', N'["event"]', 1),
                ('431c6a98-275f-4e9a-960e-dafd251fc316', N'customer-fund-tax-statement', N'Fund Tax Statement', N'The income that the firm''s managed funds attributed to one Customer in one tax year, with the rate, the tax paid for them and the credits.', N'Customer', N'["manual"]', 1),
                ('51870a5a-dcb7-4361-aa6b-96f56bca8c9b', N'fund-tax-return-report', N'Fund Tax Return Report', N'The tax of one managed fund of the firm for one tax year: the figures of each quarter and of the year, as the firm returns them to Inland Revenue.', N'Tenant', N'["manual"]', 1),
                ('88c655a2-9dd1-4655-9a86-0b0bd8e8470c', N'fund-update', N'Fund Update', N'One managed fund of the firm at the end of a quarter: its value, its returns before and after tax, its fund charges, what it invests in and its risk indicator.', N'Tenant', N'["manual"]', 1),
                ('8b8fc6ad-83fc-4dd0-a8b5-09843d9045db', N'limit-breach-report', N'Limit Breach Report', N'One managed fund of the firm for a quarter: the breaches of a limit of its investment policy, and what the firm said of each.', N'Tenant', N'["manual"]', 1),
                ('7d2f6b48-1a9c-4e35-a7d0-5c8e3b1f9a44', N'customer-fif', N'FIF Report', N'Foreign investment fund (FIF) figures of one customer for one New Zealand tax year: the threshold test, and FIF income under the fair dividend rate and the comparative value methods.', N'Customer', N'["manual"]', 1),
                ('4b6e2d91-3f7a-4c18-9d52-8a1e7c0b6f55', N'customer-income-summary', N'Tax Year Income Summary', N'Dividends and interest paid to one customer in one New Zealand tax year, in New Zealand dollars, with the tax taken from them and the imputation credits.', N'Customer', N'["manual"]', 1),
                ('2c8f5a36-9e1d-4b74-8a63-1f5d9c2e7b66', N'customer-performance', N'Performance Report', N'The returns of one customer over a period of days: the time-weighted and the money-weighted return of the accounts held on the platform, together and one by one, after and before the advisory fee, with charts.', N'Customer', N'["manual","scheduled"]', 1),
                ('9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77', N'customer-statement', N'Customer Statement', N'What the firm held for one customer on the platform at the end of a period and everything that happened in it: the value at the start and the end, the holdings and the cash, every entry with its source, the income, the tax and the fees.', N'Customer', N'["manual","scheduled"]', 1),
                ('6e1b4c83-7a2f-4d96-a5c8-0b3e9f7d1a88', N'customer-trade-confirmation', N'Trade Confirmation', N'A confirmation of each trade the firm makes for a Customer on an account held on the platform, and a notice when the broker cancels a trade.', N'Customer', N'["event"]', 1),
                ('1f4c7a92-8d3e-4b65-9c07-6a2e5d8b3c99', N'funds-under-management', N'Funds Under Management Report', N'How the funds under management of the firm moved over a period: the value at the start and the end, what customers paid in and took out, the advisory fees and the investment result, per currency and per adviser, with the largest payments and a chart.', N'Tenant', N'["manual","scheduled"]', 1),
                ('5d8a2f60-3c1e-4a97-b2d4-9e6f1c7a3baa', N'fee-income', N'Fee Income Report', N'The fees of the firm over a period: the advisory fee accrued, billed, collected, waived and unpaid, and the brokerage charged, per currency, per adviser and per customer, and the management fee of the firm''s managed funds.', N'Tenant', N'["manual","scheduled"]', 1),
                ('8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb', N'custodian-reconciliation', N'Custodian Reconciliation Report', N'One stored custodian reconciliation of a safekeeping account: the custodian''s position and the platform''s quantity in each instrument, and what explains each difference.', N'Tenant', N'["manual","scheduled"]', 1),
                ('4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc', N'due-diligence-register', N'Due Diligence Register', N'Every customer of the firm with the state of the due diligence record, the level, the risk rating, the days of the approvals and the reviews, and counts of customers for a year.', N'Tenant', N'["manual","scheduled"]', 1)
            """);
        await scope.ServiceProvider.GetRequiredService<ICurrencyCatalog>().ReloadAsync();
        await DevelopmentIdentitySeeder.SeedAsync(scope.ServiceProvider, CancellationToken.None);
    }
}
