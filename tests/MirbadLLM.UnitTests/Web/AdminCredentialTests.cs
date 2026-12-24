using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using Microsoft.AspNetCore.Identity;
using MirbadLLM.Orchestration;

namespace MirbadLLM.UnitTests.Web;

public sealed class AdminCredentialTests
{
    [Fact]
    public void APasswordChangedOnTheMasterReplacesTheConfiguredOneAndEndsItsSessions()
    {
        var data = Directory.CreateTempSubdirectory();
        try
        {
            AdminCredential Open() => new(Options.Create(new AuthOptions { AdminPassword = "bootstrap" }),
                Options.Create(new MirbadLLMOptions { DataPath = data.FullName }));
            var credentials = Open();
            var stamp = credentials.Authenticate("bootstrap");
            Assert.NotNull(stamp);
            Assert.True(credentials.IsCurrent(stamp));
            Assert.Null(credentials.Authenticate("incorrect"));
            File.WriteAllText(Path.Combine(data.FullName, AdminCredential.FileName), new PasswordHasher<string>().HashPassword("admin", "new-test-password"));
            Assert.False(Open().IsCurrent(stamp));
            Assert.Null(Open().Authenticate("bootstrap"));
            Assert.NotNull(Open().Authenticate("new-test-password"));
        }
        finally { data.Delete(true); }
    }
}
