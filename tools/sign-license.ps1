param(
    [Parameter(Mandatory = $true)][string]$Name,
    [int]$Days = 30,
    [string]$Id = "",
    [switch]$Dev,
    [string]$PrivateKeyPath = "$env:USERPROFILE\Documents\TaldoMacro-keys\license-private.xml",
    [string]$OutFile = ""
)

$ErrorActionPreference = "Stop"

if ($Days -lt 1 -or $Days -gt 36500) { throw "Days must be between 1 and 36500." }
if ([string]::IsNullOrWhiteSpace($Name)) { throw "Name is required." }
if ([string]::IsNullOrWhiteSpace($Id)) { $Id = [guid]::NewGuid().ToString() }

$privateXml = $env:LICENSE_PRIVATE_KEY
if ([string]::IsNullOrWhiteSpace($privateXml)) {
    if (-not (Test-Path $PrivateKeyPath)) {
        throw "Private key not found: $PrivateKeyPath. Use -PrivateKeyPath or set LICENSE_PRIVATE_KEY."
    }
    $privateXml = Get-Content $PrivateKeyPath -Raw
}

$now = [DateTime]::UtcNow
$payload = [ordered]@{
    v       = 1
    product = "TaldoMacro"
    id      = $Id
    name    = $Name
    issued  = $now.ToString("o")
    expires = $now.AddDays($Days).ToString("o")
    dev     = [bool]$Dev
}

$json = $payload | ConvertTo-Json -Compress
$bytes = [Text.Encoding]::UTF8.GetBytes($json)

$rsa = [Security.Cryptography.RSA]::Create()
try {
    $rsa.FromXmlString($privateXml)
    $signature = $rsa.SignData(
        $bytes,
        [Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)
}
finally {
    $rsa.Dispose()
}

function ToBase64Url([byte[]]$data) {
    return [Convert]::ToBase64String($data).TrimEnd('=').Replace('+', '-').Replace('/', '_')
}

$token = "TM1." + (ToBase64Url $bytes) + "." + (ToBase64Url $signature)

if ($OutFile) {
    $dir = Split-Path -Parent $OutFile
    if ($dir -and -not (Test-Path $dir)) { New-Item -ItemType Directory -Force $dir | Out-Null }
    [IO.File]::WriteAllText($OutFile, $token, (New-Object Text.UTF8Encoding($false)))
}

Write-Host "Licenca gerada"
Write-Host "  Nome: $Name"
Write-Host "  ID: $Id"
Write-Host "  Emitida: $($payload.issued)"
Write-Host "  Expira: $($payload.expires)"
Write-Host "  Dev: $([bool]$Dev)"
if ($OutFile) {
    Write-Host "  Arquivo: $OutFile"
} else {
    Write-Output $token
}
