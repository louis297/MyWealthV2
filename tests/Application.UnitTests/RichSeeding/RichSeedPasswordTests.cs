using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using MyWealthV2.Infrastructure.Data.RichSeeding;
using MyWealthV2.Infrastructure.Identity;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.RichSeeding;

// rich-seed-outside-development R2: the password of every person the platform side creates.
public class RichSeedPasswordTests
{
    private const string Strong = "Showcase-Seed-2026";

    [Test]
    public async Task Development_KeyUnset_IsTheDevelopmentPassword()
    {
        var result = await RichSeedPassword.ResolveAsync(null, isDevelopment: true, UserManager());

        result.Password.ShouldBe(DevelopmentIdentitySeeder.AdviserPassword);
        result.Problem.ShouldBeNull();
    }

    [Test]
    public async Task Development_KeySet_IsTheConfiguredPassword()
    {
        var result = await RichSeedPassword.ResolveAsync(Strong, isDevelopment: true, UserManager());

        result.Password.ShouldBe(Strong);
        result.Problem.ShouldBeNull();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task OutsideDevelopment_KeyUnset_IsAProblem_NamingTheKey(string? configured)
    {
        var result = await RichSeedPassword.ResolveAsync(configured, isDevelopment: false, UserManager());

        result.Password.ShouldBeNull();
        result.Problem.ShouldNotBeNull().ShouldContain(RichSeedPassword.Key);
    }

    [Test]
    public async Task OutsideDevelopment_KeySet_IsTheConfiguredPassword()
    {
        var result = await RichSeedPassword.ResolveAsync(Strong, isDevelopment: false, UserManager());

        result.Password.ShouldBe(Strong);
        result.Problem.ShouldBeNull();
    }

    [Test]
    public async Task AValueThatFailsARule_IsAProblem_NamingTheRuleByItsCode_AndNeverTheValue()
    {
        const string weak = "shortpw";

        var result = await RichSeedPassword.ResolveAsync(weak, isDevelopment: false, UserManager());

        result.Password.ShouldBeNull();
        var problem = result.Problem.ShouldNotBeNull();
        problem.ShouldContain(RichSeedPassword.Key);
        problem.ShouldContain("PasswordTooShort");
        problem.ShouldContain("PasswordRequiresUpper");
        problem.ShouldNotContain(weak);
        result.ToString().ShouldNotContain(weak);
    }

    [Test]
    public void Settings_ReadTheKey_AndNeverPrintIt()
    {
        var settings = RichSeedSettings.From(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [RichSeedPassword.Key] = Strong })
            .Build());

        settings.Password.ShouldBe(Strong);
        settings.ToString().ShouldNotContain(Strong);
    }

    /// <summary>A user manager with the password rules webapi configures (RequiredLength 8, the other defaults).</summary>
    private static UserManager<ApplicationUser> UserManager()
    {
        var options = new IdentityOptions();
        options.Password.RequiredLength = 8;
        return new UserManager<ApplicationUser>(
            new Mock<IUserStore<ApplicationUser>>().Object,
            Options.Create(options),
            new PasswordHasher<ApplicationUser>(),
            [],
            [new PasswordValidator<ApplicationUser>()],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);
    }
}
