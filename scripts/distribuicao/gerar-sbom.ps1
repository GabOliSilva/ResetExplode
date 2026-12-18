# Gera o SBOM SPDX 2.3 da release: pacotes NuGet do lockfile (com
# licenca/supplier do mapa curado), runtime .NET embutido (deps.json
# por RID) e drivers seriais embutidos (manifesto SHA-256). Extraido
# do publicar.yml para ser testavel com fixtures (testar-gerar-sbom.ps1).
param(
  [Parameter(Mandatory = $true)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Versao,
  [Parameter(Mandatory = $true)][ValidatePattern('^[0-9a-f]{40}$')][string]$Sha,
  [string]$Raiz = ".",
  [string]$Agora = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
)

$ErrorActionPreference = "Stop"
# SBOM SPDX gerado do lockfile versionado: pacotes NuGet diretos
# e transitivos com versao resolvida e hash de conteudo. As
# secoes por RID repetem pacotes: deduplica por nome+versao,
# fora a ferramenta de build (ILLink) e os runtime packs de
# outros sistemas, que nao embarcam nos executaveis Windows.
$lock = Get-Content (Join-Path $Raiz "packages.lock.json") -Raw | ConvertFrom-Json
# Licenca/supplier por pacote: mapa curado versionado (afirmacao
# juridica nao sai de metadado automatico). Pacote sem entrada
# reprova aqui, antes de qualquer pacote ser montado.
$mapaLicencas = Get-Content (Join-Path $Raiz "scripts/distribuicao/licencas.json") -Raw | ConvertFrom-Json
$licencas = $mapaLicencas.packages
$licencasDrivers = $mapaLicencas.drivers
$vistos = @{}
$versaoPorNome = @{}
$pacotes = @()
$relacoes = @()
$diretos = @()
foreach ($tfm in $lock.dependencies.PSObject.Properties) {
  foreach ($dep in $tfm.Value.PSObject.Properties) {
    $info = $dep.Value
    if ($dep.Name -eq "Microsoft.NET.ILLink.Tasks") { continue }
    if ($dep.Name -like "runtime.*" -and $dep.Name -notlike "runtime.win-*") { continue }
    $chave = "$($dep.Name)@$($info.resolved)"
    if ($info.type -eq "Direct" -and $diretos -notcontains $dep.Name) { $diretos += $dep.Name }
    if ($info.dependencies) {
      foreach ($filho in $info.dependencies.PSObject.Properties) {
        $rel = "$($dep.Name)->$($filho.Name)"
        if (-not $vistos.ContainsKey("rel:$rel")) {
          $vistos["rel:$rel"] = $true
          $relacoes += [ordered]@{
            spdxElementId = "SPDXRef-Package-" + ($dep.Name -replace '[^A-Za-z0-9.-]', '-')
            relationshipType = "DEPENDS_ON"
            relatedSpdxElement = "SPDXRef-Package-" + ($filho.Name -replace '[^A-Za-z0-9.-]', '-')
          }
        }
      }
    }
    if ($versaoPorNome.ContainsKey($dep.Name) -and
        $versaoPorNome[$dep.Name] -ne $info.resolved) {
      # SPDXID e so o nome: duas versoes gerariam ID duplicado e o
      # erro so apareceria generico no verificador.
      Write-Host "::error title=SBOM versoes multiplas::Pacote $($dep.Name) em $($versaoPorNome[$dep.Name]) e $($info.resolved); resolva para uma versao no lockfile."
      exit 1
    }
    $versaoPorNome[$dep.Name] = $info.resolved
    if ($vistos.ContainsKey($chave)) { continue }
    $vistos[$chave] = $true
    $licenca = $licencas.PSObject.Properties[$dep.Name].Value
    if (-not $licenca) {
      Write-Host "::error title=SBOM sem licenca::Pacote $($dep.Name) sem entrada em scripts/distribuicao/licencas.json"
      exit 1
    }
    $hex = -join ([Convert]::FromBase64String($info.contentHash) | ForEach-Object { $_.ToString('x2') })
    $pacotes += [ordered]@{
      name = $dep.Name
      SPDXID = "SPDXRef-Package-" + ($dep.Name -replace '[^A-Za-z0-9.-]', '-')
      versionInfo = $info.resolved
      downloadLocation = "https://api.nuget.org/v3-flatcontainer/" + $dep.Name.ToLower() + "/" + $info.resolved + "/" + $dep.Name.ToLower() + "." + $info.resolved + ".nupkg"
      filesAnalyzed = $false
      licenseConcluded = $licenca.licenseConcluded
      supplier = $licenca.supplier
      copyrightText = "NOASSERTION"
      checksums = @([ordered]@{ algorithm = "SHA512"; checksumValue = $hex })
      externalRefs = @([ordered]@{
        referenceCategory = "PACKAGE-MANAGER"
        referenceType = "purl"
        referenceLocator = "pkg:nuget/$($dep.Name)@$($info.resolved)"
      })
    }
  }
}
# Licenca orfa (pacote removido do lockfile, entrada esquecida no
# mapa) e drift silencioso com os avisos: reprova como a faltante.
foreach ($prop in $licencas.PSObject.Properties) {
  if (-not $versaoPorNome.ContainsKey($prop.Name)) {
    Write-Host "::error title=SBOM licenca orfa::Entrada $($prop.Name) em licencas.json sem pacote no lockfile; remova ou restaure o pacote."
    exit 1
  }
}
# THIRD-PARTY-NOTICES.txt viaja nos pacotes e lista nome+versao de
# cada pacote: bump do Dependabot sem atualizar os avisos e drift
# silencioso de licenca. Conjunto exato contra o lockfile (mesmas
# exclusoes do SBOM: ILLink e runtime de outro sistema fora).
$avisosPath = Join-Path $Raiz "THIRD-PARTY-NOTICES.txt"
if (-not (Test-Path $avisosPath)) {
  Write-Host "::error title=SBOM sem avisos::THIRD-PARTY-NOTICES.txt nao encontrado na raiz."
  exit 1
}
$avisos = @{}
foreach ($linha in Get-Content $avisosPath) {
  if ($linha -cmatch '^- (\S+) (\d+\.\d+[^ ]*)(\s|$)') {
    if ($avisos.ContainsKey($Matches[1])) {
      Write-Host "::error title=SBOM avisos duplicados::Pacote $($Matches[1]) repetido no THIRD-PARTY-NOTICES.txt."
      exit 1
    }
    $avisos[$Matches[1]] = $Matches[2]
  }
}
foreach ($nome in $versaoPorNome.Keys) {
  if (-not $avisos.ContainsKey($nome)) {
    Write-Host "::error title=SBOM avisos divergentes::Pacote $nome $($versaoPorNome[$nome]) do lockfile ausente no THIRD-PARTY-NOTICES.txt."
    exit 1
  }
  if ($avisos[$nome] -cne $versaoPorNome[$nome]) {
    Write-Host "::error title=SBOM avisos divergentes::Pacote $nome no THIRD-PARTY-NOTICES.txt esta $($avisos[$nome]), lockfile resolve $($versaoPorNome[$nome])."
    exit 1
  }
}
foreach ($nome in $avisos.Keys) {
  if (-not $versaoPorNome.ContainsKey($nome)) {
    Write-Host "::error title=SBOM avisos divergentes::Pacote $nome $($avisos[$nome]) no THIRD-PARTY-NOTICES.txt sem pacote no lockfile."
    exit 1
  }
}
# Runtime .NET embutido (self-contained): nao esta no lockfile,
# mas e o maior componente dos executaveis. A versao resolvida
# vem do deps.json de cada publish (x64 e x86).
$runtimePacks = @{}
# Arquivo unico nao deixa deps.json na pasta final: o do
# intermediario por RID (obj/.../win-x64|win-x86) e o mesmo
# documento que foi embutido no executavel.
$depsFiles = @(Get-ChildItem (Join-Path $Raiz "obj") -Recurse -Filter "ResetExplode.deps.json" -ErrorAction SilentlyContinue |
  Where-Object { $_.FullName -match "win-x(64|86)" })
$depsX64 = @($depsFiles | Where-Object { $_.FullName -match "win-x64" })
$depsX86 = @($depsFiles | Where-Object { $_.FullName -match "win-x86" })
if ($depsX64.Count -ne 1 -or $depsX86.Count -ne 1) {
  # Dois do mesmo RID (residuo de obj) e nenhum do outro passava no
  # minimo antigo e o SBOM saia sem o runtime de uma arquitetura.
  Write-Host "::error title=SBOM sem runtime::deps.json precisa ser exatamente um win-x64 e um win-x86 (achados x64: $($depsX64.Count), x86: $($depsX86.Count))"
  exit 1
}
foreach ($depsFile in $depsFiles) {
  $deps = Get-Content $depsFile.FullName -Raw | ConvertFrom-Json
  foreach ($lib in $deps.libraries.PSObject.Properties) {
    if ($lib.Name -like "runtimepack.*") { $runtimePacks[$lib.Name] = $true }
  }
}
$runtimeEsperados = @(
  "runtimepack.Microsoft.NETCore.App.Runtime.win-x64",
  "runtimepack.Microsoft.NETCore.App.Runtime.win-x86",
  "runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64",
  "runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x86")
$runtimeNomes = @($runtimePacks.Keys | ForEach-Object { ($_ -split '/', 2)[0] } | Sort-Object -Unique)
if (($runtimeNomes -join ',') -ne (($runtimeEsperados | Sort-Object) -join ',')) {
  Write-Host "::error title=SBOM runtime divergente::Runtime packs fora do conjunto esperado de 4: $($runtimeNomes -join ', ')"
  exit 1
}
foreach ($chave in @($runtimePacks.Keys | Sort-Object)) {
  $nomePack, $versaoPack = $chave -split '/', 2
  $pacotes += [ordered]@{
    name = $nomePack
    SPDXID = "SPDXRef-Package-" + ($nomePack -replace '[^A-Za-z0-9.-]', '-')
    versionInfo = $versaoPack
    downloadLocation = "NOASSERTION"
    filesAnalyzed = $false
    licenseConcluded = "MIT"
    supplier = "Organization: Microsoft"
    copyrightText = "NOASSERTION"
  }
}
# Drivers seriais embutidos (41 arquivos): entram como arquivos
# SPDX com o SHA-256 do manifesto versionado Drivers/SHA256SUMS.txt,
# o mesmo conferido no CI.
$arquivosSbom = @()
$driversVistos = @{}
$driversAvisados = @{}
$pastasDrivers = @{}
foreach ($linha in Get-Content (Join-Path $Raiz "Drivers/SHA256SUMS.txt")) {
  $partes = $linha -split '  ', 2
  if ($partes.Count -ne 2 -or $partes[0] -notmatch '^[0-9a-f]{64}$') {
    Write-Host "::error title=SBOM drivers::Linha invalida em Drivers/SHA256SUMS.txt: $linha"
    exit 1
  }
  if ($driversVistos.ContainsKey($partes[1])) {
    Write-Host "::error title=SBOM drivers::Arquivo duplicado em Drivers/SHA256SUMS.txt: $($partes[1])"
    exit 1
  }
  $driversVistos[$partes[1]] = $true
  $pastaDriver = ($partes[1] -split '/')[0]
  $pastasDrivers[$pastaDriver] = $true
  $licencaDriver = $licencasDrivers.PSObject.Properties[$pastaDriver].Value
  if (-not $licencaDriver) {
    Write-Host "::error title=SBOM sem licenca::Driver $pastaDriver sem entrada em scripts/distribuicao/licencas.json"
    exit 1
  }
  if ($licencaDriver.licenseConcluded -eq "NOASSERTION" -and
      -not $driversAvisados.ContainsKey($pastaDriver)) {
    $driversAvisados[$pastaDriver] = $true
    Write-Host "::warning title=SBOM driver sem licenca concluida::Driver $pastaDriver com licenseConcluded NOASSERTION em scripts/distribuicao/licencas.json; SBOM sai com NOASSERTION para os arquivos dele."
  }
  $arquivosSbom += [ordered]@{
    fileName = "./Drivers/" + $partes[1]
    SPDXID = "SPDXRef-File-" + ($partes[1] -replace '[^A-Za-z0-9.-]', '-')
    checksums = @([ordered]@{ algorithm = "SHA256"; checksumValue = $partes[0] })
    licenseConcluded = $licencaDriver.licenseConcluded
    copyrightText = "NOASSERTION"
    fileContributors = @($licencaDriver.contributor)
  }
}
foreach ($prop in $licencasDrivers.PSObject.Properties) {
  if (-not $pastasDrivers.ContainsKey($prop.Name)) {
    Write-Host "::error title=SBOM licenca orfa::Driver $($prop.Name) em licencas.json sem arquivo no manifesto; remova ou restaure."
    exit 1
  }
}
if ($arquivosSbom.Count -eq 0) {
  Write-Host "::error title=SBOM drivers::Nenhum driver embutido no manifesto"
  exit 1
}
# Relacoes so para pacotes presentes no SBOM (filho excluido
# acima nao pode ser referenciado).
$ids = @($pacotes | ForEach-Object { $_.SPDXID })
$relacoes = @($relacoes | Where-Object { $ids -contains $_.relatedSpdxElement -and $ids -contains $_.spdxElementId })
foreach ($chave in @($runtimePacks.Keys | Sort-Object)) {
  $nomePack = ($chave -split '/', 2)[0]
  $relacoes += [ordered]@{
    spdxElementId = "SPDXRef-Package-RESET-EXPLODE"
    relationshipType = "DEPENDS_ON"
    relatedSpdxElement = "SPDXRef-Package-" + ($nomePack -replace '[^A-Za-z0-9.-]', '-')
  }
}
foreach ($arquivo in $arquivosSbom) {
  $relacoes += [ordered]@{
    spdxElementId = "SPDXRef-Package-RESET-EXPLODE"
    relationshipType = "CONTAINS"
    relatedSpdxElement = $arquivo.SPDXID
  }
}
foreach ($nome in $diretos) {
  $id = "SPDXRef-Package-" + ($nome -replace '[^A-Za-z0-9.-]', '-')
  if ($ids -contains $id) {
    $relacoes += [ordered]@{
      spdxElementId = "SPDXRef-Package-RESET-EXPLODE"
      relationshipType = "DEPENDS_ON"
      relatedSpdxElement = $id
    }
  }
}
$pacoteRaiz = [ordered]@{
  name = "RESET EXPLODE"
  SPDXID = "SPDXRef-Package-RESET-EXPLODE"
  versionInfo = $Versao
  downloadLocation = "https://github.com/GabOliSilva/ResetExplode"
  filesAnalyzed = $false
  licenseConcluded = "MIT"
  supplier = "NOASSERTION"
  copyrightText = "NOASSERTION"
}
$sbom = [ordered]@{
  spdxVersion = "SPDX-2.3"
  dataLicense = "CC0-1.0"
  SPDXID = "SPDXRef-DOCUMENT"
  name = "RESET-EXPLODE-$Versao"
  documentNamespace = "https://github.com/GabOliSilva/ResetExplode/sbom/$Sha"
  creationInfo = [ordered]@{
    created = $Agora
    creators = @("Tool: ResetExplode-publicar")
  }
  packages = @($pacoteRaiz) + $pacotes
  files = $arquivosSbom
  relationships = $relacoes
  hasDescribes = @("SPDXRef-Package-RESET-EXPLODE")
}
$sbom | ConvertTo-Json -Depth 8 | Out-File (Join-Path $Raiz "sbom.spdx.json") -Encoding utf8
Write-Host "SBOM gerado para a versao $Versao."
exit 0
