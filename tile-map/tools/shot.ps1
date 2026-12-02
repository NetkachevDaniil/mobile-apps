# Стенд для проверки окна TileMap: запускает приложение, выполняет сценарий
# (нажатия, клики, снимки) и сохраняет картинки. Окно рисуется через
# PrintWindow, поэтому его не нужно выводить на передний план.
param(
    [string]$Exe = "",
    [string]$Out = "v2-shot.png",
    [int]$Wait = 14,
    [switch]$KeepOpen,
    [string]$Script = ""
)

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms

Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class WindowApi
{
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left; public int Top; public int Right; public int Bottom; }
}
"@

[void][WindowApi]::SetProcessDPIAware()

$leftButtonDown = 0x0002
$leftButtonUp = 0x0004

function Get-WindowRect([IntPtr]$window) {
    $rect = New-Object WindowApi+Rect
    [void][WindowApi]::GetWindowRect($window, [ref]$rect)
    return $rect
}

function Save-Shot([IntPtr]$window, [string]$file) {
    $rect = Get-WindowRect $window
    $width = $rect.Right - $rect.Left
    $height = $rect.Bottom - $rect.Top

    $bitmap = New-Object System.Drawing.Bitmap $width, $height
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $hdc = $graphics.GetHdc()
    [void][WindowApi]::PrintWindow($window, $hdc, 2)
    $graphics.ReleaseHdc($hdc)
    $graphics.Dispose()
    $bitmap.Save((Join-Path (Get-Location) $file), [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    Write-Output "shot=$file"
}

function Invoke-Click([IntPtr]$window, [double]$fx, [double]$fy) {
    # Окно должно быть сверху: иначе щелчок достанется тому, что его перекрывает.
    [void][WindowApi]::SetForegroundWindow($window)
    Start-Sleep -Milliseconds 120
    $rect = Get-WindowRect $window
    $x = [int]($rect.Left + (($rect.Right - $rect.Left) * $fx))
    $y = [int]($rect.Top + (($rect.Bottom - $rect.Top) * $fy))
    [void][WindowApi]::SetCursorPos($x, $y)
    Start-Sleep -Milliseconds 150
    [WindowApi]::mouse_event($leftButtonDown, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [WindowApi]::mouse_event($leftButtonUp, 0, 0, 0, [UIntPtr]::Zero)
}

function Invoke-Key([IntPtr]$window, [int]$virtualKey) {
    $keyDown = 0x0100
    $keyUp = 0x0101
    [void][WindowApi]::PostMessage($window, $keyDown, [IntPtr]$virtualKey, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [void][WindowApi]::PostMessage($window, $keyUp, [IntPtr]$virtualKey, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 300
}

function Invoke-Text([IntPtr]$window, [string]$text) {
    $charMessage = 0x0102
    foreach ($symbol in $text.ToCharArray()) {
        [void][WindowApi]::PostMessage($window, $charMessage, [IntPtr][int]$symbol, [IntPtr]::Zero)
        Start-Sleep -Milliseconds 40
    }

    Start-Sleep -Milliseconds 250
}

function Invoke-Move([IntPtr]$window, [double]$fx, [double]$fy) {
    [void][WindowApi]::SetForegroundWindow($window)
    Start-Sleep -Milliseconds 120
    $rect = Get-WindowRect $window
    [void][WindowApi]::SetCursorPos(($rect.Left + [int](($rect.Right - $rect.Left) * $fx)), ($rect.Top + [int](($rect.Bottom - $rect.Top) * $fy)))
    Start-Sleep -Milliseconds 300
}

function Invoke-Wheel([IntPtr]$window, [int]$dx, [int]$dy, [int]$notches) {
    $wheel = 0x0800
    # Без фокуса колесо уходит в чужое окно: сначала поднимаем приложение.
    [void][WindowApi]::SetForegroundWindow($window)
    Start-Sleep -Milliseconds 120
    $rect = Get-WindowRect $window
    [void][WindowApi]::SetCursorPos(($rect.Left + $dx), ($rect.Top + $dy))
    Start-Sleep -Milliseconds 150
    [WindowApi]::mouse_event($wheel, 0, 0, ($notches * 120), [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 400
}

function Invoke-ClickPixels([IntPtr]$window, [int]$dx, [int]$dy) {
    [void][WindowApi]::SetForegroundWindow($window)
    Start-Sleep -Milliseconds 120
    $rect = Get-WindowRect $window
    [void][WindowApi]::SetCursorPos(($rect.Left + $dx), ($rect.Top + $dy))
    Start-Sleep -Milliseconds 150
    [WindowApi]::mouse_event($leftButtonDown, 0, 0, 0, [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 60
    [WindowApi]::mouse_event($leftButtonUp, 0, 0, 0, [UIntPtr]::Zero)
}

Get-Process -Name TileMap -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

if (-not $Exe) {
    $Exe = (Get-ChildItem -Path "v2\src\TileMap.Desktop\bin" -Recurse -Filter "TileMap.exe" |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1).FullName
}

$process = Start-Process -FilePath $Exe -PassThru
$watch = [Diagnostics.Stopwatch]::StartNew()
$handle = [IntPtr]::Zero

while ($watch.Elapsed.TotalSeconds -lt $Wait -and $handle -eq [IntPtr]::Zero) {
    Start-Sleep -Milliseconds 400

    if ($process.HasExited) {
        Write-Output "exited code=$($process.ExitCode)"
        return
    }

    $process.Refresh()
    $handle = $process.MainWindowHandle
}

if ($handle -eq [IntPtr]::Zero) {
    Write-Output "no window pid=$($process.Id)"
    return
}

# Карта грузится из сети: даём окну время дорисоваться.
Start-Sleep -Seconds 6
[void][WindowApi]::SetForegroundWindow($handle)
Start-Sleep -Milliseconds 600

if (-not $Script) {
    Save-Shot $handle $Out
}
else {
    foreach ($step in $Script.Split('|')) {
        if (-not $step) { continue }

        $parts = $step.Split(':', 2)
        $action = $parts[0].Trim()
        $value = if ($parts.Count -gt 1) { $parts[1] } else { "" }

        switch ($action) {
            "shot" { Save-Shot $handle $value }
            "wait" { Start-Sleep -Seconds ([double]$value) }
            "key" { [System.Windows.Forms.SendKeys]::SendWait($value); Start-Sleep -Milliseconds 400 }
            "vkey" { Invoke-Key $handle ([Convert]::ToInt32($value, 16)) }
            "click" {
                $xy = $value.Split(',')
                Invoke-Click $handle ([double]$xy[0]) ([double]$xy[1])
                Start-Sleep -Milliseconds 500
            }
            "clickpx" {
                $xy = $value.Split(',')
                Invoke-ClickPixels $handle ([int]$xy[0]) ([int]$xy[1])
                Start-Sleep -Milliseconds 500
            }
            "move" {
                # move:X,Y — навести курсор, не нажимая кнопку.
                $xy = $value.Split(',')
                Invoke-Move $handle ([double]$xy[0]) ([double]$xy[1])
            }
            "type" { Invoke-Text $handle $value }
            "wheel" {
                # wheel:X,Y,NOTCHES — прокрутка в точке окна (отрицательное значение — вниз).
                $parts = $value.Split(',')
                Invoke-Wheel $handle ([int]$parts[0]) ([int]$parts[1]) ([int]$parts[2])
            }
            default { Write-Output "unknown=$action" }
        }
    }
}

if (-not $KeepOpen) {
    [void]$process.CloseMainWindow()
}

Write-Output "pid=$($process.Id) done"
