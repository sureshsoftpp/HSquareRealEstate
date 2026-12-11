using System.Security.Cryptography;

namespace HSquare.Web.Data;

/// <summary>PBKDF2 (SHA-256) password hashing. Stored format: v1.iterations.salt.hash</summary>
public static class PasswordService
{
    private const int Iterations = 120_000;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string stored, string password)
    {
        var p = stored?.Split('.');
        if (p == null || p.Length != 4 || p[0] != "v1" || !int.TryParse(p[1], out var iterations)) return false;
        try
        {
            var salt = Convert.FromBase64String(p[2]);
            var expected = Convert.FromBase64String(p[3]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(password ?? "", salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException) { return false; }
    }
}
