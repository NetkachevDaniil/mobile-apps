# Переключает тему оформления в файле настроек TileMap: light или dark.
param(
    [ValidateSet("light", "dark")]
    [string]$Theme = "light"
)

$path = Join-Path $env:LOCALAPPDATA 'TileMapLite\settings.json'

$value = if ($Theme -eq "dark") { 1 } else { 0 }

if (-not (Test-Path $path)) {
    # Файла ещё нет: приложение дополнит недостающее значениями по умолчанию.
    $folder = Split-Path $path -Parent
    if (-not (Test-Path $folder)) {
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
    }

    "{`n  `"Theme`": $value`n}" | Set-Content $path -Encoding UTF8
    Write-Output "created theme=$Theme file=$path"
    return
}

$json = Get-Content $path -Raw -Encoding UTF8 | ConvertFrom-Json
$json.Theme = $value
$json | ConvertTo-Json -Depth 10 | Set-Content $path -Encoding UTF8

Write-Output "theme=$Theme file=$path"
