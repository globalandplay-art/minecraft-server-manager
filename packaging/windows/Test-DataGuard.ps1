param([Parameter(Mandatory)][string]$Assembly,[string[]]$ReadOnlyRoots=@())
$ErrorActionPreference='Stop'
$t=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path $Assembly).Path)).GetType('Program')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
function Test-DataGuard([string]$Path,[string]$Expected='') {
    $message=''
    try { $t.GetMethod('CheckData',$flags).Invoke($null,@($Path)) }
    catch { $message=$t.GetMethod('Failure',$flags).Invoke($null,@($_.Exception.GetBaseException())) }
    if ($Expected -eq 'observe') { Write-Output "$Path => $message"; return }
    if (($Expected -and $message -notmatch $Expected) -or (!$Expected -and $message)) {throw "Expected [$Expected], got [$message]"}
    Write-Output "PASS $Path $Expected"
}
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('MSL-R2-'+[guid]::NewGuid())
$dir="$fixture\instances\旧实例"
$null=New-Item -ItemType Directory "$dir\server\world" -Force
Set-Content "$dir\server\world\level.dat" 'keep'
foreach ($file in @("$fixture\daemon.lock","$dir\supervisor.lock")) {
    $handle=[IO.File]::Open($file,'CreateNew','ReadWrite','None')
    try { Test-DataGuard $fixture (([regex]::Escape([IO.Path]::GetFileName($file)))+'.*占用') }
    finally { $handle.Dispose() }
    Test-DataGuard $fixture
}
$state="$dir\active.json"
foreach ($case in @(@(2147483647,'2000-01-01T00:00:00Z','残留'),@($PID,'2000-01-01T00:00:00Z','复用'),@($PID,(Get-Process -Id $PID).StartTime.ToUniversalTime().ToString('o'),'启动时间匹配'))) {
    @{pid=$case[0];started=$case[1]} | ConvertTo-Json | Set-Content $state
    Test-DataGuard $fixture $case[2]
}
Set-Content $state 'invalid'
Test-DataGuard $fixture '格式无效'
if ((Get-Content "$dir\server\world\level.dat") -ne 'keep') {throw 'World modified'}
foreach($path in $ReadOnlyRoots){Test-DataGuard $path 'observe'}
