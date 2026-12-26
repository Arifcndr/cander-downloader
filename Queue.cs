using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace com.canderlabs.core;

public partial class MainWindow
{
    private readonly List<Job> _waiting = [];
    private readonly List<(Job Job, Outcome Result, DateTime At)> _history = [];
    private Job? _active;
    private CancellationTokenSource? _cancel;
    private TaskCompletionSource<bool>? _resume;
    private bool _pumping, _paused, _aborted;
    private TextBlock? _activeDetail;
    private string _currentDetail = "";

    private int Enqueue(Job job)
    {
        bool Same(Job other) => other.Source.Url.AbsoluteUri == job.Source.Url.AbsoluteUri &&
            other.Format == job.Format && other.Quality == job.Quality && other.Folder == job.Folder;
        if (_waiting.Any(Same) || _active != null && Same(_active))
        {
            Tell("Bu bağlantı aynı ayarlarla zaten kuyrukta.", true);
            return 409;
        }
        if (_waiting.Count >= 50) { Tell("Kuyruk dolu. Bir indirmenin bitmesini bekle.", true); return 429; }
        if (!_preview) Persist();
        ClearMessage();
        _waiting.Add(job);
        if (_pumping || TabHome.IsChecked != true) Tell($"{job.Format} kuyruğa eklendi.");
        RefreshLists();
        if (!_pumping) _ = Pump();
        return 202;
    }

    private async Task Pump()
    {
        _pumping = true;
        try
        {
            while (_waiting.Count > 0 && !_exiting)
            {
                _active = _waiting[0];
                _waiting.RemoveAt(0);
                _aborted = _paused = false;
                _currentDetail = "Hazırlanıyor…";
                RefreshLists();
                // Let the browser receive its acknowledgement before opening any dialog.
                await Task.Yield();
                var job = _active;
                Outcome outcome;
                try
                {
                    if (job.Ask)
                    {
                        Reveal(false);
                        var folder = ChooseFolder(job.Folder);
                        if (folder == null) _aborted = true;
                        else _active = job = job with { Folder = folder, Ask = false };
                    }
                    outcome = await RunJob(job);
                }
                catch (Exception ex) { outcome = new(false, "İşlem durdu. " + ex.Message); }
                _active = null;
                _history.Insert(0, (job, outcome, DateTime.Now));
                if (_history.Count > 50) _history.RemoveAt(50);
                StateLabel.Text = outcome.Success ? "Tamamlandı" : _aborted ? "İptal edildi" : "İndirme başarısız";
                Stats.Text = outcome.Success ? Path.GetFileName(outcome.FileName) : outcome.Text;
                Progress.Visibility = Actions.Visibility = Visibility.Collapsed;
                if (outcome.Success && _prefs.Notifications && (!IsActive || !IsVisible))
                    _tray?.ShowBalloonTip(2300, "İndirme tamamlandı", Stats.Text ?? "Dosya hazır.", System.Windows.Forms.ToolTipIcon.Info);
                RefreshLists();
            }
        }
        finally { _pumping = false; }
    }

    private async Task<Outcome> RunJob(Job job)
    {
        while (!_aborted && !_exiting)
        {
            Actions.Visibility = Progress.Visibility = Visibility.Visible;
            Pause.Content = "Duraklat";
            Pause.IsEnabled = Cancel.IsEnabled = true;
            StateLabel.Text = $"{job.Source.Label}   ·   {job.Format}";
            SetProgress(new(0, "Bağlantı kuruluyor…"));
            using var attempt = new CancellationTokenSource();
            _cancel = attempt;
            var updates = new Progress<Transfer>(value =>
            {
                if (_cancel == attempt && !_paused && !_aborted) SetProgress(value);
            });
            try
            {
                return await Task.Run(() => Downloads.Run(job, updates, attempt.Token));
            }
            catch (OperationCanceledException) when (attempt.IsCancellationRequested) { }
            finally { _cancel = null; }
            if (!_paused || _aborted || _exiting) break;
            _resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Pause.Content = "Devam et";
            Pause.IsEnabled = true;
            SetProgress(new(null, "Duraklatıldı"));
            bool restart = await _resume.Task;
            _resume = null;
            if (!restart) break;
            _paused = false;
        }
        return new(false, "İndirme iptal edildi.");
    }

    private void SetProgress(Transfer transfer)
    {
        Stats.Text = _currentDetail = transfer.Detail;
        if (_activeDetail != null) _activeDetail.Text = _currentDetail;
        if (transfer.Percent is not double percent) return;
        if (Motion && percent > Progress.Value)
            Progress.BeginAnimation(ProgressBar.ValueProperty, new DoubleAnimation(Progress.Value, percent, TimeSpan.FromMilliseconds(165)));
        else
        {
            Progress.BeginAnimation(ProgressBar.ValueProperty, null);
            Progress.Value = percent;
        }
    }

    private void TogglePause(object sender, RoutedEventArgs e)
    {
        if (_resume != null) { _resume.TrySetResult(true); return; }
        if (_cancel == null || _aborted) return;
        Pause.IsEnabled = false;
        _paused = true;
        _cancel.Cancel();
    }

    private void CancelActive(object sender, RoutedEventArgs e)
    {
        _aborted = true;
        Pause.IsEnabled = Cancel.IsEnabled = false;
        _resume?.TrySetResult(false);
        _cancel?.Cancel();
    }

    private void ClearWaiting(object sender, RoutedEventArgs e) { _waiting.Clear(); RefreshLists(); }
    private void ClearHistory(object sender, RoutedEventArgs e) { _history.Clear(); RefreshLists(); }

    private void RefreshLists()
    {
        int count = _waiting.Count + (_active != null ? 1 : 0);
        QueueCount.Text = count.ToString();
        CountPill.Visibility = VisibleIf(count > 0);
        StartLabel.Text = count == 0 ? "İndirmeyi başlat" : "Kuyruğa ekle";
        _activeDetail = null;
        QueueList.Children.Clear();
        HistoryList.Children.Clear();
        if (TabQueue.IsChecked == true)
        {
            QueueSummary.Text = count == 0 ? "Kuyruk boş" : $"1 etkin   ·   {_waiting.Count} bekliyor";
            if (_active != null)
            {
                _activeDetail = Row(QueueList, _active.Source.Label + "  ·  " + _active.Format, _currentDetail,
                    "Yönet", () => TabHome.IsChecked = true, true);
            }
            foreach (var job in _waiting) Row(QueueList, job.Source.Label, Description(job), "Kaldır",
                () => { _waiting.Remove(job); RefreshLists(); });
            if (count == 0) Row(QueueList, "Bekleyen indirme yok", "Bağlantı eklediğinde ilerlemeyi burada görebilirsin.",
                "Yeni indirme", () => TabHome.IsChecked = true);
        }
        else if (TabHistory.IsChecked == true)
        {
            HistorySummary.Text = _history.Count == 0 ? "Henüz işlem yok" : $"{_history.Count} işlem";
            foreach (var (job, result, at) in _history)
            {
                var title = result.Success ? Path.GetFileName(result.FileName)! : job.Source.Label;
                Row(HistoryList, title, $"{at:HH:mm}   ·   {job.Format}   ·   {result.Text}",
                    result.Success ? "Dosyayı göster" : "Tekrar dene",
                    () => { if (result.Success) OpenPath(result.FileName!, true); else Enqueue(job); }, result.Success);
            }
            if (_history.Count == 0) Row(HistoryList, "Bu oturumda kayıt yok", "Tamamlanan ve yarım kalan işlemler burada görünür.",
                "Yeni indirme", () => TabHome.IsChecked = true);
        }
    }

    private static string Description(Job job) => $"{job.Format}   ·   {(job.Format is "WAV" or "FLAC" ? "Kayıpsız" : job.Quality)}   ·   {job.Folder}";

    private TextBlock Row(StackPanel parent, string title, string detail, string action, Action run, bool highlight = false)
    {
        var panel = new DockPanel();
        var button = new Button { Content = action, FontSize = 13, Margin = new Thickness(14, 0, 0, 0) };
        button.Click += (_, _) => run();
        DockPanel.SetDock(button, Dock.Right);
        panel.Children.Add(button);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, ToolTip = title,
            TextTrimming = TextTrimming.CharacterEllipsis });
        var subtitle = new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
            FontSize = 13, Foreground = (Brush)FindResource(highlight ? "Accent" : "Muted") };
        text.Children.Add(subtitle);
        panel.Children.Add(text);
        parent.Children.Add(new Border { Child = panel, Style = (Style)FindResource("Card"), Margin = new Thickness(0, 0, 0, 12) });
        return subtitle;
    }
}
