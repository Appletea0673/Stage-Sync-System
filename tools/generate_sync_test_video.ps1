param(
    [string]$OutputPath = "Temp\sss_sync_test_60fps_allintra.mp4",
    [int]$DurationSeconds = 30,
    [int]$Width = 1280,
    [int]$Height = 720,
    [int]$Fps = 60,
    [switch]$IncludeBeep
)

$ErrorActionPreference = "Stop"

$ffmpeg = Get-Command ffmpeg -ErrorAction SilentlyContinue
if (-not $ffmpeg) {
    Write-Error "ffmpeg not found in PATH."
    exit 1
}

$outDir = Split-Path -Parent $OutputPath
if (-not [string]::IsNullOrEmpty($outDir) -and -not (Test-Path $outDir)) {
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
}

# 1秒ごと（60フレームごと）に先頭2フレームを白フラッシュ + 下部にフレーム番号の12bitバイナリバーを描画（drawtext非搭載ffmpegでも動作）
$vfParts = @(
    "drawbox=x=0:y=0:w=iw:h=ih:color=white@1.0:t=fill:enable='lt(mod(n\,$Fps)\,2)'"
)
for ($bit = 0; $bit -lt 12; $bit++) {
    $mask = 1 -shl $bit
    $bx = 80 + ((11 - $bit) * 92)
    $vfParts += "drawbox=x=${bx}:y=580:w=76:h=76:color=yellow@1.0:t=fill:enable='bitand(n\,$mask)'"
}
$vf = $vfParts -join ","

$args = @(
    "-y",
    "-f", "lavfi",
    "-i", "color=c=0x10141C:s=${Width}x${Height}:r=${Fps}:d=${DurationSeconds}"
)

if ($IncludeBeep) {
    $args += @("-f", "lavfi", "-i", "sine=frequency=1000:sample_rate=48000:duration=${DurationSeconds}")
} else {
    $args += @("-f", "lavfi", "-i", "anullsrc=channel_layout=stereo:sample_rate=48000")
}

$args += @(
    "-vf", $vf,
    "-c:v", "libx264",
    "-preset", "fast",
    "-crf", "18",
    "-g", "1",
    "-keyint_min", "1",
    "-bf", "0",
    "-pix_fmt", "yuv420p",
    "-r", "$Fps",
    "-c:a", "aac",
    "-b:a", "128k",
    "-shortest",
    $OutputPath
)

& $ffmpeg.Source @args
if ($LASTEXITCODE -ne 0) {
    Write-Error "ffmpeg exited with code $LASTEXITCODE"
    exit $LASTEXITCODE
}

Write-Host "[OK] Generated All-Intra ${Fps}fps sync test video: $OutputPath" -ForegroundColor Green
