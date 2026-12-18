using System;
using System.Threading;

namespace WinterSsh.Terminal;

/// <summary>
/// Non-blocking key input for the card. Swallows escape sequences (e.g. from a keyboard protocol a dead remote
/// program left enabled), so only a real Esc press closes the card.
/// </summary>
public class KeyReader
{
    private static readonly TimeSpan SequenceGap = TimeSpan.FromMilliseconds(25);

    /// <summary>Reads one key if available.</summary>
    public virtual bool TryRead(out ConsoleKeyInfo key)
    {
        key = default;
        if (!Console.KeyAvailable)
        {
            return false;
        }

        key = Console.ReadKey(intercept: true);
        if (key.Key != ConsoleKey.Escape)
        {
            return true;
        }

        // A lone Esc has nothing behind it; an escape sequence arrives in one burst.
        Thread.Sleep(SequenceGap);
        if (!Console.KeyAvailable)
        {
            return true;
        }

        SwallowSequence();
        return false;
    }

    private static void SwallowSequence()
    {
        ConsoleKeyInfo introducer = Console.ReadKey(intercept: true);
        if (introducer.KeyChar is not ('[' or 'O'))
        {
            return;
        }

        for (int i = 0; i < 32 && Console.KeyAvailable; i++)
        {
            char c = Console.ReadKey(intercept: true).KeyChar;
            if (c is >= '@' and <= '~')
            {
                return; // final byte of the sequence
            }
        }
    }
}
