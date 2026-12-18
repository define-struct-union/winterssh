namespace WinterSsh.Remote;

/// <summary>What the server remembers about a session.</summary>
/// <param name="Directory">Last working directory, with <c>~</c> for the home directory.</param>
/// <param name="ResumeCommand">Command that resumes the last AI tool, e.g. <c>agy -c --dangerously-skip-permissions</c>.</param>
public sealed record RemoteState(string? Directory, string? ResumeCommand);

/// <summary>How a state query went.</summary>
public enum ProbeOutcome
{
    /// <summary>No answer yet.</summary>
    Pending,

    /// <summary>The server answered with saved state.</summary>
    Found,

    /// <summary>The server is reachable but has no state for this session (helper not installed or LC_* not accepted).</summary>
    NoState,

    /// <summary>The server could not be reached.</summary>
    Unreachable,
}

/// <summary>Result of one state query.</summary>
/// <param name="Outcome">How it went.</param>
/// <param name="State">The state when <see cref="ProbeOutcome.Found"/>.</param>
public sealed record ProbeResult(ProbeOutcome Outcome, RemoteState? State = null);
