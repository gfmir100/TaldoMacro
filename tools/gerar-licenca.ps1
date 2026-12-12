param(
    [string]$Name = "",
    [int]$Days = 0,
    [switch]$NoPause,
    [switch]$NoOpen
)

$ErrorActionPreference = "Stop"
$manager = Join-Path $PSScriptRoot "manage-licenses.ps1"

Write-Host "=============================================="
Write-Host " Taldo Macro - gerar licenca para cliente"
Write-Host "=============================================="
Write-Host ""

if ([string]::IsNullOrWhiteSpace($Name)) {
    while ([string]::IsNullOrWhiteSpace($Name)) {
        $Name = Read-Host "Nome do cliente"
    }
}

if ($Days -le 0) {
    $daysText = Read-Host "Dias de validade (Enter = 30)"
    $Days = 30
    if (-not [string]::IsNullOrWhiteSpace($daysText)) {
        $parsed = 0
        if ([int]::TryParse($daysText, [ref]$parsed) -and $parsed -ge 1 -and $parsed -le 36500) {
            $Days = $parsed
        }
        else {
            Write-Host "Valor invalido; usando 30 dias."
        }
    }
}

& $manager new -Name $Name -Days $Days

$ledgerPath = Join-Path $env:USERPROFILE "Documents\TaldoMacro-licenses\issued.json"
$keyPath = $null
try {
    $ledger = @(Get-Content $ledgerPath -Raw | ConvertFrom-Json)
    if ($ledger.Count -gt 0) { $keyPath = $ledger[$ledger.Count - 1].file }
}
catch { }

Write-Host ""
Write-Host "O arquivo da licenca foi criado."
if ($keyPath -and (Test-Path $keyPath)) {
    Write-Host "Arquivo: $keyPath"
    try { Set-Clipboard -Value $keyPath } catch { }
    Write-Host "O caminho do arquivo foi copiado para a area de transferencia."
    if (-not $NoOpen) {
        Start-Process explorer.exe -ArgumentList "/select,`"$keyPath`""
    }
}
else {
    $keysDir = Join-Path $env:USERPROFILE "Documents\TaldoMacro-licenses\keys"
    if ((-not $NoOpen) -and (Test-Path $keysDir)) { Start-Process explorer.exe $keysDir }
}

Write-Host ""
Write-Host "COMO ENVIAR:"
Write-Host "  1. Anexe o arquivo .key na conversa/email para o cliente."
Write-Host "  2. O cliente abre o .key no Bloco de Notas, copia TODO o conteudo,"
Write-Host "     cola no Taldo Macro e clica em 'Ativar licenca'."
Write-Host ""
Write-Host "NUNCA envie a pasta TaldoMacro-keys (chave privada)."
Write-Host ""

if (-not $NoPause) {
    Read-Host "Pressione Enter para fechar" | Out-Null
}
