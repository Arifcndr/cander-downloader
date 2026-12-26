using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace com.canderlabs.core;

public partial class MainWindow : Window
{
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint handle, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint handle, int id);
    private const int HotkeyId = 9000;
    private readonly Preferences _prefs;
    private readonly bool _preview;
    private readonly BrowserBridge? _bridge;
    private Forms.NotifyIcon? _tray;
    private readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(4) };
    private bool _exiting, _changing, _hotkeyReady;
    private nint _handle;
    private static readonly string[] Modifiers = ["Alt", "Ctrl", "Shift", "Ctrl + Shift", "Alt + Shift", "Ctrl + Alt"];
    private static readonly string[] Keys = ["Z", "X", "C", "V", "D", "Q", "W", "Space", "F1", "F2", "F3", "F4", "F9", "F10", "F11", "F12"];
    private static readonly string[] VideoFormats = ["MP4", "MKV", "WebM"];
    private static readonly string[] AudioFormats = ["MP3", "M4A", "WAV", "FLAC"];
    private static readonly string[] VideoQualities = ["En iyi", "2160p · 4K", "1440p · 2K", "1080p · FHD", "720p · HD", "480p", "360p"];
    private static readonly string[] AudioQualities = ["320 kbps", "192 kbps", "128 kbps"];
    private static string ExtensionDir => Path.Combine(AppContext.BaseDirectory, "chrome-extension");
    private static Visibility VisibleIf(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    private bool Motion => _prefs.Animation && SystemParameters.ClientAreaAnimation;

    internal MainWindow(bool preview = false, Preferences? preferences = null)
    {
        _preview = preview;
        _prefs = preferences ?? (preview ? new() : Preferences.Read());
        InitializeComponent();
        if (!preview)
        {
            Width = Math.Min(Width, SystemParameters.WorkArea.Width - 16);
            Height = Math.Min(Height, SystemParameters.WorkArea.Height - 16);
        }
        _noticeTimer.Tick += (_, _) => ClearMessage();
        Folder.Text = _prefs.DownloadFolder;
        Modifier.ItemsSource = Modifiers;
        KeyName.ItemsSource = Keys;
        BrowserAddress.ItemsSource = new[] { "chrome://extensions", "edge://extensions", "brave://extensions" };
        BrowserAddress.SelectedIndex = 0;
        (_prefs.Audio ? Audio : Video).IsChecked = true;
        TabBrowser.Visibility = VisibleIf(preview || File.Exists(Path.Combine(ExtensionDir, "manifest.json")));
        TabHome.IsChecked = true;
        if (preview) { BridgeState.Text = "Eklentiye hazır"; BridgeInfo.Text = "Masaüstü bağlantısı hazır"; ShortcutInfo.Text = "Alt + Z"; return; }

        _handle = new WindowInteropHelper(this).EnsureHandle();
        HwndSource.FromHwnd(_handle)?.AddHook(WindowMessages);
        SetShortcut();
        BuildTray();
        _bridge = new BrowserBridge(source => Dispatcher.InvokeAsync(() => FromBrowser(source)).Task);
        bool ready = _bridge.Start();
        BridgeState.Text = TabBrowser.Visibility != Visibility.Visible ? "İndirmeye hazır" : ready ? "Eklentiye hazır" : "Bağlantı kapalı";
        BridgeInfo.Text = ready ? "Masaüstü bağlantısı hazır" : "38124 numaralı bağlantı noktası açılamadı. Eski sürümü kapatıp tekrar başlat.";
        if (!ready && TabBrowser.Visibility == Visibility.Visible) BridgeLamp.Fill = Brushes.Salmon;
        if (!_hotkeyReady) Tell("Kısayol kullanımda. Ayarlar’dan başka bir kısayol seç.", true);
    }

    private void SetShortcut()
    {
        UnregisterHotKey(_handle, HotkeyId);
        uint mods = _prefs.HotkeyModifier switch
        {
            "Ctrl" => 2, "Shift" => 4, "Ctrl + Alt" => 3, "Ctrl + Shift" => 6, "Alt + Shift" => 5, _ => 1
        };
        if (!Keys.Contains(_prefs.HotkeyKey)) _prefs.HotkeyKey = "Z";
        if (!Modifiers.Contains(_prefs.HotkeyModifier)) _prefs.HotkeyModifier = "Alt";
        _hotkeyReady = RegisterHotKey(_handle, HotkeyId, mods | 0x4000,
            (uint)KeyInterop.VirtualKeyFromKey(Enum.Parse<Key>(_prefs.HotkeyKey)));
        ShortcutInfo.Text = _hotkeyReady ? $"{_prefs.HotkeyModifier} + {_prefs.HotkeyKey}" : "Kısayol kullanımda";
    }

    private nint WindowMessages(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == 0x0312 && wParam == HotkeyId) { Toggle(); handled = true; }
        return 0;
    }

    private void Toggle()
    {
        if (IsVisible && WindowState != WindowState.Minimized) Hide();
        else Reveal();
    }

    public void Reveal(bool clipboard = true)
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        if (clipboard && _prefs.Clipboard && string.IsNullOrWhiteSpace(Link.Text) && Home.IsVisible)
            ReadPaste(false);
    }

    private void BuildTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Göster / gizle", null, (_, _) => Toggle());
        menu.Items.Add("Kuyruk", null, (_, _) => { Reveal(false); TabQueue.IsChecked = true; });
        menu.Items.Add("Klasörü aç", null, (_, _) => OpenPath(_prefs.DownloadFolder));
        menu.Items.Add("Ayarlar", null, (_, _) => { Reveal(false); TabSettings.IsChecked = true; });
        menu.Items.Add("-");
        menu.Items.Add("Çıkış", null, (_, _) => Quit(this, new()));
        _tray = new Forms.NotifyIcon
        {
            Text = "Cander Downloader", Visible = true, ContextMenuStrip = menu,
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application
        };
        _tray.DoubleClick += (_, _) => Reveal();
    }

    private void Navigate(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton tab || tab.Tag is not string name) return;
        foreach (FrameworkElement page in Pages.Children) page.Visibility = VisibleIf(page.Name == name);
        PageTitle.Text = System.Windows.Automation.AutomationProperties.GetName(tab);
        Subtitle.Text = name switch
        {
            "Queue" => "İndirmeler eklediğin sırayla başlar.",
            "History" => "Bu oturumdaki son 50 işlem.",
            "Browser" => "Tarayıcından doğrudan Cander’a gönder.",
            "Settings" => "Uygulamayı kendine göre ayarla.",
            "Help" => "Kullanım ipuçları ve kısayollar.",
            _ when TabBrowser.Visibility != Visibility.Visible => "Bir bağlantı yapıştır veya bu pencereye sürükle.",
            _ => "Bir bağlantı yapıştır veya tarayıcıdan gönder."
        };
        if (name == "Settings")
        {
            Ask.IsChecked = _prefs.AskFolderEachTime;
            Startup.IsChecked = !_preview && Preferences.StartsWithWindows();
            Animate.IsChecked = _prefs.Animation;
            NotifyDone.IsChecked = _prefs.Notifications;
            ReadClipboard.IsChecked = _prefs.Clipboard;
            Modifier.SelectedItem = _prefs.HotkeyModifier;
            KeyName.SelectedItem = _prefs.HotkeyKey;
        }
        RefreshLists();
        ClearMessage();
        Scroller.ScrollToTop();
        if (Motion && IsLoaded)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Pages.BeginAnimation(OpacityProperty, new DoubleAnimation(.2, 1, TimeSpan.FromMilliseconds(210)));
            Pages.RenderTransform.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(235)) { EasingFunction = ease });
        }
    }

    private void ClearMessage()
    {
        _noticeTimer.Stop();
        Notice.Visibility = Visibility.Collapsed;
    }

    private void Tell(string text, bool error = false)
    {
        ClearMessage();
        Message.Text = text;
        Message.Foreground = error ? Brushes.LightPink : (Brush)FindResource("Accent");
        Notice.Background = new SolidColorBrush(error ? Color.FromRgb(61, 38, 53) : Color.FromRgb(32, 55, 56));
        Notice.Visibility = Visibility.Visible;
        _noticeTimer.Start();
    }

    private void SaveSettings(object sender, RoutedEventArgs e)
    {
        if (_preview) return;
        try
        {
            bool startup = Startup.IsChecked == true;
            if (startup != Preferences.StartsWithWindows()) Preferences.SetStartup(startup);
            _prefs.HotkeyModifier = Modifier.Text;
            _prefs.HotkeyKey = KeyName.Text;
            _prefs.AskFolderEachTime = Ask.IsChecked == true;
            _prefs.Clipboard = ReadClipboard.IsChecked == true;
            _prefs.Notifications = NotifyDone.IsChecked == true;
            _prefs.Animation = Animate.IsChecked == true;
            SetShortcut();
            if (Persist()) Tell(_hotkeyReady ? "Ayarlar kaydedildi." : "Kısayol kullanımda. Başka bir tuş seç.", !_hotkeyReady);
        }
        catch (Exception ex) { Tell("Ayarlar kaydedilemedi. " + ex.Message, true); }
    }

    private bool Persist()
    {
        if (_preview) return true;
        try { _prefs.Save(); return true; }
        catch (Exception) { Tell("Tercihler diske kaydedilemedi.", true); return false; }
    }

    private void OnShortcut(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
        {
            TabHome.IsChecked = true; Link.Focus(); Link.SelectAll(); e.Handled = true;
        }
        else if (e.Key == Key.Escape && !Quality.IsDropDownOpen && !Format.IsDropDownOpen &&
                 !BrowserAddress.IsDropDownOpen && !Modifier.IsDropDownOpen && !KeyName.IsDropDownOpen)
        {
            if (TabHome.IsChecked == true) Hide(); else TabHome.IsChecked = true;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Link.IsKeyboardFocused)
        {
            AddFromInput(sender, e); e.Handled = true;
        }
    }

    private void MinimizeWindow(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeWindow(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void HideWindow(object sender, RoutedEventArgs e) => Hide();
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exiting && !_preview) { e.Cancel = true; Hide(); }
        base.OnClosing(e);
    }

    private void Quit(object sender, RoutedEventArgs e)
    {
        if (_active != null && MessageBox.Show("Kuyruk silinecek ve etkin indirme duracak. Çıkmak istiyor musun?",
            "Cander Downloader", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _exiting = true;
        Persist();
        _waiting.Clear();
        _cancel?.Cancel();
        _resume?.TrySetResult(false);
        Application.Current.Shutdown();
    }

    protected override void OnClosed(EventArgs e)
    {
        _noticeTimer.Stop();
        _bridge?.Dispose();
        if (_handle != 0) UnregisterHotKey(_handle, HotkeyId);
        if (_tray != null)
        {
            _tray.Visible = false;
            _tray.ContextMenuStrip?.Dispose();
            _tray.Icon?.Dispose();
            _tray.Dispose();
        }
        base.OnClosed(e);
    }
}
