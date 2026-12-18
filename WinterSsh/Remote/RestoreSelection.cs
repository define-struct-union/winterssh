namespace WinterSsh.Remote;

/// <summary>Which optional restore steps are switched on (the ssh login itself always happens).</summary>
/// <param name="ChangeDirectory">Go back to the last directory.</param>
/// <param name="StartTool">Resume the last AI tool.</param>
public readonly record struct RestoreSelection(bool ChangeDirectory, bool StartTool)
{
    /// <summary>Everything on (the default).</summary>
    public static RestoreSelection All => new(ChangeDirectory: true, StartTool: true);
}
