namespace MirbadLLM.Web.Components.Ui;

/// <summary>
/// How a memory bar splits (the node page's memory card draws it): models, other processes, free and the reserve inside
/// free, and the sentence that says when the readings disagree. The component that drew it before option C is gone
/// (phase 8).
/// </summary>
internal static class MemoryHeadroom
{
    /// <summary>GiB below which two readings count as equal.</summary>
    private const double Tolerance = 0.05;

    /// <summary>Why the bar does not draw a reading as given; null when the readings agree.</summary>
    internal static string? Disagreement(BarMath bar)
    {
        var parts = new List<string>(2);
        if (bar.FreeExceedsTotal)
        {
            parts.Add($"The node reports {UiFormat.GiB(bar.Available)} free of {UiFormat.GiB(bar.Total)} total; the bar caps free at the total.");
        }

        if (bar.BudgetsExceedMeasured)
        {
            parts.Add($"Budgets total {UiFormat.GiB(bar.Models)}, but {UiFormat.GiB(bar.ModelsShown)} is measured in use; the bar draws the measured figure. " +
                "A model still loading, or holding less than its budget, reads this way.");
        }

        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    /// <summary>
    /// How one bar splits: models (capped at what is measured in use), other processes, free (capped at the total), and
    /// the reserve inside free. The drawn segments always sum to at most the total.
    /// </summary>
    internal readonly record struct BarMath(double Total, double Available, double Models, double Reserve)
    {
        /// <summary>Free as drawn: never below zero, never above the total.</summary>
        public double FreeShown => Math.Clamp(Available, 0, Math.Max(0, Total));

        private double Used => Math.Max(0, Total - FreeShown);

        public double ModelsShown => Math.Min(Models, Used);

        public double Other => Math.Max(0, Used - ModelsShown);

        public double ReserveShown => Math.Min(Reserve, FreeShown);

        public double Admittable => Math.Max(0, FreeShown - Reserve);

        /// <summary>Model budgets add up to more than the node measures in use.</summary>
        public bool BudgetsExceedMeasured => Models - ModelsShown > Tolerance;

        /// <summary>The free reading is above the total (two readings taken at different instants, or a bad probe).</summary>
        public bool FreeExceedsTotal => Total > 0 && Available - Total > Tolerance;

        public string Pct(double gib) =>
            Total <= 0 ? "0%" : FormattableString.Invariant($"{Math.Clamp(gib / Total * 100, 0, 100):0.##}%");
    }
}
