namespace MirbadLLM.Web.Components.Ui;

/// <summary>What a region of a screen (a card's body, a table, a panel) shows (KIT rule 10).</summary>
public enum RegionStatus
{
    /// <summary>Its content.</summary>
    Ready,

    /// <summary>The first reading has not arrived.</summary>
    Loading,

    /// <summary>There is nothing yet; the region offers the next step.</summary>
    Empty,

    /// <summary>There are items, and the filters hide them all; the region offers to clear the filters.</summary>
    NoMatch,

    /// <summary>The reading failed; the region says what was not read, why, and offers to read again.</summary>
    Error,
}
