using Avalonia;

namespace PingMonitor;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Loggfiler och rapporter hamnar bredvid programfilen (som i Windows-versionen)
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath);
        if (!string.IsNullOrEmpty(exeDir)) PingLog.Folder = exeDir;

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
