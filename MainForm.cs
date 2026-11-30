namespace PingMonitor;

public sealed class MainForm : Form
{
    private readonly Settings _settings = Settings.Load();
    private readonly PingPanel[] _panels = new PingPanel[3];
    private readonly SelectorItem _rb3 = new("3 s");
    private readonly SelectorItem _rb5 = new("5 s");
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly ToggleSwitch _logBox = new() { Text = "Log to file" };
    private readonly FluentButton _openLogs = new() { Text = "Open log folder", Glyph = Theme.GlyphFolder, AutoSize = true };
    private readonly FluentButton _showGraph = new() { Text = "Show graph", Glyph = Theme.GlyphChart, AutoSize = true };
    private readonly FlowLayoutPanel _logWaiting = new() { AutoSize = true, WrapContents = false, Visible = false };
    private readonly Label _logWaitingText = new() { AutoSize = true };

    public MainForm()
    {
        Text = "PingMonitor";
        // Skalning efter skärmens förstoring görs av Theme.ApplyScaling i slutet av konstruktorn
        AutoScaleMode = AutoScaleMode.None;
        Font = Theme.Body;
        ClientSize = new Size(900, 640);
        StartPosition = FormStartPosition.CenterScreen;
        // Fast storlek: layouten är gjord för just den här storleken
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Theme.PageBackground;
        Icon = LoadAppIcon();

        // Verktygsrad: intervall till vänster, loggning till höger
        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 5,
            RowCount = 1,
            Padding = new Padding(18, 10, 18, 6),
            BackColor = Theme.PageBackground,
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var interval = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        interval.Controls.Add(new Label
        {
            Text = "Interval",
            AutoSize = true,
            Font = Theme.Body,
            ForeColor = Theme.TextSecondary,
            Margin = new Padding(0, 8, 8, 0),
        });
        // Valen ligger i samma behållare, så de hör ihop och piltangenterna växlar
        interval.Controls.Add(_rb3);
        interval.Controls.Add(_rb5);
        _rb3.AccessibleName = "Ping every 3 seconds";
        _rb5.AccessibleName = "Ping every 5 seconds";
        _rb3.Checked = _settings.IntervalSeconds == 3;
        _rb5.Checked = _settings.IntervalSeconds == 5;
        _rb3.CheckedChanged += (_, _) => { if (_rb3.Checked) SetInterval(3); };
        _rb5.CheckedChanged += (_, _) => { if (_rb5.Checked) SetInterval(5); };

        // Varning när loggfilen är låst (t.ex. öppen i Excel)
        _logWaiting.Margin = new Padding(16, 7, 0, 0);
        _logWaiting.Controls.Add(new Label
        {
            Text = Theme.GlyphWarning,
            AutoSize = true,
            Font = Theme.IconFont(Theme.Body.SizeInPoints),
            ForeColor = Theme.CautionText,
            Margin = new Padding(0, 2, 4, 0),
        });
        _logWaitingText.Font = Theme.Body;
        _logWaitingText.ForeColor = Theme.CautionText;
        _logWaitingText.Margin = new Padding(0);
        _logWaiting.Controls.Add(_logWaitingText);

        // Loggning till CSV i appens mapp
        _logBox.Margin = new Padding(0, 2, 16, 0);
        _logBox.Checked = _settings.LogToFile;
        _logBox.CheckedChanged += (_, _) =>
        {
            _settings.LogToFile = _logBox.Checked;
            _settings.Save();
            if (!_logBox.Checked) { PingLog.Discard(); UpdateLogWaiting(); }
        };
        _showGraph.Margin = new Padding(0, 0, 8, 0);
        _showGraph.MinimumSize = new Size(0, 32);
        _showGraph.LinkOrClick(() =>
        {
            try { ReportBuilder.CreateAndOpen(DateTime.Today); }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not create the report:\n\n{ex.Message}", "PingMonitor",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        });
        _openLogs.Margin = new Padding(0);
        _openLogs.MinimumSize = new Size(0, 32);
        _openLogs.LinkOrClick(() =>
        {
            try { System.Diagnostics.Process.Start("explorer.exe", $"\"{PingLog.Folder}\""); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "PingMonitor"); }
        });

        toolbar.Controls.Add(interval, 0, 0);
        toolbar.Controls.Add(_logWaiting, 1, 0);
        toolbar.Controls.Add(_logBox, 2, 0);
        toolbar.Controls.Add(_showGraph, 3, 0);
        toolbar.Controls.Add(_openLogs, 4, 0);

        // Tre kort bredvid varandra
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(12, 0, 12, 12),
            BackColor = Theme.PageBackground,
        };
        for (int i = 0; i < 3; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            var p = new PingPanel(i + 1);
            p.SetHistory(_settings.History);
            p.AddressText = _settings.LastAddresses[i] ?? "";
            p.AddressStarted += OnAddressStarted;
            p.PingCompleted += OnPingCompleted;
            p.AddressRemoved += (_, address) =>
            {
                _settings.History.RemoveAll(a => string.Equals(a, address, StringComparison.OrdinalIgnoreCase));
                RefreshHistory();
            };
            p.HistoryCleared += (_, _) =>
            {
                _settings.History.Clear();
                RefreshHistory();
            };
            _panels[i] = p;
            grid.Controls.Add(p, i, 0);
        }
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Controls.Add(grid);
        Controls.Add(toolbar);

        _timer.Interval = _settings.IntervalSeconds * 1000;
        _timer.Tick += (_, _) =>
        {
            foreach (var p in _panels)
                if (p.IsRunning) _ = p.PingOnceAsync();
        };
        _timer.Start();

        // Allt ovan är angivet för 100 % skalning: räkna om storlek, marginaler och minsta höjder
        // efter skärmens förstoring (125 %, 150 % …). Typsnitten skalas redan av Windows.
        Theme.ApplyScaling(this);
        ClientSize = new Size(Theme.Px(this, 900), Theme.Px(this, 640));
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        NativeMethods.StyleWindow(this, Theme.PageBackground);
    }

    private static Icon? LoadAppIcon()
    {
        try
        {
            using var stream = typeof(MainForm).Assembly.GetManifestResourceStream("PingMonitor.app.ico");
            return stream == null ? null : new Icon(stream);
        }
        catch { return null; }
    }

    private void SetInterval(int seconds)
    {
        _settings.IntervalSeconds = seconds;
        _timer.Interval = seconds * 1000;
        _settings.Save();
    }

    private void OnAddressStarted(object? sender, string address)
    {
        _settings.AddToHistory(address);
        for (int i = 0; i < 3; i++)
        {
            _panels[i].SetHistory(_settings.History);
            _settings.LastAddresses[i] = _panels[i].AddressText.Trim();
        }
        _settings.Save();
    }

    private void OnPingCompleted(object? sender, PingResult result)
    {
        if (!_logBox.Checked) return;
        try
        {
            PingLog.Write(result); // false = filen är låst, raderna väntar i minnet
            UpdateLogWaiting();
        }
        catch (Exception ex)
        {
            // Mappen går inte att skriva i: stäng av loggningen så att felet inte upprepas
            _logBox.Checked = false;
            MessageBox.Show(this,
                $"Could not write to the log file:\n{PingLog.FileFor(result.Time)}\n\n{ex.Message}\n\n" +
                "Logging has been turned off. Move PingMonitor.exe to a folder you can write to, " +
                "for example Documents or the Desktop.",
                "PingMonitor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void UpdateLogWaiting()
    {
        int n = PingLog.PendingCount;
        _logWaiting.Visible = n > 0;
        if (n > 0) _logWaitingText.Text = $"Log file in use – {n} rows waiting";
    }

    private void RefreshHistory()
    {
        foreach (var p in _panels) p.SetHistory(_settings.History);
        _settings.Save();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // Rader som väntar för att loggfilen är låst: ge användaren chansen att stänga Excel
        while (PingLog.PendingCount > 0)
        {
            bool written;
            try { written = PingLog.Flush(); }
            catch { break; }
            if (written) break;
            var answer = MessageBox.Show(this,
                $"{PingLog.PendingCount} log rows could not be written because the log file is open " +
                "in another program (for example Excel).\n\nClose the file there and press Retry, " +
                "or press Cancel to quit without saving them.",
                "PingMonitor", MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning);
            if (answer != DialogResult.Retry) break;
        }

        _timer.Stop();
        for (int i = 0; i < 3; i++) _settings.LastAddresses[i] = _panels[i].AddressText.Trim();
        _settings.Save();
        base.OnFormClosing(e);
    }
}
