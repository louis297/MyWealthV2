using MyWealthV2.Application.FunctionalTests.Accounts;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ValueObjects;
using static MyWealthV2.Application.FunctionalTests.AdvisoryFees.AdvisoryFeeDb;
using static MyWealthV2.Application.FunctionalTests.Fees.FeeIncomeDb;
using static MyWealthV2.Application.FunctionalTests.Performance.CustomerPerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Performance.PerformanceDb;
using static MyWealthV2.Application.FunctionalTests.Valuations.ValuationHttp;

namespace MyWealthV2.Application.FunctionalTests.Fees;

/// <summary>
/// The worked example of fee-income-report §1.1. A Tenant with reporting currency NZD and the schedules 1.00 % from 0 for
/// NZD and USD from 1 May 2026; Adviser Ann with Customer Amy (Customer A) and Adviser Ben with Customer Bea
/// (Customer B). M1 of Bea in NZD, opened on 20 April, accrues 5.00 a day on 182,500.00; N1 and U1 of Amy in NZD and
/// USD, opened on 11 June, accrue 10.00 and 2.00 a day on 365,000.00 and 73,000.00. Every day from the first through
/// 30 September is accrued, and the charges, collections, waiver and trade fees are those of §1.1, each at 03:10 UTC of
/// its day. USD → NZD is 1.6500 from 30 June to 31 July, 1.7000 in August and 1.6800 in September. Amy also has an
/// External account with a payment in and a trade fee, which are in no figure.
/// </summary>
internal sealed record FeeIncomeWorld(
    Tenant Tenant,
    string Token,
    User Ann,
    User Ben,
    User Amy,
    User Bea,
    Guid M1,
    Guid N1,
    Guid U1,
    Guid External,
    IReadOnlyDictionary<string, Guid> Charges)
{
    public static DateOnly D(int month, int day) => new(2026, month, day);

    /// <summary>03:10 UTC of the day, when the advisory fee run of the day posts.</summary>
    public static DateTimeOffset Run(int month, int day) => At(D(month, day), 3, 10);

    public static readonly DateOnly From = D(7, 1);

    public static readonly DateOnly To = D(9, 30);

    public static async Task<FeeIncomeWorld> CreateAsync()
    {
        var (tenant, ann, _, tokens) = await AccountHttp.SignInTenantAdmin();
        var token = tokens.AccessToken;
        await SetReportingCurrencyAsync(tenant.Id, "NZD");
        var ben = await TestApp.CreatePersonAsync(UserRole.Adviser, "Ben Adviser", "ben@north.example", "Password1!", tenant.Id);
        var amy = await TestApp.CreatePersonAsync(UserRole.Customer, "Amy Customer", "amy@north.example", "Password1!", tenant.Id, ann.Id);
        var bea = await TestApp.CreatePersonAsync(UserRole.Customer, "Bea Customer", "bea@north.example", "Password1!", tenant.Id, ben.Id);
        await InsertScheduleAsync(tenant.Id, "NZD", D(5, 1), new FeeBand(0m, 1m));
        await InsertScheduleAsync(tenant.Id, "USD", D(5, 1), new FeeBand(0m, 1m));
        var aaa = await CustodialHttp.CreateInstrumentAsync(token, "AAA", "NZD", price: null);
        var bbb = await CustodialHttp.CreateInstrumentAsync(token, "BBB", "USD", price: null);

        // The trade fees are booked while each account is External, then the account is made Custodial.
        var m1 = await OpenAsync(token, bea.PublicId, "NZD", "M1");
        await PostAsync(token, Cash(m1, "TransferIn", 200_000.00m, Iso(D(4, 20), 10)));
        await PostAsync(token, Trade(m1, "Buy", aaa, 1m, 1.00m, Iso(D(6, 9), 10), fee: 15.00m));
        await MakeCustodialAsync(m1, D(4, 20));

        var n1 = await OpenAsync(token, amy.PublicId, "NZD", "N1");
        await PostAsync(token, Cash(n1, "TransferIn", 400_000.00m, Iso(D(6, 11), 10)));
        await PostAsync(token, Trade(n1, "Buy", aaa, 1m, 1.00m, Iso(D(7, 14), 10), fee: 25.00m));
        await PostAsync(token, Trade(n1, "Buy", aaa, 1m, 1.00m, Iso(D(8, 20), 10), fee: 30.00m));
        await MakeCustodialAsync(n1, D(6, 11));

        var u1 = await OpenAsync(token, amy.PublicId, "USD", "U1");
        await PostAsync(token, Cash(u1, "TransferIn", 80_000.00m, Iso(D(6, 11), 10)));
        await PostAsync(token, Trade(u1, "Buy", bbb, 1m, 1.00m, Iso(D(8, 11), 10), fee: 12.50m));
        await MakeCustodialAsync(u1, D(6, 11));

        var external = await OpenAsync(token, amy.PublicId, "NZD", "Held elsewhere");
        await PostAsync(token, Cash(external, "TransferIn", 5_000.00m, Iso(D(7, 3), 10)));
        await PostAsync(token, Trade(external, "Buy", aaa, 1m, 1.00m, Iso(D(7, 10), 10), fee: 9.99m));
        await StoreAsync(external, D(7, 1), D(9, 30), 5_000.00m);

        await AccrueAsync(m1, D(5, 1), To, 182_500.00m, 5.00m);
        await AccrueAsync(n1, D(6, 11), To, 365_000.00m, 10.00m);
        await AccrueAsync(u1, D(6, 11), To, 73_000.00m, 2.00m);
        foreach (var account in new[] { m1, n1, u1 })
        {
            await SetAccruedThroughAsync(account, To);
        }

        await EndedRunAsync(tenant.Id, To);
        await AddRatesAsync(D(6, 30), D(7, 31), 1.6500m);
        await AddRatesAsync(D(8, 1), D(8, 31), 1.7000m);
        await AddRatesAsync(D(9, 1), D(9, 30), 1.6800m);

        var charges = new Dictionary<string, Guid>
        {
            ["M1 May"] = await ChargeAsync(m1, D(5, 1), D(5, 31), 155.00m, Run(6, 2)),
            ["M1 June"] = await ChargeAsync(m1, D(6, 1), D(6, 30), 150.00m, Run(7, 2)),
            ["M1 July"] = await ChargeAsync(m1, D(7, 1), D(7, 31), 155.00m, Run(8, 2)),
            ["M1 August"] = await ChargeAsync(m1, D(8, 1), D(8, 31), 155.00m, Run(9, 2)),
            ["M1 September"] = await ChargeAsync(m1, D(9, 1), D(9, 30), 150.00m, Run(10, 2)),
            ["N1 June"] = await ChargeAsync(n1, D(6, 11), D(6, 30), 200.00m, Run(7, 2)),
            ["N1 July"] = await ChargeAsync(n1, D(7, 1), D(7, 31), 310.00m, Run(8, 2)),
            ["N1 August"] = await ChargeAsync(n1, D(8, 1), D(8, 31), 310.00m, Run(9, 2)),
            ["N1 September"] = await ChargeAsync(n1, D(9, 1), D(9, 30), 300.00m, Run(10, 2)),
            ["U1 June"] = await ChargeAsync(u1, D(6, 11), D(6, 30), 40.00m, Run(7, 2)),
            ["U1 July"] = await ChargeAsync(u1, D(7, 1), D(7, 31), 62.00m, Run(8, 2)),
            ["U1 August"] = await ChargeAsync(u1, D(8, 1), D(8, 31), 62.00m, Run(9, 2)),
            ["U1 September"] = await ChargeAsync(u1, D(9, 1), D(9, 30), 60.00m, Run(10, 2))
        };

        await CollectAsync(charges["M1 May"], 105.00m, Run(6, 2));
        await WaiveAsync(charges["M1 May"], At(D(7, 15), 9));
        await CollectAsync(charges["M1 June"], 150.00m, Run(7, 2));
        await CollectAsync(charges["M1 July"], 155.00m, Run(8, 2));
        await CollectAsync(charges["M1 August"], 55.00m, Run(9, 2));
        await CollectAsync(charges["N1 June"], 200.00m, Run(7, 2));
        await CollectAsync(charges["N1 July"], 310.00m, Run(8, 2));
        await CollectAsync(charges["N1 August"], 310.00m, Run(9, 2));
        await CollectAsync(charges["N1 September"], 300.00m, Run(10, 2));
        await CollectAsync(charges["U1 June"], 25.00m, Run(7, 2));
        await CollectAsync(charges["U1 June"], 15.00m, Run(8, 10));
        await CollectAsync(charges["U1 July"], 62.00m, Run(8, 10));
        await CollectAsync(charges["U1 August"], 62.00m, Run(9, 2));
        await CollectAsync(charges["U1 September"], 60.00m, Run(10, 2));

        return new FeeIncomeWorld(tenant, token, ann, ben, amy, bea, m1, n1, u1, external, charges);
    }
}
