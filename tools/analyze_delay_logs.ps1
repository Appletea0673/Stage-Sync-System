param(
    [string]$LogPath = "",
    [string]$OutReportPath = ""
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrEmpty($LogPath)) {
    $vrcLogDir = Join-Path $env:USERPROFILE "AppData\LocalLow\VRChat\VRChat"
    if (Test-Path $vrcLogDir) {
        $latest = Get-ChildItem -Path $vrcLogDir -Filter "output_log_*.txt" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($latest) { $LogPath = $latest.FullName }
    }
}

if ([string]::IsNullOrEmpty($LogPath) -or -not (Test-Path $LogPath)) {
    Write-Error "Log file not found: $LogPath"
    exit 1
}

function Get-MetricStats {
    param([double[]]$Values)
    if (-not $Values -or $Values.Count -eq 0) {
        return "N=0"
    }
    $sorted = $Values | Sort-Object
    $n = $sorted.Count
    $min = $sorted[0]
    $max = $sorted[$n - 1]
    $med = if ($n % 2 -eq 1) { $sorted[[int]($n / 2)] } else { ($sorted[($n / 2) - 1] + $sorted[$n / 2]) * 0.5 }
    $p95Idx = [Math]::Min($n - 1, [Math]::Max(0, [int][Math]::Ceiling(0.95 * $n) - 1))
    $p95 = $sorted[$p95Idx]
    return ("N={0} Min={1:F1} Med={2:F1} P95={3:F1} Max={4:F1}" -f $n, $min, $med, $p95, $max)
}

$lines = Get-Content -Path $LogPath
$delayLines = $lines | Where-Object { $_ -match "\[SSS-Delay\]" }
$beaconLines = $lines | Where-Object { $_ -match "\[SSS-Beacon\]" }
$rtSummaryLines = $lines | Where-Object { $_ -match "\[SSS-RT-SUMMARY\]" }

$simDelays = New-Object System.Collections.Generic.List[double]
$finalDelays = New-Object System.Collections.Generic.List[double]
$rtts = New-Object System.Collections.Generic.List[double]
$rttVars = New-Object System.Collections.Generic.List[double]
$estDs = New-Object System.Collections.Generic.List[double]
$estDAs = New-Object System.Collections.Generic.List[double]
$estLs = New-Object System.Collections.Generic.List[double]
$offOp = New-Object System.Collections.Generic.List[double]
$offA = New-Object System.Collections.Generic.List[double]
$offB = New-Object System.Collections.Generic.List[double]
$offC = New-Object System.Collections.Generic.List[double]
$seekErrs = New-Object System.Collections.Generic.List[double]
$caseEvents = @{}

$inStage = $false
$midStageLogCount = 0

foreach ($line in $delayLines) {
    if ($line -match "Ev=StageStart") { $inStage = $true; continue }
    if ($line -match "Ev=StageEnd") { $inStage = $false; continue }
    if ($inStage) { $midStageLogCount++ }

    if ($line -match "SimDelay=([-\d\.]+)") { $v = [double]$Matches[1]; if ($v -ge 0) { $simDelays.Add($v) } }
    if ($line -match "FinalDelay=([-\d\.]+)") { $v = [double]$Matches[1]; if ($v -ge 0) { $finalDelays.Add($v) } }
    if ($line -match "Rtt=([-\d\.]+)") { $v = [double]$Matches[1]; if ($v -ge 0) { $rtts.Add($v) } }
    if ($line -match "RttVar=([-\d\.]+)") { $v = [double]$Matches[1]; if ($v -ge 0) { $rttVars.Add($v) } }
    if ($line -match "Est_d=([-\d\.]+)") { $estDs.Add([double]$Matches[1]) }
    if ($line -match "Est_dA=([-\d\.]+)") { $estDAs.Add([double]$Matches[1]) }
    if ($line -match "Est_L=([-\d\.]+)") { $v = [double]$Matches[1]; if ($v -ge 0) { $estLs.Add($v) } }
    if ($line -match "Offset=([-\d\.]+)") { $offOp.Add([double]$Matches[1]) }
    if ($line -match "ShadowOffsetA=([-\d\.]+)") { $offA.Add([double]$Matches[1]) }
    if ($line -match "ShadowOffsetB=([-\d\.]+)") { $offB.Add([double]$Matches[1]) }
    if ($line -match "ShadowOffsetC=([-\d\.]+)") { $offC.Add([double]$Matches[1]) }
    if ($line -match "SeekErr=([-\d\.]+)") { $seekErrs.Add([double]$Matches[1]) }
    if ($line -match "CaseName=([^\s]+)") {
        $cName = $Matches[1]
        if (-not $caseEvents.ContainsKey($cName)) { $caseEvents[$cName] = 0 }
        $caseEvents[$cName]++
    }
}

$report = @()
$report += "# SSS Delay Log Analysis Report"
$report += "- Source: ``$LogPath``"
$report += "- [SSS-Delay] events: $($delayLines.Count) | Mid-stage [SSS-Delay] logs (must be 0): **$midStageLogCount**"
$report += ""
$report += "## API Probe Summary (§5.1)"
$report += "- ``Networking.SimulationTime`` delay (ms): $(Get-MetricStats $simDelays.ToArray())"
$report += "- ``Stats.FinalDelay`` (ms): $(Get-MetricStats $finalDelays.ToArray())"
$report += "- ``Stats.RoundTripTime`` (ms): $(Get-MetricStats $rtts.ToArray())"
$report += "- ``Stats.RoundTripVariance``: $(Get-MetricStats $rttVars.ToArray())"
$report += ""
$report += "## Estimator & Shadow Offset Comparison (§5.2 / §7.1)"
$report += "- ``Est_d`` (Legacy Min3, ms): $(Get-MetricStats $estDs.ToArray())"
$report += "- ``Est_dA`` (Method A Med9, ms): $(Get-MetricStats $estDAs.ToArray())"
$report += "- ``Est_L`` (SimulationTime Med9, ms): $(Get-MetricStats $estLs.ToArray())"
$report += "- ``Offset`` (Applied, ms): $(Get-MetricStats $offOp.ToArray())"
$report += "- ``ShadowOffsetA`` (ms): $(Get-MetricStats $offA.ToArray())"
$report += "- ``ShadowOffsetB`` (ms): $(Get-MetricStats $offB.ToArray())"
$report += "- ``ShadowOffsetC`` (ms): $(Get-MetricStats $offC.ToArray())"
$report += "- ``SeekErr`` (VideoT - TargetT, ms): $(Get-MetricStats $seekErrs.ToArray())"

if ($caseEvents.Count -gt 0) {
    $report += ""
    $report += "## Case-by-Case Event Counts"
    foreach ($k in ($caseEvents.Keys | Sort-Object)) {
        $report += "- ``$k``: $($caseEvents[$k]) events"
    }
}

if ($rtSummaryLines.Count -gt 0) {
    $report += ""
    $report += "## Runtime Verification Summary"
    foreach ($s in $rtSummaryLines) { $report += "- $s" }
}

$verifyLines = $delayLines | Where-Object { $_ -match "Ev=VerifySummary" }
if ($beaconLines.Count -gt 0 -or $verifyLines.Count -gt 0) {
    $report += ""
    $report += "## Beacon Assignment & Load Offload Verification"
    $report += "- ``[SSS-Beacon]`` slot-change events: $($beaconLines.Count)"
    foreach ($b in $beaconLines) {
        $report += "  - $b"
    }
    foreach ($v in $verifyLines) {
        $report += "- VerifySummary: $v"
    }
}

$text = $report -join "`r`n"
Write-Output $text

if (-not [string]::IsNullOrEmpty($OutReportPath)) {
    $text | Set-Content -Path $OutReportPath -Encoding UTF8
    Write-Host "[OK] Saved analysis report to: $OutReportPath" -ForegroundColor Green
}
