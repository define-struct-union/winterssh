using System;
using System.Collections.Generic;
using WinterSsh.Card;
using WinterSsh.Remote;
using WinterSsh.Ssh;
using WinterSsh.Terminal;

namespace WinterSsh.Session;

/// <summary>
/// Runs one managed ssh session: log in, and every time the session ends show the restore card and reconnect
/// if asked to. The session keeps its id across restores, so the server-side state carries over.
/// </summary>
public sealed class SessionLoop
{
    private readonly SshProcess _ssh;
    private readonly ConsoleSession _console;
    private readonly RestoreCard _card;
    private readonly WinterSshSettings _settings;

    /// <summary>Creates the loop.</summary>
    public SessionLoop(SshProcess ssh, ConsoleSession console, RestoreCard card, WinterSshSettings settings)
    {
        _ssh = ssh;
        _console = console;
        _card = card;
        _settings = settings;
    }

    /// <summary>Runs the session; returns the exit code of the last ssh process.</summary>
    public int Run(SshInvocation invocation)
    {
        if (!invocation.IsInteractiveLogin)
        {
            throw new ArgumentException("Only interactive logins are managed.", nameof(invocation));
        }

        string sessionId = NewSessionId();
        var probe = new RemoteStateProbe(_ssh, invocation, _settings.ConnectTimeoutSeconds);
        IReadOnlyList<string> arguments = invocation.BuildLoginArguments(sessionId);

        while (true)
        {
            int exitCode = _ssh.RunInteractive(arguments);
            _console.RecoverAfterRemoteSession();

            if (exitCode != SshProcess.ConnectionErrorExitCode && !_settings.ShowCardOnLogout)
            {
                return exitCode;
            }

            var state = new CardState(invocation.Destination!, invocation.DisplayCommand, exitCode);
            CardDecision decision = _card.Show(state, cancellationToken => probe.QueryAsync(sessionId, cancellationToken));
            if (decision is not CardDecision.Restore restore)
            {
                return exitCode;
            }

            arguments = invocation.BuildRestoreArguments(sessionId, RemoteScripts.BuildRestoreScript(sessionId, restore.Selection));
        }
    }

    /// <summary>A new alphanumeric session id (unique per ssh call, reused for its restores).</summary>
    public static string NewSessionId() => Guid.NewGuid().ToString("N")[..16];
}
