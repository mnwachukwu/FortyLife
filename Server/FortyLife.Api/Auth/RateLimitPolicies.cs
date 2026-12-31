namespace FortyLife.Api.Auth;

public static class RateLimitPolicies
{
    /// <summary>
    /// The auth routes. ⚠ Per-account lockout only counts failures against accounts that exist, so
    /// this is what stands between an attacker and an unlimited sweep of guessed addresses.
    /// </summary>
    public const string Auth = "auth";
}
