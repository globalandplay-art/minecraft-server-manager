param([Parameter(Mandatory)][string]$ValidationDirectory)
$ErrorActionPreference='Stop'
$dir=(Resolve-Path -LiteralPath $ValidationDirectory).Path
$test=Join-Path $dir ([guid]::NewGuid().ToString("N"))
$null=New-Item -ItemType Directory $test
$dest="$test\程序 MSL (é)"
$source="$test\payload"
$exe="$dir\Transaction.exe"
Copy-Item "$dir/payload" $test -Recurse
# NSIS writes its uninstaller at install time. Use a non-executable sentinel ONLY for the helper test.
Set-Content "$source/Uninstall.exe" 'uninstaller ownership fixture'
$manifest=[IO.File]::ReadAllText("$source/MSL.files")
$env:PATH="$env:SystemRoot\System32;$env:SystemRoot"
$env:JAVA_HOME=''
$env:DOTNET_ROOT=''
function Invoke-TransactionCase($label,$mode,$expect,$index=$manifest) {
    [IO.File]::WriteAllText("$source/MSL.files",$index)
    $sum=(Get-FileHash "$source/MSL.files").Hash
    $before=@(Get-ChildItem -LiteralPath $env:TEMP -Directory -Filter 'msl-jre-*' | ForEach-Object FullName)
    $p=Start-Process $exe -ArgumentList "$mode ""$dest"" ""$source"" $sum isolated" -WindowStyle Hidden -PassThru
    if(!$p.WaitForExit(120000)){throw "Timeout $label"}
    if ($p.ExitCode -ne $expect) {
        if(Test-Path "$dir/error.txt"){Get-Content "$dir/error.txt"}
        if ($label -eq 'fresh') {
            $probe = "$test\诊断 MSL (é)"
            Copy-Item $source $probe -Recurse
            Push-Location $probe
            try {
                & '.\runtime\bin\java.exe' -version
                & '.\runtime\bin\java.exe' -jar MSL.jar --help | Select-Object -First 2
                Get-ChildItem "$env:TEMP\MSL-probe-*\daemon.log" -ErrorAction SilentlyContinue | ForEach-Object {Get-Content $_.FullName -Tail 5}
            } finally {Pop-Location}
        }
        throw "$label returned $($p.ExitCode)"
    }
    if (Get-ChildItem -LiteralPath $env:TEMP -Directory -Filter 'msl-jre-*' | Where-Object FullName -notin $before) { throw 'Runtime alias leaked' }
    if ($label -eq 'rollback' -and (Get-Content "$dir/error.txt" -Raw) -notmatch '启动验证失败') { throw 'Rollback did not reach startup probe' }
    if ($label -eq 'checksum' -and (Get-Content "$dir/error.txt" -Raw) -notmatch '06 SHA256 MSL.jar expected=.*actual=') { throw 'Missing digest diagnostic' }
    "PASS $label"
}
"Testing $dest"
Invoke-TransactionCase fresh install 0
$hash=(Get-FileHash "$dest/MSL.jar").Hash
Set-Content "$dest/runtime/user.txt" 'keep'
Invoke-TransactionCase overwrite install 0
# Reproduce the original #203 receipt, then the legacy updater rewrite.
$marker = "$dest/MSL.version"
$legacy = "2026-12-18_19-02"
$indexPath = "$dest/MSL.files"
$indexText = [IO.File]::ReadAllText($indexPath)
$line = "(?m)^[A-F0-9]{64}\t[0-9]+\tMSL\.version$"
$oldLine = "F1AB030BAB5937B80F813B7926AE5286DAB3FB42A7FFF5B5DEAF72D88A369CE1" + "`t17`tMSL.version"
if ($indexText -notmatch $line) { throw 'Missing marker row' }
[IO.File]::WriteAllText($indexPath,($indexText -replace $line,$oldLine))
[IO.File]::WriteAllText("$dest/MSL.receipt",(Get-FileHash $indexPath).Hash)
[IO.File]::WriteAllText($marker,"wrong|203")
Invoke-TransactionCase wrong_version install 1
[IO.File]::WriteAllText($marker,"$legacy|203`n")
Invoke-TransactionCase extra_bytes install 1
[IO.File]::WriteAllText($marker,"$legacy|203")
Invoke-TransactionCase legacy_upgrade install 0
if ((Get-FileHash $marker).Hash -ne (Get-FileHash "$source/MSL.version").Hash) { throw 'Marker mismatch' }
Invoke-TransactionCase next_upgrade install 0
$handle=[IO.File]::Open("$dest/MSL.jar",'Open','Read','None')
try { Invoke-TransactionCase locked install 1 } finally {$handle.Dispose()}
$jar="$source/MSL.jar"
[IO.File]::WriteAllText($jar,'bad jar')
Invoke-TransactionCase checksum install 1
$broken=$manifest.Replace("$hash`t$((Get-Item "$dest/MSL.jar").Length)`tMSL.jar","$((Get-FileHash $jar).Hash)`t$((Get-Item $jar).Length)`tMSL.jar")
Invoke-TransactionCase rollback install 1 $broken
if ((Get-FileHash "$dest/MSL.jar").Hash -ne $hash -or (Test-Path "$dest.msl-transaction")) {throw 'Rollback incomplete'}
Copy-Item "$dir/payload/MSL.jar" $source -Force
Invoke-TransactionCase remove remove 0
if((Get-Content "$dest/runtime/user.txt") -ne 'keep' -or (Test-Path "$dest/MSL.jar")){throw 'Ownership violation'}
Invoke-TransactionCase unrelated install 1
$dest="$test\reinstalled"
Invoke-TransactionCase reinstall install 0
Invoke-TransactionCase clean_remove remove 0
