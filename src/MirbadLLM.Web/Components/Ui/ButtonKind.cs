namespace MirbadLLM.Web.Components.Ui;

/// <summary>The looks of an option C button (KIT rule 8).</summary>
public enum ButtonKind
{
    /// <summary>The plain button.</summary>
    Default,

    /// <summary>The one main action of a view.</summary>
    Primary,

    /// <summary>A quiet button: a close cross, a "more" button.</summary>
    Ghost,

    /// <summary>Dashed red: it leads to a destruction and opens a confirm dialog.</summary>
    Danger,

    /// <summary>Filled red: the confirm button of a destructive dialog.</summary>
    ConfirmDanger,
}
