namespace PingMonitor;

public sealed class MainForm : Form
{
    private readonly Settings _settings = Settings.Load();
    private readonly PingPanel[] _panels = new PingPanel[3];
    private readonly RadioButton _rb3 = new() { Text = "3 s", AutoSize = true };
    private readonly RadioButton _rb5 = new() { Text = "5 s", AutoSize = true };
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly CheckBox _logBox = new() { Text = "Log to file", AutoSize = true, Margin = new Padding(40, 1, 6, 0) };
    private readonly LinkLabel _openLogs = new() { Text = "Open log folder", AutoSize = true, Margin = new Padding(6, 3, 0, 0) };

    public MainForm()
    {
        Text = "PingMonitor";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(900, 560);
        StartPosition = FormStartPosition.CenterScreen;
        // Fast storlek: layouten är gjord för just den här storleken
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = Color.White;

        // Översta raden: intervall
        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            Padding = new Padding(10, 8, 10, 0),
            BackColor = Color.FromArgb(240, 240, 240),
        };
        top.Controls.Add(new Label { Text = "Interval:", AutoSize = true, Margin = new Padding(0, 3, 6, 0) });
        top.Controls.Add(_rb3);
        top.Controls.Add(_rb5);
        _rb3.Checked = _settings.IntervalSeconds == 3;
        _rb5.Checked = _settings.IntervalSeconds == 5;
        _rb3.CheckedChanged += (_, _) => { if (_rb3.Checked) SetInterval(3); };
        _rb5.CheckedChanged += (_, _) => { if (_rb5.Checked) SetInterval(5); };

        // Loggning till CSV i appens mapp
        top.Controls.Add(_logBox);
        top.Controls.Add(_openLogs);
        _logBox.Checked = _settings.LogToFile;
        _logBox.CheckedChanged += (_, _) =>
        {
            _settings.LogToFile = _logBox.Checked;
            _settings.Save();
        };
        _openLogs.LinkClicked += (_, _) =>
        {
            try { System.Diagnostics.Process.Start("explorer.exe", $"\"{PingLog.Folder}\""); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "PingMonitor"); }
        };

        // Tre kolumner
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
        };
        for (int i = 0; i < 3; i++)
        {
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            var p = new PingPanel();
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
        Controls.Add(top);

        _timer.Interval = _settings.IntervalSeconds * 1000;
        _timer.Tick += (_, _) =>
        {
            foreach (var p in _panels)
                if (p.IsRunning) _ = p.PingOnceAsync();
        };
        _timer.Start();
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
            PingLog.Write(result);
        }
        catch (Exception ex)
        {
            // Stäng av loggningen så att felet inte upprepas var tredje sekund
            _logBox.Checked = false;
            MessageBox.Show(this,
                $"Could not write to the log file:\n{PingLog.FileFor(result.Time)}\n\n{ex.Message}\n\n" +
                "Logging has been turned off. Move PingMonitor.exe to a folder you can write to, " +
                "for example Documents or the Desktop.",
                "PingMonitor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void RefreshHistory()
    {
        foreach (var p in _panels) p.SetHistory(_settings.History);
        _settings.Save();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _timer.Stop();
        for (int i = 0; i < 3; i++) _settings.LastAddresses[i] = _panels[i].AddressText.Trim();
        _settings.Save();
        base.OnFormClosing(e);
    }
}
