using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace com.canderlabs.core;

internal sealed record Source(Uri Url, string Title = "", Uri? Referer = null, bool Audio = false)
{
    public static Uri? Parse(string? raw)
    {
        var value = raw?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length > 8192 || value.Any(char.IsControl)) return null;
        return Uri.TryCreate(value, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" &&
               u.Host.Length > 0 && u.UserInfo.Length == 0 ? u : null;
    }

    public bool Spotify => Url.IdnHost.Equals("open.spotify.com", StringComparison.OrdinalIgnoreCase)
        && Url.AbsolutePath.Contains("/track/", StringComparison.Ordinal);
    public string Label => string.IsNullOrWhiteSpace(Title) ? Url.IdnHost : Title;
}

internal sealed record Job(Source Source, string Folder, string Format, string Quality, bool Audio, bool Ask);
internal sealed record Outcome(bool Success, string Text, string? FileName = null);
internal sealed record Transfer(double? Percent, string Detail);

internal static class Downloads
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(10), MaxResponseContentBufferSize = 128_000 };
    private static string Tool(string name) => Path.Combine(AppContext.BaseDirectory, name);

    private static async Task<string> SpotifySearch(Uri link, CancellationToken token)
    {
        // Only use public track metadata. Playback is never requested from Spotify.
        var id = link.AbsolutePath.Split("/track/")[1].Split('/')[0];
        if (id.Length == 0 || !id.All(char.IsAsciiLetterOrDigit)) return "";
        var track = Uri.EscapeDataString("https://open.spotify.com/track/" + id);
        var data = await Client.GetStringAsync("https://open.spotify.com/oembed?url=" + track, token).ConfigureAwait(false);
        using var meta = JsonDocument.Parse(data);
        if (!meta.RootElement.TryGetProperty("title", out var field) || string.IsNullOrWhiteSpace(field.GetString())) return "";
        return $"ytsearch1:{field.GetString()} audio";
    }

    internal static ProcessStartInfo Build(Job job, string target)
    {
        var info = new ProcessStartInfo(Tool("yt-dlp.exe"))
        {
            UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8, CreateNoWindow = true
        };
        void Add(params string[] items)
        {
            foreach (var item in items) info.ArgumentList.Add(item);
        }
        Add("--ignore-config", "--no-playlist", "--playlist-items", "1", "--no-overwrites",
            "--windows-filenames", "--continue", "--newline", "--no-simulate", "--encoding", "utf-8",
            "--color", "never", "--progress", "--progress-delta", "0.25", "--socket-timeout", "18",
            "--retries", "3", "--fragment-retries", "3", "--abort-on-unavailable-fragments",
            "-N", "4", "--ffmpeg-location", Tool("ffmpeg.exe"), "--js-runtimes", "node",
            "--progress-template", "download:CD|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s",
            "--print", "after_move:FILE|%(filepath)s");
        if (!job.Source.Spotify && job.Source.Referer is Uri referer && referer != job.Source.Url)
            Add("--referer", referer.GetLeftPart(UriPartial.Authority) + "/");
        var ext = job.Format.ToLowerInvariant();
        if (job.Audio)
        {
            Add("-f", "ba/b", "-x", "--audio-format", ext);
            if (ext is "mp3" or "m4a") Add("--audio-quality", job.Quality.Split(' ')[0] + "K");
        }
        else
        {
            Add("-f", "bv*+ba/b/bv");
            var resolution = new string(job.Quality.TakeWhile(char.IsAsciiDigit).ToArray());
            var sort = resolution.Length > 0 ? "res:" + resolution : "res";
            if (ext == "mp4") sort += ",vcodec:h264,acodec:aac";
            if (ext == "webm") sort += ",vcodec:vp9,acodec:opus";
            Add("-S", sort);
            if (ext == "webm") Add("--merge-output-format", "mkv", "--recode-video", "webm");
            else Add("--merge-output-format", ext, "--remux-video", ext);
        }
        // Generic streams commonly share names such as index.m3u8 across sites.
        string suffix = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(
            job.Source.Url.AbsoluteUri + "|" + job.Format + "|" + job.Quality)))[..10];
        Add("-P", job.Folder, "-o", $"%(title).100s [{suffix}].%(ext)s", "--", target);
        return info;
    }

    internal static Transfer ParseProgress(string line)
    {
        var fields = line.Split('|', StringSplitOptions.TrimEntries);
        double? percent = fields.Length > 1 && double.TryParse(fields[1].TrimEnd('%'), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? Math.Clamp(value, 0, 100) : null;
        var details = new List<string> { percent is null ? "İndiriliyor" : $"%{percent:0.#}" };
        if (fields.Length > 2 && fields[2].Contains("/s") && !fields[2].Contains("Unknown")) details.Add(fields[2]);
        if (fields.Length > 3 && fields[3].Contains(':')) details.Add(fields[3] + " kaldı");
        if (percent >= 100) details.Add("Dosya hazırlanıyor");
        return new(percent, string.Join("   ·   ", details));
    }

    public static async Task<Outcome> Run(Job job, IProgress<Transfer> progress, CancellationToken token)
    {
        try
        {
            if (!File.Exists(Tool("yt-dlp.exe")) || !File.Exists(Tool("ffmpeg.exe")))
                return new(false, "yt-dlp.exe veya ffmpeg.exe eksik. Kurulum dosyalarını kontrol et.");
            var target = job.Source.Url.AbsoluteUri;
            if (job.Source.Spotify)
            {
                progress.Report(new(null, "YouTube’da eşleşme aranıyor…"));
                target = await SpotifySearch(job.Source.Url, token).ConfigureAwait(false);
                if (target.Length == 0) return new(false, "Spotify parça adı alınamadı.");
            }
            Directory.CreateDirectory(job.Folder);
            token.ThrowIfCancellationRequested();
            using var proc = new Process { StartInfo = Build(job, target) };
            proc.Start();
            using var reg = token.Register(() =>
            {
                try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or AggregateException) { }
            });
            string? file = null;
            string error = "";
            async Task Read(StreamReader reader)
            {
                while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
                {
                    if (line.StartsWith("CD|", StringComparison.Ordinal)) progress.Report(ParseProgress(line));
                    else if (line.StartsWith("FILE|", StringComparison.Ordinal)) file = line[5..].Trim();
                    else if (line.Contains("ERROR:", StringComparison.OrdinalIgnoreCase)) error = line;
                }
            }
            await Task.WhenAll(Read(proc.StandardOutput), Read(proc.StandardError), proc.WaitForExitAsync()).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (proc.ExitCode != 0 || string.IsNullOrEmpty(file) || !File.Exists(file))
                return new(false, Explain(error));
            return new(true, "Tamamlandı", file);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            return new(false, "Parça bilgisine erişilemedi. Bağlantıyı kontrol et.");
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return new(false, "Dosya yazılamadı. Klasörü ve boş alanı kontrol et.");
        }
        catch (Exception ex) { return new(false, "İndirme başlatılamadı. " + ex.Message); }
    }

    private static string Explain(string error)
    {
        bool Has(string s) => error.Contains(s, StringComparison.OrdinalIgnoreCase);
        if (Has("DRM")) return "Bu medya DRM korumalı.";
        if (Has("unsupported") || Has("no video")) return "Medya bulunamadı. Doğrudan video veya ses bağlantısını dene.";
        if (Has("403") || Has("401") || Has("login") || Has("sign in")) return "Erişim reddedildi veya bağlantının süresi doldu.";
        if (Has("404")) return "Kaynak bulunamadı. Bağlantıyı kontrol et.";
        if (Has("timed out") || Has("resolve")) return "Sunucuya ulaşılamadı. Ağ bağlantını kontrol et.";
        if (Has("ffmpeg") || Has("postprocessing")) return "Dönüştürme başarısız. Farklı bir biçim dene.";
        if (Has("format")) return "Seçilen medya türü veya biçim bu kaynakta yok.";
        if (Has("permission") || Has("space")) return "Kayıt klasörünü ve boş disk alanını kontrol et.";
        return "İndirilemedi. Bağlantıyı, kaynağı ve biçimi kontrol et.";
    }
}
