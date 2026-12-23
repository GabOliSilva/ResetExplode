# Fixtures do montar-pacotes.ps1: zips com conjunto exato, notas só da
# seção atual e recusas (documento/exe ausente, seção de outra versão).
# Roda no CI.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "montar-pacotes.ps1"
$falhas = 0

function Nova-Fixture([string]$Novidades) {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-mont-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist") -Force | Out-Null
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist32") -Force | Out-Null
  "exe64" | Out-File (Join-Path $pasta "dist/ResetExplode.exe") -Encoding ascii
  "exe86" | Out-File (Join-Path $pasta "dist32/ResetExplode.exe") -Encoding ascii
  foreach ($doc in @("LEIA-ME.txt", "LICENSE", "THIRD-PARTY-NOTICES.txt", "PRIVACY.md", "SECURITY.md")) {
    "doc $doc" | Out-File (Join-Path $pasta $doc) -Encoding ascii
  }
  $Novidades | Out-File (Join-Path $pasta "NOVIDADES.md") -Encoding utf8
  return $pasta
}

function Caso([string]$Nome, [int]$Esperado, [string]$Pasta) {
  $saida = & pwsh -NoProfile -File $script -Versao "0.17.0" -Curta "0.17" `
    -Sha "abc123" -Raiz $Pasta 2>&1 | Out-String
  if ($LASTEXITCODE -ne $Esperado) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado, veio $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $Esperado)" }
}

$novidades = "## Novidades da v0.17`n`n- item atual`n`n## Novidades da v0.16`n`n- item antigo`n"
$p = Nova-Fixture $novidades
Caso "montar aceita" 0 $p
Caso "montar de novo aceita (Force)" 0 $p
$notas = Get-Content (Join-Path $p "NOTAS-RELEASE.md") -Raw
if ($notas -notmatch "item atual" -or $notas -match "item antigo" -or
    $notas -notmatch "Versao 0\.17\.0 - commit abc123") {
  Write-Host "::error title=Fixture falhou::notas incorretas: $notas"
  $falhas++
} else { Write-Host "OK notas so da secao atual" }

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead((Join-Path $p "ResetExplode-x86.zip"))
try {
  $nomes = @($zip.Entries | ForEach-Object { $_.FullName } | Sort-Object)
  $esperado = @("LEIA-ME.txt", "LICENSE.txt", "PRIVACY.md", "SECURITY.md", "ResetExplode-x86.exe", "THIRD-PARTY-NOTICES.txt") | Sort-Object
  if (($nomes -join ",") -ne ($esperado -join ",")) {
    Write-Host "::error title=Fixture falhou::zip x86 contem $($nomes -join ', ')"
    $falhas++
  } else { Write-Host "OK zip x86 com conjunto exato" }
} finally { $zip.Dispose() }
Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue

# Seção da v0.170 não pode satisfazer a v0.17.
$p2 = Nova-Fixture "## Novidades da v0.170`n`n- outra versao`n"
Caso "secao v0.170 nao casa v0.17" 1 $p2
Remove-Item $p2 -Recurse -Force -ErrorAction SilentlyContinue

$p3 = Nova-Fixture $novidades
Remove-Item (Join-Path $p3 "PRIVACY.md")
Caso "documento ausente recusa" 1 $p3
Remove-Item $p3 -Recurse -Force -ErrorAction SilentlyContinue

$p4 = Nova-Fixture $novidades
"" | Out-File (Join-Path $p4 "PRIVACY.md") -Encoding ascii -NoNewline
Caso "documento vazio recusa" 1 $p4
Remove-Item $p4 -Recurse -Force -ErrorAction SilentlyContinue

$p5 = Nova-Fixture $novidades
"dll" | Out-File (Join-Path $p5 "dist/iCUESDK.x64_2019.dll") -Encoding ascii
Caso "arquivo extra no dist recusa" 1 $p5
Remove-Item $p5 -Recurse -Force -ErrorAction SilentlyContinue

$p6 = Nova-Fixture $novidades
"residuo" | Out-File (Join-Path $p6 "dist32/residuo.txt") -Encoding ascii
Caso "arquivo extra no dist32 recusa" 1 $p6
Remove-Item $p6 -Recurse -Force -ErrorAction SilentlyContinue

# Tetos de tamanho (MF-RELEASE-TETO-PACOTE): a fixture encolhe o teto
# pela variavel de ambiente e exige a recusa nomeando o referente.
function CasoTeto([string]$Nome, [string]$Ambiente, [string]$Valor, [string]$Referente) {
  $pastaT = Nova-Fixture $novidades
  [Environment]::SetEnvironmentVariable($Ambiente, $Valor)
  try {
    $saidaT = & pwsh -NoProfile -File $script -Versao "0.17.0" -Curta "0.17" `
      -Sha "abc123" -Raiz $pastaT 2>&1 | Out-String
    if ($LASTEXITCODE -ne 1 -or $saidaT -notmatch [regex]::Escape($Referente)) {
      Write-Host "::error title=Fixture falhou::$Nome - esperado exit 1 nomeando '$Referente', veio exit $LASTEXITCODE. Saida: $saidaT"
      $script:falhas++
    } else { Write-Host "OK $Nome (exit 1, referente nomeado)" }
  } finally {
    [Environment]::SetEnvironmentVariable($Ambiente, $null)
    Remove-Item $pastaT -Recurse -Force -ErrorAction SilentlyContinue
  }
}
CasoTeto "teto do zip x64 recusa nomeando o referente" "RESET_TETO_ZIP_X64_BYTES" "10" "zip de download x64 (ResetExplode.zip)"
CasoTeto "teto do executavel x64 recusa nomeando o referente" "RESET_TETO_EXE_X64_BYTES" "2" "executavel solto x64 (dist/ResetExplode.exe)"
CasoTeto "teto invalido recusa" "RESET_TETO_ZIP_X86_BYTES" "abc" "RESET_TETO_ZIP_X86_BYTES"

# SDK exato nas notas (MF-RELEASE-REPRODUTIBILIDADE): com -Sdk, as
# notas registram a versao exata; SDK que nao e versao recusa.
$p7 = Nova-Fixture $novidades
$saidaSdk = & pwsh -NoProfile -File $script -Versao "0.17.0" -Curta "0.17" `
  -Sha "abc123" -Sdk "8.0.404" -Raiz $p7 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) {
  Write-Host "::error title=Fixture falhou::montar com SDK valido - esperado exit 0, veio $LASTEXITCODE. Saida: $saidaSdk"
  $falhas++
} else {
  $notasSdk = Get-Content (Join-Path $p7 "NOTAS-RELEASE.md") -Raw
  if ($notasSdk -notmatch [regex]::Escape("SDK .NET usado no build: 8.0.404")) {
    Write-Host "::error title=Fixture falhou::notas sem a linha do SDK exato: $notasSdk"
    $falhas++
  } else { Write-Host "OK notas registram o SDK exato" }
}
Remove-Item $p7 -Recurse -Force -ErrorAction SilentlyContinue

$p8 = Nova-Fixture $novidades
$saidaSdkRuim = & pwsh -NoProfile -File $script -Versao "0.17.0" -Curta "0.17" `
  -Sha "abc123" -Sdk "oito" -Raiz $p8 2>&1 | Out-String
if ($LASTEXITCODE -ne 1 -or $saidaSdkRuim -notmatch "SDK invalido") {
  Write-Host "::error title=Fixture falhou::SDK invalido - esperado exit 1 com 'SDK invalido', veio exit $LASTEXITCODE. Saida: $saidaSdkRuim"
  $falhas++
} else { Write-Host "OK SDK invalido recusa" }
Remove-Item $p8 -Recurse -Force -ErrorAction SilentlyContinue

if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de montar-pacotes passaram."
exit 0
