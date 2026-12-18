namespace WinterSsh.Card;

/// <summary>Kinds of restore steps, in execution order.</summary>
public enum StepKind
{
    /// <summary>The ssh login (always on).</summary>
    Connect,

    /// <summary><c>cd</c> back to the last folder.</summary>
    ChangeDirectory,

    /// <summary>Resume the last AI tool.</summary>
    StartTool,
}

/// <summary>One line of the card with its toggle.</summary>
/// <param name="Kind">What the step does.</param>
/// <param name="Text">The command shown, e.g. <c>cd ~/projects/api</c>.</param>
/// <param name="IsOn">Toggle state.</param>
/// <param name="IsPlaceholder"><see langword="true"/> while the server has not told us the real command yet.</param>
public sealed record CardRow(StepKind Kind, string Text, bool IsOn, bool IsPlaceholder)
{
    /// <summary>The ssh step cannot be switched off.</summary>
    public bool IsLocked => Kind == StepKind.Connect;
}

/// <summary>What the user decided on the card.</summary>
public abstract record CardDecision
{
    /// <summary>Restore with the toggled steps.</summary>
    public sealed record Restore(Remote.RestoreSelection Selection, string Summary) : CardDecision;

    /// <summary>Close the card and return to the local shell.</summary>
    public sealed record Cancel : CardDecision;
}
