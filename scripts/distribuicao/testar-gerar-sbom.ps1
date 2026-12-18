# Fixtures do gerar-sbom.ps1: lockfile/licenças/deps/manifesto mínimos,
# deduplicação por RID, exclusões (ILLink, runtime de outro sistema) e
# recusas (sem licença, versões múltiplas, sem deps.json). Roda no CI.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "gerar-sbom.ps1"
$falhas = 0
$hashB64 = [Convert]::ToBase64String((New-Object byte[] 64))

function Nova-Fixture([string]$LockExtra, [bool]$ComDeps = $true) {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-sbom-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path (Join-Path $pasta "scripts/distribuicao") -Force | Out-Null
  New-Item -ItemType Directory -Path (Join-Path $pasta "Drivers") -Force | Out-Null
  $lock = @"
{
  "version": 1,
  "dependencies": {
    "net8.0-windows7.0": {
      "Direto": { "type": "Direct", "resolved": "1.0.0", "contentHash": "$hashB64",
                  "dependencies": { "Transitivo": "2.0.0" } },
      "Transitivo": { "type": "Transitive", "resolved": "2.0.0", "contentHash": "$hashB64" },
      "Microsoft.NET.ILLink.Tasks": { "type": "Transitive", "resolved": "8.0.0", "contentHash": "$hashB64" },
      "runtime.linux-x64": { "type": "Transitive", "resolved": "8.0.0", "contentHash": "$hashB64" }
      $LockExtra
    },
    "net8.0-windows7.0/win-x64": {
      "Direto": { "type": "Direct", "resolved": "1.0.0", "contentHash": "$hashB64" }
    }
  }
}
"@
  $lock | Out-File (Join-Path $pasta "packages.lock.json") -Encoding utf8
  @'
{
  "packages": {
    "Direto": { "licenseConcluded": "MIT", "supplier": "Organization: Teste" },
    "Transitivo": { "licenseConcluded": "Apache-2.0", "supplier": "Organization: Teste" }
  },
  "drivers": {
    "CH340": { "licenseConcluded": "LicenseRef-Teste", "contributor": "Teste" }
  }
}
'@ | Out-File (Join-Path $pasta "scripts/distribuicao/licencas.json") -Encoding utf8
  (("a" * 64) + "  CH340/ch341ser.sys") |
    Out-File (Join-Path $pasta "Drivers/SHA256SUMS.txt") -Encoding ascii
  @("- Direto 1.0.0 - MIT", "- Transitivo 2.0.0") |
    Out-File (Join-Path $pasta "THIRD-PARTY-NOTICES.txt") -Encoding utf8
  if ($ComDeps) {
    foreach ($rid in @("win-x64", "win-x86")) {
      $dir = Join-Path $pasta "obj/Release/net8.0-windows/$rid"
      New-Item -ItemType Directory -Path $dir -Force | Out-Null
      @"
{ "libraries": {
    "runtimepack.Microsoft.NETCore.App.Runtime.$rid/8.0.0": {},
    "runtimepack.Microsoft.WindowsDesktop.App.Runtime.$rid/8.0.0": {}
} }
"@ | Out-File (Join-Path $dir "ResetExplode.deps.json") -Encoding utf8
    }
  }
  return $pasta
}

function Caso([string]$Nome, [int]$Esperado, [string]$Pasta) {
  $saida = & pwsh -NoProfile -File $script -Versao "0.17.0" -Sha ("a" * 40) `
    -Raiz $Pasta -Agora "2026-12-13T00:00:00Z" 2>&1 | Out-String
  if ($LASTEXITCODE -ne $Esperado) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado, veio $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $Esperado)" }
}

$p = Nova-Fixture ""
Caso "gerar aceita" 0 $p
$sbom = Get-Content (Join-Path $p "sbom.spdx.json") -Raw | ConvertFrom-Json
$nomes = @($sbom.packages | ForEach-Object { $_.name })
# Raiz + Direto + Transitivo + 4 runtime packs; sem ILLink/linux, sem duplicar Direto.
if ($nomes.Count -ne 7 -or $nomes -contains "Microsoft.NET.ILLink.Tasks" -or
    @($nomes | Where-Object { $_ -eq "Direto" }).Count -ne 1 -or
    @($sbom.files).Count -ne 1 -or $sbom.creationInfo.created -ne "2026-12-13T00:00:00Z") {
  Write-Host "::error title=Fixture falhou::SBOM inesperado: $($nomes -join ', ')"
  $falhas++
} else { Write-Host "OK SBOM deduplicado sem ILLink/linux" }
Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue

$p2 = Nova-Fixture ", `"SemLicenca`": { `"type`": `"Transitive`", `"resolved`": `"1.0.0`", `"contentHash`": `"$hashB64`" }"
Caso "pacote sem licenca recusa" 1 $p2
Remove-Item $p2 -Recurse -Force -ErrorAction SilentlyContinue

$p3 = Nova-Fixture "" $false
Caso "sem deps.json recusa" 1 $p3
Remove-Item $p3 -Recurse -Force -ErrorAction SilentlyContinue

# Mesmo pacote em duas versoes entre RIDs recusa com mensagem clara
$p4 = Nova-Fixture ""
$lockPath = Join-Path $p4 "packages.lock.json"
$lockText = Get-Content $lockPath -Raw
$idx = $lockText.IndexOf("win-x64")
$lockText = $lockText.Substring(0, $idx) +
  $lockText.Substring($idx).Replace('"resolved": "1.0.0"', '"resolved": "9.9.9"')
$lockText | Out-File $lockPath -Encoding utf8
Caso "versoes multiplas recusa" 1 $p4
Remove-Item $p4 -Recurse -Force -ErrorAction SilentlyContinue

# Dois deps.json do mesmo RID e nenhum do outro recusa
$p5 = Nova-Fixture ""
Remove-Item (Join-Path $p5 "obj/Release/net8.0-windows/win-x86") -Recurse -Force
$extra = Join-Path $p5 "obj/Debug/net8.0-windows/win-x64"
New-Item -ItemType Directory -Path $extra -Force | Out-Null
Copy-Item (Join-Path $p5 "obj/Release/net8.0-windows/win-x64/ResetExplode.deps.json") `
  (Join-Path $extra "ResetExplode.deps.json")
Caso "deps duplicado mesmo RID recusa" 1 $p5
Remove-Item $p5 -Recurse -Force -ErrorAction SilentlyContinue

# Licenca orfa de pacote recusa
$p6 = Nova-Fixture ""
$licPath = Join-Path $p6 "scripts/distribuicao/licencas.json"
(Get-Content $licPath -Raw).Replace('"Transitivo":', '"Orfao": { "licenseConcluded": "MIT", "supplier": "Organization: Teste" }, "Transitivo":') |
  Out-File $licPath -Encoding utf8
Caso "licenca orfa recusa" 1 $p6
Remove-Item $p6 -Recurse -Force -ErrorAction SilentlyContinue

# Driver duplicado no manifesto recusa
$p7 = Nova-Fixture ""
$manPath = Join-Path $p7 "Drivers/SHA256SUMS.txt"
$linhaDriver = Get-Content $manPath -Raw
($linhaDriver.TrimEnd() + "`n" + $linhaDriver.TrimEnd()) | Out-File $manPath -Encoding ascii
Caso "driver duplicado recusa" 1 $p7
Remove-Item $p7 -Recurse -Force -ErrorAction SilentlyContinue

# THIRD-PARTY divergente do lockfile recusa (bump sem atualizar avisos)
$p8 = Nova-Fixture ""
$avisosPath = Join-Path $p8 "THIRD-PARTY-NOTICES.txt"
(Get-Content $avisosPath -Raw).Replace("Transitivo 2.0.0", "Transitivo 2.0.1") |
  Out-File $avisosPath -Encoding utf8
Caso "avisos versao divergente recusa" 1 $p8
Remove-Item $p8 -Recurse -Force -ErrorAction SilentlyContinue

$p9 = Nova-Fixture ""
"- Extra 1.0.0" | Add-Content (Join-Path $p9 "THIRD-PARTY-NOTICES.txt")
Caso "avisos pacote extra recusa" 1 $p9
Remove-Item $p9 -Recurse -Force -ErrorAction SilentlyContinue

# Sha curto/vazio recusa (namespace nao pode ficar sem commit)
$p10 = Nova-Fixture ""
$saida = & pwsh -NoProfile -File $script -Versao "0.17.0" -Sha "abc123" `
  -Raiz $p10 -Agora "2026-12-13T00:00:00Z" 2>&1 | Out-String
if ($LASTEXITCODE -eq 0) {
  Write-Host "::error title=Fixture falhou::sha curto aceito. Saida: $saida"
  $falhas++
} else { Write-Host "OK sha curto recusa" }
Remove-Item $p10 -Recurse -Force -ErrorAction SilentlyContinue

# Driver com licenseConcluded NOASSERTION (o estado real dos 4 grupos
# em licencas.json) avisa com ::warning uma vez por grupo, mas gera o
# SBOM e sai 0: licenca nao concluida nao e erro de geracao, e fato a
# sinalizar. O segundo arquivo do mesmo grupo prova a deduplicacao.
$p11 = Nova-Fixture ""
$licDriverPath = Join-Path $p11 "scripts/distribuicao/licencas.json"
(Get-Content $licDriverPath -Raw).Replace('"LicenseRef-Teste"', '"NOASSERTION"') |
  Out-File $licDriverPath -Encoding utf8
(("b" * 64) + "  CH340/outro.sys") | Add-Content (Join-Path $p11 "Drivers/SHA256SUMS.txt")
$saida = & pwsh -NoProfile -File $script -Versao "0.17.0" -Sha ("a" * 40) `
  -Raiz $p11 -Agora "2026-12-13T00:00:00Z" 2>&1 | Out-String
$sbomDriver = Get-Content (Join-Path $p11 "sbom.spdx.json") -Raw | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or $saida -notmatch "::warning" -or
    $saida -notmatch "CH340" -or $saida -notmatch "NOASSERTION" -or
    ([regex]::Matches($saida, "::warning")).Count -ne 1 -or
    @($sbomDriver.files)[0].licenseConcluded -ne "NOASSERTION") {
  Write-Host "::error title=Fixture falhou::driver NOASSERTION sem aviso unico ou sem gerar. Exit: $LASTEXITCODE. Saida: $saida"
  $falhas++
} else { Write-Host "OK driver NOASSERTION avisa e gera (exit 0)" }
Remove-Item $p11 -Recurse -Force -ErrorAction SilentlyContinue

if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de gerar-sbom passaram."
exit 0
