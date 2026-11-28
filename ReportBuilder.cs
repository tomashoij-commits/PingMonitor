using System.Diagnostics;
using System.Text;

namespace PingMonitor;

/// <summary>
/// Skapar en fristående HTML-rapport (diagram + statistik) av en dags loggfil och öppnar den
/// i webbläsaren. Sidan innehåller loggen inbäddad och behöver ingen internetanslutning.
/// </summary>
internal static class ReportBuilder
{
    /// <summary>Skapar rapporten för angiven dag och öppnar den. Returnerar sökvägen.</summary>
    public static string CreateAndOpen(DateTime day)
    {
        // Skriv först ut rader som väntar (om loggfilen var låst)
        try { PingLog.Flush(); } catch { /* rapporten visar det som finns i filen */ }

        string logPath = PingLog.FileFor(day);
        string csv = File.Exists(logPath) ? ReadShared(logPath) : "";

        string template = LoadTemplate();
        string html = template
            .Replace("__LOG_BASE64__", Convert.ToBase64String(Encoding.UTF8.GetBytes(csv)))
            .Replace("__LOG_NAME__", csv.Length > 0 ? SafeName(Path.GetFileName(logPath)) : "");

        string fileName = $"ping-report-{day:yyyy-MM-dd}.html";
        string outPath = Path.Combine(PingLog.Folder, fileName);
        try
        {
            File.WriteAllText(outPath, html, new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            // Appens mapp går inte att skriva i: lägg rapporten i Temp i stället
            outPath = Path.Combine(Path.GetTempPath(), fileName);
            File.WriteAllText(outPath, html, new UTF8Encoding(false));
        }

        Process.Start(new ProcessStartInfo(outPath) { UseShellExecute = true });
        return outPath;
    }

    /// <summary>Läser loggen även om PingMonitor eller Excel har den öppen.</summary>
    private static string ReadShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static string LoadTemplate()
    {
        using var stream = typeof(ReportBuilder).Assembly.GetManifestResourceStream("PingMonitor.report.html")
                           ?? throw new InvalidOperationException("Report template is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>Filnamnet hamnar i sidans källkod; tillåt bara ofarliga tecken.</summary>
    private static string SafeName(string name) =>
        new string(name.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.').ToArray());
}
