using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MirbadLLM.Core;

namespace MirbadLLM.Orchestration.Benchmarking;

public sealed record ReviewCriterion(string Name, string Low, string Middle, string High);
public sealed record ReviewBallot(Guid Id, DateTimeOffset At, Guid Run, Guid? Opponent, string Reviewer,
    int[] Scores, string Comment, bool ShareComment, Guid? Winner, bool CannotJudge);
public sealed record CriterionScore(ReviewCriterion Criterion, double Mean);
public sealed record ReviewSummary(int Reviewers, IReadOnlyList<CriterionScore> Criteria, int Wins, int Losses,
    int Ties, int CannotJudge, IReadOnlyList<string> Comments);

public sealed partial class BenchmarkStore
{
    public static int MinimumRating(ScenarioRevision scenario, int criterion) =>
        scenario.Id == ScenarioCatalog.Game.Revision && criterion == 0 && scenario.Rubric?[0].Name == "Functional checks" ? 0 : 1;

    public static void ValidateRubric(IReadOnlyList<ReviewCriterion>? rubric)
    {
        if (rubric is null) return;
        if (rubric.Count > 8 || rubric.Select(c => c.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rubric.Count ||
            rubric.Any(c => string.IsNullOrWhiteSpace(c.Name) || c.Name.Length > 80 ||
                new[]{c.Low,c.Middle,c.High}.Any(a => string.IsNullOrWhiteSpace(a) || a.Length > 200)))
            throw new ArgumentException("Use up to eight distinct criteria. Give each a name and descriptions for scores 1, 3 and 5.");
    }

    private string ReviewDirectory(Guid revision,int window,int repetition) => Path.Combine(_root,"scenario-reviews",revision.ToString("N"),
        window.ToString(CultureInfo.InvariantCulture),repetition.ToString(CultureInfo.InvariantCulture));

    public async Task RecordReviewAsync(ScenarioExecution run, ScenarioTrial trial, string reviewer, int[] scores,
        string comment, bool shareComment, ScenarioExecution? opponent = null, string? preference = null, CancellationToken ct = default)
    {
        RoleGate.Demand(UserRole.Operator);
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(trial);
        ArgumentNullException.ThrowIfNull(scores);
        ArgumentException.ThrowIfNullOrWhiteSpace(reviewer);
        reviewer = reviewer.Trim();
        if (reviewer.Length > 80 || comment.Length > 800 || run.Scenario.Rubric is not {Count: > 0} rubric ||
            run.FinishedAt is null || trial.Sample is null || !run.Trials.Contains(trial))
            throw new ArgumentException("Choose a completed trial, enter a reviewer name (80 characters) and keep comments under 800 characters.");
        if (opponent is null)
        {
            if (preference is not null || scores.Length != rubric.Count || scores.Where((s,i)=>s < MinimumRating(run.Scenario,i) || s > 5).Any())
                throw new ArgumentException("Rate every criterion within its displayed range.");
        }
        else if (scores.Length != 0 || preference is not ("A" or "B" or "Tie" or "Cannot judge") ||
            opponent.Id == run.Id || opponent.Model.Id == run.Model.Id || opponent.Scenario.Revision != run.Scenario.Revision ||
            opponent.FinishedAt is null || !opponent.Trials.Any(t=>t.Window == trial.Window && t.Repetition == trial.Repetition && t.Sample is not null))
            throw new ArgumentException("Blind comparisons require different deployments and the same revision, context window and repetition.");
        var ballot = new ReviewBallot(Guid.NewGuid(),DateTimeOffset.UtcNow,run.Id,opponent?.Id,reviewer,scores,comment.Trim(),shareComment,
            preference == "A" ? run.Id : preference == "B" ? opponent?.Id : null,preference == "Cannot judge");
        await WriteAsync(ReviewDirectory(run.Scenario.Revision,trial.Window,trial.Repetition),ballot.Id.ToString("N"),ballot,ct).ConfigureAwait(false);
    }

    public async Task<ReviewSummary> SummarizeReviewsAsync(ScenarioExecution run, ScenarioTrial trial, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(trial);
        var all = await ReadAllAsync<ReviewBallot>(ReviewDirectory(run.Scenario.Revision,trial.Window,trial.Repetition),ct).ConfigureAwait(false);
        var latest = all.Where(b=>b.Run == run.Id || b.Opponent == run.Id)
            .OrderByDescending(b=>b.At).ThenByDescending(b=>b.Id)
            .DistinctBy(b=>(b.Reviewer.ToUpperInvariant(),Other:b.Run == run.Id ? b.Opponent : b.Run)).ToArray();
        int rubricLength = run.Scenario.Rubric?.Count ?? 0;
        var ratings = latest.Where(b=>b.Opponent is null && b.Scores?.Length == rubricLength).ToArray();
        var comparisons = latest.Where(b=>b.Opponent is not null).ToArray();
        var means = ratings.Length == 0 ? [] : (run.Scenario.Rubric ?? []).Select((c,i)=>new CriterionScore(c,ratings.Average(b=>b.Scores[i]))).ToArray();
        return new(ratings.Length,means,comparisons.Count(b=>b.Winner==run.Id),comparisons.Count(b=>b.Winner.HasValue && b.Winner!=run.Id),
            comparisons.Count(b=>b.Winner is null && !b.CannotJudge),comparisons.Count(b=>b.CannotJudge),
            ratings.Where(b=>b.ShareComment && b.Comment.Length>0).Select(b=>b.Comment).Take(32).ToArray());
    }
}
