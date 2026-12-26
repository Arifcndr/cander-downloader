$ErrorActionPreference = "Stop"
Add-Type -AssemblyName PresentationFramework
$mark = [System.Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText((Join-Path $PSScriptRoot '..\Mark.xaml')))
function Get-CanderBrush([string]$hex) {
    return [Windows.Media.BrushConverter]::new().ConvertFromString($hex)
}
function Write-CanderImage([string]$name, [int]$width, [int]$height, [bool]$small) {
    $visual = [Windows.Media.DrawingVisual]::new()
    $ctx = $visual.RenderOpen()
    $scale = 3
    $ctx.PushTransform([Windows.Media.ScaleTransform]::new($scale,$scale))
    if ($small) {
        $ctx.DrawRectangle([Windows.Media.Brushes]::White, $null, [Windows.Rect]::new(0,0,$width,$height))
        $ctx.DrawImage($mark,[Windows.Rect]::new(4,4,47,47))
    } else {
        $ctx.DrawRectangle((Get-CanderBrush '#111B28'), $null, [Windows.Rect]::new(0,0,$width,$height))
        $halo = [Windows.Media.RadialGradientBrush]::new([Windows.Media.Color]::FromRgb(20,61,68),[Windows.Media.Color]::FromRgb(17,27,40))
        $ctx.DrawEllipse($halo, $null,[Windows.Point]::new(15,220),178,120)
        $ctx.DrawImage($mark,[Windows.Rect]::new(50,58,64,64))
        foreach($entry in @(@('Cander',24,129,'#F4F7FC','Segoe UI Bold'),@('D O W N L O A D E R',8,163,'#C0D3E3','Segoe UI Semibold'))) {
            $text = [Windows.Media.FormattedText]::new($entry[0], [Globalization.CultureInfo]::InvariantCulture, [Windows.FlowDirection]::LeftToRight, [Windows.Media.Typeface]::new($entry[4]), $entry[1], (Get-CanderBrush $entry[3]), 1.0)
            $ctx.DrawText($text,[Windows.Point]::new((164-$text.Width)/2,$entry[2]))
        }
        $gradient=[Windows.Media.LinearGradientBrush]::new([Windows.Media.Color]::FromRgb(53,142,211),[Windows.Media.Color]::FromRgb(101,243,194),0.0)
        $pen=[Windows.Media.Pen]::new($gradient,.47)
        for($i=0;$i -lt 28;$i++){
            $g=[Windows.Media.StreamGeometry]::new()
            $c=$g.Open()
            $c.BeginFigure([Windows.Point]::new(-12,(214+1.7*$i)), $false, $false)
            $c.BezierTo([Windows.Point]::new(38,(187+4.2*$i)),[Windows.Point]::new(96,(307-3.5*$i)),[Windows.Point]::new(180,(197+2.7*$i)), $true,$false)
            $c.Close()
            $ctx.DrawGeometry($null,$pen,$g)
        }
    }
    $ctx.Pop()
    $ctx.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($width*$scale,$height*$scale,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $out=[Windows.Media.Imaging.FormatConvertedBitmap]::new($bitmap,[Windows.Media.PixelFormats]::Bgr24,$null,0)
    $encoder=[Windows.Media.Imaging.BmpBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($out))
    $stream=[IO.File]::Create((Join-Path $PSScriptRoot $name))
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
Write-CanderImage 'Wizard.bmp' 164 314 $false
Write-CanderImage 'Small.bmp' 55 55 $true
