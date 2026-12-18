using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WinterSsh.Remote;
using WinterSsh.Terminal;

namespace WinterSsh.Card;

/// <summary>
/// The interactive card drawn below the ended session: shows the steps with toggles, keeps asking the server
/// for the saved state in the background and returns what the user chose.
/// </summary>
public sealed class RestoreCard
{
    private static readonly TimeSpan IdleDelay = TimeSpan.FromMilliseconds(30);
    private readonly ConsoleSession _console;
    private readonly KeyReader _keys;
    private readonly TimeSpan _retryDelay;

    /// <summary>Creates the card.</summary>
    /// <param name="console">Console to draw on.</param>
    /// <param name="keys">Key source.</param>
    /// <param name="retryDelay">Pause between server queries while the server is unreachable.</param>
    public RestoreCard(ConsoleSession console, KeyReader keys, TimeSpan retryDelay)
    {
        _console = console;
        _keys = keys;
        _retryDelay = retryDelay;
    }

    /// <summary>Shows the card until the user restores or closes it.</summary>
    /// <param name="state">Card content.</param>
    /// <param name="probe">Queries the server for the saved state.</param>
    public CardDecision Show(CardState state, Func<CancellationToken, Task<ProbeResult>> probe)
    {
        using var stop = new CancellationTokenSource();
        using var retryNow = new SemaphoreSlim(0);
        Task probing = Task.Run(() => ProbeUntilAnsweredAsync(state, probe, retryNow, stop.Token));

        bool treatCtrlCAsInput = Console.TreatControlCAsInput;
        Console.TreatControlCAsInput = true;
        _console.EnsureLineStart();
        _console.Output.Write(Ansi.HideCursor);

        int drawnLines = 0;
        int drawnVersion = -1;
        try
        {
            while (true)
            {
                if (state.Version != drawnVersion)
                {
                    drawnVersion = state.Version;
                    drawnLines = Redraw(state, drawnLines);
                }

                if (!_keys.TryRead(out ConsoleKeyInfo key))
                {
                    Thread.Sleep(IdleDelay);
                    continue;
                }

                switch (key.Key)
                {
                    case ConsoleKey.Enter:
                        Erase(drawnLines);
                        _console.Output.WriteLine(Ansi.Accent("⟳ ") + Ansi.Dim("restoring: " + state.Summary));
                        return new CardDecision.Restore(state.Selection, state.Summary);

                    case ConsoleKey.Escape:
                    case ConsoleKey.Q:
                    case ConsoleKey.C when key.Modifiers.HasFlag(ConsoleModifiers.Control):
                        Erase(drawnLines);
                        _console.Output.WriteLine(Ansi.Dim("restore skipped – " + state.ConnectCommand + " ended."));
                        return new CardDecision.Cancel();

                    case ConsoleKey.UpArrow:
                    case ConsoleKey.K:
                        state.MoveSelection(-1);
                        break;

                    case ConsoleKey.DownArrow:
                    case ConsoleKey.J:
                    case ConsoleKey.Tab:
                        state.MoveSelection(+1);
                        break;

                    case ConsoleKey.Spacebar:
                    case ConsoleKey.LeftArrow:
                    case ConsoleKey.RightArrow:
                        state.ToggleSelected();
                        break;

                    case >= ConsoleKey.D1 and <= ConsoleKey.D9:
                        state.ToggleAt(key.Key - ConsoleKey.D1);
                        break;

                    case ConsoleKey.R:
                        retryNow.Release();
                        break;
                }
            }
        }
        finally
        {
            stop.Cancel();
            Console.TreatControlCAsInput = treatCtrlCAsInput;
            _console.Output.Write(Ansi.ShowCursor);
            _console.Output.Flush();
            try
            {
                probing.Wait(TimeSpan.FromSeconds(1));
            }
            catch (AggregateException)
            {
                // Cancelled query – nothing to report.
            }
        }
    }

    private int Redraw(CardState state, int previousLines)
    {
        IReadOnlyList<string> lines = CardRenderer.Render(state, ConsoleSession.Width);
        Erase(previousLines);
        foreach (string line in lines)
        {
            _console.Output.Write(line);
            _console.Output.Write('\n');
        }

        _console.Output.Flush();
        return lines.Count;
    }

    private void Erase(int lines)
    {
        if (lines > 0)
        {
            _console.Output.Write(Ansi.LinesUp(lines) + Ansi.EraseBelow);
        }
    }

    private async Task ProbeUntilAnsweredAsync(
        CardState state,
        Func<CancellationToken, Task<ProbeResult>> probe,
        SemaphoreSlim retryNow,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            ProbeResult result = await probe(cancellationToken).ConfigureAwait(false);
            state.SetProbe(result);
            if (result.Outcome != ProbeOutcome.Unreachable)
            {
                return; // the server answered; nothing more to learn
            }

            // Waits for the delay or an "r" press. With a timeout the wait is withdrawn when it expires, so a later
            // press is not swallowed by a stale waiter from an earlier round.
            await retryNow.WaitAsync(_retryDelay, cancellationToken).ConfigureAwait(false);
        }
    }
}
