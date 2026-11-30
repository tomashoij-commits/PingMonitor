using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace PingMonitor;

/// <summary>Sparas som JSON i %AppData%\PingMonitor\settings.json.</summary>
[DataContract]
public sealed class Settings
{
    public const int MaxHistory = 20;

    [DataMember] public int IntervalSeconds { get; set; } = 3;
    [DataMember] public List<string> History { get; set; } = new();
    [DataMember] public bool LogToFile { get; set; }
    [DataMember] public string[] LastAddresses { get; set; } = new string[3];

    private static readonly DataContractJsonSerializer Serializer = new(typeof(Settings));

    private static string FilePath => Path.Combine(ConfigFolder(), "PingMonitor", "settings.json");

    /// <summary>
    /// %AppData% i Windows, ~/.config i Linux. Mappen skapas om den saknas (annars ger .NET
    /// en tom sökväg i Linux, och inställningarna skulle hamna fel).
    /// </summary>
    private static string ConfigFolder()
    {
        string dir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData,
            Environment.SpecialFolderOption.Create);
        if (string.IsNullOrEmpty(dir))
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        return dir;
    }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                Settings? s;
                using (var stream = File.OpenRead(FilePath))
                    s = (Settings?)Serializer.ReadObject(stream);
                if (s != null)
                {
                    if (s.IntervalSeconds != 3 && s.IntervalSeconds != 5) s.IntervalSeconds = 3;
                    if (s.LastAddresses is not { Length: 3 }) s.LastAddresses = new string[3];
                    s.History ??= new();
                    // Tål en handredigerad fil: inga tomma/för långa poster, högst MaxHistory
                    s.History = s.History
                        .Where(a => !string.IsNullOrWhiteSpace(a) && a.Length <= 255)
                        .Take(MaxHistory).ToList();
                    for (int i = 0; i < 3; i++)
                        if (s.LastAddresses[i] is { Length: > 255 }) s.LastAddresses[i] = "";
                    return s;
                }
            }
        }
        catch { /* trasig fil – börja om med standardvärden */ }
        return new Settings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            using var stream = new MemoryStream();
            using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, Encoding.UTF8, ownsStream: false, indent: true))
                Serializer.WriteObject(writer, this);
            // Skriv först till en temporär fil och byt sedan ut den gamla,
            // så att ett avbrott mitt i sparningen aldrig lämnar en trasig fil.
            string tmp = FilePath + ".tmp";
            File.WriteAllBytes(tmp, stream.ToArray());
            if (!File.Exists(FilePath)) File.Move(tmp, FilePath);
            else
            {
                try { File.Replace(tmp, FilePath, null); }
                catch (IOException)
                {
                    // Vissa enheter (t.ex. nätverksdiskar) stöder inte Replace
                    File.Copy(tmp, FilePath, overwrite: true);
                    File.Delete(tmp);
                }
            }
        }
        catch { /* inte kritiskt */ }
    }

    /// <summary>Lägger adressen överst i historiken (utan dubbletter).</summary>
    public void AddToHistory(string address)
    {
        History.RemoveAll(a => string.Equals(a, address, StringComparison.OrdinalIgnoreCase));
        History.Insert(0, address);
        if (History.Count > MaxHistory) History.RemoveRange(MaxHistory, History.Count - MaxHistory);
    }
}
