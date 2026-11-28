using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PingMonitor;

/// <summary>Ett kort: rubrik, statusruta, fem senaste svar, adressfält och start/stopp.</summary>
public sealed class PingPanel : CardPanel
{
    private enum State { Idle, Ok, Fail }

    private readonly Label _title = new();
    private readonly Label _subtitle = new();
    private readonly StatusBox _status = new();
    private readonly Label _detail = new();
    private readonly Label _historyCaption = new();
    private readonly HistoryBox _history = new();
    private readonly ComboBox _address = new();
    private readonly LockedField _addressLocked = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly Panel _addressHost = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 14, 0, 0) };
    private readonly FluentButton _startStop = new();
    private readonly ToolTip _toolTip = new();
    private readonly System.Windows.Forms.Timer _blinkTimer = new() { Interval = 200 };

    private readonly Queue<HistoryItem> _lastReplies = new();
    private State _state = State.Idle;
    private Color _stateFill = Theme.NeutralFill;
    private Color _stateText = Theme.TextOnNeutral;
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

    public PingPanel(int number)
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(16, 12, 16, 16);
        Margin = new Padding(6);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 8,
            BackColor = Theme.CardBackground,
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

        // Rubrik och IP: vänsterställda enligt Fluent
        _title.Text = $"Host {number}";
        _title.Font = Theme.Subtitle;
        _title.ForeColor = Theme.TextTertiary;
        _title.AutoEllipsis = true;
        _title.TextAlign = ContentAlignment.MiddleLeft;
        _title.Dock = DockStyle.Fill;
        _title.Margin = new Padding(0);

        _subtitle.Text = "Enter a host below";
        _subtitle.Font = Theme.Body;
        _subtitle.ForeColor = Theme.TextSecondary;
        _subtitle.TextAlign = ContentAlignment.MiddleLeft;
        _subtitle.Dock = DockStyle.Fill;
        _subtitle.AutoEllipsis = true;
        _subtitle.Margin = new Padding(0);

        _status.Text = "Idle";
        _status.MaxFontSize = 18f;
        _status.ForeColor = Theme.TextOnNeutral;
        _status.BackColor = Theme.NeutralFill;
        _status.Dock = DockStyle.Fill;
        _status.MinimumSize = new Size(0, 60); // krymper hellre än att täcka raden under
        _status.Margin = new Padding(0, 12, 0, 0);

        _detail.Text = " ";
        _detail.Font = Theme.Body;
        _detail.ForeColor = Theme.TextSecondary;
        _detail.TextAlign = ContentAlignment.MiddleLeft;
        _detail.Dock = DockStyle.Fill;
        _detail.AutoEllipsis = true;
        _detail.Margin = new Padding(0, 8, 0, 0);

        _historyCaption.Text = "Latest replies";
        _historyCaption.Font = Theme.BodyStrong;
        _historyCaption.ForeColor = Theme.TextPrimary;
        _historyCaption.Dock = DockStyle.Fill;
        _historyCaption.AutoSize = true;
        _historyCaption.Margin = new Padding(0, 10, 0, 4);

        _history.Dock = DockStyle.Fill;
        _history.Margin = new Padding(0);

        _address.Font = Theme.Body;
        _address.Dock = DockStyle.Fill;
        _address.DropDownStyle = ComboBoxStyle.DropDown;
        _address.Margin = new Padding(0);
        // Adressfältet och det låsta fältet delar samma plats; bara ett syns åt gången
        _addressHost.BackColor = Theme.CardBackground;
        _addressHost.Controls.Add(_addressLocked);
        _addressHost.Controls.Add(_address);
        _address.AccessibleName = $"Host {number} name or IP address";
        // Autokomplettering och platshållartext slås på först när fältet är skapat, annars kan
        // Windows bygga om fältet medan fönstret skapas (fel 1400).
        _address.HandleCreated += (_, _) => _address.BeginInvoke((MethodInvoker)(() =>
        {
            if (_address.IsDisposed) return;
            NativeMethods.SetCueBanner(_address, "Host name or IP address");
            if (_address.AutoCompleteMode != AutoCompleteMode.None) return;
            _address.AutoCompleteSource = AutoCompleteSource.ListItems;
            _address.AutoCompleteMode = AutoCompleteMode.Append;
        }));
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
        var menu = new ContextMenuStrip { Font = Theme.Body };
        var removeItem = new ToolStripMenuItem("Remove from list");
        var clearItem = new ToolStripMenuItem("Clear list…");
        removeItem.Click += (_, _) => RemoveFromHistory(_address.Text.Trim());
        clearItem.Click += (_, _) =>
        {
            int count = _address.Items.Count;
            var answer = MessageBox.Show(this,
                $"Remove all {count} saved addresses from the list?\n\nThis can't be undone.",
                "Clear list", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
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

        _startStop.Dock = DockStyle.Fill;
        _startStop.MinimumSize = new Size(0, 34);
        _startStop.Margin = new Padding(0, 8, 0, 0);
        _startStop.Click += (_, _) => { if (IsRunning) Stop(); else Start(); };
        ShowStartButton();

        layout.Controls.Add(_title, 0, 0);
        layout.Controls.Add(_subtitle, 0, 1);
        layout.Controls.Add(_status, 0, 2);
        layout.Controls.Add(_detail, 0, 3);
        layout.Controls.Add(_historyCaption, 0, 4);
        layout.Controls.Add(_history, 0, 5);
        layout.Controls.Add(_addressHost, 0, 6);
        layout.Controls.Add(_startStop, 0, 7);
        Controls.Add(layout);

        _blinkTimer.Tick += BlinkTick;
    }

    private void ShowStartButton()
    {
        _startStop.Text = "Start";
        _startStop.Glyph = Theme.GlyphPlay;
        _startStop.Accent = true;   // huvudåtgärd
    }

    private void ShowStopButton()
    {
        _startStop.Text = "Stop";
        _startStop.Glyph = Theme.GlyphStop;
        _startStop.Accent = false;
    }

    private void RemoveFromHistory(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return;
        bool wasShown = string.Equals(_address.Text.Trim(), address, StringComparison.OrdinalIgnoreCase);
        AddressRemoved?.Invoke(this, address!);
        if (wasShown && !IsRunning) _address.Text = "";
    }

    /// <summary>
    /// Tar bort markeringen i adressfältet. Görs även efter att pågående uppdateringar
    /// är klara, eftersom Windows markerar texten igen när listan fylls på.
    /// </summary>
    private void ClearSelection()
    {
        _address.SelectionLength = 0;
        if (_address.IsHandleCreated)
            _address.BeginInvoke((MethodInvoker)(() =>
            {
                if (!_address.IsDisposed) _address.Select(_address.Text.Length, 0);
            }));
    }

    public void SetHistory(IReadOnlyList<string> items)
    {
        var text = _address.Text;
        _address.BeginUpdate();
        _address.Items.Clear();
        foreach (var item in items) _address.Items.Add(item);
        _address.EndUpdate();
        _address.Text = text;
        ClearSelection();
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
        _title.ForeColor = Theme.TextPrimary;
        _toolTip.SetToolTip(_title, host);
        _subtitle.Text = IPAddress.TryParse(host, out _) ? "IP address" : "Resolving name…";
        SetState(State.Idle, "Waiting…", blink: false);
        _detail.Text = "Waiting for the first reply";

        _addressLocked.Text = host;
        _addressLocked.Visible = true;
        _address.Visible = false;   // låst fält i stället för avstängt (blåmarkerat) adressfält
        ShowStopButton();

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
        _detail.Text = "Press Start to continue";
        _address.Visible = true;
        _addressLocked.Visible = false;
        ShowStartButton();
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
        _lastReplies.Enqueue(new HistoryItem($"{now:HH:mm:ss}", historyText, ok));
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
        bool shouldBlink = blink && changed && _state != State.Idle; // blinka vid byte OK <-> NO REPLY
        _state = state;
        (_stateFill, _stateText, _status.Glyph) = state switch
        {
            State.Ok => (Theme.SuccessFill, Theme.TextOnSuccess, Theme.GlyphCheck),
            State.Fail => (Theme.CriticalFill, Theme.TextOnCritical, Theme.GlyphError),
            _ => (Theme.NeutralFill, Theme.TextOnNeutral, ""),
        };
        _status.MaxFontSize = state == State.Idle ? 18f : 32f;
        _status.Text = text;

        if (shouldBlink)
        {
            _blinkTicks = 0;
            _blinkTimer.Start();
        }
        else if (!_blinkTimer.Enabled)
        {
            _status.BackColor = _stateFill;
            _status.ForeColor = _stateText;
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
        FitHeight(_title, 4);
        FitHeight(_subtitle, 0);
        FitHeight(_detail, 4);
        if (_history.Height != _history.NeededHeight) _history.Height = _history.NeededHeight;
        if (_addressHost.Height != _address.Height) _addressHost.Height = _address.Height;
        base.OnLayout(e);
    }


    private void BlinkTick(object? sender, EventArgs e)
    {
        _blinkTicks++;
        // 3 blinkningar = 6 växlingar: rutan blir ljus med färgad text och tillbaka
        bool off = _blinkTicks % 2 == 1;
        _status.BackColor = off ? Theme.CardBackground : _stateFill;
        _status.ForeColor = off ? _stateFill : _stateText;
        if (_blinkTicks >= 6)
        {
            _blinkTimer.Stop();
            _status.BackColor = _stateFill;
            _status.ForeColor = _stateText;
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
