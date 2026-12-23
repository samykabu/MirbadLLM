using MirbadLLM.Agent.Fakes;
using MirbadLLM.Agent.Storage;

namespace MirbadLLM.UnitTests.Multinode.DevSetup;

/// <summary>
/// The images a development fake node lists (<c>DevFakeRuntime:Images</c>, the demo's <c>imagepin</c> state): the fake
/// Docker Engine answers its image list with them, so the agent reports each tag on its id, and still refuses everything else.
/// </summary>
public sealed class DevFakeImagesTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task TheListedImagesAreReadAsTheEngineWouldReportThemAndNoneByDefault()
    {
        const string Id = "sha256:fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";
        var fake = new DevFakeRuntimeOptions { Images = [new DevFakeImage { Ref = "lmsysorg/sglang:v0.5.4", Id = Id }] };
        fake.Validate();

        using var listed = new HttpClient(new NoDockerHandler(fake.Images)) { BaseAddress = new Uri("http://docker/v1.47/") };
        var image = Assert.Single(await new DockerImageClient(listed).ListAsync(Ct));
        Assert.Equal(("lmsysorg/sglang:v0.5.4", Id), (image.Ref, image.Id));

        using var empty = new HttpClient(new NoDockerHandler()) { BaseAddress = new Uri("http://docker/v1.47/") };
        Assert.Empty(await new DockerImageClient(empty).ListAsync(Ct));
        // A pull is still refused: the fake engine has nothing to pull with.
        using var pull = await listed.PostAsync("images/create?fromImage=x", null, Ct);
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, pull.StatusCode);
    }

    [Theory]
    [InlineData("", "sha256:abc")]
    [InlineData("repo:tag", "abc")]
    public void AnImageWithoutATagOrAnIdIsRefused(string reference, string id)
    {
        var fake = new DevFakeRuntimeOptions { Images = [new DevFakeImage { Ref = reference, Id = id }] };
        var ex = Assert.Throws<ArgumentException>(fake.Validate);
        Assert.Contains("Images: each image needs a Ref", ex.Message, StringComparison.Ordinal);
    }
}
