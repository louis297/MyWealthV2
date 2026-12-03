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

    public static Task<RichSeedPasswordResult> ResolveAsync(
        string? configured, bool isDevelopment, UserManager<ApplicationUser> userManager) =>
        Task.FromResult(new RichSeedPasswordResult(null, null));
}
