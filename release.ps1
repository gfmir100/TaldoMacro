param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [string]$Message = ""
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
Set-Location $root

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Versao invalida. Use o formato 1.2.3"
}

# Git must be installed and configured.
git --version | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Git nao encontrado no PATH." }

git rev-parse --is-inside-work-tree | Out-Null
if ($LASTEXITCODE -ne 0) { throw "Esta pasta ainda nao e um repositorio Git. Rode git init primeiro." }

$status = git status --porcelain
if ($status) {
    throw "Existem alteracoes nao commitadas. Faca commit (ou stash) antes de lancar uma versao."
}

$branch = (git rev-parse --abbrev-ref HEAD).Trim()
if ($branch -eq "HEAD") { throw "Checkout destacado. Entre em uma branch (ex.: main) antes de lancar." }

$tagName = "v$Version"
$existing = git tag --list $tagName
if ($existing) { throw "A tag $tagName ja existe." }

# Update AssemblyInfo so the built EXE carries the release version.
$parts = $Version.Split('.') + '0'
$ver = ($parts[0..3] -join '.')
$path = Join-Path $root "src\AssemblyInfo.cs"
$text = Get-Content $path -Raw
$text = [regex]::Replace($text, 'AssemblyVersion\(".*?"\)', "AssemblyVersion(`"$ver`")")
$text = [regex]::Replace($text, 'AssemblyFileVersion\(".*?"\)', "AssemblyFileVersion(`"$ver`")")
[IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding($false)))

# Build locally first; this catches compile errors before pushing.
$running = Get-Process TinyTaskPro -ErrorAction SilentlyContinue
if ($running) { throw "Feche o TinyTaskPro antes de publicar (o EXE esta em uso)." }

.\build.ps1

git add src/AssemblyInfo.cs
$commitMessage = if ($Message) { $Message } else { "Release $tagName" }
git commit -m $commitMessage
git tag -a $tagName -m "Release $tagName"

git push origin $branch
git push origin $tagName

Write-Host ""
Write-Host "Tag $tagName enviada."
Write-Host "O GitHub Actions vai compilar e criar a release."
Write-Host "Acompanhe em: (Actions do repositorio) / Releases"
