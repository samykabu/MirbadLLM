using Microsoft.Extensions.Options;
using MirbadLLM.Core;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Web;

public sealed class AdminCredentialTests
{
    [Fact]
    public void RotationPersistsAndInvalidatesEarlierCredentials()
    {
        var data = Directory.CreateTempSubdirectory();
        try
        {
            AdminCredential Open() => new(Options.Create(new AuthOptions { AdminPassword = "bootstrap" }),
                Options.Create(new MirbadLLMOptions { DataPath = data.FullName }));
            var credentials = Open();
            var stamp = credentials.Authenticate("bootstrap");
            Assert.NotNull(stamp);
            Assert.False(credentials.Change("incorrect", "new-test-password"));
            Assert.True(credentials.Change("bootstrap", "new-test-password"));
            Assert.False(Open().IsCurrent(stamp));
            Assert.Null(Open().Authenticate("bootstrap"));
            Assert.NotNull(Open().Authenticate("new-test-password"));
        }
        finally { data.Delete(true); }
    }
}
