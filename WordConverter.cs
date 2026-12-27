using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Orbit;

internal static class WordConverter
{
    // Called off the UI thread. Word needs an STA and can block on a modal PDF import notice.
    internal static string Convert(string source, string target)
    {
        if (!FileTools.Targets(source).Contains(target)) throw new ArgumentException(nameof(target));
        var type = Type.GetTypeFromProgID("Word.Application") ?? throw new InvalidOperationException(L.WordMissing);
        var scratch = Directory.CreateTempSubdirectory("Orbit-");
        string input = Path.Combine(scratch.FullName, "input" + Path.GetExtension(source));
        string output = Path.Combine(scratch.FullName, "output." + target.ToLowerInvariant());
        Process? instance = null;
        Exception? error = null;
        var worker = new Thread(() =>
        {
            try { RunWord(type, input, output, target, p => Volatile.Write(ref instance, p)); }
            catch (Exception ex) { error = ex; }
        }) { IsBackground = true, Name = "Orbit document conversion" };
        worker.SetApartmentState(ApartmentState.STA);
        try
        {
            // A private copy avoids locking a document that may already be open.
            File.Copy(source, input);
            File.SetAttributes(input, FileAttributes.Normal);
            bool pdf = Path.GetExtension(source).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
            var timer = Stopwatch.StartNew();
            worker.Start();
            while (!worker.Join(200))
            {
                var word = Volatile.Read(ref instance);
                if (pdf && word != null && !word.HasExited) ConfirmPdfNotice(word.Id);
                if (timer.Elapsed < TimeSpan.FromMinutes(2)) continue;
                // Only the fresh, hidden automation instance can be retired here.
                if (word != null && !word.HasExited && word.MainWindowHandle == IntPtr.Zero)
                {
                    try { word.Kill(); } catch (InvalidOperationException) { }
                }
                worker.Join(3000);
                throw new TimeoutException(L.WordTimeout);
            }
            if (error is COMException) throw new InvalidOperationException(L.WordFailed, error);
            if (error != null) throw error;
            if (!File.Exists(output) || new FileInfo(output).Length == 0) throw new IOException(L.WordFailed);
            return FileTools.WriteCopy(source, "", Path.GetExtension(output), dest => File.Copy(output, dest));
        }
        finally
        {
            instance?.Dispose();
            try { scratch.Delete(true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    static void RunWord(Type type, string input, string output, string target, Action<Process> started)
    {
        var existing = new HashSet<int>();
        foreach (var process in Process.GetProcessesByName("WINWORD"))
            using (process) existing.Add(process.Id);
        dynamic word = Activator.CreateInstance(type) ?? throw new InvalidOperationException(L.WordMissing);
        dynamic? doc = null;
        bool owned = false;
        try
        {
            if (word.Visible || word.Documents.Count != 0) throw new InvalidOperationException(L.WordBusy);
            doc = word.Documents.Add();
            GetWindowThreadProcessId((IntPtr)(int)doc.ActiveWindow.Hwnd, out int pid);
            if (pid == 0 || existing.Contains(pid)) throw new InvalidOperationException(L.WordBusy);
            owned = true;
            started(Process.GetProcessById(pid));
            word.AutomationSecurity = 3; // msoAutomationSecurityForceDisable
            word.DisplayAlerts = 0;
            doc.Close(0);
            Marshal.FinalReleaseComObject(doc);
            doc = null;
            doc = word.Documents.Open(input, ConfirmConversions: false, ReadOnly: true,
                AddToRecentFiles: false, Visible: false, NoEncodingDialog: true,
                PasswordDocument: Guid.NewGuid().ToString("N")[..12]);
            switch (target)
            {
                case "PDF": doc.ExportAsFixedFormat(output, 17, false); break;
                case "DOCX": doc.SaveAs2(output, 12, AddToRecentFiles: false); break;
                case "RTF": doc.SaveAs2(output, 6, AddToRecentFiles: false); break;
                case "TXT": doc.SaveAs2(output, 7, AddToRecentFiles: false, Encoding: 65001); break;
                default: throw new ArgumentException(nameof(target));
            }
        }
        finally
        {
            if (doc != null)
            {
                try { doc.Close(0); } catch (COMException) { }
                Marshal.FinalReleaseComObject(doc);
            }
            if (owned)
            {
                try { word.Quit(0); } catch (COMException) { }
            }
            Marshal.FinalReleaseComObject(word);
        }
    }

    // Word's separate PDFREFLOW process ignores DisplayAlerts. Match only its
    // informational reflow notice owned by our Word window. Leave preferences alone.
    static void ConfirmPdfNotice(int wordId)
    {
        EnumWindows((dialog, _) =>
        {
            var owner = GetWindow(dialog, 4);
            if (owner == IntPtr.Zero || !IsWindowVisible(dialog)) return true;
            GetWindowThreadProcessId(owner, out int ownerId);
            if (ownerId != wordId || GetDlgItem(dialog, 4096) == IntPtr.Zero) return true;
            var text = new StringBuilder(1024);
            if (GetDlgItemText(dialog, 4001, text, text.Capacity) == 0 ||
                !text.ToString().Contains("PDF", StringComparison.OrdinalIgnoreCase)) return true;
            GetWindowThreadProcessId(dialog, out int pid);
            try
            {
                using var process = Process.GetProcessById(pid);
                if (process.ProcessName.Equals("PDFREFLOW", StringComparison.OrdinalIgnoreCase))
                    PostMessage(GetDlgItem(dialog, 1), 0xF5, IntPtr.Zero, IntPtr.Zero);
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return true;
        }, IntPtr.Zero);
    }

    delegate bool VisitWindow(IntPtr window, IntPtr state);
    [DllImport("user32.dll")] static extern bool EnumWindows(VisitWindow visit, IntPtr state);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr hwnd, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetDlgItemText(IntPtr hwnd, int id, StringBuilder text, int length);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wparam, IntPtr lparam);
}
