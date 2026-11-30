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
///
/// Om filen är låst av ett annat program (t.ex. öppen i Excel) sparas raderna i minnet
/// och skrivs så fort filen är ledig igen.
/// </summary>
public static class PingLog
{
    private const string Header = "Date;Time;Host;IP;Status;ms";
    private const int MaxPending = 50_000; // ca 2 MB; därefter släpps de äldsta raderna
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
    private static readonly byte[] Utf8Bom = { 0xEF, 0xBB, 0xBF };

    // Rader som väntar på att skrivas: (filnamn, rad)
    private static readonly Queue<(string Path, string Line)> Pending = new();

    /// <summary>Mappen där loggfilerna sparas: samma mapp som programfilen.</summary>
    public static string Folder { get; set; } =
        AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

    public static string FileFor(DateTime time) => Path.Combine(Folder, $"ping-{time:yyyy-MM-dd}.csv");

    /// <summary>Antal rader som ännu inte kunnat skrivas (filen var låst).</summary>
    public static int PendingCount => Pending.Count;

    /// <summary>Lägger till en rad och försöker skriva allt som väntar.</summary>
    /// <returns>true om allt skrevs, false om filen är låst och raderna väntar i minnet.</returns>
    /// <exception cref="Exception">Om filen inte går att skriva av annat skäl än att den är låst.</exception>
    public static bool Write(PingResult r)
    {
        string line = string.Join(";",
            r.Time.ToString("yyyy-MM-dd"),
            r.Time.ToString("HH:mm:ss"),
            Clean(r.Host),
            Clean(r.Ip),
            Clean(r.Status),
            r.Ms?.ToString() ?? "");

        Pending.Enqueue((FileFor(r.Time), line));
        while (Pending.Count > MaxPending) Pending.Dequeue();
        return Flush();
    }

    /// <summary>Skriver väntande rader. false om filen fortfarande är låst.</summary>
    public static bool Flush()
    {
        while (Pending.Count > 0)
        {
            string path = Pending.Peek().Path;
            var sb = new StringBuilder();
            int count = 0;
            foreach (var (p, l) in Pending)
            {
                if (!string.Equals(p, path, StringComparison.OrdinalIgnoreCase)) break; // ny dag = ny fil
                sb.Append(l).Append("\r\n");
                count++;
            }

            try
            {
                using var fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
                if (fs.Length == 0)
                {
                    // Ny fil: BOM så att Excel läser den som UTF-8, plus rubrikrad
                    fs.Write(Utf8Bom, 0, Utf8Bom.Length);
                    sb.Insert(0, Header + "\r\n");
                }
                var bytes = Utf8NoBom.GetBytes(sb.ToString());
                fs.Write(bytes, 0, bytes.Length);
            }
            catch (IOException ex) when (IsLocked(ex))
            {
                return false; // försök igen vid nästa ping
            }

            for (int i = 0; i < count; i++) Pending.Dequeue();
        }
        return true;
    }

    /// <summary>Glömmer väntande rader (när loggningen stängs av).</summary>
    public static void Discard() => Pending.Clear();

    private static bool IsLocked(IOException ex)
    {
        int code = ex.HResult & 0xFFFF;
        return code == 32 /* ERROR_SHARING_VIOLATION */ || code == 33 /* ERROR_LOCK_VIOLATION */;
    }

    /// <summary>
    /// Tar bort tecken som förstör CSV-formatet, och skyddar mot att Excel tolkar
    /// ett fält som formel (fält som börjar med = + - @ får en apostrof först).
    /// </summary>
    private static string Clean(string s)
    {
        s = s.Replace(";", ",").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        return s.Length > 0 && "=+-@".IndexOf(s[0]) >= 0 ? "'" + s : s;
    }
}
