$ErrorActionPreference = "Stop"
$project = Split-Path -Parent $PSScriptRoot
$root = Join-Path ([IO.Path]::GetTempPath()) ("Cander-" + [Guid]::NewGuid().ToString("N"))
$media = Join-Path $root "media"
$null = New-Item -ItemType Directory -Path $media -Force
$exe = Join-Path $project "ffmpeg.exe"
$tests = Join-Path $PSScriptRoot "Cander.Tests.csproj"
$server = $null
Push-Location $media
try {
    & $exe -hide_banner -loglevel error -f lavfi -i testsrc2=size=480x270:rate=25 -f lavfi -i sine=frequency=440 -t 5 -c:v libx264 -preset ultrafast -c:a aac -movflags +faststart ornek.mp4
    if ($LASTEXITCODE) { throw "MP4" }
    & $exe -hide_banner -loglevel error -i ornek.mp4 -codec copy -hls_time 2 -hls_list_size 0 yayin.m3u8
    if ($LASTEXITCODE) { throw "HLS" }
    & $exe -hide_banner -loglevel error -i ornek.mp4 -codec copy -f dash test.mpd
    if ($LASTEXITCODE) { throw "DASH" }
    $server = Start-Process -FilePath (Get-Command python.exe).Source -ArgumentList '-m','http.server','38462','--bind','127.0.0.1' -WorkingDirectory $media -WindowStyle Hidden -PassThru
    Set-Location -LiteralPath $root
    Start-Sleep -Milliseconds 600
    if ($server.HasExited) { throw "Yerel test sunucusu açılamadı." }
    & dotnet run --project $tests -- http://127.0.0.1:38462/
    if ($LASTEXITCODE) { throw "Test başarısız." }
    Write-Output "Test dosyaları $root klasöründe."
}
finally {
    if ($server -and !$server.HasExited) { $server.Kill() }
    Pop-Location
}
