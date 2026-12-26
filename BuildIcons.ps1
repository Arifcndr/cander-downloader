$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$dest = $PSScriptRoot
$mark = [System.Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText("$dest\Mark.xaml"))
$sizes=@(16,20,24,32,40,48,64,96,128,256)
$images=@()
foreach ($n in $sizes) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $ctx=$visual.RenderOpen()
    $ctx.PushTransform([Windows.Media.ScaleTransform]::new(($n/64),($n/64)))
    $ctx.DrawDrawing($mark.Drawing)
    $ctx.Pop()
    $ctx.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($n,$n,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $s=[IO.MemoryStream]::new()
    $encoder.Save($s)
    $images+=,($s.ToArray())
    if($n -in 16,32,48,128){[IO.File]::WriteAllBytes("$dest\chrome-extension\icons\icon$n.png",$s.ToArray())}
    if($n -eq 128){[IO.File]::WriteAllBytes("$dest\mark.png",$s.ToArray())}
    $s.Dispose()
}
$f=[IO.BinaryWriter]::new([IO.File]::Create("$dest\app.ico"))
$f.Write([uint16]0);$f.Write([uint16]1);$f.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
for($i=0;$i -lt $sizes.Count;$i++){
    $n=$sizes[$i]%256
    $f.Write([byte]$n);$f.Write([byte]$n);$f.Write([uint16]0)
    $f.Write([uint16]1);$f.Write([uint16]32)
    $f.Write([uint32]$images[$i].Length);$f.Write([uint32]$offset)
    $offset+=$images[$i].Length
}
foreach($bytes in $images){$f.Write([byte[]]$bytes)}
$f.Dispose()
