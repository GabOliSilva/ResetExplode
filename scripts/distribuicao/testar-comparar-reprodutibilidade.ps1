# Fixtures do comparar-reprodutibilidade.ps1: dois builds com bytes
# iguais aceitam; divergencia em qualquer arquitetura, arquivo ausente
# ou vazio recusam nomeando o referente. Roda no CI.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "comparar-reprodutibilidade.ps1"
$falhas = 0

function Nova-Fixture([string]$Exe64, [string]$Exe86) {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) (("re-repro-" + [guid]::NewGuid().ToString("N")))
  New-Item -ItemType Directory -Path $pasta -Force | Out-Null
  $x64 = Join-Path $pasta "x64.exe"
  $x86 = Join-Path $pasta "x86.exe"
  $Exe64 | Out-File $x64 -Encoding ascii
  $Exe86 | Out-File $x86 -Encoding ascii
  return @{ Pasta = $pasta; X64 = $x64; X86 = $x86 }
}

function Caso([string]$Nome, [int]$Esperado, [string]$Trecho, $Primeiro, $Segundo) {
  $saida = & pwsh -NoProfile -File $script -X64Primeiro $Primeiro.X64 -X64Segundo $Segundo.X64 `
    -X86Primeiro $Primeiro.X86 -X86Segundo $Segundo.X86 2>&1 | Out-String
  if ($LASTEXITCODE -ne $Esperado -or ($Trecho -and $saida -notmatch [regex]::Escape($Trecho))) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado com '$Trecho', veio exit $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $Esperado)" }
}

$a = Nova-Fixture "exe64-identico" "exe86-identico"
$b = Nova-Fixture "exe64-identico" "exe86-identico"
Caso "builds identicos aceitam" 0 "Reprodutibilidade conferida" $a $b
Remove-Item $a.Pasta -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $b.Pasta -Recurse -Force -ErrorAction SilentlyContinue

$a = Nova-Fixture "exe64-a" "exe86-identico"
$b = Nova-Fixture "exe64-b" "exe86-identico"
Caso "x64 divergente recusa nomeando o referente" 1 "executavel solto x64" $a $b
Remove-Item $a.Pasta -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $b.Pasta -Recurse -Force -ErrorAction SilentlyContinue

$a = Nova-Fixture "exe64-identico" "exe86-a"
$b = Nova-Fixture "exe64-identico" "exe86-b"
Caso "x86 divergente recusa nomeando o referente" 1 "executavel solto x86" $a $b
Remove-Item $a.Pasta -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $b.Pasta -Recurse -Force -ErrorAction SilentlyContinue

$a = Nova-Fixture "exe64-identico" "exe86-identico"
$b = Nova-Fixture "exe64-identico" "exe86-identico"
Remove-Item $b.X64
Caso "segundo build ausente recusa" 1 "Build ausente ou vazio" $a $b
Remove-Item $a.Pasta -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $b.Pasta -Recurse -Force -ErrorAction SilentlyContinue

$a = Nova-Fixture "exe64-identico" "exe86-identico"
$b = Nova-Fixture "exe64-identico" "exe86-identico"
"" | Out-File $b.X86 -Encoding ascii -NoNewline
Caso "segundo build vazio recusa" 1 "Build ausente ou vazio" $a $b
Remove-Item $a.Pasta -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item $b.Pasta -Recurse -Force -ErrorAction SilentlyContinue

if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de comparar-reprodutibilidade passaram."
exit 0
