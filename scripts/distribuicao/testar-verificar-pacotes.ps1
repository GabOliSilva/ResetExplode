# Fixtures do verificar-pacotes.ps1: PE falso com assinatura, zips
# montados e SBOM mínimo válido, mais cada adulteração. Roda no CI.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "verificar-pacotes.ps1"
$falhas = 0

function Novo-Pe([string]$Caminho, [int]$Maquina) {
  $bytes = New-Object byte[] 512
  $bytes[0] = 0x4D; $bytes[1] = 0x5A                       # MZ
  [System.BitConverter]::GetBytes([int]0x80).CopyTo($bytes, 0x3c)
  $bytes[0x80] = 0x50; $bytes[0x81] = 0x45                 # PE\0\0
  [System.BitConverter]::GetBytes([uint16]$Maquina).CopyTo($bytes, 0x84)
  [System.IO.File]::WriteAllBytes($Caminho, $bytes)
}

function Novo-Sbom([string]$Caminho, [scriptblock]$Mutar) {
  $pacote = {
    param($nome, $id)
    [ordered]@{
      name = $nome; SPDXID = $id; versionInfo = "1.0"
      downloadLocation = "NOASSERTION"; licenseConcluded = "MIT"
      supplier = "Organization: Teste"
    }
  }
  $sbom = [ordered]@{
    spdxVersion = "SPDX-2.3"; SPDXID = "SPDXRef-DOCUMENT"
    name = "RESET-EXPLODE-0.17.0"
    documentNamespace = "https://github.com/GabOliSilva/ResetExplode/sbom/" + ("a" * 40)
    hasDescribes = @("SPDXRef-Package-RESET-EXPLODE")
    packages = @(
      (& $pacote "RESET EXPLODE" "SPDXRef-Package-RESET-EXPLODE"),
      (& $pacote "runtimepack.Microsoft.NETCore.App.Runtime.win-x64" "SPDXRef-Package-runtime-net-x64"),
      (& $pacote "runtimepack.Microsoft.NETCore.App.Runtime.win-x86" "SPDXRef-Package-runtime-net-x86"),
      (& $pacote "runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64" "SPDXRef-Package-runtime-desktop-x64"),
      (& $pacote "runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x86" "SPDXRef-Package-runtime-desktop-x86")
    )
    files = @(
      [ordered]@{
        fileName = "./Drivers/CH340/ch341ser.sys"; SPDXID = "SPDXRef-File-ch341ser"
        licenseConcluded = "LicenseRef-Teste"
        fileContributors = @("Contribuidor Teste")
        checksums = @([ordered]@{ algorithm = "SHA256"; checksumValue = ("a" * 64) })
      }
    )
    relationships = @(
      [ordered]@{
        spdxElementId = "SPDXRef-Package-RESET-EXPLODE"
        relationshipType = "CONTAINS"; relatedSpdxElement = "SPDXRef-File-ch341ser"
      }
    )
  }
  $sbom.packages[0].versionInfo = "0.17.0"
  if ($Mutar) { & $Mutar $sbom }
  $sbom | ConvertTo-Json -Depth 8 | Out-File $Caminho -Encoding utf8
}

function Nova-Fixture {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-ver-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist") -Force | Out-Null
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist32") -Force | Out-Null
  Novo-Pe (Join-Path $pasta "dist/ResetExplode.exe") 0x8664
  Novo-Pe (Join-Path $pasta "dist32/ResetExplode-x86.exe") 0x14c
  foreach ($doc in @("LEIA-ME.txt", "LICENSE.txt", "THIRD-PARTY-NOTICES.txt", "PRIVACY.md", "SECURITY.md")) {
    "doc" | Out-File (Join-Path $pasta "dist/$doc") -Encoding ascii
  }
  Compress-Archive -Path (Join-Path $pasta "dist/ResetExplode.exe"),
    (Join-Path $pasta "dist/LEIA-ME.txt"), (Join-Path $pasta "dist/LICENSE.txt"),
    (Join-Path $pasta "dist/THIRD-PARTY-NOTICES.txt"), (Join-Path $pasta "dist/PRIVACY.md"), (Join-Path $pasta "dist/SECURITY.md") `
    -DestinationPath (Join-Path $pasta "ResetExplode.zip")
  Compress-Archive -Path (Join-Path $pasta "dist32/ResetExplode-x86.exe"),
    (Join-Path $pasta "dist/LEIA-ME.txt"), (Join-Path $pasta "dist/LICENSE.txt"),
    (Join-Path $pasta "dist/THIRD-PARTY-NOTICES.txt"), (Join-Path $pasta "dist/PRIVACY.md"), (Join-Path $pasta "dist/SECURITY.md") `
    -DestinationPath (Join-Path $pasta "ResetExplode-x86.zip")
  Novo-Sbom (Join-Path $pasta "sbom.spdx.json") $null
  $shaFixture = "a" * 40
  "Versao 0.17.0 - commit $shaFixture`nConfira o download com o SHA256SUMS.txt desta release.`n`n## Novidades da v0.17`n- Item da versao.`n" |
    Out-File (Join-Path $pasta "NOTAS-RELEASE.md") -Encoding utf8
  return $pasta
}

function Caso([string]$Nome, [int]$Esperado, [string]$Pasta, [string]$Fonte = "") {
  $argumentos = @("-Versao", "0.17.0", "-Sha", ("a" * 40), "-Raiz", $Pasta,
    "-MinDrivers", "1", "-PularVersaoExe")
  if ($Fonte) { $argumentos += @("-RaizFonte", $Fonte) }
  $saida = & pwsh -NoProfile -File $script @argumentos 2>&1 | Out-String
  if ($LASTEXITCODE -ne $Esperado) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado, veio $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $Esperado)" }
}

$p = Nova-Fixture
Caso "pacotes integros aceita" 0 $p

# Arquitetura trocada
Novo-Pe (Join-Path $p "dist/ResetExplode.exe") 0x14c
Caso "arquitetura trocada recusa" 1 $p
Novo-Pe (Join-Path $p "dist/ResetExplode.exe") 0x8664

# Sem assinatura MZ
$bytes = [System.IO.File]::ReadAllBytes((Join-Path $p "dist/ResetExplode.exe"))
$bytes[0] = 0; [System.IO.File]::WriteAllBytes((Join-Path $p "dist/ResetExplode.exe"), $bytes)
Caso "sem MZ recusa" 1 $p
Novo-Pe (Join-Path $p "dist/ResetExplode.exe") 0x8664

# Zip sem PRIVACY
Remove-Item (Join-Path $p "ResetExplode.zip")
Compress-Archive -Path (Join-Path $p "dist/ResetExplode.exe"),
  (Join-Path $p "dist/LEIA-ME.txt"), (Join-Path $p "dist/LICENSE.txt"),
  (Join-Path $p "dist/THIRD-PARTY-NOTICES.txt") `
  -DestinationPath (Join-Path $p "ResetExplode.zip")
Caso "zip incompleto recusa" 1 $p

# SBOM com relação quebrada (zip restaurado antes)
Remove-Item (Join-Path $p "ResetExplode.zip")
Compress-Archive -Path (Join-Path $p "dist/ResetExplode.exe"),
  (Join-Path $p "dist/LEIA-ME.txt"), (Join-Path $p "dist/LICENSE.txt"),
  (Join-Path $p "dist/THIRD-PARTY-NOTICES.txt"), (Join-Path $p "dist/PRIVACY.md"), (Join-Path $p "dist/SECURITY.md") `
  -DestinationPath (Join-Path $p "ResetExplode.zip")
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.relationships[0].relatedSpdxElement = "SPDXRef-File-inexistente"
}
Caso "sbom relacao quebrada recusa" 1 $p

Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.packages[1].SPDXID = $s.packages[0].SPDXID
}
Caso "sbom id duplicado recusa" 1 $p

Novo-Sbom (Join-Path $p "sbom.spdx.json") $null
Caso "restaurado aceita" 0 $p

# Exe do zip divergente do avulso (mesma arquitetura, byte trocado)
$bytes = [System.IO.File]::ReadAllBytes((Join-Path $p "dist/ResetExplode.exe"))
$bytes[400] = 0xFF; [System.IO.File]::WriteAllBytes((Join-Path $p "dist/ResetExplode.exe"), $bytes)
Caso "exe do zip divergente recusa" 1 $p
Novo-Pe (Join-Path $p "dist/ResetExplode.exe") 0x8664
Caso "exe restaurado aceita" 0 $p

# SBOM sem pack x86, com driver a mais e raiz de outra versao recusa
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.packages = @($s.packages | Where-Object { $_.name -notlike "*win-x86" })
}
Caso "sbom sem runtime x86 recusa" 1 $p
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.files = @($s.files) + @([ordered]@{
    fileName = "./Drivers/extra.sys"; SPDXID = "SPDXRef-File-extra"
    licenseConcluded = "LicenseRef-Teste"
    checksums = @([ordered]@{ algorithm = "SHA256"; checksumValue = ("b" * 64) }) })
}
Caso "sbom driver a mais recusa" 1 $p
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.packages[0].versionInfo = "9.9.9"
}
Caso "sbom raiz outra versao recusa" 1 $p
Novo-Sbom (Join-Path $p "sbom.spdx.json") $null
Caso "sbom conjunto exato aceita" 0 $p

# Notas ausentes, de outra versao/commit ou sem secao recusam
$notasBoas = Get-Content (Join-Path $p "NOTAS-RELEASE.md") -Raw
Remove-Item (Join-Path $p "NOTAS-RELEASE.md")
Caso "notas ausentes recusa" 1 $p
$notasBoas.Replace("Versao 0.17.0", "Versao 0.16.0") |
  Out-File (Join-Path $p "NOTAS-RELEASE.md") -Encoding utf8
Caso "notas de outra versao recusa" 1 $p
$notasBoas.Replace("a" * 40, "b" * 40) |
  Out-File (Join-Path $p "NOTAS-RELEASE.md") -Encoding utf8
Caso "notas de outro commit recusa" 1 $p
$notasBoas.Replace("## Novidades da v0.17", "## Novidades da v0.16") |
  Out-File (Join-Path $p "NOTAS-RELEASE.md") -Encoding utf8
Caso "notas sem secao da versao recusa" 1 $p
$notasBoas | Out-File (Join-Path $p "NOTAS-RELEASE.md") -Encoding utf8
Caso "notas restauradas aceita" 0 $p

# SBOM de outro commit / outro nome recusa (namespace exato)
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.documentNamespace = "https://github.com/GabOliSilva/ResetExplode/sbom/" + ("b" * 40)
}
Caso "sbom de outro commit recusa" 1 $p
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.name = "RESET-EXPLODE-0.16.0"
}
Caso "sbom de outra versao recusa" 1 $p
Novo-Sbom (Join-Path $p "sbom.spdx.json") $null
Caso "sbom restaurado aceita" 0 $p


# Reconferencia contra a fonte: fonte integra aceita; documento/notas/
# SBOM forjados de forma consistente (zip remontado) recusam.
$fonte = Join-Path ([System.IO.Path]::GetTempPath()) ("re-fonte-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path (Join-Path $fonte "scripts/distribuicao") -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $fonte "Drivers") -Force | Out-Null
foreach ($doc in @("LEIA-ME.txt", "LICENSE", "THIRD-PARTY-NOTICES.txt", "PRIVACY.md", "SECURITY.md")) {
  "doc" | Out-File (Join-Path $fonte $doc) -Encoding ascii
}
"## Novidades da v0.17`n- Item da versao.`n" |
  Out-File (Join-Path $fonte "NOVIDADES.md") -Encoding utf8
'{"version":1,"dependencies":{}}' |
  Out-File (Join-Path $fonte "packages.lock.json") -Encoding ascii
'{"packages":{},"drivers":{"CH340":{"licenseConcluded":"LicenseRef-Teste","contributor":"Contribuidor Teste"}}}' |
  Out-File (Join-Path $fonte "scripts/distribuicao/licencas.json") -Encoding ascii
(("a" * 64) + "  CH340/ch341ser.sys") |
  Out-File (Join-Path $fonte "Drivers/SHA256SUMS.txt") -Encoding ascii
Caso "fonte integra aceita" 0 $p $fonte

# PRIVACY adulterado no dist E nos zips (autoconsistente) recusa com fonte
"adulterado" | Out-File (Join-Path $p "dist/PRIVACY.md") -Encoding ascii
foreach ($zipPar in @(@("ResetExplode.zip", "dist/ResetExplode.exe"),
                      @("ResetExplode-x86.zip", "dist32/ResetExplode-x86.exe"))) {
  Remove-Item (Join-Path $p $zipPar[0])
  Compress-Archive -Path (Join-Path $p $zipPar[1]),
    (Join-Path $p "dist/LEIA-ME.txt"), (Join-Path $p "dist/LICENSE.txt"),
    (Join-Path $p "dist/THIRD-PARTY-NOTICES.txt"), (Join-Path $p "dist/PRIVACY.md"),
    (Join-Path $p "dist/SECURITY.md") -DestinationPath (Join-Path $p $zipPar[0])
}
Caso "documento forjado consistente recusa com fonte" 1 $p $fonte
"doc" | Out-File (Join-Path $p "dist/PRIVACY.md") -Encoding ascii
foreach ($zipPar in @(@("ResetExplode.zip", "dist/ResetExplode.exe"),
                      @("ResetExplode-x86.zip", "dist32/ResetExplode-x86.exe"))) {
  Remove-Item (Join-Path $p $zipPar[0])
  Compress-Archive -Path (Join-Path $p $zipPar[1]),
    (Join-Path $p "dist/LEIA-ME.txt"), (Join-Path $p "dist/LICENSE.txt"),
    (Join-Path $p "dist/THIRD-PARTY-NOTICES.txt"), (Join-Path $p "dist/PRIVACY.md"),
    (Join-Path $p "dist/SECURITY.md") -DestinationPath (Join-Path $p $zipPar[0])
}
Caso "documento restaurado aceita com fonte" 0 $p $fonte

# Corpo das notas forjado mantendo cabecalho/secao recusa com fonte
$notasBoas.Replace("- Item da versao.", "- Item forjado.") |
  Out-File (Join-Path $p "NOTAS-RELEASE.md") -Encoding utf8
Caso "notas forjadas recusa com fonte" 1 $p $fonte
$notasBoas | Out-File (Join-Path $p "NOTAS-RELEASE.md") -Encoding utf8

# Hash de driver forjado no SBOM recusa com fonte
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.files[0].checksums[0].checksumValue = ("b" * 64)
}
Caso "sbom driver forjado recusa com fonte" 1 $p $fonte

# Pacote NuGet fora do lockfile recusa com fonte
Novo-Sbom (Join-Path $p "sbom.spdx.json") {
  param($s) $s.packages = @($s.packages) + @([ordered]@{
    name = "Pacote.Forjado"; SPDXID = "SPDXRef-Package-Pacote-Forjado"
    versionInfo = "9.9.9"
    downloadLocation = "https://api.nuget.org/v3-flatcontainer/pacote.forjado/9.9.9/pacote.forjado.9.9.9.nupkg"
    licenseConcluded = "MIT"; supplier = "Organization: Teste"
    checksums = @([ordered]@{ algorithm = "SHA512"; checksumValue = ("c" * 128) })
    externalRefs = @([ordered]@{ referenceType = "purl"; referenceLocator = "pkg:nuget/Pacote.Forjado@9.9.9" }) })
}
Caso "sbom pacote fora do lockfile recusa com fonte" 1 $p $fonte
Novo-Sbom (Join-Path $p "sbom.spdx.json") $null
Caso "sbom restaurado aceita com fonte" 0 $p $fonte
Remove-Item $fonte -Recurse -Force -ErrorAction SilentlyContinue

Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue
if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de verificar-pacotes passaram."
exit 0
