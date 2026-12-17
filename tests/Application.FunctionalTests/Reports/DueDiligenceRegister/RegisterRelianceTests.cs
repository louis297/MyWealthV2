using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.FunctionalTests.DueDiligence;
using MyWealthV2.Application.FunctionalTests.DueDiligence.Reliance;
using MyWealthV2.Application.Reports.DueDiligenceRegister;
using MyWealthV2.Domain.Entities;
using static MyWealthV2.Application.FunctionalTests.DueDiligence.EvidenceHttp;

namespace MyWealthV2.Application.FunctionalTests.Reports.DueDiligenceRegister;

/// <summary>Due-diligence-reliance R31: the mark of a record that rests on another firm, and the two counts of now.</summary>
[Parallelizable]
public class RegisterRelianceTests : TestBase
{
    private static async Task<DueDiligenceRegisterRead> ReadAsync(Tenant tenant)
    {
        using var scope = FunctionalTestSetup.WebApiServices.CreateScope();
        var reader = scope.ServiceProvider.GetRequiredService<DueDiligenceRegisterReader>();
        return await reader.ReadAsync(tenant.Id, null, DateTimeOffset.UtcNow, CancellationToken.None);
    }

    private static RegisterLine LineOf(DueDiligenceRegisterRead read, User customer) =>
        read.Lines.Single(line => line.CustomerId == customer.PublicId);

    [Test]
    public async Task AnApprovedRecordOnTwoFirms_IsMarkedWithBoth_InTheOrderOfTheName_AndCounted_AndThenAwaitsRecords()
    {
        var (world, party) = await RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var kauri = await RelianceFixture.ArrangementAsync(admin);
        var aussie = await RelianceFixture.ArrangementAsync(admin, firmName: "Aussie Onboarding Limited");
        var token = world.AdviserToken.AccessToken;
        await AddVerificationAsync(token, world.Customer.PublicId, party, VerificationByRelianceTests.ByReliance(kauri, "Name"));
        var dateOfBirth = await AddVerificationAsync(
            token, world.Customer.PublicId, party, VerificationByRelianceTests.ByReliance(aussie, "DateOfBirth"));
        await DecisionHttp.SubmitAsync(token, world.Customer.PublicId);
        await DecisionHttp.ApproveAsync(admin, world.Customer.PublicId);

        var read = await ReadAsync(world.Tenant);

        var reliance = LineOf(read, world.Customer).Reliance.ShouldNotBeNull();
        reliance.Firms.ShouldBe(["Aussie Onboarding Limited", RelianceFixture.Kauri]);
        reliance.RecordsAwaited.ShouldBeFalse();
        LineOf(read, world.OtherCustomer).Reliance.ShouldBeNull();
        (read.Now.Reliance, read.Now.RelianceRecordsAwaited).ShouldBe((1, 0));

        await VerificationRecordsTests.RequestAsync(token, world.Customer.PublicId, dateOfBirth);

        read = await ReadAsync(world.Tenant);
        LineOf(read, world.Customer).Reliance!.RecordsAwaited.ShouldBeTrue();
        (read.Now.Reliance, read.Now.RelianceRecordsAwaited).ShouldBe((1, 1));
    }

    [Test]
    public async Task ARecordWhoseRelianceWasWithdrawn_ARecordNotApproved_AndOneVerifiedInPerson_AreNotMarked()
    {
        var (world, party) = await RecordedWorldAsync();
        var admin = world.TenantAdmin.AccessToken;
        var token = world.AdviserToken.AccessToken;
        var kauri = await RelianceFixture.ArrangementAsync(admin);
        var byReliance = await AddVerificationAsync(token, world.Customer.PublicId, party, VerificationByRelianceTests.ByReliance(kauri));
        await DecisionHttp.SubmitAsync(token, world.Customer.PublicId);
        LineOf(await ReadAsync(world.Tenant), world.Customer).Reliance.ShouldBeNull();
        await DecisionHttp.ApproveAsync(admin, world.Customer.PublicId);

        (await WithdrawAsync(admin, world.Customer.PublicId, byReliance)).StatusCode.ShouldBe(System.Net.HttpStatusCode.NoContent);

        var read = await ReadAsync(world.Tenant);
        LineOf(read, world.Customer).Reliance.ShouldBeNull();
        read.Now.Reliance.ShouldBe(0);
        var (inPerson, _, _) = await DecisionHttp.ApprovedWorldAsync("South Advisory", "south-advisory");
        LineOf(await ReadAsync(inPerson.Tenant), inPerson.Customer).Reliance.ShouldBeNull();
    }
}
