using System.Collections.Generic;
using System.Text;

namespace WinterSsh.Terminal;

/// <summary>
/// One line of styled text that can be cut to a maximum visible width, so the card never wraps
/// (wrapping would break redrawing, which moves the cursor up by a fixed number of lines).
/// </summary>
public sealed class StyledLine
{
    private readonly List<(string Text, string Style)> _segments = new();

    /// <summary>Appends <paramref name="text"/> drawn with <paramref name="style"/> (an <see cref="Ansi"/> style code or empty).</summary>
    public StyledLine Add(string text, string style = "")
    {
        _segments.Add((text, style));
        return this;
    }

    /// <summary>The text without styles.</summary>
    public string PlainText
    {
        get
        {
            var builder = new StringBuilder();
            foreach ((string text, _) in _segments)
            {
                builder.Append(text);
            }

            return builder.ToString();
        }
    }

    /// <summary>Visible width in terminal cells (all characters used by the card are single-width).</summary>
    public int Width => PlainText.Length;

    /// <summary>
    /// Renders exactly <paramref name="width"/> cells: cut with "…" when too long, padded with spaces when shorter,
    /// all on <paramref name="background"/> (an <see cref="Ansi"/> background code or empty).
    /// </summary>
    public string RenderPadded(int width, string background = "")
    {
        string body = Render(width, background);
        int padding = width - System.Math.Min(Width, width);
        return body + background + new string(' ', padding) + (background.Length > 0 ? Ansi.Reset : string.Empty);
    }

    /// <summary>Renders the line, cutting it with "…" if it is wider than <paramref name="maxWidth"/> cells.</summary>
    public string Render(int maxWidth, string background = "")
    {
        var builder = new StringBuilder();
        int remaining = maxWidth;
        foreach ((string text, string style) in _segments)
        {
            if (remaining <= 0)
            {
                break;
            }

            string visible = text;
            if (visible.Length > remaining)
            {
                visible = remaining > 1 ? visible[..(remaining - 1)] + "…" : "…";
            }

            builder.Append(background).Append(style).Append(visible);
            if (style.Length > 0 || background.Length > 0)
            {
                builder.Append(Ansi.Reset);
            }

            remaining -= visible.Length;
        }

        return builder.ToString();
    }
}
