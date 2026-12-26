# Cander Downloader

A Windows download manager built with C# and WPF. Paste a media URL or send a selection from Brave, Chrome or Edge to the same desktop queue.

[Build from source](#build-from-source) · [Browser integration](#browser-integration) · [Tests](#tests) · [Türkçe kurulum](docs/kurulum.md)

![Cander Downloader showing video quality, format and destination controls](docs/desktop.png)

## How it works

- Choose an audio or video format, set a quality preference and select the destination folder. The interface is in Turkish.
- Manage pending downloads in the queue and review completed transfers in history.
- Optionally use the Manifest V3 extension to identify media on a page and send a selection to the running desktop app.

| Component | Responsibility |
| --- | --- |
| [Queue.cs](Queue.cs) | Job state and queue management |
| [Downloads.cs](Downloads.cs) | Launching yt-dlp and FFmpeg, parsing progress and reporting results |
| [BrowserBridge.cs](BrowserBridge.cs) | Receiving requests on the local loopback interface |
| [chrome-extension](chrome-extension/) | Media detection, filtering and selection |

## Build from source

Use Windows x64 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). For downloads, place [yt-dlp.exe](https://github.com/yt-dlp/yt-dlp/releases) and [ffmpeg.exe](https://ffmpeg.org/download.html) beside **CanderDownloader.csproj** before building. These third-party executables are excluded from Git. Some providers also require Node.js.

~~~powershell
dotnet build CanderDownloader.csproj -c Release
dotnet run --project CanderDownloader.csproj -c Release
~~~

Only download media you have permission to save. Available formats depend on the source. Protected streams, expired links and services requiring authentication may fail.

## Browser integration

1. Start the desktop app and open your browser’s extensions page.
2. Enable developer mode, choose **Load unpacked** and select the **chrome-extension** directory.
3. Refresh the media page, open the extension and choose **Kuyruğa ekle** to send a selection.

The extension requests access to HTTP and HTTPS pages to detect media. It keeps up to 24 candidates per tab in session storage and sends selected links to **127.0.0.1:38124**. See the [extension guide](chrome-extension/README.md) for details.

## Tests

The desktop checks render the WPF views and test format selection, URL validation and progress parsing. The Node.js suite covers media detection, filtering, ranking and duplicate handling.

~~~powershell
dotnet run --project tests/Cander.Tests.csproj -c Release
node tests/media.test.cjs
~~~

For the optional integration suite, install Python 3, supply both media tools and run **./tests/Integration.ps1** in PowerShell. It generates local fixtures and uses ports 38462 and 38463.

## Package for Windows

With Inno Setup 6 on PATH and both executables present, run the following from the project root. The browser extension is loaded separately.

~~~powershell
dotnet publish CanderDownloader.csproj -r win-x64 -c Release --self-contained true -p:CanderShare=true -o publish/share
ISCC.exe installer.iss
~~~
