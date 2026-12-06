param(
    [string]$LogPath = "$env:LOCALAPPDATA\Unity\Editor\Editor.log",
    [int]$TailLines = 500
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $LogPath)) {
    Write-Host "[ERROR] Editor.log not found at: $LogPath" -ForegroundColor Red
    exit 1
}

$info = Get-Item $LogPath
$lines = Get-Content $LogPath
$total = $lines.Count
$start = [Math]::Max(0, $total - $TailLines)
$tail = $lines[$start..($total - 1)]

Write-Host "=== Unity Editor.log Summary ===" -ForegroundColor Cyan
Write-Host ("Path         : " + $info.FullName)
Write-Host ("LastWriteTime: " + $info.LastWriteTime)
Write-Host ("Size (bytes) : " + $info.Length)
Write-Host ("Total Lines  : " + $total + " (inspecting last " + ($total - $start) + " lines)")
Write-Host ""

$compileLines = $tail | Select-String -Pattern "Compile of \d+ scripts finished|Build Finished"
if ($compileLines) {
    Write-Host "--- Recent Compile / Build Status ---" -ForegroundColor Yellow
    $compileLines | Select-Object -Last 5 | ForEach-Object { Write-Host $_.Line.Trim() }
    Write-Host ""
}

$errors = $tail | Select-String -Pattern "error CS\d+|\[<color=#FF00FF>UdonSharp</color>\]|MissingReferenceException|NullReferenceException|UdonVMException|Compilation failed"
if ($errors) {
    Write-Host "--- Recent Errors / Exceptions ---" -ForegroundColor Red
    $errors | ForEach-Object { Write-Host $_.Line.Trim() }
} else {
    Write-Host "[OK] No C# / UdonSharp / Exception errors found in the last $TailLines lines." -ForegroundColor Green
}
