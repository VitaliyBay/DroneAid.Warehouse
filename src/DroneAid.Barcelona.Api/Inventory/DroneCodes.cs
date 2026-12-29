using System.Globalization;

namespace DroneAid.Barcelona.Api.Inventory;

/// <summary>The sequential drone codes: the prefix DABCN and a number padded to four digits, at most six.</summary>
public static class DroneCodes
{
    public const string Prefix = "DABCN";

    private const int MaxDigits = 6;
    private const int MaxNumber = 999_999;

    /// <summary>
    /// The code after the highest number in use. Gaps are not filled and codes with another shape are ignored.
    /// Null when the highest number is already used.
    /// </summary>
    public static string? Next(IEnumerable<string> normalizedCodes)
    {
        var next = normalizedCodes.Select(NumberOf).DefaultIfEmpty(0).Max() + 1;
        return next > MaxNumber ? null : Prefix + next.ToString("D4", CultureInfo.InvariantCulture);
    }

    private static int NumberOf(string code)
    {
        if (!code.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return 0;
        }

        var digits = code[Prefix.Length..];
        return digits.Length <= MaxDigits
            && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : 0;
    }
}
