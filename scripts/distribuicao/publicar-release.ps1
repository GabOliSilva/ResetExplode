# Publica a release (latest da main ou fixa da tag) com reparo de
# criacao interrompida e verificacao pos-publicacao. Extraido do
# publicar.yml: a simulacao nunca exercita este caminho, entao ele e
# provado com gh falso nas fixtures (testar-publicar-release.ps1).
# So roda no job release, modo publicar, com os pacotes ja conferidos.
param(
  [Parameter(Mandatory = $true)][ValidateSet("latest", "tag")][string]$Modo,
  [Parameter(Mandatory = $true)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Versao,
  [Parameter(Mandatory = $true)][string]$Sha,
  [string]$RefName = "",
  [Parameter(Mandatory = $true)][string]$Repositorio,
  [string]$ExecutavelGh = "gh"
)

$ErrorActionPreference = "Continue"
# JSON do gh ilegivel ou sem os campos obrigatorios e falha fechada:
# sem isto, erro de parse virava "release de outro commit" e o fluxo
# caia no caminho destrutivo (apagar a release latest).
function Ler-JsonObrigatorio($Saida, [string[]]$Campos, [string]$Titulo) {
  try {
    $obj = ($Saida | Out-String) | ConvertFrom-Json -ErrorAction Stop
  } catch {
    Write-Host "::error title=$Titulo::Resposta do gh nao e JSON valido: $Saida"
    exit 1
  }
  foreach ($campo in $Campos) {
    if ($null -eq $obj -or $obj.PSObject.Properties.Name -notcontains $campo) {
      Write-Host "::error title=$Titulo::Resposta do gh sem o campo obrigatorio '$campo': $Saida"
      exit 1
    }
  }
  return $obj
}

# Assets esperados e onde estao localmente (nome publicado -> arquivo).
$script:AssetsLocais = [ordered]@{
  "ResetExplode.zip" = "ResetExplode.zip"
  "ResetExplode-x86.zip" = "ResetExplode-x86.zip"
  "ResetExplode.exe" = "dist/ResetExplode.exe"
  "ResetExplode-x86.exe" = "dist32/ResetExplode-x86.exe"
  "SHA256SUMS.txt" = "SHA256SUMS.txt"
  "sbom.spdx.json" = "sbom.spdx.json"
}
$script:ArquivosAssets = @("ResetExplode.zip", "ResetExplode-x86.zip",
  "dist/ResetExplode.exe", "dist32/ResetExplode-x86.exe",
  "SHA256SUMS.txt", "sbom.spdx.json")

# Conferencia dos assets RECEBIDOS: conjunto exato, state uploaded,
# tamanho e digest sha256 iguais aos arquivos locais, isDraft como
# esperado. Digest ausente/nulo reprova (fail-closed), nunca pula.
# Devolve o objeto da release conferida.
function Conferir-AssetsRecebidos([string]$Tag, [bool]$EsperadoDraft, [string]$Titulo) {
  $saida = & $ExecutavelGh release view $Tag --json tagName,targetCommitish,isDraft,isPrerelease,assets 2>&1
  if ($LASTEXITCODE -ne 0) {
    Write-Host "::error title=$Titulo::Nao foi possivel conferir a release $Tag : $saida"
    exit 1
  }
  $release = Ler-JsonObrigatorio $saida @("isDraft", "assets") $Titulo
  if ([bool]$release.isDraft -ne $EsperadoDraft) {
    Write-Host "::error title=$Titulo::Release $Tag isDraft=$($release.isDraft), esperado $EsperadoDraft."
    exit 1
  }
  $assets = @($release.assets)
  $nomes = @($assets | ForEach-Object { $_.name })
  if ($nomes.Count -ne $script:AssetsLocais.Count -or
      @($script:AssetsLocais.Keys | Where-Object { $nomes -notcontains $_ }).Count -gt 0 -or
      @($nomes | Select-Object -Unique).Count -ne $nomes.Count) {
    Write-Host "::error title=$Titulo::Assets de $Tag : $($nomes -join ', '); esperado: $($script:AssetsLocais.Keys -join ', ')."
    exit 1
  }
  foreach ($asset in $assets) {
    $local = $script:AssetsLocais[$asset.name]
    if (-not (Test-Path $local)) {
      Write-Host "::error title=$Titulo::Arquivo local $local ausente para conferir $($asset.name)."
      exit 1
    }
    $tamanhoLocal = (Get-Item $local).Length
    $hashLocal = (Get-FileHash $local -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($asset.state -ne "uploaded" -or [long]$asset.size -ne $tamanhoLocal -or
        "$($asset.digest)" -cne "sha256:$hashLocal") {
      Write-Host "::error title=$Titulo::Asset $($asset.name) recebido divergente (state=$($asset.state), size=$($asset.size)/$tamanhoLocal, digest=$($asset.digest))."
      exit 1
    }
  }
  return $release
}

if ($Modo -eq "latest") {
# Falha de rede/autenticacao nao pode ser confundida com "sem
# release anterior": so o "release not found" libera o caminho.
$esperados = @("ResetExplode.zip", "ResetExplode-x86.zip", "ResetExplode.exe", "ResetExplode-x86.exe", "SHA256SUMS.txt", "sbom.spdx.json")
$reparar = $false
$saida = & $ExecutavelGh release view latest --json tagName,targetCommitish,assets 2>&1
if ($LASTEXITCODE -eq 0) {
  $anterior = Ler-JsonObrigatorio $saida @("targetCommitish", "assets") "Release latest"
  if ($anterior.targetCommitish -eq $Sha) {
    # Mesmo commit nao e no-op: uma criacao interrompida no meio
    # do upload deixaria a release quebrada para sempre. Repara:
    # remove asset estranho, completa com --clobber e confere
    # titulo/notas, igual ao caminho da tag.
    Write-Host "Release latest ja aponta para este commit; conferindo e reparando os assets."
    $reparar = $true
    foreach ($nome in @($anterior.assets | ForEach-Object { $_.name } | Where-Object { $esperados -notcontains $_ })) {
      & $ExecutavelGh release delete-asset latest $nome --yes
      if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release latest::Falha ao remover asset estranho $nome."; exit 1 }
    }
    & $ExecutavelGh release upload latest ResetExplode.zip ResetExplode-x86.zip dist/ResetExplode.exe dist32/ResetExplode-x86.exe SHA256SUMS.txt sbom.spdx.json --clobber
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release latest::Falha ao completar os assets."; exit 1 }
    & $ExecutavelGh release edit latest --title "RESET EXPLODE $Versao (versão mais recente)" --notes-file NOTAS-RELEASE.md --latest
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release latest::Falha ao atualizar titulo/notas."; exit 1 }
  } else {
  & $ExecutavelGh release delete latest --cleanup-tag --yes
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release latest::Falha ao remover a release latest anterior."; exit 1 }
  }
} elseif ("$saida" -match "release not found") {
  Write-Host "Sem release latest anterior para remover."
  # Tag orfa sem release faria o create reutilizar a tag velha
  # e ignorar o --target: remove antes de criar.
  $saidaOrfa = & $ExecutavelGh api "repos/$Repositorio/git/ref/tags/latest" 2>&1
  if ($LASTEXITCODE -eq 0) {
    & $ExecutavelGh api -X DELETE "repos/$Repositorio/git/refs/tags/latest"
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Tag orfa::Falha ao remover a tag latest orfa."; exit 1 }
  } elseif ("$saidaOrfa" -notmatch "not found|404") {
    # Erro de rede/autenticacao nao e "sem tag orfa": seguir criaria a
    # release reusando tag velha e ignorando o --target (fail-open).
    Write-Host "::error title=Tag orfa::Nao foi possivel consultar a tag latest: $saidaOrfa"
    exit 1
  }
} else {
  Write-Host "::error title=Release latest::Nao foi possivel consultar a release latest: $saida"
  exit 1
}
if (-not $reparar) {
  & $ExecutavelGh release create latest ResetExplode.zip ResetExplode-x86.zip dist/ResetExplode.exe dist32/ResetExplode-x86.exe SHA256SUMS.txt sbom.spdx.json --target $Sha --latest --title "RESET EXPLODE $Versao (versão mais recente)" --notes-file NOTAS-RELEASE.md
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release latest::Falha ao criar a release latest."; exit 1 }
}
# Verificacao pos-publicacao: alvo, estado e digest/tamanho dos assets.
$nova = Conferir-AssetsRecebidos "latest" $false "Release latest"
if ($nova.targetCommitish -ne $Sha) {
  Write-Host "::error title=Release latest::Release criada nao aponta para $Sha."
  exit 1
}
Write-Host "Release latest publicada e conferida (alvo, estado e digest dos assets)."

  exit 0
}

# Reexecucao repara release parcial da mesma tag (upload com
# --clobber + notas/titulo) em vez de falhar no create.
$esperados = @("ResetExplode.zip", "ResetExplode-x86.zip", "ResetExplode.exe", "ResetExplode-x86.exe", "SHA256SUMS.txt", "sbom.spdx.json")
# A tag nao pode ter sido movida entre o disparo e este job:
# resolve a referencia (tag anotada aponta para objeto tag).
$saidaRef = & $ExecutavelGh api "repos/$Repositorio/git/ref/tags/$RefName" 2>&1
if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Nao foi possivel resolver a tag $RefName : $saidaRef"; exit 1 }
$ref = Ler-JsonObrigatorio $saidaRef @("object") "Release da versao"
$alvoTag = $ref.object.sha
if ($ref.object.type -eq "tag") {
  $saidaTag = & $ExecutavelGh api "repos/$Repositorio/git/tags/$alvoTag" 2>&1
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Nao foi possivel resolver a tag anotada: $saidaTag"; exit 1 }
  $alvoTag = (Ler-JsonObrigatorio $saidaTag @("object") "Release da versao").object.sha
}
if (-not $alvoTag -or $alvoTag -ne $Sha) {
  Write-Host "::error title=Release da versao::Tag $RefName aponta para $alvoTag, nao para $Sha."
  exit 1
}
$saida = & $ExecutavelGh release view $RefName --json tagName,isDraft,assets 2>&1
if ($LASTEXITCODE -eq 0) {
  $anterior = Ler-JsonObrigatorio $saida @("isDraft", "assets") "Release da versao"
  $eraDraft = [bool]$anterior.isDraft
  Write-Host "Release $RefName ja existe (draft=$eraDraft); completando os assets."
  foreach ($nome in @($anterior.assets | ForEach-Object { $_.name } | Where-Object { $esperados -notcontains $_ })) {
    & $ExecutavelGh release delete-asset $RefName $nome --yes
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao remover asset estranho $nome."; exit 1 }
  }
  & $ExecutavelGh release upload $RefName ResetExplode.zip ResetExplode-x86.zip dist/ResetExplode.exe dist32/ResetExplode-x86.exe SHA256SUMS.txt sbom.spdx.json --clobber
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao completar os assets."; exit 1 }
  & $ExecutavelGh release edit $RefName --title "RESET EXPLODE $RefName" --notes-file NOTAS-RELEASE.md --latest=false
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao atualizar titulo/notas."; exit 1 }
  if ($eraDraft) {
    # Draft interrompido/manual: confere digest ainda em draft e so
    # entao publica (antes o reparo "passava" sem publicar nada).
    [void](Conferir-AssetsRecebidos $RefName $true "Release da versao")
    & $ExecutavelGh release edit $RefName --draft=false --latest=false
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao tirar a release do draft."; exit 1 }
  }
} elseif ("$saida" -match "release not found") {
  # Draft-first: cria em draft, confere digest/tamanho/estado dos
  # assets recebidos e so entao publica. Falha antes do undraft nao
  # publica nada e a reexecucao retoma o draft.
  & $ExecutavelGh release create $RefName ResetExplode.zip ResetExplode-x86.zip dist/ResetExplode.exe dist32/ResetExplode-x86.exe SHA256SUMS.txt sbom.spdx.json --verify-tag --draft --title "RESET EXPLODE $RefName" --notes-file NOTAS-RELEASE.md
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao criar a release em draft."; exit 1 }
  [void](Conferir-AssetsRecebidos $RefName $true "Release da versao")
  & $ExecutavelGh release edit $RefName --draft=false --latest=false
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao tirar a release do draft."; exit 1 }
} else {
  Write-Host "::error title=Release da versao::Nao foi possivel consultar a release: $saida"
  exit 1
}
[void](Conferir-AssetsRecebidos $RefName $false "Release da versao")
Write-Host "Release da versao publicada e conferida (estado e digest dos assets)."
exit 0
