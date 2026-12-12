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

$keysDir = Join-Path $env:USERPROFILE "Documents\TaldoMacro-licenses\keys"
$keyPath = $null
if (Test-Path $keysDir) {
    $newest = Get-ChildItem $keysDir -Filter *.key | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($newest) { $keyPath = $newest.FullName }
}

Write-Host ""
Write-Host "O arquivo da licenca foi criado."
if ($keyPath -and (Test-Path $keyPath)) {
    $token = (Get-Content $keyPath -Raw).Trim()
    Write-Host "Backup: $keyPath"
    Write-Host "Tamanho do codigo: $($token.Length) caracteres."
    try {
        Set-Clipboard -Value $token
        Write-Host "O CODIGO DA LICENCA foi copiado para a area de transferencia."
    }
    catch {
        Write-Host "Nao foi possivel copiar automaticamente. Abra o arquivo .key e copie o conteudo."
    }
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
Write-Host "  1. Cole o CODIGO (ja esta na area de transferencia) na conversa/email."
Write-Host "  2. O cliente abre o Taldo Macro, cola o codigo e clica em 'Ativar licenca'."
Write-Host "  3. O arquivo .key fica como backup; nao precisa enviar."
Write-Host ""
Write-Host "NUNCA envie a pasta TaldoMacro-keys (chave privada)."
Write-Host ""

if (-not $NoPause) {
    Read-Host "Pressione Enter para fechar" | Out-Null
}
