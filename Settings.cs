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

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PingMonitor", "settings.json");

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
            File.WriteAllBytes(FilePath, stream.ToArray());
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
