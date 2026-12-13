<#
.SYNOPSIS
    MSL 离线根密钥授权与密钥轮换/撤销工具（仅由用户手工离线运行）
.DESCRIPTION
    生成 trust.json 并使用用户显式指定的离线根私钥（通过 OpenSSL 3.x）对原始字节生成 64 字节 trust.json.sig。
    本脚本不会自动读取或扫描 D:\MSL-Keys，也不会保存、打印或上传任何私钥内容。
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$RootPrivateKeyPath,
    [Parameter(Mandatory = $true)]
    [int]$TrustVersion,
    [string]$ProductionPublicKeyPemPath = "",
    [string]$ProductionKeyId = "production-v1",
    [string[]]$RevokedKeyIds = @(),
    [int]$ValidDays = 365,
    [string]$OutputDir = "."
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $RootPrivateKeyPath)) {
    throw "未找到指定的离线根私钥文件: $RootPrivateKeyPath"
}

$prodPem = @"
-----BEGIN PUBLIC KEY-----
MCowBQYDK2VwAyEATtlObJRBCu6MaYHCyBx+8lr/Ts5gWPA7OOiM+IgqxHc=
-----END PUBLIC KEY-----
"@
if (-not [string]::IsNullOrWhiteSpace($ProductionPublicKeyPemPath)) {
    $prodPem = (Get-Content -LiteralPath $ProductionPublicKeyPemPath -Raw).Trim() + "`n"
}

$nowUtc = [DateTimeOffset]::UtcNow
$trust = [ordered]@{
    schemaVersion  = 1
    product        = "msl"
    trustVersion   = $TrustVersion
    rootKeyId      = "root-v1"
    publishedAt    = $nowUtc.ToString("yyyy-MM-ddTHH:mm:ssZ")
    expiresAt      = $nowUtc.AddDays($ValidDays).ToString("yyyy-MM-ddTHH:mm:ssZ")
    authorizedKeys = @(
        [ordered]@{
            keyId        = $ProductionKeyId
            environment  = "production"
            publicKeyPem = $prodPem
            notBefore    = $nowUtc.AddMinutes(-5).ToString("yyyy-MM-ddTHH:mm:ssZ")
            notAfter     = $nowUtc.AddDays($ValidDays).ToString("yyyy-MM-ddTHH:mm:ssZ")
        }
    )
    revokedKeyIds  = @($RevokedKeyIds)
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$trustPath = Join-Path $OutputDir "trust.json"
$sigPath = Join-Path $OutputDir "trust.json.sig"

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($trustPath, ($trust | ConvertTo-Json -Depth 6), $utf8NoBom)

& openssl pkeyutl -sign -inkey $RootPrivateKeyPath -rawin -in $trustPath -out $sigPath
if ($LASTEXITCODE -ne 0) { throw "OpenSSL 签名失败" }

$sigLen = (Get-Item -LiteralPath $sigPath).Length
if ($sigLen -ne 64) { throw "签名长度异常: 预期 64 字节，实际 $sigLen 字节" }

Write-Host "已生成并签名信任元数据:" -ForegroundColor Green
Write-Host "  $trustPath"
Write-Host "  $sigPath (64 bytes)"
