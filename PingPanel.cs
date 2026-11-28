using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PingMonitor;

/// <summary>En kolumn: rubrik, statusruta, fem senaste svar, adressfält och start/stopp.</summary>
public sealed class PingPanel : UserControl
{
    private enum State { Idle, Ok, Fail }

    private static readonly Color IdleColor = Color.FromArgb(200, 200, 200);
    private static readonly Color OkColor = Color.FromArgb(46, 160, 67);
    private static readonly Color FailColor = Color.FromArgb(207, 34, 46);
    private static readonly Color BlinkColor = Color.White;

    private readonly Label _title = new();
    private readonly Label _subtitle = new();
    private readonly StatusBox _status = new();
    private readonly Label _detail = new();
    private readonly Label _historyCaption = new();
    private readonly HistoryBox _history = new();
    private readonly ComboBox _address = new();
    private readonly Button _startStop = new();
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _blinkTimer = new() { Interval = 200 };

    private readonly Queue<(string Time, string Value)> _lastReplies = new();
    private State _state = State.Idle;
    private Color _stateColor = IdleColor;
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
    public string AddressText { get => _address.Text; set => _address.Text = value; }

    public PingPanel()
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(8);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
        };
        // Kolumnen följer panelens bredd (annars "minns" den sin största bredd och krymper aldrig)
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // titel
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // ip
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // status
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // detalj
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // "Latest replies"
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // historik
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // adress
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // knapp

        _title.Text = "(not started)";
        _title.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
        _title.AutoEllipsis = true;
        _title.Padding = new Padding(0, 2, 0, 4);
        _title.TextAlign = ContentAlignment.MiddleCenter;
        _title.Dock = DockStyle.Fill;

        _subtitle.Text = " ";
        _subtitle.Font = new Font("Segoe UI", 10f);
        _subtitle.ForeColor = Color.DimGray;
        _subtitle.TextAlign = ContentAlignment.MiddleCenter;
        _subtitle.Dock = DockStyle.Fill;
        _subtitle.AutoEllipsis = true;

        _status.Text = "–";
        _status.ForeColor = Color.White;
        _status.BackColor = IdleColor;
        _status.Dock = DockStyle.Fill;
        _status.MinimumSize = new Size(0, 120);
        _status.Margin = new Padding(0, 6, 0, 0);

        _detail.Text = " ";
        _detail.Font = new Font("Segoe UI", 10f);
        _detail.TextAlign = ContentAlignment.MiddleCenter;
        _detail.Dock = DockStyle.Fill;
        _detail.AutoEllipsis = true;

        _historyCaption.Text = "Latest replies:";
        _historyCaption.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        _historyCaption.Dock = DockStyle.Fill;
        _historyCaption.AutoSize = true;
        _historyCaption.Margin = new Padding(3, 8, 3, 0);

        _history.Dock = DockStyle.Fill;

        _address.Font = new Font("Segoe UI", 11f);
        _address.Dock = DockStyle.Fill;
        _address.DropDownStyle = ComboBoxStyle.DropDown;
        // Autokomplettering slås på först när fältet är skapat, annars kan
        // Windows bygga om fältet medan fönstret skapas (fel 1400).
        _address.HandleCreated += (_, _) => _address.BeginInvoke((MethodInvoker)(() =>
        {
            if (_address.IsDisposed || _address.AutoCompleteMode != AutoCompleteMode.None) return;
            _address.AutoCompleteSource = AutoCompleteSource.ListItems;
            _address.AutoCompleteMode = AutoCompleteMode.Append;
        }));
        _address.Margin = new Padding(3, 12, 3, 3);
        _address.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter && !IsRunning && !_address.DroppedDown)
            {
                e.SuppressKeyPress = true;
                Start();
            }
            // Delete i den öppna listan tar bort markerad adress ur historiken
            else if (e.KeyCode == Keys.Delete && _address.DroppedDown && _address.SelectedIndex >= 0)
            {
                e.Handled = e.SuppressKeyPress = true;
                RemoveFromHistory(_address.Items[_address.SelectedIndex].ToString());
            }
        };

        // Högerklicksmeny i adressfältet
        var menu = new ContextMenuStrip();
        var removeItem = new ToolStripMenuItem("Remove from list");
        var clearItem = new ToolStripMenuItem("Clear list");
        removeItem.Click += (_, _) => RemoveFromHistory(_address.Text.Trim());
        clearItem.Click += (_, _) =>
        {
            var answer = MessageBox.Show(this, "Remove all saved addresses from the list?", "PingMonitor",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer == DialogResult.Yes) HistoryCleared?.Invoke(this, EventArgs.Empty);
        };
        menu.Items.Add(removeItem);
        menu.Items.Add(clearItem);
        menu.Opening += (_, _) =>
        {
            string text = _address.Text.Trim();
            bool inList = _address.Items.Cast<object>().Any(i =>
                string.Equals(i.ToString(), text, StringComparison.OrdinalIgnoreCase));
            removeItem.Text = inList ? $"Remove \"{text}\" from list" : "Remove from list";
            removeItem.Enabled = inList;
            clearItem.Enabled = _address.Items.Count > 0;
        };
        _address.ContextMenuStrip = menu;

        _startStop.Text = "Start";
        _startStop.Font = new Font("Segoe UI", 11f);
        _startStop.Dock = DockStyle.Fill;
        _startStop.Height = 36;
        _startStop.MinimumSize = new Size(0, 34);
        _startStop.Margin = new Padding(3, 10, 3, 3); // luft mellan adressfält och knapp
        _startStop.Click += (_, _) => { if (IsRunning) Stop(); else Start(); };

        layout.Controls.Add(_title, 0, 0);
        layout.Controls.Add(_subtitle, 0, 1);
        layout.Controls.Add(_status, 0, 2);
        layout.Controls.Add(_detail, 0, 3);
        layout.Controls.Add(_historyCaption, 0, 4);
        layout.Controls.Add(_history, 0, 5);
        layout.Controls.Add(_address, 0, 6);
        layout.Controls.Add(_startStop, 0, 7);
        Controls.Add(layout);

        _blinkTimer.Tick += BlinkTick;
    }

    private void RemoveFromHistory(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return;
        bool wasShown = string.Equals(_address.Text.Trim(), address, StringComparison.OrdinalIgnoreCase);
        AddressRemoved?.Invoke(this, address!);
        if (wasShown && !IsRunning) _address.Text = "";
    }

    public void SetHistory(IReadOnlyList<string> items)
    {
        var text = _address.Text;
        _address.BeginUpdate();
        _address.Items.Clear();
        foreach (var item in items) _address.Items.Add(item);
        _address.EndUpdate();
        _address.Text = text;
        _address.SelectionLength = 0;
    }

    public void Start()
    {
        var host = _address.Text.Trim();
        if (host.Length == 0)
        {
            _address.Focus();
            return;
        }

        _generation++;
        _host = host;
        _busy = false;
        _lastReplies.Clear();
        _resolvedIp = IPAddress.TryParse(host, out _) ? host : "";
        RenderHistory();

        _title.Text = ShortName(host);
        _toolTip.SetToolTip(_title, host);
        _subtitle.Text = IPAddress.TryParse(host, out _) ? " " : "resolving name…";
        SetState(State.Idle, "…", blink: false);
        _detail.Text = "Waiting for reply";

        _address.Select(0, 0); // ingen blå markering i det låsta fältet
        _address.Enabled = false;
        _startStop.Text = "Stop";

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
        SetState(State.Idle, "Stopped", blink: false);
        _detail.Text = " ";
        _address.Enabled = true;
        _startStop.Text = "Start";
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
            text = ip?.ToString() ?? "no address found";
            if (ip != null && generation == _generation) _resolvedIp = ip.ToString();
        }
        catch
        {
            text = "name could not be resolved";
        }
        if (generation == _generation && !IsDisposed) _subtitle.Text = text;
    }

    /// <summary>Anropas av huvudfönstrets timer.</summary>
    public async Task PingOnceAsync()
    {
        if (_host == null || _busy) return;
        _busy = true;
        int generation = _generation;
        string host = _host;
        int timeoutMs = 2000;

        bool ok;
        string summary;
        string historyText;
        string? replyIp = null;
        long roundtrip = 0;
        try
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(host, timeoutMs);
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

        if (generation != _generation || IsDisposed) return; // stoppad/omstartad under tiden
        _busy = false;

        if (replyIp != null && !IPAddress.TryParse(host, out _)) _subtitle.Text = replyIp;
        if (replyIp != null) _resolvedIp = replyIp;

        SetState(ok ? State.Ok : State.Fail, ok ? "OK" : "NO REPLY", blink: true);
        _detail.Text = summary;

        var now = DateTime.Now;
        _lastReplies.Enqueue(($"{now:HH:mm:ss}", historyText));
        PingCompleted?.Invoke(this, new PingResult(now, host, _resolvedIp,
            ok ? "OK" : historyText, ok ? roundtrip : null));
        while (_lastReplies.Count > 5) _lastReplies.Dequeue();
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
        // nyaste överst
        _history.SetItems(_lastReplies.Reverse().ToList());
    }

    private void SetState(State state, string text, bool blink)
    {
        bool changed = state != _state;
        bool shouldBlink = blink && changed && _state != State.Idle; // blinka vid byte OK <-> INGET SVAR
        _state = state;
        _stateColor = state switch
        {
            State.Ok => OkColor,
            State.Fail => FailColor,
            _ => IdleColor,
        };
        _status.Text = text;

        if (shouldBlink)
        {
            _blinkTicks = 0;
            _blinkTimer.Start();
        }
        else if (!_blinkTimer.Enabled)
        {
            _status.BackColor = _stateColor;
        }
    }

    /// <summary>"server01.domain.com" → "server01". IP-adresser visas som de är.</summary>
    private static string ShortName(string host)
    {
        if (IPAddress.TryParse(host, out _)) return host;
        int dot = host.IndexOf('.');
        return dot > 0 ? host.Substring(0, dot) : host;
    }

    /// <summary>Höjd för en textrad, beräknad efter att fönstret skalats.</summary>
    private static void FitHeight(Label label, int extra)
    {
        int h = TextRenderer.MeasureText("Ag", label.Font).Height + label.Padding.Vertical + extra;
        if (label.Height != h) label.Height = h;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        FitHeight(_title, 2);
        FitHeight(_subtitle, 0);
        FitHeight(_detail, 4);
        if (_history.Height != _history.NeededHeight) _history.Height = _history.NeededHeight;
        base.OnLayout(e);
    }


    private void BlinkTick(object? sender, EventArgs e)
    {
        _blinkTicks++;
        // 3 blinkningar = 6 växlingar (av, på, av, på, av, på)
        _status.BackColor = _blinkTicks % 2 == 1 ? BlinkColor : _stateColor;
        _status.ForeColor = _blinkTicks % 2 == 1 ? _stateColor : Color.White;
        if (_blinkTicks >= 6)
        {
            _blinkTimer.Stop();
            _status.BackColor = _stateColor;
            _status.ForeColor = Color.White;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _blinkTimer.Dispose();
            _toolTip.Dispose();
        }
        base.Dispose(disposing);
    }
}
