using System.IO.Compression;

namespace Orbit;

internal enum FileAction { Convert, Archive, Clipboard, Duplicate, Folder, Path, Sign }

internal static class FileTools
{
    internal const string Documents = "*.docx;*.pdf;*.doc;*.rtf;*.odt;*.txt";

    // Dropping directly on Format takes the first option.
    internal static string[] Targets(string file) => Path.GetExtension(file).ToLowerInvariant() switch
    {
        ".pdf" => ["DOCX", "RTF", "TXT"],
        ".docx" => ["PDF", "RTF", "TXT"],
        ".rtf" => ["PDF", "DOCX", "TXT"],
        ".txt" => ["PDF", "DOCX", "RTF"],
        ".doc" or ".odt" => ["PDF", "DOCX", "RTF", "TXT"],
        _ => []
    };

    internal static readonly FileAction[] General =
        [FileAction.Archive, FileAction.Clipboard, FileAction.Duplicate, FileAction.Folder, FileAction.Path];

    internal static FileAction[] Actions(string file) =>
        Path.GetExtension(file).Equals(".pdf", StringComparison.OrdinalIgnoreCase)
            ? [FileAction.Convert, FileAction.Sign, .. General]
            : Targets(file).Length == 0 ? General : [FileAction.Convert, .. General];

    internal static string Title(FileAction action) => action switch
    {
        FileAction.Convert => L.Format,
        FileAction.Sign => L.Sign,
        FileAction.Archive => "ZIP",
        FileAction.Clipboard => L.ToClipboard,
        FileAction.Duplicate => L.Duplicate,
        FileAction.Folder => L.Folder,
        _ => L.PathLabel
    };

    internal static string Duplicate(string source) =>
        WriteCopy(source, "-copy", Path.GetExtension(source), dest => File.Copy(source, dest));

    internal static string Archive(string source) =>
        WriteCopy(source, "", ".zip", dest =>
        {
            using var stream = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
            zip.CreateEntryFromFile(source, Path.GetFileName(source), CompressionLevel.Optimal);
        });

    // Finish writing outside the final name. Never overwrite an existing file.
    internal static string WriteCopy(string source, string suffix, string extension, Action<string> write)
    {
        string directory = Path.GetDirectoryName(Path.GetFullPath(source))!;
        string name = Path.GetFileNameWithoutExtension(source);
        if (name.Length == 0) { name = Path.GetFileName(source); if (suffix.Length > 0) extension = ""; }
        string temp = Path.Combine(directory, $".orbit-{Guid.NewGuid():N}.tmp");
        try
        {
            write(temp);
            for (int i = 1; i <= 9999; i++)
            {
                string number = i == 1 ? "" : $" ({i})";
                string output = Path.Combine(directory, name + suffix + number + extension);
                try { File.Move(temp, output); return output; }
                catch (IOException) when (File.Exists(output) || Directory.Exists(output)) { }
            }
            throw new IOException(L.NameUnavailable);
        }
        finally
        {
            try { File.Delete(temp); } catch (IOException) { }
        }
    }
}
