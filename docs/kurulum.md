# Cander Downloader kurulumu

Windows x64 üzerinde .NET 8 SDK kurulu olmalı. İndirme işlemleri için yt-dlp.exe ve ffmpeg.exe dosyalarını [ana sayfadaki bağlantılardan](../README.md#build-from-source) edinip CanderDownloader.csproj ile aynı klasöre koy.

Proje klasöründe PowerShell aç ve aşağıdaki komutu çalıştır.

~~~powershell
dotnet run --project CanderDownloader.csproj -c Release
~~~

İndirme iznin olan bir bağlantıyı yapıştır. Ses veya video seçimini yapıp hedef klasörü kontrol et. **İndirmeyi başlat** düğmesiyle işlemi başlatabilirsin.

Tarayıcıdan doğrudan kuyruğa eklemek için [eklenti kurulumunu](../chrome-extension/README.md) takip et. Eklenti isteğe bağlıdır.
