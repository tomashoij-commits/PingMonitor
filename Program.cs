using System.Runtime.InteropServices;

namespace PingMonitor;

internal static class Program
{
    [DllImport("user32.dll")]
    private static extern bool SetProcessDPIAware();

    [STAThread]
    private static void Main()
    {
        // Skarp text på skärmar med förstoring (125 %, 150 % …)
        try { if (Environment.OSVersion.Version.Major >= 6) SetProcessDPIAware(); } catch { }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
