using System.Globalization;
using Microsoft.EntityFrameworkCore;

namespace SRConstruction.Api.Services;

internal static class MasterCodes
{
    public static async Task<string> NextAsync(IQueryable<string> codes, CancellationToken ct)
    {
        long highest = 0;
        foreach (var code in await codes.ToListAsync(ct))
            if (long.TryParse(code, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
                highest = Math.Max(highest, number);
        return checked(highest + 1).ToString(CultureInfo.InvariantCulture);
    }
}
