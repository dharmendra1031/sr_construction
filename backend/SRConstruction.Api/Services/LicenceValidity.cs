namespace SRConstruction.Api.Services;

internal static class LicenceValidity
{
    private static readonly DateTimeOffset ExpiresAt =
        new(2026, 12, 30, 18, 0, 0, TimeSpan.FromMinutes(330));

    public static bool IsExpired(TimeProvider clock) => clock.GetUtcNow() >= ExpiresAt;
}
