using System;
using System.Collections.Generic;
using System.Linq;

namespace WinterSsh.Remote;

/// <summary>
/// The POSIX shell snippets the wrapper runs on the server. They only read the state file written by
/// <c>~/.winterssh.sh</c> (see <c>Remote/winterssh.sh</c>), so the server is the single source of truth for folder and tool.
/// </summary>
public static class RemoteScripts
{
    /// <summary>First line of the state query output; anything a noisy <c>.bashrc</c> prints before it is ignored.</summary>
    public const string StateMarker = "WINTERSSH-STATE";

    /// <summary>Exit code of the state query when no state exists for the session.</summary>
    public const int NoStateExitCode = 3;

    /// <summary>Printed by the install script on success.</summary>
    public const string InstalledMarker = "WINTERSSH-INSTALLED";

    /// <summary>Installs <c>~/.winterssh.sh</c> from stdin and sources it from <c>~/.bashrc</c> (once).</summary>
    public const string InstallScript =
        "mkdir -p ~/.cache/winterssh && cat > ~/.winterssh.sh && "
        + "{ grep -qF '.winterssh.sh' ~/.bashrc 2>/dev/null || "
        + "printf '\\n# winterssh\\n[ -f ~/.winterssh.sh ] && . ~/.winterssh.sh\\n' >> ~/.bashrc; } && "
        + "echo " + InstalledMarker;

    /// <summary>Prints the session id the server received (checks that sshd accepts LC_* variables).</summary>
    public const string EchoSessionIdScript = "printf '%s' \"${LC_WINTERSSH_ID:-}\"";

    /// <summary>Prints <see cref="StateMarker"/>, the directory (with ~ for $HOME) and the resume command.</summary>
    public static string BuildStateQuery(string sessionId) =>
        $"f={StateFile(sessionId)}; [ -r \"$f\" ] || exit {NoStateExitCode}; . \"$f\"; d=$WINTERSSH_DIR; "
        + "case $d in \"$HOME\"|\"$HOME\"/*) d=\"~${d#\"$HOME\"}\";; esac; "
        + $"printf '{StateMarker}\\n%s\\n%s\\n' \"$d\" \"$WINTERSSH_RESUME\"";

    /// <summary>Loads the state, optionally changes directory and resumes the tool, then continues in a login shell.</summary>
    public static string BuildRestoreScript(string sessionId, RestoreSelection selection)
    {
        var steps = new List<string>();
        if (selection.ChangeDirectory)
        {
            steps.Add("cd -- \"${WINTERSSH_DIR:-.}\"");
        }

        if (selection.StartTool)
        {
            steps.Add("{ [ -z \"$WINTERSSH_RESUME\" ] || eval \"$WINTERSSH_RESUME\"; }");
        }

        string load = $"f={StateFile(sessionId)}; [ -r \"$f\" ] && . \"$f\"; ";
        string run = steps.Count > 0 ? string.Join(" && ", steps) + "; " : string.Empty;
        return load + run + "exec \"${SHELL:-/bin/sh}\" -l";
    }

    /// <summary>Parses the output of <see cref="BuildStateQuery"/>; <see langword="null"/> if the marker is missing.</summary>
    public static RemoteState? ParseStateQueryOutput(string output)
    {
        string[] lines = output.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        int marker = Array.IndexOf(lines, StateMarker);
        if (marker < 0)
        {
            return null;
        }

        string? directory = lines.ElementAtOrDefault(marker + 1)?.Trim();
        string? tool = lines.ElementAtOrDefault(marker + 2)?.Trim();
        return new RemoteState(
            string.IsNullOrEmpty(directory) ? null : directory,
            string.IsNullOrEmpty(tool) ? null : tool);
    }

    private static string StateFile(string sessionId)
    {
        if (sessionId.Length == 0 || !sessionId.All(char.IsAsciiLetterOrDigit))
        {
            throw new ArgumentException("Session ids must be alphanumeric.", nameof(sessionId));
        }

        return "~/.cache/winterssh/" + sessionId;
    }
}
