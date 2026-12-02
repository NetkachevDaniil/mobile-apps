# Рисует иконку TileMap: компас на графитовой подложке.
# Картинка рисуется кодом со сглаживанием, поэтому исходников-картинок
# в проекте не нужно: скрипт собирает .ico нужных размеров.
param(
    [string]$Out = "v2/src/TileMap.Desktop/Assets/tilemap.ico",

    # Необязательный PNG того же значка — удобно посмотреть результат глазами.
    [string]$Png = ""
)

Add-Type -AssemblyName System.Drawing

$sizes = @(256, 64, 48, 32, 16)

$shell = [System.Drawing.ColorTranslator]::FromHtml("#1B1D21") # подложка
$ring = [System.Drawing.ColorTranslator]::FromHtml("#E9EAEC") # обод компаса
$field = [System.Drawing.ColorTranslator]::FromHtml("#14171B") # поле внутри
$north = [System.Drawing.ColorTranslator]::FromHtml("#FF6B2C") # стрелка на север
$south = [System.Drawing.ColorTranslator]::FromHtml("#7C838C") # стрелка на юг
$axis = [System.Drawing.Color]::White # ось

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

$images = @()

foreach ($size in $sizes) {
    # Рисуем в сетке 256 и уменьшаем — так все размеры выглядят одинаково.
    $scale = $size / 256.0

    $bitmap = New-Object System.Drawing.Bitmap $size, $size
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $graphics.ScaleTransform($scale, $scale)

    # Подложка: графитовый квадрат со скруглёнными углами.
    $shellPath = New-RoundedPath 8 8 240 240 56
    $shellBrush = New-Object System.Drawing.SolidBrush $shell
    $graphics.FillPath($shellBrush, $shellPath)

    # Корпус компаса: светлый обод и тёмное поле внутри.
    $ringPen = New-Object System.Drawing.Pen $ring, ([single]11)
    $graphics.DrawEllipse($ringPen, [single]56, [single]56, [single]144, [single]144)

    $fieldBrush = New-Object System.Drawing.SolidBrush $field
    $graphics.FillEllipse($fieldBrush, [single]62, [single]62, [single]132, [single]132)

    # Стрелка: северный лепесток оранжевый, южный — серый.
    $northBrush = New-Object System.Drawing.SolidBrush $north
    $southBrush = New-Object System.Drawing.SolidBrush $south
    $graphics.FillPolygon($northBrush, @(
        (New-Object System.Drawing.PointF([single]128, [single]52)),
        (New-Object System.Drawing.PointF([single]157, [single]128)),
        (New-Object System.Drawing.PointF([single]99, [single]128))
    ))
    $graphics.FillPolygon($southBrush, @(
        (New-Object System.Drawing.PointF([single]128, [single]204)),
        (New-Object System.Drawing.PointF([single]157, [single]128)),
        (New-Object System.Drawing.PointF([single]99, [single]128))
    ))

    # Ось: светлая точка в центре.
    $axisBrush = New-Object System.Drawing.SolidBrush $axis
    $graphics.FillEllipse($axisBrush, [single]118, [single]118, [single]20, [single]20)
    $graphics.FillEllipse($fieldBrush, [single]123, [single]123, [single]10, [single]10)

    $graphics.Dispose()

    if ($Png -ne "" -and $size -eq 256) {
        $bitmap.Save((Join-Path (Get-Location) $Png), [System.Drawing.Imaging.ImageFormat]::Png)
    }

    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $images += , @($size, $stream.ToArray())
    $bitmap.Dispose()

    $shellBrush.Dispose()
    $ringPen.Dispose()
    $fieldBrush.Dispose()
    $northBrush.Dispose()
    $southBrush.Dispose()
    $axisBrush.Dispose()
    $shellPath.Dispose()
}

# Контейнер ICO: заголовок, записи каталога и PNG-кадры.
$target = Join-Path (Get-Location) $Out
$folder = Split-Path -Parent $target
if (-not (Test-Path $folder)) {
    New-Item -ItemType Directory -Path $folder -Force | Out-Null
}

$file = [System.IO.File]::Create($target)
$writer = New-Object System.IO.BinaryWriter $file

# reserved | type (1 = icon) | число кадров
$writer.Write([uint16]0)
$writer.Write([uint16]1)
$writer.Write([uint16]$images.Count)

$offset = 6 + (16 * $images.Count)
foreach ($image in $images) {
    $size = [int]$image[0]
    $bytes = $image[1]
    $edge = if ($size -ge 256) { 0 } else { $size }
    $writer.Write([byte]$edge)
    $writer.Write([byte]$edge)
    $writer.Write([byte]0)
    $writer.Write([byte]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]32)
    $writer.Write([uint32]$bytes.Length)
    $writer.Write([uint32]$offset)
    $offset += $bytes.Length
}

foreach ($image in $images) {
    $writer.Write([byte[]]$image[1])
}

$writer.Flush()
$writer.Dispose()
$file.Dispose()

Write-Output ("icon=" + $Out + " sizes=" + ($sizes -join ","))
