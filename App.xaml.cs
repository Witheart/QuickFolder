using System.IO;
using System.IO.Pipes;
using System.Windows;
using QuickFolder.Native;

namespace QuickFolder;

public partial class App : Application
{
    private const string MutexName = "Global\\Witheart_QuickFolder_SingleInstance";
    private const string PipeName = "Witheart_QuickFolder_IPC";

    private Mutex? _mutex;
    private CancellationTokenSource? _pipeCts;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        Win32.SetCurrentProcessExplicitAppUserModelID("Witheart.QuickFolder");

        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            NotifyExistingInstance();
            Shutdown();
            return;
        }

        bool startMinimized = e.Args.Any(a =>
            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("-m", StringComparison.OrdinalIgnoreCase));

        _mainWindow = new MainWindow(startMinimized);
        MainWindow = _mainWindow;
        _mainWindow.Show();

        StartPipeServer();
    }

    private static void NotifyExistingInstance()
    {
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(400);
            using var writer = new StreamWriter(client);
            writer.WriteLine("SHOW");
            writer.Flush();
        }
        catch
        {
            // Ignore if existing instance is closing
        }
    }

    private void StartPipeServer()
    {
        _pipeCts = new CancellationTokenSource();
        var token = _pipeCts.Token;

        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await server.WaitForConnectionAsync(token);
                    using var reader = new StreamReader(server);
                    var line = await reader.ReadLineAsync(token);
                    if (line == "SHOW")
                    {
                        Dispatcher.Invoke(() => _mainWindow?.RestoreAndFocus());
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    await Task.Delay(200, token);
                }
            }
        }, token);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _pipeCts?.Cancel();
        _mutex?.ReleaseMutex();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
