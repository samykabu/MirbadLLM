using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration;

/// <summary>
/// The admin password of this master: <c>{DataPath}/admin-password.hash</c> when it exists (a password changed in the
/// console before there were users), else <c>MirbadLLM:AdminPassword</c>. It is the first Admin's password until they set
/// their own, and their emergency login after that. The console never writes it: it is changed on the master.
/// </summary>
public sealed class AdminCredential(IOptions<AuthOptions> auth, IOptions<MirbadLLMOptions> options)
{
    public const string FileName = "admin-password.hash";

    private static readonly PasswordHasher<string> Hasher = new();

    private string FilePath => Path.Combine(options.Value.DataPath, FileName);

    /// <summary>True when this master has an admin password.</summary>
    public bool Exists => ReadHash() is not null || !string.IsNullOrEmpty(auth.Value.AdminPassword);

    /// <summary>The stamp of the password when <paramref name="password"/> is right, else null.</summary>
    public string? Authenticate(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return null;
        }

        if (ReadHash() is { } hash)
        {
            return Hasher.VerifyHashedPassword("admin", hash, password) != PasswordVerificationResult.Failed ? Stamp(hash) : null;
        }

        return auth.Value.AdminPassword is { Length: > 0 } configured && ConstantTimeCompare.Equals(password, configured) ? Stamp(configured) : null;
    }

    /// <summary>True while the password a session was opened with is still the admin password.</summary>
    public bool IsCurrent(string? stamp) =>
        stamp is not null && (ReadHash() ?? auth.Value.AdminPassword) is { Length: > 0 } current && ConstantTimeCompare.Equals(stamp, Stamp(current));

    /// <summary>The password as a hash, for a backup (the first Admin must be able to sign in where it is restored).</summary>
    public string? HashForBackup() =>
        ReadHash() ?? (auth.Value.AdminPassword is { Length: > 0 } configured ? Hasher.HashPassword("admin", configured) : null);

    private string? ReadHash()
    {
        try
        {
            return File.ReadAllText(FilePath) is { Length: > 0 } hash ? hash : null;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    // Keyed, and cut short: the stamp of a configured password travels in the (encrypted) cookie and must not be a plain hash of it.
    private string Stamp(string basis) =>
        Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes("mirbadllm-admin:" + FilePath), Encoding.UTF8.GetBytes(basis)))[..16];
}
