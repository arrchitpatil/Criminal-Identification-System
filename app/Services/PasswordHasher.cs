using System.Security.Cryptography;
using System.Text;

namespace CriminalId.App.Services;

/// <summary>Verifies "pbkdf2$iterations$salt_b64$hash_b64" (identical to python/security.py).</summary>
public static class PasswordHasher
{
    private const string Dummy = "pbkdf2$200000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=";

    public static bool Verify(string password, string stored)
    {
        try
        {
            var parts = (stored ?? "").Split('$');
            if (parts.Length != 4 || parts[0] != "pbkdf2") return false;
            int iterations = int.Parse(parts[1]);
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password ?? ""), salt, iterations,
                                                      HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch { return false; }
    }

    /// <summary>Spend the same time as a real check so unknown usernames are not distinguishable by timing.</summary>
    public static void BurnTime() => Verify("x", Dummy);
}
