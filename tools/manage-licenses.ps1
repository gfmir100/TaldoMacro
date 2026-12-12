$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$root = Split-Path -Parent $PSScriptRoot
$privateKeyPath = Join-Path $env:USERPROFILE 'Documents\TaldoMacro-keys\license-private.xml'
$publicKeyPath = Join-Path $env:USERPROFILE 'Documents\TaldoMacro-keys\license-public.xml'
$licenseDir = Join-Path $env:USERPROFILE 'Documents\TaldoMacro-licenses'
$keysDir = Join-Path $licenseDir 'keys'
$ledgerPath = Join-Path $licenseDir 'issued.json'
$revokedPath = Join-Path $root 'licenses\revoked.json'
$repo = 'gfmir100/TaldoMacro'
$utf8 = New-Object System.Text.UTF8Encoding($false)

# Manual argument parsing (PowerShell 5.1 parameter binding was unreliable here).
$argv = @($args)
$Action = 'help'
$Name = ''
$Days = 30
$Id = ''
$Dev = $false
$File = ''
$NoOnline = $false

if ($argv.Count -gt 0) {
    $Action = [string]$argv[0]
    $i = 1
}
else {
    $i = 0
}

while ($i -lt $argv.Count) {
    $token = [string]$argv[$i]
    if ($token -eq '-Action' -or $token -eq '--action') {
        if ($i + 1 -ge $argv.Count) { throw 'Faltou o valor de -Action.' }
        $Action = [string]$argv[$i + 1]; $i += 2
    }
    elseif ($token -eq '-Name' -or $token -eq '--name') {
        if ($i + 1 -ge $argv.Count) { throw 'Faltou o valor de -Name.' }
        $Name = [string]$argv[$i + 1]; $i += 2
    }
    elseif ($token -eq '-Days' -or $token -eq '--days') {
        if ($i + 1 -ge $argv.Count) { throw 'Faltou o valor de -Days.' }
        $Days = [int]$argv[$i + 1]; $i += 2
    }
    elseif ($token -eq '-Id' -or $token -eq '--id') {
        if ($i + 1 -ge $argv.Count) { throw 'Faltou o valor de -Id.' }
        $Id = [string]$argv[$i + 1]; $i += 2
    }
    elseif ($token -eq '-File' -or $token -eq '--file') {
        if ($i + 1 -ge $argv.Count) { throw 'Faltou o valor de -File.' }
        $File = [string]$argv[$i + 1]; $i += 2
    }
    elseif ($token -eq '-Dev' -or $token -eq '--dev') {
        $Dev = $true; $i++
    }
    elseif ($token -eq '-NoOnline' -or $token -eq '--noonline') {
        $NoOnline = $true; $i++
    }
    else {
        $i++
    }
}

function FromBase64Url([string]$value) {
    $s = $value.Replace('-', '+').Replace('_', '/')
    switch ($s.Length % 4) {
        2 { $s += '==' }
        3 { $s += '=' }
    }
    return [Convert]::FromBase64String($s)
}

function Read-License([string]$token) {
    $parts = $token.Trim().Split('.')
    if ($parts.Count -ne 3 -or $parts[0] -ne 'TM1') { throw 'Token invalido (esperado TM1....).' }
    $payload = FromBase64Url $parts[1]
    $signature = FromBase64Url $parts[2]
    if (-not (Test-Path $publicKeyPath)) { throw "Chave publica nao encontrada: $publicKeyPath" }

    $rsa = [Security.Cryptography.RSA]::Create()
    try {
        $rsa.FromXmlString((Get-Content $publicKeyPath -Raw))
        $ok = $rsa.VerifyData(
            $payload,
            $signature,
            [Security.Cryptography.HashAlgorithmName]::SHA256,
            [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    }
    finally {
        $rsa.Dispose()
    }
    if (-not $ok) { throw 'Assinatura invalida.' }

    $data = [Text.Encoding]::UTF8.GetString($payload) | ConvertFrom-Json
    if ($data.product -ne 'TaldoMacro') { throw 'Licenca de outro produto.' }
    return $data
}

function Read-TokenFile([string]$path) {
    if (-not (Test-Path $path)) { throw "Arquivo nao encontrado: $path" }
    return (Get-Content $path -Raw).Trim()
}

function Read-Ledger {
    if (-not (Test-Path $ledgerPath)) { return @() }
    try {
        $data = Get-Content $ledgerPath -Raw | ConvertFrom-Json
    }
    catch { return @() }
    if ($null -eq $data) { return @() }
    if ($data -isnot [array]) { return @($data) }
    return @($data)
}

function Save-Ledger($entries) {
    New-Item -ItemType Directory -Force $licenseDir | Out-Null
    $arr = @($entries)
    if ($arr.Count -eq 0) {
        $json = '[]'
    }
    else {
        $json = ConvertTo-Json -InputObject $arr -Depth 6
        if ($arr.Count -eq 1 -and $json.TrimStart().StartsWith('{')) {
            $json = '[' + $json + ']'
        }
    }
    [IO.File]::WriteAllText($ledgerPath, $json, $utf8)
}

function Get-Revoked {
    if (-not $NoOnline) {
        try {
            $headers = @{
                'User-Agent' = 'TaldoMacro-license-manager'
                'Accept'     = 'application/vnd.github+json'
            }
            $r = Invoke-RestMethod -Uri "https://api.github.com/repos/$repo/contents/licenses/revoked.json?ref=main" -Headers $headers -TimeoutSec 8
            if ($r.content) {
                $jsonText = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String(($r.content -replace '\s', '')))
                $data = $jsonText | ConvertFrom-Json
                return @($data.revoked)
            }
        }
        catch { }
    }

    if (Test-Path $revokedPath) {
        try {
            $data = Get-Content $revokedPath -Raw | ConvertFrom-Json
            return @($data.revoked)
        }
        catch { }
    }
    return @()
}

function Get-LocalRevoked {
    if (-not (Test-Path $revokedPath)) { return @() }
    try {
        $data = Get-Content $revokedPath -Raw | ConvertFrom-Json
        return @($data.revoked)
    }
    catch { return @() }
}

function Get-AllRevoked {
    $online = @(Get-Revoked)
    $local = @(Get-LocalRevoked)
    return @(($online + $local) | Select-Object -Unique)
}

function Save-Revoked($ids) {
    $clean = @($ids | Where-Object { $_ -and $_.ToString().Trim().Length -gt 0 })
    $updated = (Get-Date).ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ssZ')
    $items = @()
    foreach ($id in $clean) {
        $items += ('"' + ($id.ToString().Replace('\', '\\').Replace('"', '\"')) + '"')
    }
    $json = "{`r`n  `"updated`": `"$updated`",`r`n  `"revoked`": [" + ($items -join ', ') + "]`r`n}`r`n"
    New-Item -ItemType Directory -Force (Split-Path -Parent $revokedPath) | Out-Null
    [IO.File]::WriteAllText($revokedPath, $json, $utf8)
}

function Get-LicenseStatus($entry, $revokedIds) {
    if ($revokedIds -contains $entry.id) { return 'REVOGADA' }
    try {
        $exp = [DateTime]::Parse($entry.expires).ToUniversalTime()
        if ($exp -le [DateTime]::UtcNow) { return 'EXPIRADA' }
        return 'ATIVA'
    }
    catch { return '?' }
}

function New-KeyFileName([string]$name, [string]$id) {
    $short = $id.Substring(0, [Math]::Min(8, $id.Length))
    $slug = ($name -replace '[^A-Za-z0-9]+', '_').Trim('_')
    if (-not $slug) { $slug = 'cliente' }
    return "TaldoMacro_$slug`_$short.key"
}

function Show-Help {
    Write-Host 'Taldo Macro - gerenciador de licencas'
    Write-Host ''
    Write-Host 'Emitir uma licenca de 30 dias:'
    Write-Host '  .\manage-licenses.cmd new -Name "Cliente" -Days 30'
    Write-Host ''
    Write-Host 'Listar o controle local (nome, ID, validade, revogada):'
    Write-Host '  .\manage-licenses.cmd list'
    Write-Host ''
    Write-Host 'Importar uma licenca emitida pelo GitHub Actions:'
    Write-Host '  .\manage-licenses.cmd import -File license.key'
    Write-Host ''
    Write-Host 'Validar uma licenca:'
    Write-Host '  .\manage-licenses.cmd validate -File license.key'
    Write-Host ''
    Write-Host 'Revogar (atualiza licenses/revoked.json; publique depois):'
    Write-Host '  .\manage-licenses.cmd revoke -Id <id>'
    Write-Host '  .\manage-licenses.cmd revoke -File clientekey.key'
    Write-Host ''
    Write-Host 'Desfazer uma revogacao:'
    Write-Host '  .\manage-licenses.cmd unrevoke -Id <id>'
    Write-Host ''
    Write-Host 'Remover do controle local (nao revoga):'
    Write-Host '  .\manage-licenses.cmd remove -Id <id>'
    Write-Host ''
    Write-Host 'Chave privada:'
    Write-Host "  $privateKeyPath"
    Write-Host 'Controle local:'
    Write-Host "  $ledgerPath"
}

$validActions = @('new', 'list', 'import', 'revoke', 'unrevoke', 'remove', 'validate', 'help')
if ($validActions -notcontains $Action) {
    Show-Help
    return
}

switch ($Action) {
    'new' {
        if ([string]::IsNullOrWhiteSpace($Name)) { throw 'Use -Name "Cliente".' }
        if ($Days -lt 1 -or $Days -gt 36500) { throw 'Days deve ficar entre 1 e 36500.' }
        if ([string]::IsNullOrWhiteSpace($Id)) { $Id = [guid]::NewGuid().ToString() }
        if (-not (Test-Path $privateKeyPath)) { throw "Chave privada nao encontrada: $privateKeyPath" }

        New-Item -ItemType Directory -Force $keysDir | Out-Null
        $outFile = Join-Path $keysDir (New-KeyFileName $Name $Id)
        $signParams = @{
            Name           = $Name
            Days           = $Days
            Id             = $Id
            PrivateKeyPath = $privateKeyPath
            OutFile        = $outFile
        }
        if ($Dev) { $signParams['Dev'] = $true }

        & (Join-Path $PSScriptRoot 'sign-license.ps1') @signParams 6>$null | Out-Null

        $info = Read-License (Read-TokenFile $outFile)
        $ledger = @(Read-Ledger)
        $ledger += [pscustomobject]@{
            id      = $info.id
            name    = $info.name
            issued  = $info.issued
            expires = $info.expires
            dev     = [bool]$info.dev
            file    = $outFile
            created = (Get-Date).ToUniversalTime().ToString('o')
        }
        Save-Ledger $ledger

        Write-Host 'Licenca criada.'
        Write-Host "  Nome: $($info.name)"
        Write-Host "  ID: $($info.id)"
        Write-Host "  Expira: $($info.expires)"
        Write-Host "  Arquivo: $outFile"
        Write-Host ''
        Write-Host 'Envie o codigo (conteudo do .key) ou o arquivo .key ao cliente.'
        Write-Host 'No app: Licenca... -> colar o codigo/conteudo -> Ativar licenca.'
        return
    }

    'list' {
        $ledger = @(Read-Ledger)
        if ($ledger.Count -eq 0) {
            Write-Host 'Nenhuma licenca no controle local.'
            Write-Host "Controle: $ledgerPath"
            return
        }

        $revoked = @(Get-AllRevoked)
        $rows = @()
        foreach ($entry in $ledger) {
            $expText = '?'
            $days = ''
            try {
                $exp = [DateTime]::Parse($entry.expires).ToLocalTime()
                $expText = $exp.ToString('dd/MM/yyyy')
                $days = [Math]::Ceiling(($exp.ToUniversalTime() - [DateTime]::UtcNow).TotalDays)
            }
            catch { }

            $rows += [pscustomobject]@{
                Nome    = $entry.name
                ID      = $entry.id.Substring(0, [Math]::Min(8, $entry.id.Length))
                Expira  = $expText
                Dias    = $days
                Status  = Get-LicenseStatus $entry $revoked
                Arquivo = $entry.file
            }
        }
        $rows | Format-Table -AutoSize
        Write-Host "Controle: $ledgerPath"
        Write-Host "Lista de revogacao consultada: $(if ($NoOnline) { 'local' } else { 'GitHub (API)' })"
        return
    }

    'import' {
        if ([string]::IsNullOrWhiteSpace($File)) { throw 'Use -File caminho\license.key.' }
        $token = Read-TokenFile $File
        $info = Read-License $token
        $ledger = @(Read-Ledger)
        $existing = $ledger | Where-Object { $_.id -eq $info.id } | Select-Object -First 1
        if ($existing) {
            Write-Host "Esta licenca ja esta no controle: $($existing.name)"
            return
        }

        New-Item -ItemType Directory -Force $keysDir | Out-Null
        $dest = Join-Path $keysDir (New-KeyFileName $info.name $info.id)
        Copy-Item $File $dest -Force
        $ledger += [pscustomobject]@{
            id      = $info.id
            name    = $info.name
            issued  = $info.issued
            expires = $info.expires
            dev     = [bool]$info.dev
            file    = $dest
            created = (Get-Date).ToUniversalTime().ToString('o')
        }
        Save-Ledger $ledger
        Write-Host "Licenca importada: $($info.name)"
        Write-Host "  ID: $($info.id)"
        Write-Host "  Arquivo: $dest"
        return
    }

    'validate' {
        if ([string]::IsNullOrWhiteSpace($File)) { throw 'Use -File caminho\license.key.' }
        $info = Read-License (Read-TokenFile $File)
        $revoked = @(Get-AllRevoked)
        $exp = [DateTime]::Parse($info.expires).ToUniversalTime()
        $days = [Math]::Ceiling(($exp - [DateTime]::UtcNow).TotalDays)
        $status = if ($revoked -contains $info.id) { 'REVOGADA' } elseif ($exp -le [DateTime]::UtcNow) { 'EXPIRADA' } else { 'ATIVA' }

        Write-Host 'Licenca valida.'
        Write-Host "  Nome: $($info.name)"
        Write-Host "  ID: $($info.id)"
        Write-Host "  Emitida: $($info.issued)"
        Write-Host "  Expira: $($info.expires)"
        Write-Host "  Dias restantes: $days"
        Write-Host "  Dev: $([bool]$info.dev)"
        Write-Host "  Status: $status"
        return
    }

    'revoke' {
        if ([string]::IsNullOrWhiteSpace($Id) -and -not [string]::IsNullOrWhiteSpace($File)) {
            $info = Read-License (Read-TokenFile $File)
            $Id = $info.id
        }
        if ([string]::IsNullOrWhiteSpace($Id)) { throw 'Use -Id <id> ou -File license.key.' }

        $revoked = @(Get-AllRevoked)
        if ($revoked -contains $Id) {
            Write-Host "O ID $Id ja esta na lista de revogacao."
            return
        }
        $revoked += $Id
        Save-Revoked $revoked

        Write-Host "ID adicionado a lista local: $Id"
        Write-Host "Arquivo: $revokedPath"
        Write-Host ''
        Write-Host 'Publique a revogacao com UMA das opcoes:'
        Write-Host '  1) GitHub Actions -> Revoke license -> Run workflow (recomendado)'
        Write-Host '  2) Commit/push de licenses/revoked.json (GitHub Desktop)'
        Write-Host ''
        Write-Host 'O app do cliente aplica na proxima abertura, com internet.'
        return
    }

    'unrevoke' {
        if ([string]::IsNullOrWhiteSpace($Id)) { throw 'Use -Id <id>.' }
        $revoked = @(Get-AllRevoked)
        $newList = @($revoked | Where-Object { $_ -ne $Id })
        if ($newList.Count -eq $revoked.Count) {
            Write-Host "O ID $Id nao estava na lista de revogacao."
            return
        }
        Save-Revoked $newList
        Write-Host "ID removido da lista local: $Id"
        Write-Host "Arquivo: $revokedPath"
        Write-Host 'Publique com commit/push de licenses/revoked.json.'
        return
    }

    'remove' {
        if ([string]::IsNullOrWhiteSpace($Id)) { throw 'Use -Id <id>.' }
        $ledger = @(Read-Ledger)
        $entry = $ledger | Where-Object { $_.id -eq $Id } | Select-Object -First 1
        if (-not $entry) {
            Write-Host "Nao encontrei o ID $Id no controle local."
            return
        }
        $ledger = @($ledger | Where-Object { $_.id -ne $Id })
        Save-Ledger $ledger
        Write-Host "Removido do controle local: $($entry.name)"
        Write-Host "Arquivo da licenca: $($entry.file)"
        Write-Host ''
        Write-Host 'Isso NAO revoga uma licenca ja entregue.'
        Write-Host ('Para bloquear, use: .\manage-licenses.cmd revoke -Id ' + $Id)
        return
    }

    default {
        Show-Help
        return
    }
}
