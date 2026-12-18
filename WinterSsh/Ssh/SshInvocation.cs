using System;
using System.Collections.Generic;
using System.Linq;

namespace WinterSsh.Ssh;

/// <summary>
/// The arguments of one <c>ssh</c> call, split getopt-style into connection options, destination and remote command.
/// Decides whether the call is an interactive login (gets the restore card) or must be passed through unchanged.
/// </summary>
public sealed class SshInvocation
{
    /// <summary>Environment variable carrying the session id to the server (LC_* is accepted by Debian/Ubuntu sshd by default).</summary>
    public const string SessionVariable = "LC_WINTERSSH_ID";

    /// <summary>ssh options that take a value (as in OpenSSH's getopt string).</summary>
    private const string OptionsWithValue = "BbcDEeFIiJLlmOoPpQRSWw";

    /// <summary>Flags that make a call non-interactive (no shell to restore).</summary>
    private const string NonInteractiveFlags = "NfGVTsWQO";

    private readonly bool _hasNonInteractiveFlag;

    private SshInvocation(
        IReadOnlyList<string> arguments,
        IReadOnlyList<string> connectionOptions,
        string? destination,
        IReadOnlyList<string> remoteCommand,
        bool hasNonInteractiveFlag)
    {
        Arguments = arguments;
        ConnectionOptions = connectionOptions;
        Destination = destination;
        RemoteCommand = remoteCommand;
        _hasNonInteractiveFlag = hasNonInteractiveFlag;
    }

    /// <summary>The arguments exactly as given.</summary>
    public IReadOnlyList<string> Arguments { get; }

    /// <summary>All options before the destination, without <c>-t</c>/<c>-tt</c> (the wrapper decides about the tty).</summary>
    public IReadOnlyList<string> ConnectionOptions { get; }

    /// <summary>The host (or <c>user@host</c>), or <see langword="null"/> if none was given.</summary>
    public string? Destination { get; }

    /// <summary>Remote command words after the destination (empty for a login shell).</summary>
    public IReadOnlyList<string> RemoteCommand { get; }

    /// <summary><see langword="true"/> for a plain interactive login: the only kind of call the wrapper manages.</summary>
    public bool IsInteractiveLogin => Destination is not null && RemoteCommand.Count == 0 && !_hasNonInteractiveFlag;

    /// <summary>The call as the user typed it, e.g. <c>ssh myserver</c>.</summary>
    public string DisplayCommand => string.Join(' ', new[] { "ssh" }.Concat(Arguments.Select(QuoteForDisplay)));

    /// <summary>Parses ssh arguments the way OpenSSH's getopt does (grouped flags, attached or separate values).</summary>
    public static SshInvocation Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var options = new List<string>();
        bool nonInteractive = false;
        string? destination = null;
        int index = 0;

        while (index < arguments.Count)
        {
            string argument = arguments[index];
            if (argument == "--")
            {
                index++;
                if (index < arguments.Count)
                {
                    destination = arguments[index++];
                }

                break;
            }

            if (argument.Length < 2 || argument[0] != '-')
            {
                destination = argument;
                index++;
                break;
            }

            var tokens = new List<string> { argument };
            for (int position = 1; position < argument.Length; position++)
            {
                char flag = argument[position];
                nonInteractive |= NonInteractiveFlags.Contains(flag);
                if (OptionsWithValue.Contains(flag))
                {
                    bool valueIsNextArgument = position == argument.Length - 1;
                    if (valueIsNextArgument && index + 1 < arguments.Count)
                    {
                        tokens.Add(arguments[++index]);
                    }

                    break;
                }
            }

            if (argument is not ("-t" or "-tt"))
            {
                options.AddRange(tokens);
            }

            index++;
        }

        return new SshInvocation(arguments.ToList(), options, destination, arguments.Skip(index).ToList(), nonInteractive);
    }

    /// <summary>Arguments for the first, interactive login of a managed session.</summary>
    public IReadOnlyList<string> BuildLoginArguments(string sessionId) =>
        [.. ConnectionOptions, "-o", $"SetEnv={SessionVariable}={sessionId}", RequireDestination()];

    /// <summary>Arguments that reconnect and run <paramref name="remoteScript"/> in a tty.</summary>
    public IReadOnlyList<string> BuildRestoreArguments(string sessionId, string remoteScript) =>
        [.. ConnectionOptions, "-t", "-o", $"SetEnv={SessionVariable}={sessionId}", RequireDestination(), remoteScript];

    /// <summary>Arguments for a quick, non-interactive command (never prompts, gives up after <paramref name="connectTimeoutSeconds"/>).</summary>
    public IReadOnlyList<string> BuildBatchArguments(string remoteScript, int connectTimeoutSeconds) =>
        [.. ConnectionOptions, "-T", "-o", "BatchMode=yes", "-o", $"ConnectTimeout={connectTimeoutSeconds}", RequireDestination(), remoteScript];

    /// <summary>Arguments for a non-interactive command that may prompt for a password (used by the installer).</summary>
    public IReadOnlyList<string> BuildCommandArguments(string remoteScript, params string[] extraOptions) =>
        [.. ConnectionOptions, "-T", .. extraOptions, RequireDestination(), remoteScript];

    private string RequireDestination() =>
        Destination ?? throw new InvalidOperationException("The ssh call has no destination.");

    private static string QuoteForDisplay(string argument) =>
        argument.Length == 0 || argument.Any(char.IsWhiteSpace) ? $"'{argument}'" : argument;
}
