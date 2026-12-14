param([ValidateSet('sign','verify','preflight','deliver','audit')][string]$Mode)
$ErrorActionPreference='Stop'
if ($env:GITHUB_RUN_ATTEMPT -ne '1') {throw 'Duplicate run number'}
$exe = @(Get-ChildItem delivery/*.exe)
if ($exe.Count -ne 1 -or (Get-FileHash $exe[0].FullName).Hash -ne $env:EXPECT_EXE -or
    (Get-FileHash ($exe[0].FullName+'.files.tsv')).Hash -ne $env:EXPECT_FILES -or
    (Get-Content delivery/source.txt) -ne $env:GITHUB_SHA) {throw 'Build identity mismatch'}
function Get-Sums {
    Get-ChildItem -LiteralPath delivery -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name | ForEach-Object {
        "$((Get-FileHash $_.FullName).Hash)  $($_.Name)"
    }
}
if ($Mode -ne 'sign') {
    if ((Get-FileHash delivery/test-root.pem).Hash -ne $env:EXPECT_ROOT) {throw 'Wrong ephemeral root'}
    if ((Get-FileHash delivery/SHA256SUMS.txt).Hash -ne $env:EXPECT_SUMS) {throw 'Checksum list changed'}
    if (Compare-Object @(Get-Sums) @(Get-Content delivery/SHA256SUMS.txt)) {throw 'Asset mismatch'}
}
dotnet run --project scripts/DistSimulation/Simulation.csproj -c Release -- $Mode delivery $env:MSL_BUILD
if ($LASTEXITCODE) {throw 'Verification failed'}
if ($Mode -eq 'sign') {
    "root=$((Get-FileHash delivery/test-root.pem).Hash)" >> $env:GITHUB_OUTPUT
    $sums = @(Get-Sums)
    if ($sums.Count -ne 11) {throw "Unexpected asset count $($sums.Count)"}
    $sums | Set-Content delivery/SHA256SUMS.txt
    "sums=$((Get-FileHash delivery/SHA256SUMS.txt).Hash)" >> $env:GITHUB_OUTPUT
    $sums
}
