using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace WinterSsh.Terminal;

/// <summary>
/// Owns the console state of the wrapper: enables VT output, remembers the console modes at start and restores
/// them (plus sane terminal modes) after every ssh session, because a dropped session can leave raw input or a
/// remote program's terminal modes behind.
/// </summary>
public sealed class ConsoleSession : IDisposable
{
    private const int StdInputHandle = -10;
    private const int StdOutputHandle = -11;
    private const uint EnableProcessedOutput = 0x0001;
    private const uint EnableVirtualTerminalProcessing = 0x0004;

    private readonly IntPtr _input = GetStdHandle(StdInputHandle);
    private readonly IntPtr _output = GetStdHandle(StdOutputHandle);
    private readonly uint _inputMode;
    private readonly uint _outputMode;
    private readonly bool _hasModes;
    private readonly Encoding _originalOutputEncoding;

    /// <summary>Captures the current console state and enables VT output and UTF-8.</summary>
    public ConsoleSession()
    {
        _hasModes = GetConsoleMode(_input, out _inputMode) & GetConsoleMode(_output, out _outputMode);
        _originalOutputEncoding = Console.OutputEncoding;
        Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        EnableVirtualTerminal();
    }

    /// <summary>
    /// Where the card is drawn. Always read through <see cref="Console.Out"/>: setting the output encoding
    /// replaces that writer, and a writer captured earlier would still encode with the old code page
    /// (box-drawing characters would turn into "?").
    /// </summary>
    public TextWriter Output => Console.Out;

    /// <summary>Visible width of the terminal (fallback 100).</summary>
    public static int Width
    {
        get
        {
            try
            {
                return Console.WindowWidth > 0 ? Console.WindowWidth : 100;
            }
            catch (IOException)
            {
                return 100;
            }
        }
    }

    /// <summary>Call after ssh exits: restores console modes and resets terminal modes a remote program left on.</summary>
    public void RecoverAfterRemoteSession()
    {
        if (_hasModes)
        {
            SetConsoleMode(_input, _inputMode);
        }

        EnableVirtualTerminal();
        Output.Write(Ansi.ResetRemoteModes);
        Output.Flush();
    }

    /// <summary>Moves to the start of a fresh line unless the cursor already is at column 0.</summary>
    public void EnsureLineStart()
    {
        try
        {
            if (Console.CursorLeft != 0)
            {
                Output.WriteLine();
            }
        }
        catch (IOException)
        {
            Output.WriteLine();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Output.Write(Ansi.ShowCursor);
        Output.Flush();
        if (_hasModes)
        {
            SetConsoleMode(_input, _inputMode);
            SetConsoleMode(_output, _outputMode);
        }

        Console.OutputEncoding = _originalOutputEncoding;
    }

    private void EnableVirtualTerminal()
    {
        if (_hasModes)
        {
            SetConsoleMode(_output, _outputMode | EnableProcessedOutput | EnableVirtualTerminalProcessing);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(IntPtr handle, out uint mode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(IntPtr handle, uint mode);
}
