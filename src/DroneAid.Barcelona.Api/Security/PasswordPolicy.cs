using System.Security.Cryptography;

namespace DroneAid.Barcelona.Api.Security;

public static class PasswordPolicy
{
    public const int MinimumLength = 12;
    public const int MaximumLength = 256;

    // No 0/O, 1/l/I: a temporary password is read aloud or typed from a message.
    private const string TemporaryAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
    private const int TemporaryLength = 16;

    public static string GenerateTemporaryPassword() =>
        string.Create(TemporaryLength, 0, (span, _) =>
        {
            for (var index = 0; index < span.Length; index++)
            {
                span[index] = TemporaryAlphabet[RandomNumberGenerator.GetInt32(TemporaryAlphabet.Length)];
            }
        });
}
