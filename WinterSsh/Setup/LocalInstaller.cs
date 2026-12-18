using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using WinterSsh.Terminal;

namespace WinterSsh.Setup;

/// <summary>
/// Implements <c>winterssh --install</c> / <c>--uninstall</c>: copies the executable to
/// <c>%LOCALAPPDATA%\winterssh</c> and adds the <c>ssh</c> function to the PowerShell profiles.
/// </summary>
public sealed class LocalInstaller
{
    private const string ExecutableName = "winterssh.exe";
    private readonly TextWriter _out;
    private readonly TextReader _in;

    /// <summary>Creates the installer.</summary>
    public LocalInstaller(TextWriter output, TextReader input)
    {
        _out = output;
        _in = input;
    }

    /// <summary>Install folder (outside synced folders, ASCII path in the profile via %LOCALAPPDATA%).</summary>
    public static string InstallDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "winterssh");

    /// <summary>Profiles of Windows PowerShell and (if used) PowerShell 7.</summary>
    public static IEnumerable<string> ProfilePaths
    {
        get
        {
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            yield return Path.Combine(documents, "WindowsPowerShell", "Microsoft.PowerShell_profile.ps1");
            string pwsh = Path.Combine(documents, "PowerShell");
            if (Directory.Exists(pwsh))
            {
                yield return Path.Combine(pwsh, "Microsoft.PowerShell_profile.ps1");
            }
        }
    }

    /// <summary>Runs the installation; returns a process exit code.</summary>
    public int Install()
    {
        string target = Path.Combine(InstallDirectory, ExecutableName);
        CopyExecutable(target);
        _out.WriteLine(Ansi.Green($"✓ winterssh installed to {target}"));

        foreach (string profile in ProfilePaths)
        {
            ProfileEditor.Install(profile);
            _out.WriteLine(Ansi.Green($"✓ ssh function added to {profile}"));
        }

        EnsureProfilesCanRun();
        _out.WriteLine();
        _out.WriteLine("Next: open a NEW terminal tab and use ssh as usual.");
        _out.WriteLine(Ansi.Dim("Once per server, in a new tab: ssh --install-remote <host>"));
        return 0;
    }

    /// <summary>Removes the profile blocks (the executable stays; delete the folder to remove it).</summary>
    public int Uninstall()
    {
        foreach (string profile in ProfilePaths)
        {
            if (ProfileEditor.Uninstall(profile))
            {
                _out.WriteLine(Ansi.Green($"✓ removed from {profile}"));
            }
        }

        _out.WriteLine(Ansi.Dim($"You can delete {InstallDirectory} once no tab uses winterssh anymore."));
        return 0;
    }

    /// <summary>
    /// Copies the running executable to <paramref name="target"/>. A copy that is in use by an open session
    /// cannot be overwritten but can be renamed, so it is moved aside and cleaned up on a later install.
    /// </summary>
    private static void CopyExecutable(string target)
    {
        string source = Environment.ProcessPath ?? throw new InvalidOperationException("Cannot determine the executable path.");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        foreach (string stale in Directory.EnumerateFiles(Path.GetDirectoryName(target)!, "winterssh.*.old"))
        {
            TryDelete(stale);
        }

        if (string.Equals(Path.GetFullPath(source), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (File.Exists(target) && !TryDelete(target))
        {
            File.Move(target, Path.ChangeExtension(target, $"{DateTime.Now:yyyyMMddHHmmss}.old"));
        }

        File.Copy(source, target);
    }

    private static bool TryDelete(string path)
    {
        try
        {
            File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Windows PowerShell refuses profile scripts by default; offers to allow local scripts for this user.</summary>
    private void EnsureProfilesCanRun()
    {
        string policy = RunPowerShell("Get-ExecutionPolicy").Trim();
        if (policy is not ("Restricted" or "AllSigned" or "Undefined"))
        {
            return;
        }

        _out.WriteLine();
        _out.WriteLine(Ansi.Accent($"! PowerShell's execution policy is '{policy}', so your profile (and the ssh function) won't load."));
        _out.Write("  Allow local scripts for your user (Set-ExecutionPolicy -Scope CurrentUser RemoteSigned)? [y/N] ");
        string? answer = _in.ReadLine();
        if (answer is not null && answer.Trim().StartsWith("y", StringComparison.OrdinalIgnoreCase))
        {
            RunPowerShell("Set-ExecutionPolicy -Scope CurrentUser RemoteSigned -Force");
            string now = RunPowerShell("Get-ExecutionPolicy").Trim();
            _out.WriteLine(now == "RemoteSigned"
                ? Ansi.Green("✓ Execution policy is now RemoteSigned.")
                : Ansi.Accent($"! Still '{now}' – a group policy may enforce it."));
        }
        else
        {
            _out.WriteLine(Ansi.Dim($"  Skipped. Until then you can run {Path.Combine(InstallDirectory, ExecutableName)} instead of ssh."));
        }
    }

    private static string RunPowerShell(string command)
    {
        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in new[] { "-NoProfile", "-NonInteractive", "-Command", command })
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using Process process = Process.Start(startInfo)!;
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return output;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return string.Empty;
        }
    }
}
