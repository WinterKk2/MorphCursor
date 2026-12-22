# Export the filled paths in MorphCursor.svg with the same WPF geometry engine as the app.
[CmdletBinding()]
param(
    [string]$OutputPath,
    [string]$PreviewPath
)
$ErrorActionPreference = 'Stop'
if (!$OutputPath) {
    $OutputPath = "$PSScriptRoot/../src/MorphCursor.App/Assets/MorphCursor.ico"
    $PreviewPath = "$PSScriptRoot/../src/MorphCursor.App/Assets/MorphCursor.png"
}
Add-Type -AssemblyName PresentationCore,WindowsBase
[xml]$svg = Get-Content -Raw -LiteralPath "$PSScriptRoot/../assets/MorphCursor.svg"
function Export-PointerSize([int]$size) {
    $drawing = [Windows.Media.DrawingVisual]::new()
    $dc = $drawing.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / 256.0, $size / 256.0))
    foreach ($path in $svg.svg.path) {
        $brush = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($path.fill))
        $dc.DrawGeometry($brush, $null, [Windows.Media.Geometry]::Parse($path.d))
    }
    $dc.Pop()
    $dc.Close()
    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($drawing)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    try {
        $png.Save($stream)
        return ,$stream.ToArray()
    } finally { $stream.Dispose() }
}

$sizes = @(16,20,24,32,40,48,64,128,256)
$offset = 6 + 16 * $sizes.Count
$images = @{}
$ico = [IO.MemoryStream]::new()
$writer = [IO.BinaryWriter]::new($ico)
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    foreach ($size in $sizes) {
        $bytes = Export-PointerSize $size
        $images[$size] = $bytes
        $writer.Write([byte]($size % 256))
        $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([int]$bytes.Length)
        $writer.Write([int]$offset)
        $offset += $bytes.Length
    }
    foreach ($size in $sizes) { $writer.Write([byte[]]$images[$size]) }
    $writer.Flush()
    [IO.File]::WriteAllBytes([IO.Path]::GetFullPath($OutputPath), $ico.ToArray())
    if ($PreviewPath) {
        [IO.File]::WriteAllBytes([IO.Path]::GetFullPath($PreviewPath), (Export-PointerSize 512))
    }
} finally { $writer.Dispose(); $ico.Dispose() }
