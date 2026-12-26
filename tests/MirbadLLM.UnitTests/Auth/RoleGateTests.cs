using MirbadLLM.Web.Api;
using System.Reflection;
using System.Runtime.CompilerServices;
using MirbadLLM.Core;
using MirbadLLM.Orchestration;
using MirbadLLM.Orchestration.Agents;
using MirbadLLM.Orchestration.Benchmarking;
using MirbadLLM.Orchestration.Fencing;
using MirbadLLM.Orchestration.Multinode;
using MirbadLLM.Orchestration.Pki;
using MirbadLLM.Orchestration.Recovery;
using MirbadLLM.Web;

namespace MirbadLLM.UnitTests.Auth;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The role every changing service method needs. The pages call these services directly, so hiding a button protects
/// nothing: the service refuses. The check is the method's first statement, before it reads anything, which is what lets
/// this test call each one on an object that was never built.
/// </summary>
public sealed class RoleGateTests
{
    private const UserRole O = UserRole.Operator, A = UserRole.Admin;

    private static readonly (Type Service, UserRole Needs, string[] Methods)[] Table =
    [
        (typeof(JsonModelRegistry), O, ["UpsertAsync", "DeleteAsync"]),
        (typeof(ModelArtifactCleanup), O, ["DeleteModelAsync"]),
        (typeof(StableNameSettings), O, ["SaveAsync", "DeleteAsync"]),
        (typeof(RemoteModelRuntime), O, ["StartAsync", "RestartAsync", "LaunchAsync", "StopAsync"]),
        (typeof(RemoteHuggingFaceDownloader), O, ["StartAsync", "CancelAsync"]),
        (typeof(RemoteModelFolders), O, ["DeleteAsync"]),
        (typeof(MoveService), O, ["StartMoveAsync", "CancelAsync", "UnplaceAsync", "InstallRecipeAsync", "RefreshRecipeImageAsync", "GetRecipeImageRefreshAsync"]),
        (typeof(ModelJobService), O, ["StartBenchmarkAsync", "StartTuningAsync", "Cancel", "CancelOnNode", "CancelJob", "ApplyTuningCandidateAsync",
            "QueueScenarioPlanAsync", "ExecuteScenariosAsync", "ExecuteScenarioPlanAsync", "CancelScenarioPlan", "RetryScenarioRecoveryAsync", "RemoveEvidenceAsync"]),
        (typeof(BenchmarkStore), O, ["DeleteBenchmark", "DeleteTuning", "ArchiveScenario", "UnarchiveScenario", "SetRunArchivedAsync", "RemoveEvidenceAsync", "SaveRevisionAsync", "SaveReviewedRevisionAsync", "SaveSuiteAsync", "RecordReviewAsync"]),
        (typeof(ModelStartService), O, ["StartAsync", "Cancel"]),
        (typeof(AgentOperationRunner), O, ["SubmitAsync"]),

        (typeof(MoveService), A, ["ForceCommitAsync"]),
        (typeof(DeploymentQualificationService), A, ["ProbeAsync"]),
        (typeof(AlmanacPublisher), A, ["PairAsync", "PairAgainAsync", "UnpairAsync", "WithdrawAsync", "PublishSnapshotAsync", "PublishWithReceiptAsync"]),
        (typeof(JsonTokenStore), A, ["AddAsync", "UpdateAsync", "DeleteAsync", "ExportAsync", "ImportAsync"]),
        (typeof(JsonApiKeyStore), A, ["CreateAsync", "RevokeAsync", "UpdateScopesAsync", "DeleteAsync", "ImportAsync"]),
        (typeof(HostServiceManager), A, ["AddToWhitelistAsync", "RemoveFromWhitelistAsync", "UpdateWhitelistAsync", "RunAsync", "SetAutostartAsync"]),
        (typeof(AgentUpdateSettingsStore), A, ["SetAutomatic"]),
        (typeof(CertificateRotationService), A, ["RotateAsync", "AbortAsync"]),
        (typeof(CaRotationService), A, ["StartAsync", "CloseEarlyAsync"]),
        (typeof(TakeoverService), A, ["TakeOverAsync", "ContinueAsync"]),
        (typeof(BackupScheduler), A, ["SaveScheduleAsync", "UseConfigurationAsync", "DeleteFileAsync", "RunNowAsync"]),
        (typeof(BackupService), A, ["CreateAsync"]),
        (typeof(BackupDownloadTokens), A, ["Issue"]),
        (typeof(BackupDestinationManager), A, ["TestAsync", "ApplyAsync", "DisconnectAsync"]),
        (typeof(RestoreJobService), A, ["Start", "CancelAsync", "Clear"]),
        (typeof(FleetRecovery), A, ["InstallAsync"]),
        (typeof(NodeAdminService), A, ["CreateJoinTokenAsync", "ExpireJoinTokensAsync", "ApproveAsync", "RejectAsync", "SetDrainingAsync", "PatchAsync", "RevokeAsync",
            "StartAgentUpdateAsync", "PushAgentUpdateAsync", "UpdateOutdatedAgentsAsync", "SetAutomaticAgentUpdatesAsync"]),
        (typeof(UserAccounts), A, ["List", "AddAsync", "SetRoleAsync", "SetEnabledAsync", "SendLinkAsync"]),
    ];

    public static TheoryData<string, string, UserRole> Methods()
    {
        var data = new TheoryData<string, string, UserRole>();
        foreach (var (service, needs, methods) in Table)
        {
            foreach (string method in methods)
            {
                data.Add(service.AssemblyQualifiedName!, method, needs);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Methods))]
    public async Task AChangingMethod_IsRefused_ToEveryLowerRole_AndToAnEndedSession(string service, string method, UserRole needs)
    {
        var type = Type.GetType(service, throwOnError: true)!;
        var overloads = type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly).Where(m => m.Name == method)
            .Select(m => m.IsGenericMethodDefinition ? m.MakeGenericMethod([.. m.GetGenericArguments().Select(a => a.GetGenericParameterConstraints().FirstOrDefault() ?? typeof(object))]) : m).ToList();
        Assert.NotEmpty(overloads);
        foreach (var overload in overloads)
        {
            UserRole?[] lower = [null, .. Enum.GetValues<UserRole>().Where(r => r < needs)];
            foreach (var role in lower)
            {
                using (RoleGate.Enter(role))
                {
                    var refused = await Assert.ThrowsAsync<RoleRequiredException>(() => CallAsync(type, overload));
                    Assert.Equal(needs, refused.Needed);
                }
            }
        }
    }

    private static async Task CallAsync(Type type, MethodInfo method)
    {
        object?[] arguments = [.. method.GetParameters().Select(p => p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)];
        object? answer;
        try
        {
            answer = method.Invoke(RuntimeHelpers.GetUninitializedObject(type), arguments);
        }
        catch (TargetInvocationException ex)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(ex.InnerException!);
            throw;
        }

        await (answer switch
        {
            Task task => task,
            ValueTask task => task.AsTask(),
            _ => Task.CompletedTask,
        });
    }

    // Whoever picks the image or folder of a model with a saved token could read the token there.
    [Fact]
    public async Task AModelWithASavedToken_IsChangedByAnAdminOnly_ButStillMovedByAnOperator()
    {
        var ct = TestContext.Current.CancellationToken;
        var data = Directory.CreateTempSubdirectory("mirbadllm-token-model-");
        try
        {
            var registry = new JsonModelRegistry(Microsoft.Extensions.Options.Options.Create(new MirbadLLMOptions { DataPath = data.FullName }));
            var plain = new ModelDefinition
            {
                Id = "gated", ModelPath = "/models/gated", ServedName = "gated", MemoryBudgetGiB = 16,
                Runtime = RuntimeKind.Sglang, Container = new ContainerRuntimeSettings { Image = "lmsysorg/sglang:latest" },
            };
            var secret = plain with { Container = plain.Container with { SecretEnv = new Dictionary<string, string> { ["HF_TOKEN"] = "hf" } } };
            using (RoleGate.Enter(O))
            {
                await registry.UpsertAsync(plain, ct);
                await Refused(secret);
                await Refused(plain with { Container = plain.Container with { RegistryLogin = new("ghcr.io", "me", "hf") } });
                await Refused(secret with { Id = "copy", ServedName = "copy" });
            }

            using (RoleGate.Enter(A))
            {
                await registry.UpsertAsync(secret, ct);
            }

            using (RoleGate.Enter(O))
            {
                await Refused(secret with { ModelPath = "/models/other" });
                await Refused(secret with { Container = secret.Container! with { Image = "evil/image:1" } });
                await Refused(secret with { Container = secret.Container! with { Env = new Dictionary<string, string> { ["HF_ENDPOINT"] = "http://evil.test" } } });
                await registry.UpsertAsync(secret with { MemoryBudgetGiB = 20, Placement = null }, ct);
                await registry.UpsertAsync(secret with { Container = null }, ct); // without the token there is nothing to read
            }

            async Task Refused(ModelDefinition model) =>
                Assert.Contains("saved token", (await Assert.ThrowsAsync<RoleRequiredException>(() => registry.UpsertAsync(model, ct))).Message, StringComparison.Ordinal);
        }
        finally
        {
            data.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TheScope_FollowsTheWorkOfAnAction_AndEndsWithIt()
    {
        Assert.True(RoleGate.Allows(UserRole.Admin)); // no console user: background work, /v1, /mcp
        using (RoleGate.Enter(UserRole.Operator))
        {
            Assert.True(await Task.Run(() => RoleGate.Allows(UserRole.Operator), TestContext.Current.CancellationToken));
            Assert.False(await Task.Run(() => RoleGate.Allows(UserRole.Admin), TestContext.Current.CancellationToken));
            using (RoleGate.Enter(null))
            {
                Assert.False(RoleGate.Allows(UserRole.Viewer));
            }

            Assert.True(RoleGate.Allows(UserRole.Operator));
        }

        Assert.True(RoleGate.Allows(UserRole.Admin));
    }
}
