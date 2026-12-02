# Вырезает прямоугольник из снимка и увеличивает его, чтобы разглядеть детали.
param(
    [string]$Source = "v2-shot.png",
    [int]$X = 0,
    [int]$Y = 0,
    [int]$W = 400,
    [int]$H = 200,
    [double]$Scale = 2,
    [string]$Out = "v2-crop.png"
)

Add-Type -AssemblyName System.Drawing

$image = [System.Drawing.Image]::FromFile((Join-Path (Get-Location) $Source))
$rect = New-Object System.Drawing.Rectangle $X, $Y, $W, $H
$crop = New-Object System.Drawing.Bitmap $W, $H
$cropGraphics = [System.Drawing.Graphics]::FromImage($crop)
$cropGraphics.DrawImage($image, (New-Object System.Drawing.Rectangle 0, 0, $W, $H), $rect, [System.Drawing.GraphicsUnit]::Pixel)
$cropGraphics.Dispose()

$width = [int]($W * $Scale)
$height = [int]($H * $Scale)
$zoomed = New-Object System.Drawing.Bitmap $width, $height
$zoomGraphics = [System.Drawing.Graphics]::FromImage($zoomed)
$zoomGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
$zoomGraphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
$zoomGraphics.DrawImage($crop, 0, 0, $width, $height)
$zoomGraphics.Dispose()
$zoomed.Save((Join-Path (Get-Location) $Out), [System.Drawing.Imaging.ImageFormat]::Png)
$zoomed.Dispose()
$crop.Dispose()
$image.Dispose()

Write-Output "crop=$Out size=${width}x${height}"
