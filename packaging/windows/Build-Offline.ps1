# Shared entry point for Windows PowerShell and pwsh on Linux CI.
param(
    [Parameter(Mandatory)][string]$RuntimeZip,
    [Parameter(Mandatory)][string]$Desktop,
    [Parameter(Mandatory)][string]$Setup,
    [string]$Version = (Get-Date -Format 'yyyy-MM-dd_HH-mm'),
    [string]$ValidationDirectory,
    [string]$Compiler = 'makensis',
    [string]$Dotnet = 'dotnet',
    [string]$BuildNumber = ''
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path "$PSScriptRoot/../..").Path
if ($Version -cnotmatch '^([0-9]{4}-[0-9]{2}-[0-9]{2}_[0-9]{2}-[0-9]{2}(-[0-9]{2})?|[0-9]+\.[0-9]+\.[0-9]+(-[A-Za-z0-9.-]+)?)$') { throw 'Invalid version' }
$RuntimeZip = (Resolve-Path -LiteralPath $RuntimeZip).Path
if ((Get-FileHash -LiteralPath $RuntimeZip).Hash -ne 'e15ee1e54a5a3b38027a09cedfa87bc3348d7dd3ce50866dd3d9671d7fffc6c1') {throw 'Unexpected Temurin archive'}
$Setup = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Setup)
if (Test-Path -LiteralPath $Setup) { throw 'Choose a new output path' }
$null = New-Item -ItemType Directory -Force (Split-Path $Setup)
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('MSL-build-'+[guid]::NewGuid().ToString('N'))
$payload = "$tmp/payload"
$utf8 = New-Object Text.UTF8Encoding($false)
function Write-PlainText($file,$value) { [IO.File]::WriteAllText($file,$value,$utf8) }
try {
    $null = New-Item -ItemType Directory "$payload/licenses"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($RuntimeZip,$tmp)
    Move-Item -LiteralPath "$tmp/jdk-21.0.13.1+2-jre" -Destination "$payload/runtime"
    foreach ($file in 'java.exe','javaw.exe','server/jvm.dll') {
        if (!(Test-Path "$payload/runtime/bin/$file")) {throw "Missing $file"}
    }
    $exe = Get-Item -LiteralPath "$Desktop/MSL.Desktop.exe"
    if ($exe.Length -lt 60MB -or (Test-Path "$Desktop/MSL.Desktop.runtimeconfig.json")) {throw 'Expected self-contained single-file WPF'}
    $updaterExe = Get-Item -LiteralPath "$Desktop/MSL.Updater.exe"
    if ($updaterExe.Length -lt 10MB -or (Test-Path "$Desktop/MSL.Updater.runtimeconfig.json")) {throw 'Expected self-contained single-file MSL.Updater.exe'}
    Copy-Item -LiteralPath $exe.FullName, $updaterExe.FullName -Destination $payload
    Copy-Item "$repo/app/build/libs/MSL.jar","$repo/trust-out/trust.json","$repo/trust-out/trust.json.sig","$PSScriptRoot/msl.cmd" -Destination $payload
    Copy-Item "$repo/THIRD-PARTY-NOTICES" -Destination "$payload/licenses"
    # Match release.yml prepare, including its manual override. Older installed
    # updaters write these exact bytes again after Setup exits successfully.
    $markerVersion = $Version
    if (!$BuildNumber -and $env:GITHUB_ACTIONS -eq 'true' -and $env:RELEASE_TAG) {
        if ($env:RELEASE_TAG -cne $Version -and $env:RELEASE_TAG -cne "v$Version") { throw 'Release version mismatch' }
        $markerVersion = $env:RELEASE_TAG
        $BuildNumber = $env:INPUT_BUILD_NUMBER
        if (!$BuildNumber) { $BuildNumber = $env:GITHUB_RUN_NUMBER }
        if (!$BuildNumber) { throw 'Missing release build number' }
    }
    $marker = "$Version$([char]10)"
    if ($BuildNumber) {
        if ($BuildNumber -cnotmatch '\A[1-9][0-9]{0,18}\z' -or [long]$BuildNumber -lt 1) { throw 'Invalid build number' }
        $marker = "$markerVersion|$BuildNumber"
    }
    Write-PlainText "$payload/MSL.version" $marker
    & $Dotnet publish "$PSScriptRoot/Transaction/Transaction.csproj" -c Release -o "$tmp/helper"
    if ($LASTEXITCODE) {throw 'Transaction helper build failed'}
    $assets = Get-Content "$repo/windows-ui/obj/project.assets.json" -Raw | ConvertFrom-Json
    $runtimeVersions = @($assets.project.frameworks.PSObject.Properties.Value.downloadDependencies)
    $packages = @($assets.packageFolders.PSObject.Properties.Name)
    foreach ($id in 'microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64','bouncycastle.cryptography') {
        $versions = foreach ($dir in $packages) {Get-ChildItem "$dir/$id" -Directory -ErrorAction SilentlyContinue}
        $wanted = if ($id -like 'bouncy*') {'2.5.1'} else { (($runtimeVersions | Where-Object name -eq $id | Select-Object -First 1).version -split ',')[0].TrimStart('[') }
        $versionDir = $versions | Where-Object Name -eq $wanted | Select-Object -First 1
        if (!$versionDir) {throw "Missing license package $id"}
        $notices = Get-ChildItem -LiteralPath $versionDir.FullName -File | Where-Object {$_.Name -match '^(LICENSE(\..*)?|THIRD-PARTY-NOTICES.TXT)$'}
        if (!$notices) {throw "Missing license for $id"}
        foreach ($file in $notices) {Copy-Item -LiteralPath $file.FullName -Destination "$payload/licenses/$id-$($file.Name)"}
    }
    $rows = foreach ($f in (Get-ChildItem $payload -Recurse -File -Force | Sort-Object FullName)) {
        $rel = $f.FullName.Substring($payload.Length+1).Replace('\','/')
        if ($rel -match '[\t\r\n]|\.pfx$|\.key$|\.p12$' -or ($f.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw "Unsafe input $rel"}
        '{0}{1}{2}{1}{3}' -f (Get-FileHash -LiteralPath $f.FullName).Hash,[char]9,$f.Length,$rel
    }
    Write-PlainText "$payload/MSL.files" (($rows -join [char]10)+[char]10)
    $hash = (Get-FileHash "$payload/MSL.files").Hash
    $prefix = if ($env:OS -eq 'Windows_NT') {'/'} else {'-'}
    $glob = Join-Path $payload '*'
    $helper = (Resolve-Path "$tmp/helper/Transaction.exe").Path
    $icon = (Resolve-Path "$repo/windows-ui/Assets/msl-launcher.ico").Path
    $params = @("$($prefix)INPUTCHARSET",'UTF8',"$($prefix)V2")
    foreach ($def in "APP_VERSION=$Version","PAYLOAD=$glob","APP_ICON=$icon","MANIFEST_HASH=$hash","HELPER=$helper","SETUP_FILE=$Setup") {
        $params += "$($prefix)D$def"
    }
    if ($ValidationDirectory) {
        if (Test-Path -LiteralPath $ValidationDirectory) { throw 'Use an empty new validation directory' }
        $null = New-Item -ItemType Directory $ValidationDirectory
        Copy-Item -LiteralPath $payload -Destination $ValidationDirectory -Recurse
        Copy-Item -LiteralPath $helper -Destination $ValidationDirectory
    }
    & $Compiler @params "$PSScriptRoot/MSL.nsi"
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $Setup)) {throw 'NSIS compilation failed'}
    Copy-Item "$payload/MSL.files" -Destination "$Setup.files.tsv"
    Write-PlainText "$Setup.sha256" ("$((Get-FileHash -LiteralPath $Setup).Hash)  $([IO.Path]::GetFileName($Setup))"+[char]10)
    Get-Content "$Setup.sha256"
} finally {
    if ((Split-Path $tmp -Parent).TrimEnd('\','/') -eq ([IO.Path]::GetTempPath()).TrimEnd('\','/') -and (Split-Path $tmp -Leaf) -match '^MSL-build-[a-f0-9]{32}$' -and (Test-Path -LiteralPath $tmp)) {
        Remove-Item -LiteralPath $tmp -Recurse -Force
    }
}
