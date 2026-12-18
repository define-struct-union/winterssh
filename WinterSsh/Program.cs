using System;
using System.ComponentModel;
using System.Linq;
using WinterSsh.Card;
using WinterSsh.Remote;
using WinterSsh.Session;
using WinterSsh.Setup;
using WinterSsh.Ssh;
using WinterSsh.Terminal;

namespace WinterSsh;

/// <summary>
/// winterssh – a drop-in wrapper around ssh. Interactive logins get a restore card in the terminal when they end;
/// every other ssh call is passed through unchanged.
/// </summary>
internal static class Program
{
    private const string Usage = """
        winterssh – ssh with a restore card when the session ends

          ssh <host> [options]               log in (the ssh function in your PowerShell profile runs winterssh)
          ssh --install-remote <host> [..]   set up a server once (remembers folder and AI tool per session)
          ssh --uninstall                    remove the ssh function from your profile
          winterssh.exe --install            copy winterssh to %LOCALAPPDATA% and add the ssh function (install.cmd)
        """;

    private static int Main(string[] args)
    {
        // The wrapper must survive Ctrl+C: ssh handles it, and the card uses it as "close".
        Console.CancelKeyPress += (_, e) => e.Cancel = true;

        try
        {
            return args.FirstOrDefault() switch
            {
                "--install" => new LocalInstaller(Console.Out, Console.In).Install(),
                "--uninstall" => new LocalInstaller(Console.Out, Console.In).Uninstall(),
                "--install-remote" => new RemoteInstaller(new SshProcess(), Console.Out)
                    .InstallAsync(SshInvocation.Parse(args.Skip(1).ToList())).GetAwaiter().GetResult(),
                "--help" or "/?" => PrintUsage(),
                _ => RunSsh(args),
            };
        }
        catch (Win32Exception ex)
        {
            Console.Error.WriteLine($"winterssh: could not start ssh.exe ({ex.Message}). Is the OpenSSH client installed?");
            return 255;
        }
    }

    private static int RunSsh(string[] args)
    {
        var ssh = new SshProcess();
        SshInvocation invocation = SshInvocation.Parse(args);

        // Remote commands, port forwards, scp/git-style or redirected calls: behave exactly like ssh.
        if (!invocation.IsInteractiveLogin || Console.IsInputRedirected || Console.IsOutputRedirected)
        {
            return ssh.RunInteractive(args);
        }

        WinterSshSettings settings = WinterSshSettings.Load();
        using var console = new ConsoleSession();
        var card = new RestoreCard(console, new KeyReader(), TimeSpan.FromSeconds(Math.Max(1, settings.RetryDelaySeconds)));
        return new SessionLoop(ssh, console, card, settings).Run(invocation);
    }

    private static int PrintUsage()
    {
        Console.WriteLine(Usage);
        return 0;
    }
}
