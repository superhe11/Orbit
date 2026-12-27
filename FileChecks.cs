using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace Orbit;

internal static class FileChecks
{
    internal static void Run(string dir, Action<bool, string> test)
    {
        foreach (var name in new[] { "отчёт.bin", "README", ".env" })
        {
            string original = Path.Combine(dir, name);
            File.WriteAllText(original, "Orbit");
            string copy = FileTools.Duplicate(original);
            test(File.ReadAllText(copy) == "Orbit" && !copy.EndsWith('.'), "duplicate " + name);
            string archive = FileTools.Archive(original);
            using var zip = ZipFile.OpenRead(archive);
            var entry = zip.Entries.Single();
            using var reader = new StreamReader(entry.Open());
            test(entry.FullName == name && reader.ReadToEnd() == "Orbit", "zip " + name);
            test(FileTools.Archive(original) != archive && File.ReadAllText(original) == "Orbit", "collision " + name);
        }
    }

    // Optional integration test. Requires desktop Word and a new output directory.
    internal static int Word(string dir)
    {
        if (Directory.Exists(dir)) return 2;
        Directory.CreateDirectory(dir);
        var log = new List<string>();
        try
        {
            const string sample = "Orbit 123 Привет";
            string text = Path.Combine(dir, "Документ 1.txt");
            File.WriteAllText(text, sample, Encoding.UTF8);
            string doc = WordConverter.Convert(text, "DOCX");
            var before = File.ReadAllBytes(doc);
            log.Add("TXT to DOCX");
            string pdf = WordConverter.Convert(doc, "PDF");
            if (!File.ReadAllBytes(pdf).AsSpan().StartsWith("%PDF-"u8)) throw new InvalidDataException("PDF header");
            log.Add("DOCX to PDF");
            string back = WordConverter.Convert(pdf, "DOCX");
            if (doc == back || !File.ReadAllBytes(doc).SequenceEqual(before)) throw new InvalidDataException("Original changed");
            using var zip = ZipFile.OpenRead(back);
            using var xml = zip.GetEntry("word/document.xml")!.Open();
            string content = XDocument.Load(xml).Root!.Value;
            if (!content.Contains("Orbit") || !content.Contains("Привет")) throw new InvalidDataException(content);
            log.Add("PDF to editable DOCX, Latin and Cyrillic");
            string rtf = WordConverter.Convert(doc, "RTF");
            string plain = WordConverter.Convert(rtf, "TXT");
            if (!File.ReadAllText(plain).Contains(sample)) throw new InvalidDataException("RTF to TXT");
            log.Add("DOCX to RTF to UTF-8 TXT");
            return 0;
        }
        catch (Exception ex) { log.Add(ex.ToString()); return 1; }
        finally { File.WriteAllLines(Path.Combine(dir, "word-checks.txt"), log); }
    }
}
