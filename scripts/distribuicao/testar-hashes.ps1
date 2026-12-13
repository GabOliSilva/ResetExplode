# Fixtures do hashes.ps1: gerar/conferir com pacotes falsos e cada
# adulteração (linha removida, extra, duplicada, malformada, hash
# divergente, arquivo vazio). Roda no CI.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "hashes.ps1"
$falhas = 0

function Nova-Fixture {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-hash-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist") -Force | Out-Null
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist32") -Force | Out-Null
  "exe64" | Out-File (Join-Path $pasta "dist/ResetExplode.exe") -Encoding ascii
  "exe86" | Out-File (Join-Path $pasta "dist32/ResetExplode-x86.exe") -Encoding ascii
  "zip64" | Out-File (Join-Path $pasta "ResetExplode.zip") -Encoding ascii
  "zip86" | Out-File (Join-Path $pasta "ResetExplode-x86.zip") -Encoding ascii
  "{}" | Out-File (Join-Path $pasta "sbom.spdx.json") -Encoding ascii
  return $pasta
}

function Caso([string]$Nome, [int]$Esperado, [string]$Modo, [string]$Pasta) {
  $saida = & pwsh -NoProfile -File $script -Modo $Modo -Raiz $Pasta 2>&1 | Out-String
  if ($LASTEXITCODE -ne $Esperado) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado, veio $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $Esperado)" }
}

$p = Nova-Fixture
Caso "gerar aceita" 0 "gerar" $p
Caso "conferir integro aceita" 0 "conferir" $p
Caso "gerar de novo nao duplica" 0 "gerar" $p
Caso "conferir apos regerar aceita" 0 "conferir" $p
$sums = Join-Path $p "SHA256SUMS.txt"
$originais = Get-Content $sums

$originais | Select-Object -Skip 1 | Out-File $sums -Encoding ascii
Caso "linha removida recusa" 1 "conferir" $p

@($originais) + ("0" * 64 + "  estranho.exe") | Out-File $sums -Encoding ascii
Caso "linha extra recusa" 1 "conferir" $p

@($originais) + $originais[0] | Out-File $sums -Encoding ascii
Caso "linha duplicada recusa" 1 "conferir" $p

@($originais | Select-Object -Skip 1) + "linha qualquer" | Out-File $sums -Encoding ascii
Caso "linha malformada recusa" 1 "conferir" $p

$originais | Out-File $sums -Encoding ascii
"adulterado" | Out-File (Join-Path $p "ResetExplode.zip") -Encoding ascii
Caso "hash divergente recusa" 1 "conferir" $p

"zip64" | Out-File (Join-Path $p "ResetExplode.zip") -Encoding ascii
"" | Out-File (Join-Path $p "sbom.spdx.json") -Encoding ascii -NoNewline
Caso "arquivo vazio recusa" 1 "conferir" $p
Caso "gerar com vazio recusa" 1 "gerar" $p

Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue
if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de hashes passaram."
exit 0
