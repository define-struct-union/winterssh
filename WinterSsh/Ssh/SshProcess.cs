using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace WinterSsh.Ssh;

/// <summary>Output of an ssh call whose streams were captured.</summary>
/// <param name="ExitCode">Process exit code (255 = ssh itself failed, e.g. connection error).</param>
/// <param name="StandardOutput">Everything written to stdout.</param>
public sealed record SshResult(int ExitCode, string StandardOutput);

/// <summary>Starts the real OpenSSH client (<c>ssh.exe</c>).</summary>
public class SshProcess
{
    /// <summary>Exit code ssh uses for its own errors, including lost connections.</summary>
    public const int ConnectionErrorExitCode = 255;

    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private readonly string _executable;

    /// <summary>Creates a launcher for <paramref name="executable"/> (default: <c>ssh.exe</c> from PATH).</summary>
    public SshProcess(string executable = "ssh.exe")
    {
        _executable = executable;
    }

    /// <summary>Runs ssh attached to this console (the user interacts with it directly) and returns its exit code.</summary>
    public virtual int RunInteractive(IReadOnlyList<string> arguments)
    {
        using Process process = Process.Start(CreateStartInfo(arguments))
            ?? throw new InvalidOperationException("ssh could not be started.");
        process.WaitForExit();
        return process.ExitCode;
    }

    /// <summary>
    /// Runs ssh with captured output. stdin is redirected as well, so the call can never steal key presses
    /// from the console; <paramref name="standardInput"/> is written to it (UTF-8, LF line endings preserved).
    /// </summary>
    /// <param name="arguments">ssh arguments.</param>
    /// <param name="standardInput">Text sent to ssh's stdin, or <see langword="null"/> for none.</param>
    /// <param name="interactiveErrors">Show ssh's stderr (e.g. password prompts) in the console instead of capturing it.</param>
    /// <param name="cancellationToken">Kills ssh when cancelled.</param>
    public virtual async Task<SshResult> RunCapturedAsync(
        IReadOnlyList<string> arguments,
        string? standardInput = null,
        bool interactiveErrors = false,
        CancellationToken cancellationToken = default)
    {
        ProcessStartInfo startInfo = CreateStartInfo(arguments);
        startInfo.RedirectStandardInput = true;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = !interactiveErrors;
        startInfo.StandardInputEncoding = Utf8NoBom;
        startInfo.StandardOutputEncoding = Utf8NoBom;

        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("ssh could not be started.");
        Task<string> output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task errors = interactiveErrors ? Task.CompletedTask : process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            if (standardInput is not null)
            {
                await process.StandardInput.WriteAsync(standardInput.AsMemory(), cancellationToken).ConfigureAwait(false);
            }

            process.StandardInput.Close();
        }
        catch (IOException)
        {
            // ssh exited before reading its input (e.g. connection refused): its exit code tells what happened.
        }

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        await errors.ConfigureAwait(false);
        return new SshResult(process.ExitCode, await output.ConfigureAwait(false));
    }

    private ProcessStartInfo CreateStartInfo(IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo(_executable) { UseShellExecute = false };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }
}
