param(
    [switch]$SkipMatrix
)

$ErrorActionPreference = "Stop"

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Push-Location $repoRoot

$tmpDir = Join-Path $env:TEMP ("sss_verify_" + $PID)
New-Item -ItemType Directory -Path $tmpDir -Force | Out-Null

$passed = 0
$failed = 0

function Record-Check {
    param(
        [string]$Name,
        [bool]$Condition,
        [string]$Detail = ""
    )
    if ($Condition) {
        $script:passed++
        Write-Host "[PASS] $Name" -ForegroundColor Green
    } else {
        $script:failed++
        Write-Host "[FAIL] $Name" -ForegroundColor Red
        if (-not [string]::IsNullOrEmpty($Detail)) {
            Write-Host "       $Detail" -ForegroundColor Yellow
        }
    }
}

try {
    # 1. Locate Unity Editor & Roslyn
    $unityVersion = "2022.3.22f1"
    $pvPath = Join-Path $repoRoot "ProjectSettings\ProjectVersion.txt"
    if (Test-Path $pvPath) {
        $pvLine = Select-String -Path $pvPath -Pattern "m_EditorVersion:\s*(\S+)" | Select-Object -First 1
        if ($pvLine -and $pvLine.Matches.Count -gt 0) {
            $unityVersion = $pvLine.Matches[0].Groups[1].Value
        }
    }

    $unityData = "C:\Program Files\Unity\Hub\Editor\$unityVersion\Editor\Data"
    $dotnetExe = Join-Path $unityData "NetCoreRuntime\dotnet.exe"
    $cscDll = Join-Path $unityData "DotNetSdkRoslyn\csc.dll"

    if (-not (Test-Path $dotnetExe) -or -not (Test-Path $cscDll)) {
        throw "Unity Roslyn compiler not found at: $unityData"
    }

    # 2. Locate Bee .dag rsp directory
    $beeArtifacts = Join-Path $repoRoot "Library\Bee\artifacts"
    $dagDir = Get-ChildItem -Path $beeArtifacts -Directory -Filter "*.dag" -ErrorAction SilentlyContinue |
        Where-Object {
            (Test-Path (Join-Path $_.FullName "Assembly-CSharp.rsp")) -and
            (Test-Path (Join-Path $_.FullName "Assembly-CSharp-Editor.rsp"))
        } |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1

    if (-not $dagDir) {
        throw "Could not find Library/Bee/artifacts/*.dag containing Assembly-CSharp.rsp and Assembly-CSharp-Editor.rsp."
    }

    $runtimeRsp = Join-Path $dagDir.FullName "Assembly-CSharp.rsp"
    $runtimeRsp2 = Join-Path $dagDir.FullName "Assembly-CSharp.rsp2"
    $editorRsp = Join-Path $dagDir.FullName "Assembly-CSharp-Editor.rsp"
    $editorRsp2 = Join-Path $dagDir.FullName "Assembly-CSharp-Editor.rsp2"

    $sssRoot = Join-Path $repoRoot "Assets\Appletea's Item\Stage Sync System"

    function Get-SanitizedRspLines {
        param(
            [string]$BaseRspPath,
            [bool]$IsEditorRsp,
            [string]$RuntimeRefOverride = ""
        )
        $lines = Get-Content $BaseRspPath | ForEach-Object {
            if (-not [string]::IsNullOrEmpty($RuntimeRefOverride) -and $_ -match '^-r:".*Assembly-CSharp\.ref\.dll"$') {
                "-r:`"$RuntimeRefOverride`""
            } elseif ($_ -match '^"(Assets/[^"]+\.cs)"$') {
                $candPath = Join-Path $repoRoot ($Matches[1].Replace('/', '\'))
                if (Test-Path $candPath) { $_ }
            } else {
                $_
            }
        }
        $existingText = $lines -join "`n"
        $extraLines = @()
        Get-ChildItem -Path $sssRoot -Recurse -Filter "*.cs" | ForEach-Object {
            $isEdFile = $_.FullName -match "\\Editor\\"
            if ($isEdFile -eq $IsEditorRsp) {
                $relPath = $_.FullName.Substring($repoRoot.Length + 1).Replace('\', '/')
                if ($existingText -notmatch [regex]::Escape($relPath)) {
                    $extraLines += "`"$relPath`""
                }
            }
        }
        return @($lines) + $extraLines
    }

    # --- Layer 1: Exact Unity Roslyn C# Compilation ---
    $rtOut = Join-Path $tmpDir "Assembly-CSharp.dll"
    $rtRef = Join-Path $tmpDir "Assembly-CSharp.ref.dll"
    $rtPdb = Join-Path $tmpDir "Assembly-CSharp.pdb"

    $rtRspTmp = Join-Path $tmpDir "Assembly-CSharp.sanitized.rsp"
    $baseRtLines = Get-SanitizedRspLines -BaseRspPath $runtimeRsp -IsEditorRsp $false
    $baseRtLines | Set-Content -Path $rtRspTmp -Encoding UTF8

    $rtArgs = @("exec", $cscDll, "/nostdlib", "/noconfig", "@$rtRspTmp", "@$runtimeRsp2", "/out:$rtOut", "/refout:$rtRef", "/pdb:$rtPdb")
    $rtOutput = & $dotnetExe @rtArgs 2>&1
    $rtErrors = $rtOutput | Where-Object { $_ -match ": error CS\d+:" }
    Record-Check -Name "Layer 1a: Assembly-CSharp.dll (Runtime) Roslyn compile" -Condition ($LASTEXITCODE -eq 0) -Detail ($rtErrors -join "`n       ")

    # Compile Assembly-CSharp-Editor against our freshly built Assembly-CSharp.ref.dll
    $edRspTmp = Join-Path $tmpDir "Assembly-CSharp-Editor.sanitized.rsp"
    $edRspLines = Get-SanitizedRspLines -BaseRspPath $editorRsp -IsEditorRsp $true -RuntimeRefOverride $rtRef
    $edRspLines | Set-Content -Path $edRspTmp -Encoding UTF8

    $edOut = Join-Path $tmpDir "Assembly-CSharp-Editor.dll"
    $edRef = Join-Path $tmpDir "Assembly-CSharp-Editor.ref.dll"
    $edPdb = Join-Path $tmpDir "Assembly-CSharp-Editor.pdb"

    $edArgs = @("exec", $cscDll, "/nostdlib", "/noconfig", "@$edRspTmp", "@$editorRsp2", "/out:$edOut", "/refout:$edRef", "/pdb:$edPdb")
    $edOutput = & $dotnetExe @edArgs 2>&1
    $edErrors = $edOutput | Where-Object { $_ -match ": error CS\d+:" }
    Record-Check -Name "Layer 1b: Assembly-CSharp-Editor.dll (Editor) Roslyn compile" -Condition ($LASTEXITCODE -eq 0) -Detail ($edErrors -join "`n       ")

    # 4-define matrix on Assembly-CSharp
    if (-not $SkipMatrix) {
        $combos = @(
            @{ Name = "YAMA=ON,  IWA=ON "; Yama = $true;  Iwa = $true  },
            @{ Name = "YAMA=ON,  IWA=OFF"; Yama = $true;  Iwa = $false },
            @{ Name = "YAMA=OFF, IWA=ON "; Yama = $false; Iwa = $true  },
            @{ Name = "YAMA=OFF, IWA=OFF"; Yama = $false; Iwa = $false }
        )
        foreach ($c in $combos) {
            $tag = ($c.Name -replace "[^A-Za-z0-9]", "_")
            $mRsp = Join-Path $tmpDir "rt_$tag.rsp"
            $mLines = $baseRtLines | Where-Object {
                ($_ -ne "-define:SSS_YAMAPLAYER") -and ($_ -ne "-define:SSS_IWASYNC")
            }
            if ($c.Yama) { $mLines += "-define:SSS_YAMAPLAYER" }
            if ($c.Iwa)  { $mLines += "-define:SSS_IWASYNC" }
            $mLines | Set-Content -Path $mRsp -Encoding UTF8

            $mOut = Join-Path $tmpDir "rt_$tag.dll"
            $mRef = Join-Path $tmpDir "rt_$tag.ref.dll"
            $mPdb = Join-Path $tmpDir "rt_$tag.pdb"
            $mArgs = @("exec", $cscDll, "/nostdlib", "/noconfig", "@$mRsp", "@$runtimeRsp2", "/out:$mOut", "/refout:$mRef", "/pdb:$mPdb")
            $mOutput = & $dotnetExe @mArgs 2>&1
            $mErrors = $mOutput | Where-Object { $_ -match ": error CS\d+:" }
            Record-Check -Name "Layer 1c: Define Matrix [$($c.Name)]" -Condition ($LASTEXITCODE -eq 0) -Detail ($mErrors -join "`n       ")
        }
    }

    # --- Layer 2: UdonSharp & Project Static Guardrails ---
    $missingAssets = @()
    $linqHits = @()
    $tryCatchHits = @()

    Get-ChildItem -Path $sssRoot -Recurse -Filter "*.cs" | Where-Object { $_.FullName -notmatch "\\Editor\\" } | ForEach-Object {
        $content = Get-Content $_.FullName -Raw
        if ($content -match ":\s*UdonSharpBehaviour\b") {
            $assetPath = [System.IO.Path]::ChangeExtension($_.FullName, ".asset")
            if (-not (Test-Path $assetPath)) {
                $missingAssets += $_.Name
            }
            if ($content -match "using System\.Linq;") {
                $linqHits += $_.Name
            }
            if ($content -match "\btry\s*\{") {
                $tryCatchHits += $_.Name
            }
        }
    }

    Record-Check -Name "Layer 2a: All UdonSharpBehaviour .cs have matching .asset" -Condition ($missingAssets.Count -eq 0) -Detail ("Missing: " + ($missingAssets -join ", "))
    Record-Check -Name "Layer 2b: Zero 'using System.Linq;' in UdonSharp scripts" -Condition ($linqHits.Count -eq 0) -Detail ("Found in: " + ($linqHits -join ", "))
    Record-Check -Name "Layer 2c: Zero 'try/catch' in UdonSharp scripts" -Condition ($tryCatchHits.Count -eq 0) -Detail ("Found in: " + ($tryCatchHits -join ", "))

    $versionDir = Get-ChildItem -Path $sssRoot -Directory | Where-Object {
        $_.Name -ne "Test" -and (Test-Path (Join-Path $_.FullName "Script\SSSCore.cs"))
    } | Select-Object -First 1
    if (-not $versionDir) {
        throw "Could not resolve version directory containing Script\SSSCore.cs under $sssRoot"
    }

    $corePath = Join-Path $versionDir.FullName "Script\SSSCore.cs"
    $coreContent = Get-Content $corePath -Raw
    $hasUpdate = $coreContent -match "void (Update|LateUpdate|FixedUpdate)\s*\("
    $hasYamaPlayingGuard = $coreContent -match "IsUsingYamaPlayer\(\) && !IsVideoPlayerPlaying\(\)"
    Record-Check -Name "Layer 2d: SSSCore.cs has zero Update/LateUpdate/FixedUpdate" -Condition (-not $hasUpdate)
    Record-Check -Name "Layer 2e: SSSCore.cs has zero accidental YamaPlayer !IsVideoPlayerPlaying() guard" -Condition (-not $hasYamaPlayingGuard)

    $editorDir = Join-Path $versionDir.FullName "Editor"
    $editorFiles = Get-ChildItem -Path $editorDir -Recurse -Filter "*.cs" | Where-Object { $_.Name -ne "AutomatedVerificationTests.cs" }
    $editorContent = ($editorFiles | ForEach-Object { Get-Content $_.FullName -Raw }) -join "`n"
    $hasBuildGuard = $editorContent -match "BuildPipeline\.isBuildingPlayer"
    $hasForbiddenUiGen = ($editorContent -match "CreateUIElement\(") -or ($editorContent -match "BuildPerformerCanvasHierarchy\(") -or ($editorContent -match "SaveOpenScenes\(")
    $hasTestCoupling = ($editorContent -match "SSSDelayDebugMonitor|SSSRuntimeVerificationSuite|SSSMechanicalSyncTrigger|AutomatedVerificationTests|TestRigSetup|SSSRttShadowMonitor|SSSApiSurfaceDump")
    Record-Check -Name "Layer 2f: Editor scripts guard build-time AddUdonSharpComponent" -Condition $hasBuildGuard
    Record-Check -Name "Layer 2g: Editor scripts keep non-destructive UI policy" -Condition (-not $hasForbiddenUiGen)
    Record-Check -Name "Layer 2h: $($versionDir.Name)/Editor has zero references to Test/ suite" -Condition (-not $hasTestCoupling)

    Write-Host ""
    Write-Host "Summary: $passed Passed, $failed Failed." -ForegroundColor Cyan
    if ($failed -gt 0) {
        exit 1
    }
    exit 0
}
finally {
    Remove-Item -Path $tmpDir -Recurse -Force -ErrorAction SilentlyContinue
    Pop-Location
}
