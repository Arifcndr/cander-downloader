using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace com.canderlabs.core;

public partial class MainWindow
{
    private void TypeChanged(object sender, RoutedEventArgs e)
    {
        bool audio = sender == Audio;
        _changing = true;
        Format.ItemsSource = audio ? AudioFormats : VideoFormats;
        Quality.ItemsSource = audio ? AudioQualities : VideoQualities;
        Format.SelectedIndex = Math.Clamp(audio ? _prefs.AudioFormat : _prefs.VideoFormat, 0, Format.Items.Count - 1);
        Quality.SelectedIndex = Math.Clamp(audio ? _prefs.AudioQuality : _prefs.VideoQuality, 0, Quality.Items.Count - 1);
        _changing = false;
        UpdateProfile(audio);
    }

    private void ProfileChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_changing) UpdateProfile(Audio.IsChecked == true);
    }

    private void UpdateProfile(bool audio)
    {
        if (Format.SelectedIndex < 0 || Quality.SelectedIndex < 0) return;
        _changing = true;
        _prefs.Audio = audio;
        if (audio)
        {
            _prefs.AudioFormat = Format.SelectedIndex;
            bool lossless = Format.SelectedIndex >= 2;
            if (lossless && Quality.IsEnabled)
            {
                Quality.ItemsSource = new[] { "Kayıpsız" };
                Quality.SelectedIndex = 0;
                Quality.IsEnabled = false;
            }
            else if (!lossless)
            {
                if (!Quality.IsEnabled)
                {
                    Quality.ItemsSource = AudioQualities;
                    Quality.SelectedIndex = Math.Clamp(_prefs.AudioQuality, 0, 2);
                }
                Quality.IsEnabled = true;
                _prefs.AudioQuality = Quality.SelectedIndex;
            }
        }
        else
        {
            Quality.IsEnabled = true;
            _prefs.VideoFormat = Format.SelectedIndex;
            _prefs.VideoQuality = Quality.SelectedIndex;
        }
        _changing = false;
    }

    private void OnLinkChanged(object sender, TextChangedEventArgs e)
    {
        if (ClearInput == null) return;
        bool hasValue = Link.Text.Length > 0;
        Placeholder.Visibility = VisibleIf(!hasValue);
        ClearInput.Visibility = VisibleIf(hasValue);
        bool spotify = Source.Parse(Link.Text) is { } url && new Source(url).Spotify;
        SourceNote.Visibility = VisibleIf(spotify);
        if (spotify)
        {
            Audio.IsChecked = true;
            SourceNote.Text = "Spotify parçası için YouTube’da bir ses eşleşmesi aranacak.";
        }
    }

    private void ReadPaste(bool manual)
    {
        try
        {
            if (Source.Parse(Clipboard.GetText()) is { } uri)
            {
                Link.Text = uri.AbsoluteUri;
                Link.Focus();
                Link.SelectAll();
            }
            else if (manual) Tell("Panoda geçerli bir HTTP veya HTTPS bağlantısı yok.", true);
        }
        catch (Exception) { if (manual) Tell("Panoya erişilemedi.", true); }
    }

    private void Paste(object sender, RoutedEventArgs e) => ReadPaste(true);
    private void ClearLink(object sender, RoutedEventArgs e) { Link.Clear(); Link.Focus(); }

    private void OnDropLink(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.UnicodeText) is not string value || Source.Parse(value) is not { } url)
        {
            Tell("Yalnızca HTTP ve HTTPS bağlantılarını sürükleyebilirsin.", true);
            return;
        }
        TabHome.IsChecked = true;
        Link.Text = url.AbsoluteUri;
        Link.Focus();
        e.Handled = true;
    }

    private string? ChooseFolder(string path)
    {
        var dialog = new OpenFolderDialog { InitialDirectory = path, Title = "Kayıt klasörünü seç" };
        return dialog.ShowDialog(this) == true ? dialog.FolderName : null;
    }

    private void PickFolder(object sender, RoutedEventArgs e)
    {
        if (ChooseFolder(_prefs.DownloadFolder) is not { } path) return;
        Folder.Text = _prefs.DownloadFolder = path;
        Persist();
    }

    private void OpenPath(string path, bool select = false)
    {
        try
        {
            if (select && !File.Exists(path)) { Tell("Dosya taşınmış veya silinmiş.", true); return; }
            if (!select && !Directory.Exists(path)) { Tell("Klasör bulunamadı.", true); return; }
            var info = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
            if (select) info.ArgumentList.Add("/select,");
            info.ArgumentList.Add(path);
            Process.Start(info)?.Dispose();
        }
        catch (Exception) { Tell("Klasör açılamadı.", true); }
    }

    private void OpenFolder(object sender, RoutedEventArgs e) => OpenPath(_prefs.DownloadFolder);
    private void OpenExtension(object sender, RoutedEventArgs e) => OpenPath(ExtensionDir);
    private void CopyExtension(object sender, RoutedEventArgs e) => Copy(ExtensionDir);
    private void CopyAddress(object sender, RoutedEventArgs e) => Copy(BrowserAddress.Text);
    private void Copy(string value)
    {
        try { Clipboard.SetText(value); Tell("Panoya kopyalandı."); }
        catch (Exception) { Tell("Panoya erişilemedi.", true); }
    }

    private void AddFromInput(object sender, RoutedEventArgs e)
    {
        if (Source.Parse(Link.Text) is not { } url)
        {
            Tell("Geçerli bir HTTP veya HTTPS bağlantısı gir.", true);
            Link.Focus();
            return;
        }
        if (Enqueue(MakeJob(new Source(url))) == 202) { Link.Clear(); Link.Focus(); }
    }

    private int FromBrowser(Source source)
    {
        if (_exiting) return 503;
        Reveal(false);
        return Enqueue(MakeJob(source));
    }

    private Job MakeJob(Source source)
    {
        bool audio = source.Audio || source.Spotify || _prefs.Audio;
        return new Job(source, _prefs.DownloadFolder,
            audio ? AudioFormats[Math.Clamp(_prefs.AudioFormat, 0, 3)] : VideoFormats[_prefs.VideoFormat],
            audio ? AudioQualities[Math.Clamp(_prefs.AudioQuality, 0, 2)] : VideoQualities[_prefs.VideoQuality],
            audio, _prefs.AskFolderEachTime);
    }
}
