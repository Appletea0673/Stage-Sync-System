param(
    [Parameter(Mandatory = $true)]
    [string]$VideoPath,
    [double]$StartSec = 0.0,
    [double]$DurationSec = 12.0,
    [string]$OutDir = "Temp\measurement_frames"
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path $VideoPath)) {
    Write-Error "Video file not found: $VideoPath"
    exit 1
}

$ffprobe = Get-Command ffprobe -ErrorAction SilentlyContinue
$ffmpeg = Get-Command ffmpeg -ErrorAction SilentlyContinue
if (-not $ffprobe -or -not $ffmpeg) {
    Write-Error "ffprobe and ffmpeg are required in PATH."
    exit 1
}

if (-not (Test-Path $OutDir)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

# 1. ストリームメタデータ検査（CFR / FPS）
$streamInfo = & $ffprobe.Source -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,avg_frame_rate -of default=noprint_wrappers=1 $VideoPath
Write-Host "=== Video Stream Info ===" -ForegroundColor Cyan
$streamInfo | ForEach-Object { Write-Host "  $_" }

$rVal = if ($rRateLine -match "^r_frame_rate=(.+)$") { $Matches[1] } else { "" }
$avgVal = if ($avgRateLine -match "^avg_frame_rate=(.+)$") { $Matches[1] } else { "" }
$expectedFps = 60.0
if ($rVal -match "^(\d+)/(\d+)$" -and [double]$Matches[2] -gt 0) {
    $expectedFps = [double]$Matches[1] / [double]$Matches[2]
}
$expectedFrameMs = 1000.0 / $expectedFps
$isVfrWarn = ($rVal -ne $avgVal)
if ($isVfrWarn) {
    Write-Host "[WARN] r_frame_rate != avg_frame_rate (VFR の可能性あり): $rVal vs $avgVal" -ForegroundColor Yellow
}

# 2. 区間内フレーム PTS 抽出とドロップフレーム検査
$endSec = $StartSec + $DurationSec
$intervalArg = "{0:F3}%{1:F3}" -f $StartSec, $endSec
$ptsLines = & $ffprobe.Source -v error -select_streams v:0 -read_intervals $intervalArg -show_entries frame=pkt_pts_time -of csv=p=0 $VideoPath

$csvRows = New-Object System.Collections.Generic.List[string]
$csvRows.Add("frame_index,pts_ms,delta_ms,dropped_flag")

$idx = 0
$prevPtsMs = $null
$droppedCount = 0
foreach ($p in $ptsLines) {
    if ([string]::IsNullOrWhiteSpace($p)) { continue }
    $ptsMs = [double]$p * 1000.0
    if ($ptsMs -lt ($StartSec * 1000.0 - 1.0) -or $ptsMs -gt ($endSec * 1000.0 + 1.0)) { continue }

    $idx++
    $deltaMs = if ($null -eq $prevPtsMs) { $expectedFrameMs } else { $ptsMs - $prevPtsMs }
    $isDropped = ($null -ne $prevPtsMs) -and ($deltaMs -gt ($expectedFrameMs * 1.5))
    if ($isDropped) { $droppedCount++ }
    $csvRows.Add(("{0},{1:F2},{2:F2},{3}" -f $idx, $ptsMs, $deltaMs, $isDropped))
    $prevPtsMs = $ptsMs
}

$csvPath = Join-Path $OutDir "frames_pts.csv"
$csvRows | Set-Content -Path $csvPath -Encoding UTF8

# 3. PNG フレーム連番書き出し
$outPattern = Join-Path $OutDir "frame_%05d.png"
& $ffmpeg.Source -y -loglevel error -ss $StartSec -t $DurationSec -i $VideoPath -vsync passthrough $outPattern
if ($LASTEXITCODE -ne 0) {
    Write-Error "ffmpeg frame extraction failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

Write-Host "[OK] Extracted $idx frames to $OutDir (PTS CSV: $csvPath)" -ForegroundColor Green
if ($droppedCount -gt 0) {
    Write-Host "[WARN] Detected $droppedCount frame interval(s) > 1.5x expected (${expectedFrameMs:F2} ms). Use frames_pts.csv PTS values instead of raw frame index!" -ForegroundColor Yellow
} else {
    Write-Host "[OK] Zero dropped frames detected (expected ~${expectedFrameMs:F2} ms/frame)." -ForegroundColor Green
}
