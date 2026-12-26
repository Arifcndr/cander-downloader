using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using com.canderlabs.core;

internal class Program
{
    private static void Check(bool pass, string name)
    {
        if (!pass) throw new Exception(name);
        Console.WriteLine("OK " + name);
    }

    [STAThread]
    static int Main(string[] args)
    {

        var app = new Application();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        app.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                await Verify(args);
                app.Shutdown(0);
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); app.Shutdown(1); }
        });
        return app.Run();
    }

    static async Task Verify(string[] args)
    {
        var prefs = new Preferences { Animation = false, DownloadFolder = @"D:\Media" };
        var w = new MainWindow(preview: true, preferences: prefs);
        var content = (FrameworkElement)w.Content;
        void Render(string page, int width = 972, int height = 682)
        {
            var size = new Size(width, height);
            content.Measure(size);
            content.Arrange(new Rect(size));
            content.UpdateLayout();
            var bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bmp.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bmp));
            using var file = File.Create(page + ".png");
            encoder.Save(file);
        }
        Render("Home");
        w.Audio.IsChecked = true;
        w.Format.SelectedIndex = 2;
        Check(!w.Quality.IsEnabled, "lossless format");
        w.Video.IsChecked = true;
        Check(w.Quality.IsEnabled && w.Format.Text == "MP4", "restore video options");
        Render("Compact", 810, 540);
        foreach (var tab in new[] { w.TabQueue, w.TabHistory, w.TabBrowser, w.TabSettings, w.TabHelp })
        {
            tab.IsChecked = true;
            Render(tab.Tag.ToString()!);
        }
        w.TabHome.IsChecked = true;
        Check(Source.Parse("javascript:void(0)") == null && Source.Parse("file:///C:/x") == null &&
              Source.Parse("https://a:b@example.org") == null && Source.Parse("https://example.org/a?q=b") != null, "URL validation");
        var transfer = Downloads.ParseProgress("CD| 32.5%| 8.8MiB/s | 00:45");
        Check(transfer.Percent == 32.5 && transfer.Detail.Contains("00:45"), "locale-independent progress");
        if (args.Length == 0) return;
        prefs.Animation = true;
        w.ShowActivated = false;
        w.ShowInTaskbar = false;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = w.Top = -20000;
        w.Show();
        await Task.Delay(100);
        w.TabBrowser.IsChecked = true;
        await Task.Delay(300);
        Check(w.IsLoaded && w.Browser.IsVisible && w.Pages.Opacity == 1, "window loaded and page transition");
        w.TabHome.IsChecked = true;
        await Task.Delay(300);
        w.Hide();
        prefs.Animation = false;

        using var bridge = new BrowserBridge(s => Task.FromResult(s.Url.IsLoopback ? 202 : 400), 38463);
        Check(bridge.Start(), "bridge started");
        using var http = new HttpClient();
        Check((await http.GetStringAsync("http://127.0.0.1:38463/ping")).Contains("running"), "ping");
        foreach (var (origin, url, status) in new[] {
            ("https://example.org","http://127.0.0.1/a",403),
            ("chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","file:///C:/bad",400),
            ("chrome-extension://aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","http://127.0.0.1/a",202) })
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:38463/download");
            req.Headers.Add("Origin", origin);
            req.Content = new StringContent("{\"url\":\"" + url + "\"}", System.Text.Encoding.UTF8, "application/json");
            using var res = await http.SendAsync(req);
            Check((int)res.StatusCode == status, "bridge response " + status);
        }

        var folder = Path.GetFullPath("test-" + Guid.NewGuid().ToString("N")[..6]);
        foreach (var (path, format) in new[] { ("ornek.mp4","MP4"), ("ornek.mp4","MP3"), ("yayin.m3u8","MKV"), ("test.mpd","MP4") })
        {
            var job = new Job(new Source(new Uri(args[0] + path)), Path.Combine(folder, format), format, format == "MP3" ? "192 kbps" : "En iyi", format == "MP3", false);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(50));
            var outcome = await Downloads.Run(job, new Progress<Transfer>(p => Console.WriteLine(p.Detail)), cts.Token);
            Console.WriteLine(outcome);
            Check(outcome.Success && Path.GetExtension(outcome.FileName)?.Equals("." + format, StringComparison.OrdinalIgnoreCase) == true, path + " to " + format);
        }
        prefs.DownloadFolder = Path.Combine(folder, "queue");
        void Add(string name)
        {
            w.Link.Text = args[0] + name;
            w.StartButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        async Task Until(Func<bool> predicate, string label)
        {
            var timeout = DateTime.UtcNow.AddSeconds(25);
            while (!predicate() && DateTime.UtcNow < timeout) await Task.Delay(20);
            Check(predicate(), label);
        }
        Add("ornek.mp4");
        Add("ornek.mp4");
        Check(w.QueueCount.Text == "1" && w.Message.Text.Contains("zaten"), "duplicate blocked");
        Add("yayin.m3u8");
        Check(w.QueueCount.Text == "2", "queue count");
        await Until(() => w.Actions.Visibility == Visibility.Visible, "job running");
        w.Pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Until(() => (string)w.Pause.Content == "Devam et", "pause");
        w.TabQueue.IsChecked = true;
        Render("ActiveQueue");
        w.TabHome.IsChecked = true;
        w.Pause.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Until(() => w.CountPill.Visibility == Visibility.Collapsed, "queue drained");
        Check(Directory.GetFiles(prefs.DownloadFolder, "*.mp4").Length == 2, "resume and next job");
        w.TabHistory.IsChecked = true;
        Check(w.HistoryList.Children.Count == 2, "history");
        Render("Transfers");
        w.TabHome.IsChecked = true;
        Add("test.mpd");
        await Until(() => w.Actions.Visibility == Visibility.Visible, "cancel job running");
        w.Cancel.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Until(() => w.StateLabel.Text == "İptal edildi", "cancel");
    }
}
