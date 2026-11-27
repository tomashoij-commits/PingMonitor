using System.Text;

namespace PingMonitor;

/// <summary>Ett pingresultat som ska loggas.</summary>
public sealed class PingResult
{
    public PingResult(DateTime time, string host, string ip, string status, long? ms)
    {
        Time = time; Host = host; Ip = ip; Status = status; Ms = ms;
    }

    public DateTime Time { get; }
    public string Host { get; }
    public string Ip { get; }
    public string Status { get; }
    public long? Ms { get; }
}

/// <summary>
/// Skriver en rad per ping till en CSV-fil per dag i samma mapp som appen:
/// ping-ÅÅÅÅ-MM-DD.csv. Semikolon som avgränsare så att svenskt Excel delar upp kolumnerna.
/// </summary>
public static class PingLog
{
    private const string Header = "Date;Time;Host;IP;Status;ms";
    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    public static string Folder => Path.GetDirectoryName(Application.ExecutablePath)!;

    public static string FileFor(DateTime time) => Path.Combine(Folder, $"ping-{time:yyyy-MM-dd}.csv");

    /// <summary>Skriver en rad. Kastar undantag om filen inte kan skrivas.</summary>
    public static void Write(PingResult r)
    {
        string path = FileFor(r.Time);
        string line = string.Join(";",
            r.Time.ToString("yyyy-MM-dd"),
            r.Time.ToString("HH:mm:ss"),
            Clean(r.Host),
            Clean(r.Ip),
            Clean(r.Status),
            r.Ms?.ToString() ?? "") + "\r\n";

        // Ny fil: med BOM så att Excel läser den som UTF-8, plus rubrikrad
        if (!File.Exists(path))
            File.WriteAllText(path, Header + "\r\n", Utf8Bom);
        File.AppendAllText(path, line, Utf8NoBom);
    }

    private static string Clean(string s) => s.Replace(";", ",").Replace("\r", " ").Replace("\n", " ");
}
