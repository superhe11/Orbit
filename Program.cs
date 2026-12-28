using System.Threading;
using System.IO.Pipes;
using System.Diagnostics;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Orbit;

internal static class Program
{
    static Forms.NotifyIcon tray = null!;
    static bool busy, dark, armed = true;
    static RingWindow? ring;
    static G.Point start;
    static bool wasDown;
    static Window? notice;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "Orbit";
    const string StartupArg = "--autostart";
    static string StartupCommand => $"\"{Environment.ProcessPath}\" {StartupArg}";
    static readonly string PipeName = $"Orbit.File.{Process.GetCurrentProcess().SessionId}";

    static async Task ListenForFiles()
    {
        while (true)
        {
            try
            {
                using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync();
                using var timeout = new CancellationTokenSource(2500);
                using var reader = new StreamReader(server);
                string? path = await reader.ReadLineAsync(timeout.Token);
                if (!busy && ring == null && path != null && Path.IsPathFullyQualified(path) && File.Exists(path))
                    Open(path, false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(500);
            }
        }
    }

    static bool SendFile(string path)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            client.Connect(2000);
            using var writer = new StreamWriter(client);
            writer.WriteLine(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or UnauthorizedAccessException) { return false; }
    }

    static void UpdateStartup(Forms.ToolStripMenuItem item, bool toggle)
    {
        try
        {
            using var key = toggle ? Registry.CurrentUser.CreateSubKey(RunKey) : Registry.CurrentUser.OpenSubKey(RunKey);
            var entry = key?.GetValue(RunName);
            bool ours = string.Equals(entry as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
            item.Enabled = entry == null || ours;
            item.Checked = ours;
            if (!toggle || !item.Enabled) return;
            if (ours) key!.DeleteValue(RunName, false);
            else key!.SetValue(RunName, StartupCommand, RegistryValueKind.String);
            item.Checked = !ours;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            item.Enabled = false;
            if (toggle) Toast(L.StartupFailed, e.Message);
        }
    }
    static readonly string setting = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OrbitImageRing", "glass");
    [STAThread]
    public static int Main(string[] args)
    {
        int exitCode = Run(args);
        // Release WinRT resources while the main COM apartment is still active.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        return exitCode;
    }

    static int Run(string[] args)
    {
        if (args is ["--unregister-startup"])
        {
            // An uninstall must not remove a different copy's startup entry.
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (string.Equals(key?.GetValue(RunName) as string, StartupCommand, StringComparison.OrdinalIgnoreCase))
                key!.DeleteValue(RunName, false);
            return 0;
        }
        if (args.Length is 2 or 3 && args[0] == "--check") return Checks.Run(args[1], args.ElementAtOrDefault(2));
        if (args is ["--check-word", var dir]) return FileChecks.Word(dir);
        string? input = args.FirstOrDefault(File.Exists);
        if (input != null) input = Path.GetFullPath(input);
        using var wake = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Orbit.ImageRing.Show", out bool first);
        if (!first)
        {
            if (input != null && SendFile(input)) return 0;
            if (!args.Contains(StartupArg) && !args.Contains("--tray")) wake.Set();
            return 0;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        dark = !File.Exists(setting);
        using var menu = new Forms.ContextMenuStrip();
        L.Load(L.Preference);
        using var icon = TrayIcon();
        using var notify = new Forms.NotifyIcon { Icon = icon, ContextMenuStrip = menu };
        ConfigureTray(menu, notify, L.Preference);
        tray = notify;
        tray.Visible = true;
        tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Later(Pick); };
        var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        poll.Tick += (_, _) =>
        {
            if (wake.WaitOne(0)) { Pick(); return; }
            if (busy || ring != null) return;
            bool down = Native.Down(1);
            if (!down) { armed = true; wasDown = false; return; }
            if (!armed) return;
            var p = Forms.Cursor.Position;
            if (!wasDown) { start = p; wasDown = true; }
            if (Native.Down(0xA4) && (Math.Abs(p.X - start.X) > 5 || Math.Abs(p.Y - start.Y) > 5))
            {
                armed = false; Open(null, true);
            }
        };
        poll.Start();
        app.Startup += (_, _) => Later(() =>
        {
            _ = ListenForFiles();
            if (input != null) Open(input, false);
            else if (args.Contains("--choose")) Pick();
        });
        app.Exit += (_, _) => notify.Visible = false;
        return app.Run();
    }
    internal static void ConfigureTray(Forms.ContextMenuStrip menu, Forms.NotifyIcon notify, string preference)
    {
        var choose = menu.Items.Add(L.Choose, null, (_, _) => Later(Pick));
        var mode = new Forms.ToolStripMenuItem(L.Glass) { Checked = !dark, CheckOnClick = true };
        mode.CheckedChanged += (_, _) =>
        {
            dark = !mode.Checked;
            try { if (!dark) { Directory.CreateDirectory(Path.GetDirectoryName(setting)!); File.WriteAllText(setting, ""); } else File.Delete(setting); } catch (IOException) { }
        };
        menu.Items.Add(mode);
        var startup = new Forms.ToolStripMenuItem(L.Startup);
        startup.Click += (_, _) => UpdateStartup(startup, true);
        menu.Opening += (_, _) => UpdateStartup(startup, false);
        menu.Items.Add(startup);
        var language = new Forms.ToolStripMenuItem(L.Language);
        var english = new Forms.ToolStripMenuItem("English");
        var russian = new Forms.ToolStripMenuItem("Русский");
        language.DropDownItems.Add(english);
        language.DropDownItems.Add(russian);
        menu.Items.Add(language);
        var help = menu.Items.Add(L.Help, null, (_, _) => Later(() => Toast(L.Gesture, L.Drop)));
        menu.Items.Add(new Forms.ToolStripSeparator());
        var exit = menu.Items.Add(L.Exit, null, (_, _) => Application.Current.Shutdown());
        menu.Opening += (_, _) =>
        {
            exit.Enabled = !busy;
            language.Enabled = !busy && ring == null;
        };
        void Refresh()
        {
            choose.Text = L.Choose;
            mode.Text = L.Glass;
            startup.Text = L.Startup;
            language.Text = L.Language;
            english.Checked = !L.Russian;
            russian.Checked = L.Russian;
            help.Text = L.Help;
            exit.Text = L.Exit;
            notify.Text = "Orbit  ·  " + L.Gesture;
        }
        void SelectLanguage(bool ru)
        {
            if (ru == L.Russian) return;
            try
            {
                L.Save(ru, preference);
                notice?.Close();
                Refresh();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Toast(L.LanguageFailed, e.Message);
            }
        }
        english.Click += (_, _) => SelectLanguage(false);
        russian.Click += (_, _) => SelectLanguage(true);
        Refresh();
    }
    static void Later(Action fn) => Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, fn);
    static G.Icon TrayIcon() =>
        G.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? (G.Icon)G.SystemIcons.Application.Clone();
    static string? Choose()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Title = L.ChooseTitle, DereferenceLinks = false, Filter = $"{L.AllFiles}|*.*|{L.Documents}|{FileTools.Documents}|{L.ImageFilter}|{Images.Pattern}", Multiselect = false };
        return picker.ShowDialog() == true ? picker.FileName : null;
    }
    static void Pick()
    {
        if (busy || ring != null) return;
        busy = true;
        try { notice?.Close(); var f = Choose(); if (f != null) Open(f, false); }
        finally { busy = false; }
    }
    static void Open(string? file, bool dragging)
    {
        notice?.Close();
        ring = new RingWindow(file, dark, dragging, (path, index, opt) =>
        {
            ring = null;
            if (index >= 0 && path != null) ProcessFile(path, index, opt);
        });
        ring.Open(Forms.Cursor.Position);
    }
    static void Reveal(string file) => Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"") { UseShellExecute = true });
    internal static (string op, string suffix) ActionFor(int i, int k) => i switch
    {
        0 => ("convert", ""),
        1 => ("compress", "-compressed"),
        2 => ("bg", k == 3 ? "-cutout" : "-bg"),
        3 => ("crop", "-crop"),
        4 => ("pen", "-draw"),
        5 => ("file", "-copy"),
        6 => ("hide", "-redacted"),
        _ => k == 1 ? ("turn", "-90") : k == 2 ? ("flip", "-flip") : ("resize", "-resized")
    };
    static async Task<T> ProcessWithStatus<T>(string message, Func<T> work)
    {
        var task = Task.Run(work);
        if (await Task.WhenAny(task, Task.Delay(450)) == task) return await task;
        Toast(message, "", progress: true);
        var progress = notice;
        try { return await task; }
        finally { if (notice == progress) progress?.Close(); }
    }
    internal static byte[] BackgroundBytes(SKBitmap subject, int k)
    {
        if (k == 3) return Images.Encode(subject, "png");
        using var filled = Images.Render(subject, "bg", default, k == 1 ? SKColors.Black : SKColors.White, new());
        return Images.Encode(filled, "png");
    }
    static async Task HandleFile(string file, FileAction action, int option)
    {
        string output;
        switch (action)
        {
            case FileAction.Sign:
                using (var pdf = await PdfFile.Open(file))
                {
                    var editor = new SignWindow(pdf);
                    if (editor.ShowDialog() != true) return;
                    output = editor.Output!;
                }
                break;
            case FileAction.Convert:
                string target = FileTools.Targets(file)[Math.Max(0, option)];
                output = await ProcessWithStatus(L.Converting(target), () => WordConverter.Convert(file, target));
                break;
            case FileAction.Archive:
                output = await ProcessWithStatus(L.Archiving, () => FileTools.Archive(file));
                break;
            case FileAction.Duplicate:
                output = await ProcessWithStatus(L.Copying, () => FileTools.Duplicate(file));
                break;
            case FileAction.Clipboard:
                Clipboard.SetFileDropList(new System.Collections.Specialized.StringCollection { file });
                Toast(L.FileCopied, ""); return;
            case FileAction.Path:
                Clipboard.SetText(file);
                Toast(L.Copied, ""); return;
            default:
                Reveal(file); return;
        }
        Toast(action == FileAction.Duplicate ? L.CopySaved : L.Saved, "", output);
    }
    static async void ProcessFile(string file, int i, int k)
    {
        busy = true;
        var (op, suffix) = ActionFor(i, k);
        try
        {
            if (!Images.Accept(file))
            {
                await HandleFile(file, FileTools.Actions(file)[i], k);
                return;
            }
            if (op == "file")
            {
                await HandleFile(file, k switch
                {
                    0 => FileAction.Path, 1 => FileAction.Duplicate,
                    3 => FileAction.Archive, _ => FileAction.Folder
                }, k);
                return;
            }
            using var src = await Task.Run(() => Images.Load(file));
            string ext = "png", info = ""; byte[] bytes;
            if (op == "convert" && k >= 0 && k < Wheel.Formats.Length)
            {
                ext = Wheel.Formats[k].ToLowerInvariant(); bytes = await Task.Run(() => Images.Encode(src, ext));
            }
            else if (op == "compress")
            {
                long original = new FileInfo(file).Length;
                ext = "jpg";
                if (k == QuickCompression.Custom)
                {
                    const int quality = 80;
                    var frame = await Task.Run(() => new JpegFrame(Images.Encode(src, "jpg", quality)));
                    var ui = new Editor(src, op, original, quality, frame);
                    bool accepted = ui.ShowDialog() == true;
                    await ui.Pending;
                    if (!accepted) return;
                    bytes = ui.Result();
                }
                else
                {
                    bytes = await ProcessWithStatus(L.Compressing, () => QuickCompression.Encode(src, original, QuickCompression.Reduction(k)));
                }
                info = $"{Images.Size(original)} → {Images.Size(bytes.Length)}";
                if (!Images.Smaller(new FileInfo(file).Length, bytes))
                {
                    Toast(L.NoSavings, L.NoCopy); return;
                }
            }
            else if (op == "bg")
            {
                using var subject = await ProcessWithStatus(L.Removing, () => Cutout.Extract(src, k == 3));
                if (k is 0 or 1 or 3)
                {
                    bytes = await Task.Run(() => BackgroundBytes(subject, k));
                }
                else
                {
                    var ui = new Editor(subject, op);
                    if (ui.ShowDialog() != true) return;
                    bytes = await Task.Run(ui.Result);
                }
            }
            else if (op is "turn" or "flip")
            {
                bytes = await Task.Run(() =>
                {
                    using var bmp = Images.Render(src, op, default, default, new());
                    return Images.Encode(bmp, ext);
                });
            }
            else
            {
                var ui = new Editor(src, op);
                if (ui.ShowDialog() != true) return;
                ext = ui.Ext; bytes = await Task.Run(ui.Result);
            }
            string output = await Task.Run(() => Images.Save(file, suffix, ext, bytes));
            Toast(L.Saved, info, output);
        }
        catch (Exception e) when (e.GetBaseException() is DllNotFoundException && op == "bg")
        {
            Toast(L.ProcessingFailed, L.MissingRuntime);
        }
        catch (Exception e) { Toast(L.ProcessingFailed, e.Message); }
        finally { busy = false; }
    }
    static void Toast(string title, string detail, string? result = null, bool progress = false)
    {
        notice?.Close();
        var area = SystemParameters.WorkArea;
        var box = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent, ShowActivated = false, ShowInTaskbar = false, Topmost = true, Width = 344, SizeToContent = SizeToContent.Height, Left = area.Right - 364, Top = area.Bottom - 140 };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = title, FontSize = 15, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
        if (detail.Length > 0) stack.Children.Add(new TextBlock { Text = detail, FontSize = 13, Foreground = Ink("C5C6C9"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
        if (result != null) stack.Children.Add(new TextBlock { Text = L.Reveal, FontWeight = FontWeights.SemiBold, Foreground = Ink("F3F4F6"), FontSize = 13, Margin = new Thickness(0, 7, 0, 0) });
        box.Content = new Border { Child = stack, Background = Ink("27282B"), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 12), BorderThickness = new Thickness(1), BorderBrush = Ink("20FFFFFF"), Cursor = Cursors.Hand };
        box.MouseLeftButtonUp += (_, _) => { box.Close(); if (result != null) Reveal(result); };
        box.MouseRightButtonUp += (_, _) => box.Close();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += (_, _) => { if (!box.IsMouseOver) box.Close(); };
        box.Closed += (_, _) => { timer.Stop(); if (notice == box) notice = null; };
        notice = box; box.Show(); box.Top = area.Bottom - box.ActualHeight - 20;
        if (!progress) timer.Start();
    }
}
