using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows;

namespace ClassroomScoreboard;

public partial class App : Application
{
    private Mutex? instance;
    private EventWaitHandle? wake;
    private Mutex? writer;
    private CancellationTokenSource? stop;
    private Task? listener;
    private bool ownsInstance;
    private bool ownsWriter;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClassroomScoreboard");
        if (e.Args is ["--data-directory", var testDirectory])
            directory = Path.GetFullPath(testDirectory);
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(directory.ToUpperInvariant())))[..24];
        var prefix = $"ClassroomScoreboard-{key}";
        wake = new(false, EventResetMode.AutoReset, $@"Local\{prefix}-wake");
        instance = new(false, $@"Local\{prefix}");
        ownsInstance = TryOwn(instance);
        if (!ownsInstance)
        {
            wake.Set();
            Shutdown();
            return;
        }

        writer = new(false, $@"Global\{prefix}-writer");
        ownsWriter = TryOwn(writer);
        if (!ownsWriter)
        {
            MessageBox.Show("此資料目錄已由另一個 Windows 工作階段中的記分板使用。", "課堂分組記分板");
            Shutdown();
            return;
        }

        var window = new MainWindow(directory);
        MainWindow = window;
        window.Show();

        stop = new();
        var handles = new WaitHandle[] { wake, stop.Token.WaitHandle };
        listener = Task.Run(() =>
        {
            while (WaitHandle.WaitAny(handles) == 0)
                Dispatcher.BeginInvoke(window.Reveal);
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        stop?.Cancel();
        listener?.GetAwaiter().GetResult();
        stop?.Dispose();
        wake?.Dispose();
        if (ownsWriter)
            writer!.ReleaseMutex();
        if (ownsInstance)
            instance!.ReleaseMutex();
        writer?.Dispose();
        instance?.Dispose();
        base.OnExit(e);
    }

    private static bool TryOwn(Mutex mutex)
    {
        try { return mutex.WaitOne(0); }
        catch (AbandonedMutexException) { return true; }
    }
}
