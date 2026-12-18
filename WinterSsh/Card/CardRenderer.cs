using System;
using System.Collections.Generic;
using System.Linq;
using WinterSsh.Remote;
using WinterSsh.Terminal;

namespace WinterSsh.Card;

/// <summary>
/// Turns a <see cref="CardState"/> into the lines of a closed, rounded box (pure function, no console access):
/// <code>
/// ╭────────────────────────────────────────────────╮
/// │  Connection to myserver lost        ssh exit 255 │
/// ├────────────────────────────────────────────────┤
/// │                                                │
/// │      ━━●  ssh myserver                  always │
/// │   ›  ━━●  cd ~/projects/api               │
/// │      ━━●  agy -c --dangerously-skip-permissions│
/// │                                                │
/// │   ✓ myserver is reachable                      │
/// ├────────────────────────────────────────────────┤
/// │  ↑↓ select   Space toggle   Enter restore   Esc │
/// ╰────────────────────────────────────────────────╯
/// </code>
/// Every line has exactly the same visible width, and only single-width characters are used,
/// so the right border lines up in any monospace font.
/// </summary>
public static class CardRenderer
{
    /// <summary>Switch drawn for an enabled step.</summary>
    public const string SwitchOn = "━━●";

    /// <summary>Switch drawn for a disabled step.</summary>
    public const string SwitchOff = "○──";

    private const int MinInnerWidth = 52;
    private const int MaxInnerWidth = 96;

    /// <summary>Renders the card for a terminal <paramref name="terminalWidth"/> cells wide.</summary>
    public static IReadOnlyList<string> Render(CardState state, int terminalWidth)
    {
        bool connectionLost = state.ExitCode == Ssh.SshProcess.ConnectionErrorExitCode;
        IReadOnlyList<CardRow> rows = state.Rows;

        StyledLine title = new StyledLine()
            .Add("  ")
            .Add(connectionLost ? $"Connection to {state.Host} lost" : $"Session on {state.Host} ended", Ansi.AccentStyle + Ansi.BoldStyle);
        string exitText = connectionLost ? "ssh exit 255  " : $"exit code {state.ExitCode}  ";

        var body = new List<(StyledLine Line, bool Selected)> { (new StyledLine(), false) };
        int switchableIndex = 0;
        foreach (CardRow row in rows)
        {
            bool selected = !row.IsLocked && switchableIndex++ == state.SelectedIndex;
            body.Add((RenderRow(row, selected), selected));
        }

        body.Add((new StyledLine(), false));
        body.Add((new StyledLine().Add("   ").Add(StatusText(state), StatusStyle(state.Probe.Outcome)), false));

        StyledLine footer = new StyledLine()
            .Add("  ").Add("↑↓", Ansi.BrightStyle).Add(" select   ", Ansi.DimStyle)
            .Add("Space", Ansi.BrightStyle).Add(" toggle   ", Ansi.DimStyle)
            .Add("Enter", Ansi.BrightStyle).Add(" restore   ", Ansi.DimStyle)
            .Add("Esc", Ansi.BrightStyle).Add(" close", Ansi.DimStyle);

        // Inner width: wide enough for the content (plus a little air), within the terminal and sane limits.
        int wanted = new[] { title.Width + exitText.Length + 2, footer.Width + 2 }
            .Concat(body.Select(b => b.Line.Width + 2))
            .Max();
        int available = Math.Max(20, terminalWidth - 3); // two border cells + one spare column (avoids auto-wrap)
        int inner = Math.Min(available, Math.Clamp(wanted, MinInnerWidth, MaxInnerWidth));

        var lines = new List<string> { Edge('╭', '╮', inner) };

        int gap = Math.Max(1, inner - title.Width - exitText.Length);
        lines.Add(Framed(title.Add(new string(' ', gap)).Add(exitText, Ansi.DimStyle), inner));
        lines.Add(Edge('├', '┤', inner));
        lines.AddRange(body.Select(b => Framed(b.Line, inner, b.Selected ? Ansi.SelectedBackground : string.Empty)));
        lines.Add(Edge('├', '┤', inner));
        lines.Add(Framed(footer, inner));
        lines.Add(Edge('╰', '╯', inner));
        return lines;
    }

    private static StyledLine RenderRow(CardRow row, bool selected)
    {
        string textStyle = row.IsPlaceholder
            ? Ansi.DimStyle + Ansi.ItalicStyle
            : row.IsOn ? Ansi.GreenStyle : Ansi.DimStyle;
        string switchStyle = !row.IsOn ? Ansi.DimStyle : row.IsLocked ? Ansi.BorderStyle : Ansi.AccentStyle;

        StyledLine line = new StyledLine()
            .Add(selected ? "   ›  " : "      ", Ansi.AccentStyle + Ansi.BoldStyle)
            .Add(row.IsOn ? SwitchOn : SwitchOff, switchStyle)
            .Add("  ")
            .Add(row.Text, textStyle);
        if (row.IsLocked)
        {
            line.Add("  · always", Ansi.DimStyle);
        }

        return line;
    }

    private static string Edge(char left, char right, int inner) =>
        Ansi.BorderStyle + left + new string('─', inner) + right + Ansi.Reset;

    private static string Framed(StyledLine content, int inner, string background = "")
    {
        string side = Ansi.BorderStyle + "│" + Ansi.Reset;
        return side + content.RenderPadded(inner, background) + side;
    }

    private static string StatusText(CardState state) => state.Probe.Outcome switch
    {
        ProbeOutcome.Found => $"✓ {state.Host} is reachable",
        ProbeOutcome.NoState => $"✓ {state.Host} is reachable · no saved folder/tool (ssh --install-remote {state.Host})",
        ProbeOutcome.Unreachable => $"⟳ waiting for {state.Host} … retrying  (r = now)",
        _ => $"… asking {state.Host} where you were",
    };

    private static string StatusStyle(ProbeOutcome outcome) => outcome switch
    {
        ProbeOutcome.Found or ProbeOutcome.NoState => Ansi.GreenStyle,
        ProbeOutcome.Unreachable => Ansi.AccentStyle,
        _ => Ansi.DimStyle,
    };
}
