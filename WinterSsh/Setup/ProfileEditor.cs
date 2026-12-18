using System;
using System.IO;
using System.Text;

namespace WinterSsh.Setup;

/// <summary>
/// Adds or removes the marked <c>ssh</c> function block in a PowerShell profile without touching anything else.
/// The file is edited byte-preserving (Latin-1 round trip for ANSI/UTF-8, UTF-16 when it has that BOM);
/// this is safe because the block itself is plain ASCII.
/// </summary>
public static class ProfileEditor
{
    /// <summary>First line of the managed block.</summary>
    public const string StartMarker = "# >>> winterssh >>>";

    /// <summary>Last line of the managed block.</summary>
    public const string EndMarker = "# <<< winterssh <<<";

    /// <summary>The managed block (ASCII only, so it is valid in any profile encoding).</summary>
    public static string Block =>
        StartMarker + "\r\n"
        + "# ssh with a restore card when the session ends. Remove this block (or run `ssh --uninstall`) to undo.\r\n"
        + "function ssh { & \"$env:LOCALAPPDATA\\winterssh\\winterssh.exe\" @args }\r\n"
        + EndMarker + "\r\n";

    /// <summary>Writes the block into <paramref name="profilePath"/> (replacing an older one); creates the file if needed.</summary>
    public static void Install(string profilePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(profilePath)!);
        (string content, FileEncoding encoding) = Read(profilePath);
        string withoutBlock = RemoveBlock(content);
        string separator = withoutBlock.Length == 0 || withoutBlock.EndsWith('\n') ? string.Empty : "\r\n";
        Write(profilePath, withoutBlock + separator + Block, encoding);
    }

    /// <summary>Removes the block; returns <see langword="true"/> if there was one.</summary>
    public static bool Uninstall(string profilePath)
    {
        if (!File.Exists(profilePath))
        {
            return false;
        }

        (string content, FileEncoding encoding) = Read(profilePath);
        string withoutBlock = RemoveBlock(content);
        if (withoutBlock == content)
        {
            return false;
        }

        Write(profilePath, withoutBlock, encoding);
        return true;
    }

    /// <summary>Returns <paramref name="content"/> without the managed block.</summary>
    public static string RemoveBlock(string content)
    {
        int start = content.IndexOf(StartMarker, StringComparison.Ordinal);
        int end = content.IndexOf(EndMarker, StringComparison.Ordinal);
        if (start < 0 || end < start)
        {
            return content;
        }

        int afterEnd = end + EndMarker.Length;
        while (afterEnd < content.Length && content[afterEnd] is '\r' or '\n')
        {
            afterEnd++;
        }

        return content[..start] + content[afterEnd..];
    }

    private static (string Content, FileEncoding Encoding) Read(string path)
    {
        if (!File.Exists(path))
        {
            // New profiles get UTF-8 with BOM, which Windows PowerShell 5.1 reads correctly.
            return (string.Empty, FileEncoding.Utf8WithBom);
        }

        byte[] bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return (Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), FileEncoding.Utf16);
        }

        // ANSI or UTF-8: Latin-1 maps every byte to one char and back, so unknown content survives unchanged.
        bool utf8Bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        int offset = utf8Bom ? 3 : 0;
        return (Encoding.Latin1.GetString(bytes, offset, bytes.Length - offset), utf8Bom ? FileEncoding.Utf8WithBom : FileEncoding.Bytes);
    }

    private static void Write(string path, string content, FileEncoding encoding)
    {
        byte[] preamble = encoding switch
        {
            FileEncoding.Utf16 => [0xFF, 0xFE],
            FileEncoding.Utf8WithBom => [0xEF, 0xBB, 0xBF],
            _ => [],
        };
        byte[] body = encoding == FileEncoding.Utf16 ? Encoding.Unicode.GetBytes(content) : Encoding.Latin1.GetBytes(content);

        string temp = path + ".winterssh.tmp";
        using (FileStream stream = File.Create(temp))
        {
            stream.Write(preamble);
            stream.Write(body);
        }

        File.Move(temp, path, overwrite: true);
    }

    /// <summary>How a profile file is stored on disk.</summary>
    private enum FileEncoding
    {
        /// <summary>No BOM (ANSI or UTF-8): kept byte-for-byte.</summary>
        Bytes,

        /// <summary>UTF-8 with BOM: BOM kept, body byte-for-byte.</summary>
        Utf8WithBom,

        /// <summary>UTF-16 LE with BOM.</summary>
        Utf16,
    }
}
