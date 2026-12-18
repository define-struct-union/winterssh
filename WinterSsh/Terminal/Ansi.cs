namespace WinterSsh.Terminal;

/// <summary>VT escape sequences used to draw the card (Windows Terminal supports 24-bit colour).</summary>
public static class Ansi
{
    /// <summary>Escape character.</summary>
    public const string Esc = "\u001b";

    /// <summary>Resets all text attributes.</summary>
    public const string Reset = Esc + "[0m";

    /// <summary>Hides the cursor.</summary>
    public const string HideCursor = Esc + "[?25l";

    /// <summary>Shows the cursor.</summary>
    public const string ShowCursor = Esc + "[?25h";

    /// <summary>Erases from the cursor to the end of the screen.</summary>
    public const string EraseBelow = Esc + "[J";

    /// <summary>
    /// Undoes terminal modes a remote full-screen program may have left on when the connection died:
    /// attributes, cursor, alternate screen, bracketed paste, mouse reporting and the kitty keyboard protocol
    /// (which otherwise turns Esc into the text "[27;129u").
    /// Leaving the alternate screen (1049) also jumps to the cursor position saved for the main screen, even if no
    /// alternate screen was active - by default the top left corner. Saving the position first (ESC 7, kept per
    /// screen) makes it stay where it is, or return to where it was before the full-screen program started.
    /// </summary>
    public const string ResetRemoteModes =
        Reset + ShowCursor
        + Esc + "7" + Esc + "[?1049l" + Esc + "[?2004l"
        + Esc + "[?1000l" + Esc + "[?1002l" + Esc + "[?1003l" + Esc + "[?1006l"
        + Esc + "[<99u" + Esc + "[=0;1u";

    /// <summary>Style code: amber accent.</summary>
    public const string AccentStyle = Esc + "[38;2;229;165;10m";

    /// <summary>Style code: green.</summary>
    public const string GreenStyle = Esc + "[38;2;127;216;143m";

    /// <summary>Style code: muted grey.</summary>
    public const string DimStyle = Esc + "[38;2;130;130;145m";

    /// <summary>Style code: muted amber for the card border.</summary>
    public const string BorderStyle = Esc + "[38;2;150;112;30m";

    /// <summary>Style code: bright text.</summary>
    public const string BrightStyle = Esc + "[38;2;230;230;235m";

    /// <summary>Background code: highlight of the selected row.</summary>
    public const string SelectedBackground = Esc + "[48;2;48;44;36m";

    /// <summary>Style code: bold.</summary>
    public const string BoldStyle = Esc + "[1m";

    /// <summary>Style code: italic.</summary>
    public const string ItalicStyle = Esc + "[3m";

    /// <summary>Moves the cursor to the start of the line <paramref name="lines"/> lines up.</summary>
    public static string LinesUp(int lines) => $"{Esc}[{lines}F";

    /// <summary>Wraps text in the accent colour.</summary>
    public static string Accent(string text) => AccentStyle + text + Reset;

    /// <summary>Wraps text in green.</summary>
    public static string Green(string text) => GreenStyle + text + Reset;

    /// <summary>Wraps text in grey.</summary>
    public static string Dim(string text) => DimStyle + text + Reset;
}
