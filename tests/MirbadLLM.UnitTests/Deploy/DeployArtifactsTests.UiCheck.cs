using System.Text.RegularExpressions;

namespace MirbadLLM.UnitTests.Deploy;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>
/// The CI job "UI checks (demo)" of .github/workflows/ci.yml (phase 8 of option C, item 11): the demo image built on the
/// Windows runner, never on the DGX; skipped when only Markdown changed; a check that fails fails the job; the container
/// and the image go whatever happened; the states it starts all go together in deploy/demo/demo.sh.
/// </summary>
public sealed partial class DeployArtifactsTests
{
    [Fact]
    public void UiCheckJob_RunsOnTheWindowsRunner_AfterTheChangedFilesRule_AndAlwaysRemovesItsContainer()
    {
        string job = UiCheckJob();

        Assert.Contains("runs-on: [self-hosted, windows, mirbadllm-win]", job, StringComparison.Ordinal);
        Assert.DoesNotContain("dgx-spark", job, StringComparison.Ordinal);
        Assert.Contains("needs: changes", job, StringComparison.Ordinal);
        string condition = Regex.Match(job, @"^    if: (.+)$", RegexOptions.Multiline).Groups[1].Value;
        Assert.Contains("needs.changes.outputs.code == 'true'", condition, StringComparison.Ordinal);
        Assert.Contains("vars.WINDOWS_CI == '1'", condition, StringComparison.Ordinal);
        // Off until the runner has a Docker engine: a job that cannot start its demo would fail every pull request.
        Assert.Contains("vars.UI_CHECK_CI == '1'", condition, StringComparison.Ordinal);
        Assert.Contains("UI_CHECK_CI", File.ReadAllText(RepoFile("tools", "ui-check", "README.md")), StringComparison.Ordinal);
        Assert.Contains("github.event.pull_request.head.repo.full_name == github.repository", condition, StringComparison.Ordinal);
        // Pull requests only (not a push to main or a dispatch), at most an hour: it must not hold the only Windows runner.
        Assert.StartsWith("github.event_name == 'pull_request' && ", condition, StringComparison.Ordinal);
        Assert.Matches(@"(?m)^    timeout-minutes: 60$", job);

        // A failed check fails the job: no step may swallow its exit code.
        Assert.DoesNotContain("continue-on-error", job, StringComparison.Ordinal);
        foreach (string script in new[] { "check.py", "contrast.py", "keys.py", "shellwidth.py" })
        {
            Assert.Matches($@"run: python tools/ui-check/{Regex.Escape(script)} --url http://127\.0\.0\.1:%UI_PORT%", job);
        }

        // The demo is on loopback, on its own port and under a name of this run; the last step always removes both.
        Assert.Matches(@"UI_PORT: ""(?!8090"")\d+""", job);
        Assert.Contains("UI_NAME: mirbadllm-ci-ui-${{ github.run_id }}-${{ github.run_attempt }}", job, StringComparison.Ordinal);
        Assert.Contains("f\"127.0.0.1:{opt['--port']}:8080\"", File.ReadAllText(RepoFile("tools", "ui-check", "ci-demo.py")), StringComparison.Ordinal);
        string stop = Regex.Match(job, @"- name: Stop the demo.*?\n        if: (.+?)\n        run: (.+?)\n", RegexOptions.Singleline) is { Success: true } m
            ? m.Groups[1].Value + " | " + m.Groups[2].Value
            : "";
        Assert.StartsWith("always() | ", stop, StringComparison.Ordinal);
        Assert.Contains("docker rm -f %UI_NAME%", stop, StringComparison.Ordinal);
        Assert.Contains("docker rmi %UI_IMAGE%", stop, StringComparison.Ordinal);
    }

    [Fact]
    public void UiCheckJob_StartsEveryStateThatGoesWithTheOthers()
    {
        string script = Script();
        string[] states = Regex.Match(UiCheckJob(), @"^      DEMO_STATES: (\S+)$", RegexOptions.Multiline).Groups[1].Value.Split(',');
        string[] known = Regex.Match(script, @"^    (attention \|[^)]+)\) ;;$", RegexOptions.Multiline).Groups[1].Value
            .Split('|').Select(s => s.Trim(' ', '\\', '\n')).ToArray();
        Assert.Contains("imagepin", known);
        Assert.All(states, s => Assert.Contains(s, known));

        // demo.sh refuses these pairs, and empty with any fleet.
        var apart = Regex.Match(script, @"^for pair in ([^;]+); do$", RegexOptions.Multiline).Groups[1].Value.Split(' ').Select(p => p.Split(':')).ToList();
        Assert.NotEmpty(apart);
        Assert.All(apart, pair => Assert.False(states.Contains(pair[0]) && states.Contains(pair[1]), $"{pair[0]} and {pair[1]}"));
        Assert.DoesNotContain("empty", states);

        // The full set: every state except the ones that replace the fleet (empty, recovery), the password (check.py would
        // be sent to Sign in), the extras phase 7 left out of its full run, and the second of each pair above.
        string[] outside = ["takeover", "empty", "password", "recovery", "running", "unpaired", "noportal", "restored", "unlisted"];
        Assert.Equal(known.Except(outside).Order(StringComparer.Ordinal), states.Order(StringComparer.Ordinal));
    }

    private static string UiCheckJob()
    {
        string ci = File.ReadAllText(RepoFile(".github", "workflows", "ci.yml")).ReplaceLineEndings("\n");
        var job = Regex.Match(ci, @"^  ui-check:\n(.*?)(?=^  [a-z-]+:\n|\z)", RegexOptions.Multiline | RegexOptions.Singleline);
        Assert.True(job.Success, "ci.yml has no ui-check job");
        return job.Groups[1].Value;
    }
}
