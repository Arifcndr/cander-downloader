using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace com.canderlabs.core;

internal sealed class BrowserBridge(Func<Source, Task<int>> receive, int port = 38124) : IDisposable
{
    private readonly HttpListener _server = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly string Local = $"127.0.0.1:{port}";
    private sealed record Payload(string? Url, string? Referer, string? Title, string? Kind);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 4 };

    public bool Start()
    {
        try
        {
            _server.Prefixes.Add($"http://{Local}/");
            _server.Start();
            _ = Listen();
            return true;
        }
        catch (HttpListenerException) { return false; }
    }

    private async Task Listen()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                var ctx = await _server.GetContextAsync().ConfigureAwait(false);
                _ = Respond(ctx);
            }
            catch (Exception ex) when (ex is ObjectDisposedException or HttpListenerException or InvalidOperationException) { break; }
        }
    }

    private async Task Respond(HttpListenerContext context)
    {
        var req = context.Request;
        var res = context.Response;
        try
        {
            string origin = req.Headers["Origin"] ?? "";
            bool chrome = Regex.IsMatch(origin, @"^chrome-extension://[a-p]{32}$");
            if (!req.IsLocal || req.Headers["Host"] != Local || (origin != "" && !chrome))
            {
                res.StatusCode = 403;
                return;
            }
            if (chrome)
            {
                res.Headers["Access-Control-Allow-Origin"] = origin;
                res.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
                res.Headers["Access-Control-Allow-Headers"] = "Content-Type, X-Cander";
            }
            if (req.HttpMethod == "OPTIONS" && chrome) { res.StatusCode = 204; return; }
            if (req.HttpMethod == "GET" && req.Url?.AbsolutePath == "/ping")
            {
                res.ContentType = "application/json";
                await res.OutputStream.WriteAsync("{\"status\":\"running\",\"app\":\"Cander Downloader\",\"version\":2}"u8.ToArray());
                return;
            }
            if (req.HttpMethod != "POST" || req.Url?.AbsolutePath != "/download") { res.StatusCode = 404; return; }
            if (!chrome && req.Headers["X-Cander"] != "2") { res.StatusCode = 403; return; }
            if (req.ContentLength64 is <= 0 or > 32768) { res.StatusCode = 413; return; }
            if (req.ContentType?.Split(';')[0].Trim() != "application/json") { res.StatusCode = 415; return; }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var data = await JsonSerializer.DeserializeAsync<Payload>(req.InputStream, Json, timeout.Token);
            if (data == null || Source.Parse(data.Url) is not { } url) { res.StatusCode = 400; return; }
            var title = new string((data.Title ?? "").Where(c => !char.IsControl(c)).Take(150).ToArray()).Trim();
            res.StatusCode = await receive(new Source(url, title, Source.Parse(data.Referer), data.Kind == "audio"));
            res.ContentType = "application/json";
            await res.OutputStream.WriteAsync(JsonSerializer.SerializeToUtf8Bytes(new { accepted = res.StatusCode == 202 }));
        }
        catch (Exception ex) when (ex is JsonException or OperationCanceledException or System.IO.IOException or HttpListenerException or ObjectDisposedException)
        {
            try { res.StatusCode = 400; } catch (ObjectDisposedException) { }
        }
        finally
        {
            try { res.Close(); } catch (HttpListenerException) { }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _server.Close();
        _stop.Dispose();
    }
}
