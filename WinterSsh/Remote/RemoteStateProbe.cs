using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using WinterSsh.Ssh;

namespace WinterSsh.Remote;

/// <summary>Asks the server for a session's saved folder and tool with a short, non-interactive ssh call.</summary>
public sealed class RemoteStateProbe
{
    private readonly SshProcess _ssh;
    private readonly SshInvocation _invocation;
    private readonly int _connectTimeoutSeconds;

    /// <summary>Creates a probe that connects like <paramref name="invocation"/> does.</summary>
    public RemoteStateProbe(SshProcess ssh, SshInvocation invocation, int connectTimeoutSeconds)
    {
        _ssh = ssh ?? throw new ArgumentNullException(nameof(ssh));
        _invocation = invocation ?? throw new ArgumentNullException(nameof(invocation));
        _connectTimeoutSeconds = Math.Max(1, connectTimeoutSeconds);
    }

    /// <summary>Queries the state of <paramref name="sessionId"/>; never throws except on cancellation.</summary>
    public async Task<ProbeResult> QueryAsync(string sessionId, CancellationToken cancellationToken)
    {
        try
        {
            SshResult result = await _ssh.RunCapturedAsync(
                _invocation.BuildBatchArguments(RemoteScripts.BuildStateQuery(sessionId), _connectTimeoutSeconds),
                cancellationToken: cancellationToken).ConfigureAwait(false);

            if (result.ExitCode == RemoteScripts.NoStateExitCode)
            {
                return new ProbeResult(ProbeOutcome.NoState);
            }

            RemoteState? state = result.ExitCode == 0 ? RemoteScripts.ParseStateQueryOutput(result.StandardOutput) : null;
            return state is null ? new ProbeResult(ProbeOutcome.Unreachable) : new ProbeResult(ProbeOutcome.Found, state);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return new ProbeResult(ProbeOutcome.Unreachable);
        }
    }
}
