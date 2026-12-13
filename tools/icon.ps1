Add-Type -AssemblyName PresentationCore,WindowsBase,PresentationFramework
$vis=New-Object Windows.Media.DrawingVisual
$ctx=$vis.RenderOpen()
$bg=[Windows.Media.LinearGradientBrush]::new([Windows.Media.ColorConverter]::ConvertFromString('#1FA882'),[Windows.Media.ColorConverter]::ConvertFromString('#034A40'),65)
$ctx.DrawRoundedRectangle($bg,$null,[Windows.Rect]::new(4,4,248,248),60,60)
$ctx.DrawGeometry([Windows.Media.Brushes]::White,$null,[Windows.Media.Geometry]::Parse('M 39,197 L 112,54 Q 128,27 144,54 L 217,197 L 174,197 L 128,102 L 82,197 Z'))
$ctx.DrawEllipse([Windows.Media.BrushConverter]::new().ConvertFromString('#A3F097'),$null,[Windows.Point]::new(128,178),20,20)
$ctx.Close()
$img=[Windows.Media.Imaging.RenderTargetBitmap]::new(256,256,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$img.Render($vis)
$png=New-Object Windows.Media.Imaging.PngBitmapEncoder
$png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($img))
$mem=New-Object IO.MemoryStream
$png.Save($mem)
$w=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PWD 'bin\Andows.ico')))
$w.Write([byte[]]@(0,0,1,0,1,0,0,0,0,0,1,0,32,0))
$w.Write([int]$mem.Length)
$w.Write([int]22)
$w.Write($mem.ToArray())
$w.Close()
