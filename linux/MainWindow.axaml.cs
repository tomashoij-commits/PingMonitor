using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Threading;

namespace PingMonitor;

public partial class MainWindow : Window
{
    private readonly Settings _settings = Settings.Load();
    private readonly PingPanelView[] _panels = new PingPanelView[3];
    private readonly DispatcherTimer _timer = new();
    private bool _closeConfirmed;

    public MainWindow()
    {
        InitializeComponent();

        Interval3.IsChecked = _settings.IntervalSeconds == 3;
        Interval5.IsChecked = _settings.IntervalSeconds == 5;
        Interval3.IsCheckedChanged += (_, _) => { if (Interval3.IsChecked == true) SetInterval(3); };
        Interval5.IsCheckedChanged += (_, _) => { if (Interval5.IsChecked == true) SetInterval(5); };

        LogToggle.IsChecked = _settings.LogToFile;
        LogToggle.IsCheckedChanged += (_, _) =>
        {
            _settings.LogToFile = LogToggle.IsChecked == true;
            _settings.Save();
            if (!_settings.LogToFile) { PingLog.Discard(); UpdateLogWaiting(); }
        };

        ShowGraphButton.Click += async (_, _) =>
        {
            try { ReportBuilder.CreateAndOpen(DateTime.Today); }
            catch (Exception ex) { await Dialog.InfoAsync(this, "PingMonitor", $"Could not create the report:\n\n{ex.Message}"); }
        };
        OpenFolderButton.Click += async (_, _) =>
        {
            try { Process.Start(new ProcessStartInfo(PingLog.Folder) { UseShellExecute = true }); }
            catch (Exception ex) { await Dialog.InfoAsync(this, "PingMonitor", ex.Message); }
        };

        for (int i = 0; i < 3; i++)
        {
            var p = new PingPanelView(i + 1);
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
            Grid.SetColumn(p, i);
            PanelsGrid.Children.Add(p);
            _panels[i] = p;
        }

        _timer.Interval = TimeSpan.FromSeconds(_settings.IntervalSeconds);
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
        _timer.Interval = TimeSpan.FromSeconds(seconds);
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

    private async void OnPingCompleted(object? sender, PingResult result)
    {
        if (LogToggle.IsChecked != true) return;
        try
        {
            PingLog.Write(result); // false = filen är låst, raderna väntar i minnet
            UpdateLogWaiting();
        }
        catch (Exception ex)
        {
            // Mappen går inte att skriva i: stäng av loggningen så att felet inte upprepas
            LogToggle.IsChecked = false;
            await Dialog.InfoAsync(this, "PingMonitor",
                $"Could not write to the log file:\n{PingLog.FileFor(result.Time)}\n\n{ex.Message}\n\n" +
                "Logging has been turned off. Move PingMonitor to a folder you can write to, " +
                "for example your home folder.");
        }
    }

    private void UpdateLogWaiting()
    {
        int n = PingLog.PendingCount;
        LogWaiting.IsVisible = n > 0;
        if (n > 0) LogWaitingText.Text = $"Log file in use – {n} rows waiting";
    }

    private void RefreshHistory()
    {
        foreach (var p in _panels) p.SetHistory(_settings.History);
        _settings.Save();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_closeConfirmed) return;

        // Rader som väntar för att loggfilen är låst: ge användaren chansen att stänga den
        if (PingLog.PendingCount > 0)
        {
            e.Cancel = true;
            while (PingLog.PendingCount > 0)
            {
                bool written;
                try { written = PingLog.Flush(); }
                catch { break; }
                if (written) break;
                bool retry = await Dialog.ConfirmAsync(this, "PingMonitor",
                    $"{PingLog.PendingCount} log rows could not be written because the log file is locked " +
                    "by another program.\n\nClose the file there and press Retry, or press Quit to exit without saving them.",
                    "Retry", "Quit");
                if (!retry) break;
            }
            _closeConfirmed = true;
            SaveOnExit();
            Close();
            return;
        }
        SaveOnExit();
    }

    private void SaveOnExit()
    {
        _timer.Stop();
        for (int i = 0; i < 3; i++) _settings.LastAddresses[i] = _panels[i].AddressText.Trim();
        _settings.Save();
    }
}
