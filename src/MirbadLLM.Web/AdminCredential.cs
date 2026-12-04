using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MirbadLLM.Core;

namespace MirbadLLM.Web;

public sealed class AdminCredential(IOptions<AuthOptions> auth, IOptions<MirbadLLMOptions> options)
{
    private readonly object _gate = new();
    private readonly PasswordHasher<string> _hasher = new();
    private string FilePath => Path.Combine(options.Value.DataPath, "admin-password.hash");

    public string? Authenticate(string password)
    {
        lock (_gate)
        {
            if (string.IsNullOrEmpty(auth.Value.AdminPassword)) return null;
            var hash = ReadHash();
            return hash is null
                ? ConstantTimeCompare.Equals(password, auth.Value.AdminPassword) ? "initial" : null
                : _hasher.VerifyHashedPassword("admin", hash, password) != PasswordVerificationResult.Failed ? Stamp(hash) : null;
        }
    }

    public bool IsCurrent(string? stamp)
    {
        lock (_gate)
        {
            var hash = ReadHash();
            return hash is null ? stamp is null or "initial" : stamp == Stamp(hash);
        }
    }

    public bool Change(string current, string next)
    {
        if (next.Length is < 12 or > 256 || next == current) return false;
        lock (_gate)
        {
            if (Authenticate(current) is null) return false;
            var temp = FilePath + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp, _hasher.HashPassword("admin", next));
                File.Move(temp, FilePath, true);
            }
            finally { File.Delete(temp); }
            return true;
        }
    }

    private string? ReadHash()
    {
        try { return File.ReadAllText(FilePath); }
        catch (FileNotFoundException) { return null; }
    }

    private static string Stamp(string hash) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(hash)));
}
