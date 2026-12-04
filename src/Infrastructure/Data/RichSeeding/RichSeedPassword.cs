using Microsoft.AspNetCore.Identity;
using MyWealthV2.Infrastructure.Identity;

namespace MyWealthV2.Infrastructure.Data.RichSeeding;

/// <summary>
/// The password of every person the platform side creates (rich-seed-outside-development R2). <see cref="Password"/> is
/// null when there is none to use; <see cref="Problem"/> then says why, without the value.
/// </summary>
public sealed record RichSeedPasswordResult(string? Password, string? Problem)
{
    public override string ToString() => Problem ?? "RichSeedPasswordResult { Password = *** }";
}

/// <summary>Rich-seed-outside-development R2: <c>RichSeed:Password</c>, or the Development password in Development.</summary>
public static class RichSeedPassword
{
    public const string Key = "RichSeed:Password";

    /// <summary>The email the password rules are checked against; no person has it.</summary>
    private const string CandidateEmail = "rich-seed@localhost";

    /// <summary>
    /// In Development an unset key means the Development password of <see cref="DevelopmentIdentitySeeder"/>. Outside
    /// it the key must be set. A set value must pass the Identity password rules, as a bootstrap password does
    /// (identity-auth §4.6); a failed rule is named by its code, never with the value.
    /// </summary>
    public static async Task<RichSeedPasswordResult> ResolveAsync(
        string? configured, bool isDevelopment, UserManager<ApplicationUser> userManager)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return isDevelopment
                ? new RichSeedPasswordResult(DevelopmentIdentitySeeder.AdviserPassword, null)
                : new RichSeedPasswordResult(null, $"{Key} is not set. Outside Development every seeded person gets this password.");
        }

        var failedRules = await PlatformPersonBootstrap.FailedPasswordRulesAsync(userManager, CandidateEmail, configured);
        return failedRules.Count > 0
            ? new RichSeedPasswordResult(null, $"{Key} fails the Identity password rules: {string.Join(", ", failedRules)}.")
            : new RichSeedPasswordResult(configured, null);
    }
}
