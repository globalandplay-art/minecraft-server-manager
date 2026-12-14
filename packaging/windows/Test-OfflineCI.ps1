# Run only on an ephemeral Windows runner. Never install over a developer's user profile.
$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_OS -ne 'Windows' -or $env:MSL_RUNNER_KIND -ne 'github-hosted') {
    throw 'Requires a disposable GitHub-hosted Windows runner'
}
$base = Join-Path $env:RUNNER_TEMP ('MSL-check-'+[guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory $base
$reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MSL'
if (Test-Path $reg) { throw 'Existing installation' }
$compiler = "${env:ProgramFiles(x86)}\NSIS\makensis.exe"
if (!(Test-Path $compiler)) {
    choco install nsis -y --no-progress
    if ($LASTEXITCODE) {throw 'NSIS unavailable'}
}
$zip = "$base\jre.zip"
curl.exe -fsSL --retry 3 'https://github.com/adoptium/temurin21-binaries/releases/download/jdk-21.0.13.1%2B2/OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip' -o $zip
if ($LASTEXITCODE) {throw 'JRE download failed'}
$version=[datetime]::UtcNow.AddHours(8).ToString('yyyy-MM-dd_HH-mm')
if ($env:MSL_SIMULATION -eq '1') {
    $version=[datetime]::ParseExact($env:MSL_VERSION,'yyyy-MM-dd_HH-mm',[cultureinfo]::InvariantCulture).ToString('yyyy-MM-dd_HH-mm')
}
$setup = "$base\MSL-$version-win-x64.exe"
& "$PSScriptRoot\Build-Offline.ps1" -RuntimeZip $zip -Desktop "$env:RUNNER_TEMP\wpf-ci-pub" -Setup $setup -Version $version -Compiler $compiler -ValidationDirectory "$base\verify"
$digest=(Get-FileHash $setup).Hash
if (@(Get-Content "$setup.files.tsv").Count -ne 326) { throw 'Unexpected payload count' }
foreach ($n in 'trust.json','trust.json.sig') {
    if ((Get-FileHash "$base/verify/payload/$n").Hash -ne (Get-FileHash "trust-out/$n").Hash) {throw $n}
}
& "$PSScriptRoot\Test-Transaction.ps1" "$base\verify"
$desk = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'MSL.lnk'
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'MSL\MSL.lnk'
$data = "$env:LOCALAPPDATA\MSL-Data\instances\fixture\server\world"
$null = New-Item -ItemType Directory $data -Force
Set-Content "$data\level.dat" 'keep'
$env:JAVA_HOME=''
$env:DOTNET_ROOT=''
$env:PATH="$env:SystemRoot\System32;$env:SystemRoot"
function Invoke-Setup([string]$File,[string]$Arguments) {
    $since=Get-Date
    $proc=Start-Process -FilePath $File -ArgumentList $Arguments -PassThru -WindowStyle Hidden
    if (!$proc.WaitForExit(180000) -or $proc.ExitCode) {
        foreach ($log in (Get-ChildItem $env:TEMP -File -Filter '*.tmp' | Where-Object { $_.LastWriteTime -ge $since -and $_.Length -lt 2048 })) {
            $line=Get-Content -LiteralPath $log.FullName -First 1 -ErrorAction SilentlyContinue
            if ($line -like 'MSL-Setup:*') {Write-Host $line}
        }
        throw "Setup failed $File $($proc.ExitCode)"
    }
}
foreach ($dir in "$env:LOCALAPPDATA\Programs\MSL","$base\中文 MSL (é)") {
    $params = if ($dir -like "$base*") {"/S /D=$dir"} else {'/S'}
    foreach ($pass in 1,2) {
        Invoke-Setup $setup $params
        if ((Get-ItemProperty $reg).InstallLocation -ne $dir) {throw 'Registry mismatch'}
        foreach ($item in $desk,$menu,"$dir\Uninstall.exe","$dir\MSL.Desktop.exe") {
            if (!(Test-Path -LiteralPath $item)){throw "Missing $item"}
        }
        $original = @(Get-Content "$setup.files.tsv")
        $installed = @(Get-Content -LiteralPath "$dir\MSL.files")
        if ($installed.Count -ne $original.Count + 1 -or ($installed[0..($original.Count-1)] -join "`n") -cne ($original -join "`n")) {throw 'Manifest changed during extraction'}
        if ($installed[-1] -cne "$((Get-FileHash -LiteralPath "$dir\Uninstall.exe").Hash)`t$((Get-Item -LiteralPath "$dir\Uninstall.exe").Length)`tUninstall.exe") {throw 'Uninstaller receipt mismatch'}
        foreach ($line in $original) {
            $hash,$size,$file=$line -split "\t"
            if ((Get-FileHash -LiteralPath "$dir\$file").Hash -ne $hash -or (Get-Item -LiteralPath "$dir\$file").Length -ne [long]$size){throw "Installed file mismatch $file"}
        }
        "PASS NSIS $dir installation $pass ($($original.Count) original paths, sizes and SHA256 + generated uninstaller)"
    }
    Set-Content "$dir\runtime\user.txt" 'keep'
    Invoke-Setup "$dir\Uninstall.exe" "/S"
    $deadline = (Get-Date).AddSeconds(90)
    while (((Test-Path $reg) -or (Test-Path "$dir\Uninstall.exe")) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 250 }
    if (Test-Path "$dir\Uninstall.exe") {throw 'Uninstaller left behind'}
    if ((Test-Path $reg) -or (Test-Path $desk) -or (Test-Path $menu) -or (Test-Path "$dir\MSL.jar")) {throw 'Uninstall incomplete'}
    if ((Get-Content "$dir\runtime\user.txt") -ne 'keep' -or (Get-Content "$data\level.dat") -ne 'keep'){throw 'Data loss'}
    "PASS NSIS uninstall and preservation $dir"
}

if ($env:MSL_SIMULATION -eq '1') {
    if ((Get-FileHash $setup).Hash -ne $digest) {throw 'EXE changed during acceptance'}
    $target=New-Item -ItemType Directory "$env:GITHUB_WORKSPACE/delivery"
    Copy-Item $setup,"$setup.files.tsv" $target
    $env:GITHUB_SHA | Set-Content "$target/source.txt"
    "Simulation only. Windows x64 / $version / run $env:GITHUB_RUN_ID / build $env:MSL_BUILD. Transaction + default and Unicode NSIS install, overwrite, uninstall PASS. 326 files. EXE $digest" | Set-Content "$target/build-report.txt"
    "exe=$digest" >> $env:GITHUB_OUTPUT
    "files=$((Get-FileHash "$setup.files.tsv").Hash)" >> $env:GITHUB_OUTPUT
}
