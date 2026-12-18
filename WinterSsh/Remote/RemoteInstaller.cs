using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using WinterSsh.Ssh;
using WinterSsh.Terminal;

namespace WinterSsh.Remote;

/// <summary>Implements <c>winterssh --install-remote &lt;host&gt;</c>: copies <c>~/.winterssh.sh</c> to a server and checks the setup.</summary>
public sealed class RemoteInstaller
{
    private const string ScriptResource = "WinterSsh.Remote.winterssh.sh";
    private const string ProbeId = "wintersshprobe";
    private readonly SshProcess _ssh;
    private readonly TextWriter _out;

    /// <summary>Creates the installer.</summary>
    public RemoteInstaller(SshProcess ssh, TextWriter output)
    {
        _ssh = ssh;
        _out = output;
    }

    /// <summary>The server script with LF line endings, as embedded in the executable.</summary>
    public static string LoadScript()
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ScriptResource)
            ?? throw new InvalidOperationException($"Embedded resource {ScriptResource} is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    /// <summary>Installs the helper on the destination of <paramref name="invocation"/>; returns a process exit code.</summary>
    public async Task<int> InstallAsync(SshInvocation invocation)
    {
        if (invocation.Destination is null)
        {
            _out.WriteLine("Usage: ssh --install-remote <host> [ssh options]");
            return 2;
        }

        _out.WriteLine(Ansi.Dim($"Installing the restore helper on {invocation.Destination} …"));
        SshResult install = await _ssh.RunCapturedAsync(
            invocation.BuildCommandArguments(RemoteScripts.InstallScript), LoadScript(), interactiveErrors: true);
        if (install.ExitCode != 0 || !install.StandardOutput.Contains(RemoteScripts.InstalledMarker, StringComparison.Ordinal))
        {
            _out.WriteLine(Ansi.Accent($"✗ Installation failed (ssh exit {install.ExitCode})."));
            return 1;
        }

        _out.WriteLine(Ansi.Green($"✓ ~/.winterssh.sh installed and loaded from ~/.bashrc on {invocation.Destination}."));

        SshResult probe = await _ssh.RunCapturedAsync(
            invocation.BuildCommandArguments(RemoteScripts.EchoSessionIdScript, "-o", $"SetEnv={SshInvocation.SessionVariable}={ProbeId}"),
            interactiveErrors: true);
        if (probe.StandardOutput.Trim() == ProbeId)
        {
            _out.WriteLine(Ansi.Green("✓ The server accepts the session id – folder and tool will be restored."));
            return 0;
        }

        _out.WriteLine(Ansi.Accent("! The server's sshd does not accept LC_* variables (AcceptEnv), so it can't tell sessions apart."));
        _out.WriteLine(Ansi.Dim("  Restores will reconnect, but not return to the folder/tool. Ask the admin to add `AcceptEnv LC_*`."));
        return 0;
    }
}
