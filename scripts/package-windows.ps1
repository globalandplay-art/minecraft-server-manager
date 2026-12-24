param(
    [string]$OutputDir = "dist\MSL-Windows-x64",
    [string]$ZipPath = "",
    [string]$VersionTag = "",
    [string]$DotnetExe = "dotnet",
    [string]$JavaHome = "",
    [switch]$SelfContained,
    [switch]$Offline,
    [switch]$SkipJavaBuild,
    [switch]$SkipBundleRuntime,
    [string]$InstallerRuntimeZip = "",
    [string]$MakeNsis = "makensis",
    [string]$BuildNumber = "",
    [switch]$NoZip
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

if ([string]::IsNullOrWhiteSpace($VersionTag)) {
    $VersionTag = Get-Date -Format "yyyy-MM-dd_HH-mm"
}
if ([string]::IsNullOrWhiteSpace($ZipPath)) {
    $ZipPath = "dist\MSL-Windows-x64-$VersionTag.zip"
}

if ($InstallerRuntimeZip) { $SelfContained = $true; $InstallerRuntimeZip = (Resolve-Path -LiteralPath $InstallerRuntimeZip).Path }
$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot
try {
    $outFull = [System.IO.Path]::GetFullPath((Join-Path $repoRoot $OutputDir))
    $zipFull = [System.IO.Path]::GetFullPath((Join-Path $repoRoot $ZipPath))
    $stageFull = [System.IO.Path]::GetFullPath((Join-Path (Split-Path -Parent $outFull) ("_stage-" + (Split-Path -Leaf $outFull))))

    function Resolve-DotnetSdkExe([string]$requested) {
        $candidates = @()
        if (-not [string]::IsNullOrWhiteSpace($requested) -and $requested -ne "dotnet") {
            $candidates += $requested
        }
        $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
        if ($cmd) { $candidates += $cmd.Source }
        $candidates += @(
            "$env:ProgramFiles\dotnet\dotnet.exe",
            "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe",
            "$env:USERPROFILE\.dotnet\dotnet.exe"
        )
        $brainRoot = Join-Path $env:USERPROFILE ".gemini\antigravity\brain"
        if (Test-Path $brainRoot) {
            $candidates += @(Get-ChildItem $brainRoot -Directory -ErrorAction SilentlyContinue | ForEach-Object {
                Join-Path $_.FullName "scratch\dotnet\dotnet.exe"
            })
        }

        foreach ($cand in ($candidates | Select-Object -Unique)) {
            if ([string]::IsNullOrWhiteSpace($cand) -or -not (Test-Path $cand)) { continue }
            $sdks = & $cand --list-sdks 2>$null
            if ($LASTEXITCODE -eq 0 -and $sdks) {
                return $cand
            }
        }
        throw "No .NET SDK found (checked PATH, Program Files, USERPROFILE\.dotnet, and local scratch SDK). Please install .NET 8 SDK or pass -DotnetExe <path>."
    }

    $resolvedDotnet = Resolve-DotnetSdkExe $DotnetExe
    Write-Host "Using .NET SDK: $resolvedDotnet" -ForegroundColor DarkGray

    if (-not $SkipJavaBuild) {
        Write-Host "[1/4] Building Java backend and running unit tests..." -ForegroundColor Cyan
        $gradleArgs = @(":core:test", ":app:fatJar", ":app:test", "--no-daemon")
        if ($Offline) { $gradleArgs += "--offline" }
        & .\gradlew.bat @gradleArgs
        if ($LASTEXITCODE -ne 0) { throw "Gradle build failed with exit code $LASTEXITCODE" }
    }

    $jarSource = Join-Path $repoRoot "app\build\libs\MSL.jar"
    if (-not (Test-Path $jarSource)) {
        throw "MSL.jar not found at $jarSource"
    }

    Write-Host "[2/4] Publishing WPF desktop executable to staging folder..." -ForegroundColor Cyan
    if (Test-Path $stageFull) {
        Remove-Item $stageFull -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $stageFull | Out-Null

    try {
        $csproj = Join-Path $repoRoot "windows-ui\Msl.Desktop.csproj"
        $updaterCsproj = Join-Path $repoRoot "windows-ui\Msl.Updater\Msl.Updater.csproj"
        if ($SelfContained) {
            & $resolvedDotnet publish $csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $stageFull
            if ($LASTEXITCODE -ne 0) { throw "dotnet publish desktop failed with exit code $LASTEXITCODE" }
            if (Test-Path $updaterCsproj) {
                & $resolvedDotnet publish $updaterCsproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $stageFull
            }
        } else {
            & $resolvedDotnet publish $csproj -c Release --no-self-contained -o $stageFull
            if ($LASTEXITCODE -ne 0) { throw "dotnet publish desktop failed with exit code $LASTEXITCODE" }
            if (Test-Path $updaterCsproj) {
                & $resolvedDotnet publish $updaterCsproj -c Release --no-self-contained -o $stageFull
            }
        }
        if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

        foreach ($trustFile in @("trust.json", "trust.json.sig")) {
            $trustSrc = Join-Path $repoRoot "trust-out\$trustFile"
            if (Test-Path $trustSrc) {
                Copy-Item $trustSrc (Join-Path $stageFull $trustFile) -Force
            }
        }

        if ($InstallerRuntimeZip) {
            $setup = Join-Path $repoRoot "dist\candidates\$VersionTag\MSL-Windows-x64-Setup.exe"
            & "$repoRoot\packaging\windows\Build-Offline.ps1" -RuntimeZip $InstallerRuntimeZip -Desktop $stageFull -Setup $setup -Version $VersionTag -Compiler $MakeNsis -Dotnet $resolvedDotnet -BuildNumber $BuildNumber
            return
        }
        Copy-Item $jarSource (Join-Path $stageFull "MSL.jar") -Force

        # Keep windows-ui\publish usable directly via double-click as well
        $devPublish = Join-Path $repoRoot "windows-ui\publish"
        if (Test-Path $devPublish) {
            Copy-Item $jarSource (Join-Path $devPublish "MSL.jar") -Force
        }

        if (-not $SkipBundleRuntime) {
            Write-Host "[3/4] Bundling trimmed Java 21 runtime via jlink..." -ForegroundColor Cyan
            $jlink = $null
            $jdkCandidates = @()
            if (-not [string]::IsNullOrWhiteSpace($JavaHome)) { $jdkCandidates += $JavaHome }
            if (-not [string]::IsNullOrWhiteSpace($env:JAVA_HOME)) { $jdkCandidates += $env:JAVA_HOME }
            $jdkCandidates += @(Get-ChildItem "$env:ProgramFiles\Eclipse Adoptium\jdk-21*" -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -ExpandProperty FullName)
            $jdkCandidates += @(Get-ChildItem "$env:ProgramFiles\Microsoft\jdk-21*" -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -ExpandProperty FullName)
            $jdkCandidates += @(Get-ChildItem "$env:ProgramFiles\Java\jdk-21*" -Directory -ErrorAction SilentlyContinue | Sort-Object Name -Descending | Select-Object -ExpandProperty FullName)

            foreach ($cand in $jdkCandidates) {
                if ([string]::IsNullOrWhiteSpace($cand)) { continue }
                $probe = Join-Path $cand "bin\jlink.exe"
                if (Test-Path $probe) { $jlink = $probe; break }
            }
            if (-not $jlink) {
                $cmd = Get-Command jlink.exe -ErrorAction SilentlyContinue
                if ($cmd) { $jlink = $cmd.Source }
            }
            if (-not $jlink) {
                throw "jlink.exe (JDK 21) not found. Pass -JavaHome <JDK21_DIR> or -SkipBundleRuntime."
            }

            $runtimeOut = Join-Path $stageFull "runtime"
            $modules = "java.base,java.desktop,java.logging,java.management,java.naming,java.net.http,java.sql,java.xml,jdk.crypto.ec,jdk.management,jdk.security.auth"
            & $jlink --add-modules $modules --strip-debug --no-header-files --no-man-pages --compress=zip-6 --output $runtimeOut
            if ($LASTEXITCODE -ne 0) { throw "jlink failed with exit code $LASTEXITCODE" }
        }

        $modeLabel = if ($SelfContained) { "Self-Contained Single-File (.NET 8 embedded)" } else { "Framework-Dependent (requires .NET 8 Desktop Runtime)" }
        $readme = @"
MSL · Minecraft Server Manager (Windows)
========================================
1. 双击 MSL.Desktop.exe 即可直接启动（已自动探测同目录下的 MSL.jar 与 runtime\bin\java.exe）。
2. 默认实例数据目录：%LOCALAPPDATA%\MSL-Data（可在「设置 -> 运行环境」中更改）。
3. 打包模式：$modeLabel
4. 迭代版本：$VersionTag
"@
        Set-Content -Path (Join-Path $stageFull "README.txt") -Value $readme -Encoding UTF8

        if (Test-Path $outFull) {
            Remove-Item $outFull -Recurse -Force
        }
        Move-Item $stageFull $outFull
    } finally {
        if (Test-Path $stageFull) {
            Remove-Item $stageFull -Recurse -Force -ErrorAction SilentlyContinue
        }
    }

    if (-not $NoZip) {
        Write-Host "[4/4] Creating portable zip archive $zipFull ..." -ForegroundColor Cyan
        $zipDir = Split-Path -Parent $zipFull
        if (-not (Test-Path $zipDir)) { New-Item -ItemType Directory -Force -Path $zipDir | Out-Null }
        if (Test-Path $zipFull) { Remove-Item $zipFull -Force }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::CreateFromDirectory($outFull, $zipFull, [System.IO.Compression.CompressionLevel]::Optimal, $false)
        $zipSizeMb = [math]::Round((Get-Item $zipFull).Length / 1MB, 2)
        Write-Host "Package ready: $zipFull ($zipSizeMb MB)" -ForegroundColor Green
    } else {
        Write-Host "Folder ready: $outFull" -ForegroundColor Green
    }
} finally {
    Pop-Location
}
