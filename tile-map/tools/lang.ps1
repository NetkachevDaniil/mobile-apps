# Переключает язык интерфейса TileMap в файле настроек: ru или en.
param(
    [ValidateSet("ru", "en")]
    [string]$Language = "ru"
)

$path = Join-Path $env:LOCALAPPDATA 'TileMapLite\settings.json'

if (-not (Test-Path $path)) {
    $folder = Split-Path $path -Parent
    if (-not (Test-Path $folder)) {
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
    }

    "{`n  `"Language`": `"$Language`"`n}" | Set-Content $path -Encoding UTF8
    Write-Output "created language=$Language file=$path"
    return
}

$json = Get-Content $path -Raw -Encoding UTF8 | ConvertFrom-Json
$json.Language = $Language
$json | ConvertTo-Json -Depth 10 | Set-Content $path -Encoding UTF8

Write-Output "language=$Language file=$path"
