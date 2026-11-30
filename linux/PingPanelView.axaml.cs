using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace PingMonitor;

/// <summary>Ett kort: rubrik, statusruta, fem senaste svar, adressfält och start/stopp.</summary>
public partial class PingPanelView : UserControl
{
    private enum State { Idle, Ok, Fail }

    private readonly DispatcherTimer _blinkTimer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly Queue<(string Time, string Value, bool Ok)> _lastReplies = new();
    private IReadOnlyList<string> _history = Array.Empty<string>();
    private State _state = State.Idle;
    private int _blinkTicks;
    private bool _busy;
    private string? _host;
    private string _resolvedIp = "";
    private Task _resolveTask = Task.CompletedTask;
    private int _generation; // ökas vid start/stopp så att gamla svar ignoreras

    public event EventHandler<string>? AddressStarted;
    public event EventHandler<string>? AddressRemoved;
    public event EventHandler? HistoryCleared;
    public event EventHandler<PingResult>? PingCompleted;

    public bool IsRunning => _host != null;
    public string AddressText { get => AddressBox.Text ?? ""; set => AddressBox.Text = value; }

    public PingPanelView() : this(1) { }

    public PingPanelView(int number)
    {
        InitializeComponent();
        TitleText.Text = $"Host {number}";
        AutomationProperties.SetName(AddressBox, $"Host {number} name or IP address");
        AutomationProperties.SetName(StatusBox, "Status: Idle");

        StartStopButton.Click += (_, _) => { if (IsRunning) Stop(); else Start(); };
        DropDownButton.Click += (_, _) =>
        {
            AddressBox.Focus();
            AddressBox.IsDropDownOpen = !AddressBox.IsDropDownOpen;
        };

        // Enter startar; Delete i den öppna listan tar bort markerad adress
        AddressBox.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Delete && AddressBox.IsDropDownOpen && AddressBox.SelectedItem is string selected)
            {
                e.Handled = true;
                RemoveFromHistory(selected);
            }
            else if (e.Key == Key.Enter && !IsRunning && !AddressBox.IsDropDownOpen)
            {
                e.Handled = true;
                Start();
            }
        }, RoutingStrategies.Tunnel);

        // Högerklicksmeny i adressfältet: klipp/kopiera/klistra + hantera listan
        AddressBox.TemplateApplied += (_, e) =>
        {
            if (e.NameScope.Find<TextBox>("PART_TextBox") is { } tb) tb.ContextFlyout = BuildMenu(tb);
        };

        _blinkTimer.Tick += BlinkTick;
        ActualThemeVariantChanged += (_, _) => RefreshColors();
        ApplyState(State.Idle, "Idle");
        RenderHistory();
    }

    private MenuFlyout BuildMenu(TextBox tb)
    {
        var cut = new MenuItem { Header = "Cut" };
        var copy = new MenuItem { Header = "Copy" };
        var paste = new MenuItem { Header = "Paste" };
        var remove = new MenuItem { Header = "Remove from list" };
        var clear = new MenuItem { Header = "Clear list…" };
        cut.Click += (_, _) => tb.Cut();
        copy.Click += (_, _) => tb.Copy();
        paste.Click += (_, _) => tb.Paste();
        remove.Click += (_, _) => RemoveFromHistory(AddressText.Trim());
        clear.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this) is not Window owner) return;
            bool yes = await Dialog.ConfirmAsync(owner, "Clear list",
                $"Remove all {_history.Count} saved addresses from the list?\n\nThis can't be undone.",
                "Clear list", "Cancel");
            if (yes) HistoryCleared?.Invoke(this, EventArgs.Empty);
        };
        var menu = new MenuFlyout { Items = { cut, copy, paste, new Separator(), remove, clear } };
        menu.Opening += (_, _) =>
        {
            string text = AddressText.Trim();
            bool inList = _history.Any(a => string.Equals(a, text, StringComparison.OrdinalIgnoreCase));
            remove.Header = inList ? $"Remove \"{text}\" from list" : "Remove from list";
            remove.IsEnabled = inList;
            clear.IsEnabled = _history.Count > 0;
            cut.IsEnabled = copy.IsEnabled = !string.IsNullOrEmpty(tb.SelectedText);
        };
        return menu;
    }

    private void RemoveFromHistory(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return;
        bool wasShown = string.Equals(AddressText.Trim(), address, StringComparison.OrdinalIgnoreCase);
        AddressRemoved?.Invoke(this, address!);
        if (wasShown && !IsRunning) AddressText = "";
    }

    public void SetHistory(IReadOnlyList<string> items)
    {
        _history = items.ToList();
        var text = AddressBox.Text;
        AddressBox.ItemsSource = _history;
        AddressBox.Text = text;
    }

    public void Start()
    {
        var host = AddressText.Trim();
        if (host.Length == 0)
        {
            AddressBox.Focus();
            return;
        }

        _generation++;
        _host = host;
        _busy = false;
        _lastReplies.Clear();
        bool isIp = IPAddress.TryParse(host, out _);
        _resolvedIp = isIp ? host : "";
        RenderHistory();

        TitleText.Text = ShortName(host);
        TitleText.Classes.Remove("tertiary");
        ToolTip.SetTip(TitleText, host);
        SubtitleText.Text = isIp ? "IP address" : "Resolving name…";
        ApplyState(State.Idle, "Waiting…");
        DetailText.Text = "Waiting for the first reply";

        AddressBox.IsDropDownOpen = false;
        AddressBox.IsEnabled = false;
        DropDownButton.IsVisible = false;
        SetButton(running: true);

        AddressStarted?.Invoke(this, host);
        _resolveTask = ResolveAsync(host, _generation);
        _ = PingOnceAsync(); // första pingen direkt, sedan enligt intervallet
    }

    public void Stop()
    {
        _generation++;
        _host = null;
        _busy = false;
        _blinkTimer.Stop();
        ApplyState(State.Idle, "Stopped");
        DetailText.Text = "Press Start to continue";
        AddressBox.IsEnabled = true;
        DropDownButton.IsVisible = true;
        SetButton(running: false);
    }

    private void SetButton(bool running)
    {
        StartStopText.Text = running ? "Stop" : "Start";
        StartStopIcon.Data = (Geometry)Resource(running ? "IconStop" : "IconPlay")!;
        if (running) StartStopButton.Classes.Remove("accent");
        else if (!StartStopButton.Classes.Contains("accent")) StartStopButton.Classes.Add("accent");
    }

    private async Task ResolveAsync(string host, int generation)
    {
        if (IPAddress.TryParse(host, out _)) return;
        string text;
        try
        {
            var addresses = await Dns.GetHostAddressesAsync(host);
            var ip = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
                     ?? addresses.FirstOrDefault();
            text = ip?.ToString() ?? "No address found";
            if (ip != null && generation == _generation) _resolvedIp = ip.ToString();
        }
        catch
        {
            text = "Name could not be resolved";
        }
        if (generation == _generation) SubtitleText.Text = text;
    }

    /// <summary>Anropas av huvudfönstrets timer.</summary>
    public async Task PingOnceAsync()
    {
        if (_host == null || _busy) return;
        _busy = true;
        int generation = _generation;
        string host = _host;

        bool ok;
        string summary, historyText;
        string? replyIp = null;
        long roundtrip = 0;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, 2000);
            ok = reply.Status == IPStatus.Success;
            if (ok)
            {
                string ms = reply.RoundtripTime < 1 ? "<1 ms" : $"{reply.RoundtripTime} ms";
                summary = $"Reply time {ms}";
                historyText = ms;
                replyIp = reply.Address?.ToString();
                roundtrip = reply.RoundtripTime;
            }
            else
            {
                historyText = DescribeStatus(reply.Status);
                summary = historyText;
            }
        }
        catch (PingException ex) when (ex.InnerException is SocketException)
        {
            ok = false;
            historyText = "unknown host";
            summary = "Name could not be resolved";
        }
        catch (Exception ex)
        {
            ok = false;
            historyText = "error";
            summary = (ex.InnerException ?? ex).Message;
        }

        // IP-adress till loggen även om pingen blev klar före namnuppslaget
        if (replyIp == null && _resolvedIp.Length == 0)
            await Task.WhenAny(_resolveTask, Task.Delay(3000));

        if (generation != _generation) return; // stoppad/omstartad under tiden
        _busy = false;

        if (replyIp != null && !IPAddress.TryParse(host, out _)) SubtitleText.Text = replyIp;
        if (replyIp != null) _resolvedIp = replyIp;

        ApplyState(ok ? State.Ok : State.Fail, ok ? "OK" : "NO REPLY", blink: true);
        DetailText.Text = summary;

        var now = DateTime.Now;
        _lastReplies.Enqueue(($"{now:HH:mm:ss}", historyText, ok));
        while (_lastReplies.Count > 5) _lastReplies.Dequeue();
        PingCompleted?.Invoke(this, new PingResult(now, host, _resolvedIp, ok ? "OK" : historyText, ok ? roundtrip : null));
        RenderHistory();
    }

    private static string DescribeStatus(IPStatus status) => status switch
    {
        IPStatus.TimedOut => "timeout",
        IPStatus.DestinationHostUnreachable => "unreachable",
        IPStatus.DestinationNetworkUnreachable => "net unreachable",
        IPStatus.DestinationUnreachable => "unreachable",
        IPStatus.TtlExpired => "TTL expired",
        IPStatus.BadDestination => "bad address",
        _ => status.ToString(),
    };

    private void RenderHistory()
    {
        HistoryRows.Children.Clear();
        EmptyText.IsVisible = _lastReplies.Count == 0;
        foreach (var (time, value, ok) in _lastReplies.Reverse()) // nyaste överst
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Height = 24 };
            row.Children.Add(new TextBlock
            {
                Text = time, VerticalAlignment = VerticalAlignment.Center,
                Foreground = (IBrush?)Resource("TextSecondaryBrush"),
            });
            var v = new TextBlock
            {
                Text = value, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(12, 0, 0, 0),
                Foreground = (IBrush?)Resource(ok ? "TextPrimaryBrush" : "CriticalTextBrush"),
            };
            Grid.SetColumn(v, 1);
            row.Children.Add(v);
            HistoryRows.Children.Add(row);
        }
    }

    private void ApplyState(State state, string text, bool blink = false)
    {
        bool shouldBlink = blink && state != _state && _state != State.Idle; // blinka vid byte OK <-> NO REPLY
        _state = state;
        StatusBox.Classes.Set("ok", state == State.Ok);
        StatusBox.Classes.Set("fail", state == State.Fail);
        StatusIcon.IsVisible = state != State.Idle;
        if (state != State.Idle) StatusIcon.Data = (Geometry)Resource(state == State.Ok ? "IconCheck" : "IconCross")!;
        StatusText.Text = text;
        StatusText.FontSize = state == State.Idle ? 22 : 40; // vilande kort är dämpade
        AutomationProperties.SetName(StatusBox, "Status: " + text);

        if (shouldBlink)
        {
            _blinkTicks = 0;
            _blinkTimer.Start();
        }
        else if (!_blinkTimer.IsEnabled)
        {
            SetBlink(false);
        }
    }

    private void BlinkTick(object? sender, EventArgs e)
    {
        // 3 blinkningar = 6 växlingar: rutan blir ljus med färgad text och tillbaka
        _blinkTicks++;
        SetBlink(_blinkTicks % 2 == 1);
        if (_blinkTicks >= 6)
        {
            _blinkTimer.Stop();
            SetBlink(false);
        }
    }

    private void SetBlink(bool on)
    {
        StatusBox.Classes.Set("blink", on);
        IBrush? fg = _state switch
        {
            State.Idle => (IBrush?)Resource("TextOnNeutralBrush"),
            _ when on => (IBrush?)Resource(_state == State.Ok ? "SuccessFillBrush" : "CriticalFillBrush"),
            _ => (IBrush?)Resource("TextOnStatusBrush"),
        };
        StatusText.Foreground = fg;
        StatusIcon.Foreground = fg;
    }

    /// <summary>"server01.domain.com" → "server01". IP-adresser visas som de är.</summary>
    private static string ShortName(string host)
    {
        if (IPAddress.TryParse(host, out _)) return host;
        int dot = host.IndexOf('.');
        return dot > 0 ? host.Substring(0, dot) : host;
    }

    private object? Resource(string key)
    {
        var variant = ActualThemeVariant ?? Application.Current?.ActualThemeVariant;
        if (this.TryFindResource(key, variant, out var value)) return value;
        return Application.Current != null && Application.Current.TryFindResource(key, Application.Current.ActualThemeVariant, out value)
            ? value : null;
    }

    // Färger slås upp i temat; gör om det när kortet visas och när ljust/mörkt läge byts
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        RefreshColors();
    }

    private void RefreshColors()
    {
        if (!_blinkTimer.IsEnabled) SetBlink(false);
        RenderHistory();
    }
}
