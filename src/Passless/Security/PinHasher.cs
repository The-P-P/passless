using System.Security.Cryptography;
using System.Text;

namespace Passless;

/// <summary>
/// Hash e verificação de PIN com PBKDF2-SHA256.
/// Nunca armazena o PIN em texto puro.
/// </summary>
public static class PinHasher
{
    public const int DefaultIterations = 200_000;
    public const int SaltSize = 16;
    public const int HashSize = 32;
    public const int MinPinLength = 4;
    public const int MaxPinLength = 8;

    public static bool IsValidPinFormat(string? pin)
    {
        if (string.IsNullOrEmpty(pin))
            return false;
        if (pin.Length < MinPinLength || pin.Length > MaxPinLength)
            return false;
        foreach (var c in pin)
        {
            if (c < '0' || c > '9')
                return false;
        }
        return true;
    }

    /// <summary>
    /// Gera salt aleatório e deriva o hash do PIN.
    /// </summary>
    public static (byte[] Salt, byte[] Hash, int Iterations) HashPin(string pin, int iterations = DefaultIterations)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Derive(pin, salt, iterations);
        return (salt, hash, iterations);
    }

    /// <summary>
    /// Verifica o PIN com comparação em tempo constante.
    /// </summary>
    public static bool VerifyPin(string pin, byte[] salt, byte[] expectedHash, int iterations)
    {
        var actual = Derive(pin, salt, iterations);
        return CryptographicOperations.FixedTimeEquals(actual, expectedHash);
    }

    private static byte[] Derive(string pin, byte[] salt, int iterations)
    {
        var pinBytes = Encoding.UTF8.GetBytes(pin);
        try
        {
            return Rfc2898DeriveBytes.Pbkdf2(
                pinBytes,
                salt,
                iterations,
                HashAlgorithmName.SHA256,
                HashSize);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pinBytes);
        }
    }
}
