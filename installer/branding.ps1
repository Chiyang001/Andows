# Render the setup wizard and README branding with the project's WPF assets.
param([switch]$Readme)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase,PresentationFramework
$root=Split-Path $PSScriptRoot
function Write-Visual([string]$file,[int]$width,[int]$height,[scriptblock]$draw){
    $visual=[Windows.Media.DrawingVisual]::new()
    $ctx=$visual.RenderOpen()
    & $draw
    $ctx.Close()
    $img=[Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $img.Render($visual)
    $enc=if($file.EndsWith('.bmp')){[Windows.Media.Imaging.BmpBitmapEncoder]::new()}else{[Windows.Media.Imaging.PngBitmapEncoder]::new()}
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($img))
    $stream=[IO.File]::Create($file)
    try{$enc.Save($stream)}finally{$stream.Dispose()}
}
function New-Ink([string]$hex){
    [Windows.Media.BrushConverter]::new().ConvertFromString($hex)
}
# Load eagerly so a following edition can rebuild the ICO in the same PowerShell session.
$icon=[Windows.Media.Imaging.BitmapFrame]::Create([uri]"$root\bin\Andows.ico",[Windows.Media.Imaging.BitmapCreateOptions]::IgnoreImageCache,[Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
if($Readme){
    Write-Visual "$root\docs\andows.png" 256 256 {
        $ctx.DrawImage($icon,[Windows.Rect]::new(0,0,256,256))
    }
    Write-Visual "$root\docs\developer.png" 256 256 {
        $avatar=[Windows.Media.Imaging.BitmapFrame]::Create([uri]"$root\src\Developer.png")
        $shape=[Windows.Rect]::new(4,4,248,248)
        $ctx.DrawRoundedRectangle([Windows.Media.Brushes]::White,$null,$shape,60,60)
        $ctx.DrawRoundedRectangle([Windows.Media.ImageBrush]::new($avatar),[Windows.Media.Pen]::new((New-Ink '#C9DCD7'),2),$shape,60,60)
    }
    Write-Visual "$root\docs\divider.png" 128 256 {
        $ctx.DrawRoundedRectangle((New-Ink '#93ADA6'),$null,[Windows.Rect]::new(62,36,4,184),2,2)
    }
}
New-Item -ItemType Directory -Force "$root\.cache\branding" | Out-Null
Write-Visual "$root\.cache\branding\wizard.bmp" 164 314 {
    $gradient=[Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#043C38'),[Windows.Media.ColorConverter]::ConvertFromString('#108569'),68)
    $ctx.DrawRectangle($gradient,$null,[Windows.Rect]::new(0,0,164,314))
    foreach($i in 0..5){
        $ctx.DrawEllipse($null,[Windows.Media.Pen]::new((New-Ink '#448DF2C3'),1),[Windows.Point]::new(87,282),45+18*$i,16+8*$i)
    }
    $ctx.DrawRoundedRectangle([Windows.Media.Brushes]::White,$null,[Windows.Rect]::new(43,82,78,78),20,20)
    $ctx.DrawImage($icon,[Windows.Rect]::new(49,88,66,66))
    $title=[Windows.Media.FormattedText]::new('Andows',[Globalization.CultureInfo]::InvariantCulture,[Windows.FlowDirection]::LeftToRight,[Windows.Media.Typeface]::new('Segoe UI Semibold'),23,[Windows.Media.Brushes]::White,1.0)
    $ctx.DrawText($title,[Windows.Point]::new(82-$title.Width/2,169))
}
Write-Visual "$root\.cache\branding\header.bmp" 150 57 {
    $ctx.DrawRectangle([Windows.Media.Brushes]::White,$null,[Windows.Rect]::new(0,0,150,57))
    $ctx.DrawImage($icon,[Windows.Rect]::new(94,8,41,41))
}
