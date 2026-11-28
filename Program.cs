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

        // Oväntade fel: kort meddelande i stället för .NET:s långa felruta, och appen fortsätter
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show($"An unexpected error occurred:\n\n{e.Exception.Message}\n\nPingMonitor will keep running.",
                "PingMonitor", MessageBoxButtons.OK, MessageBoxIcon.Error);

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
