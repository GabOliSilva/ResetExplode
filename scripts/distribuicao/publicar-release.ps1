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
  [string]$ExecutavelGh = "gh",
  # preparar: cria/repara o draft (candidato latest ou tag) e confere o
  # digest recebido, sem publicar. finalizar: reconfere e promove/publica.
  # completo: as duas fases no mesmo processo (fixtures e uso manual).
  # O workflow roda preparar -> atestar -> finalizar, para atestar só os
  # seis assets já recebidos pelo GitHub.
  [ValidateSet("preparar", "finalizar", "completo")][string]$Fase = "completo"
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
  $saida = & $ExecutavelGh release view $Tag --json "tagName,targetCommitish,isDraft,isPrerelease,assets" 2>&1
  if ($LASTEXITCODE -ne 0) {
    Write-Host "::error title=$Titulo::Nao foi possivel conferir a release $Tag : $saida"
    exit 1
  }
  $release = Ler-JsonObrigatorio $saida @("isDraft", "assets") $Titulo
  if ([bool]$release.isDraft -ne $EsperadoDraft) {
    Write-Host "::error title=$Titulo::Release $Tag isDraft=$($release.isDraft), esperado $EsperadoDraft."
    exit 1
  }
  $motivo = Motivo-AssetsDivergentes $release
  if ($motivo) {
    Write-Host "::error title=$Titulo::Assets de $Tag divergentes: $motivo"
    exit 1
  }
  return $release
}

# Versao suave da conferencia (sem exit): "" se os seis assets recebidos
# conferem com os locais; senao o motivo. Usada no fast-path "latest ja
# completa neste commit" e para decidir reparo sem derrubar o fluxo.
function Motivo-AssetsDivergentes($release) {
  $assets = @($release.assets)
  $nomes = @($assets | ForEach-Object { $_.name })
  if ($nomes.Count -ne $script:AssetsLocais.Count -or
      @($script:AssetsLocais.Keys | Where-Object { $nomes -notcontains $_ }).Count -gt 0 -or
      @($nomes | Select-Object -Unique).Count -ne $nomes.Count) {
    return "conjunto $($nomes -join ', '); esperado: $($script:AssetsLocais.Keys -join ', ')"
  }
  foreach ($asset in $assets) {
    $local = $script:AssetsLocais[$asset.name]
    if (-not (Test-Path $local)) { return "arquivo local $local ausente" }
    $tamanhoLocal = (Get-Item $local).Length
    $hashLocal = (Get-FileHash $local -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($asset.state -ne "uploaded" -or [long]$asset.size -ne $tamanhoLocal -or
        "$($asset.digest)" -cne "sha256:$hashLocal") {
      return "$($asset.name) (state=$($asset.state), size=$($asset.size)/$tamanhoLocal, digest=$($asset.digest))"
    }
  }
  return ""
}

# Consulta uma release: objeto, $null se "release not found", exit em
# qualquer outro erro (rede/autenticacao nunca vira "sem release").
function Consultar-Release([string]$Tag, [string]$Titulo) {
  $saida = & $ExecutavelGh release view $Tag --json "tagName,targetCommitish,isDraft,isPrerelease,assets" 2>&1
  if ($LASTEXITCODE -eq 0) {
    return Ler-JsonObrigatorio $saida @("targetCommitish", "isDraft", "assets") $Titulo
  }
  if ("$saida" -match "release not found") { return $null }
  Write-Host "::error title=$Titulo::Nao foi possivel consultar a release $Tag : $saida"
  exit 1
}

# Tag orfa sem release faria o create reutilizar a tag velha e ignorar
# o --target: remove antes de criar/promover. Erro de rede aborta.
function Remover-TagOrfa([string]$Tag) {
  $saidaOrfa = & $ExecutavelGh api "repos/$Repositorio/git/ref/tags/$Tag" 2>&1
  if ($LASTEXITCODE -eq 0) {
    & $ExecutavelGh api -X DELETE "repos/$Repositorio/git/refs/tags/$Tag"
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Tag orfa::Falha ao remover a tag $Tag orfa."; exit 1 }
  } elseif ("$saidaOrfa" -notmatch "not found|404") {
    Write-Host "::error title=Tag orfa::Nao foi possivel consultar a tag $Tag : $saidaOrfa"
    exit 1
  }
}

function Remover-AssetsEstranhos([string]$Tag, $release, [string]$Titulo) {
  foreach ($nome in @($release.assets | ForEach-Object { $_.name } |
      Where-Object { $script:AssetsLocais.Keys -notcontains $_ })) {
    & $ExecutavelGh release delete-asset $Tag $nome --yes
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=$Titulo::Falha ao remover asset estranho $nome."; exit 1 }
  }
}

function Enviar-Assets([string]$Tag, [string]$Titulo) {
  & $ExecutavelGh release upload $Tag @script:ArquivosAssets --clobber
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=$Titulo::Falha ao completar os assets."; exit 1 }
}


if ($Modo -eq "latest") {
  # Latest via candidato draft: o candidato (latest-candidato) recebe os
  # seis assets e tem o digest conferido AINDA INVISIVEL; so entao a
  # latest antiga sai e o candidato e promovido num unico edit
  # (--tag latest --draft=false --latest). A janela sem latest cai de
  # minutos (delete + create + upload, com parcial publico possivel)
  # para segundos, e falha na promocao deixa o candidato integro para
  # a reexecucao promover sem re-upload obrigatorio.
  $tituloCandidato = "RESET EXPLODE $Versao (candidato)"
  $tituloFinal = "RESET EXPLODE $Versao (versão mais recente)"

  function Latest-Completa($release) {
    return $null -ne $release -and $release.targetCommitish -eq $Sha -and
      -not [bool]$release.isDraft -and (Motivo-AssetsDivergentes $release) -eq ""
  }

  if ($Fase -ne "finalizar") {
    $atual = Consultar-Release "latest" "Release latest"
    if (Latest-Completa $atual) {
      Write-Host "Release latest ja aponta para este commit e os assets conferem; nada a preparar."
      exit 0
    }
    $candidato = Consultar-Release "latest-candidato" "Release candidata"
    if ($null -ne $candidato -and -not [bool]$candidato.isDraft) {
      Write-Host "::error title=Release candidata::latest-candidato esta publicada; nao apago release publica por automacao. Inspecione e remova manualmente."
      exit 1
    }
    if ($null -ne $candidato -and $candidato.targetCommitish -ne $Sha) {
      # Candidato interrompido de outro commit: draft reservado e
      # invisivel; recriar garante o --target certo.
      & $ExecutavelGh release delete latest-candidato --cleanup-tag --yes
      if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release candidata::Falha ao remover candidato antigo."; exit 1 }
      $candidato = $null
    }
    if ($null -eq $candidato) {
      Remover-TagOrfa "latest-candidato"
      & $ExecutavelGh release create latest-candidato @script:ArquivosAssets --target $Sha --draft --title $tituloCandidato --notes-file NOTAS-RELEASE.md
      if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release candidata::Falha ao criar o candidato em draft."; exit 1 }
    } else {
      Remover-AssetsEstranhos "latest-candidato" $candidato "Release candidata"
      Enviar-Assets "latest-candidato" "Release candidata"
      & $ExecutavelGh release edit latest-candidato --title $tituloCandidato --notes-file NOTAS-RELEASE.md
      if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release candidata::Falha ao atualizar titulo/notas do candidato."; exit 1 }
    }
    $conferido = Conferir-AssetsRecebidos "latest-candidato" $true "Release candidata"
    if ($conferido.targetCommitish -ne $Sha) {
      Write-Host "::error title=Release candidata::Candidato nao aponta para $Sha."
      exit 1
    }
    Write-Host "Candidato latest-candidato preparado e conferido em draft (digest dos seis assets)."
    if ($Fase -eq "preparar") { exit 0 }
  }

  # Finalizar: reconfere tudo do zero (asset trocado entre preparar e
  # finalizar e pego aqui) antes de qualquer remocao.
  $atual = Consultar-Release "latest" "Release latest"
  if (Latest-Completa $atual) {
    Write-Host "Release latest ja aponta para este commit e os assets conferem; nada a promover."
    exit 0
  }
  $candidato = Consultar-Release "latest-candidato" "Release candidata"
  if ($null -eq $candidato) {
    Write-Host "::error title=Release candidata::Sem candidato preparado; rode a fase preparar antes de finalizar. Nada foi apagado."
    exit 1
  }
  if (-not [bool]$candidato.isDraft) {
    Write-Host "::error title=Release candidata::latest-candidato esta publicada; nao promovo nem apago release publica por automacao."
    exit 1
  }
  $conferido = Conferir-AssetsRecebidos "latest-candidato" $true "Release candidata"
  if ($conferido.targetCommitish -ne $Sha) {
    Write-Host "::error title=Release candidata::Candidato nao aponta para $Sha. Nada foi apagado."
    exit 1
  }
  if ($null -ne $atual) {
    & $ExecutavelGh release delete latest --cleanup-tag --yes
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release latest::Falha ao remover a release latest anterior. Candidato segue em draft."; exit 1 }
  } else {
    Remover-TagOrfa "latest"
  }
  & $ExecutavelGh release edit latest-candidato --tag latest --draft=false --latest --prerelease=false --title $tituloFinal --notes-file NOTAS-RELEASE.md
  if ($LASTEXITCODE -ne 0) {
    Write-Host "::error title=Release latest::Falha ao promover o candidato. Ele segue em draft integro; reexecute o mesmo workflow para promover sem re-upload."
    exit 1
  }
  $nova = Conferir-AssetsRecebidos "latest" $false "Release latest"
  if ($nova.targetCommitish -ne $Sha) {
    Write-Host "::error title=Release latest::Release promovida nao aponta para $Sha."
    exit 1
  }
  Write-Host "Release latest publicada e conferida (candidato promovido; alvo, estado e digest dos assets)."
  exit 0
}

# Modo tag: draft-first nas duas fases. Preparar cria/repara o draft e
# confere o digest; finalizar reconfere e publica. Release ja publicada
# NAO e mutada na fase preparar (C-38: mutacao publica antes da
# atestacao); o reparo em publico segue so na fase completa. O titulo
# segue o formato oficial que a atualizacao automatica reconhece
# ("RESET EXPLODE <versao completa> (versao <tag>)") e a release de tag
# publicada vira a "latest" do GitHub: e ela que releases/latest
# entrega ao atualizador quando nao ha release movel latest.
function Resolver-Tag {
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
}

Resolver-Tag
if ($Fase -ne "finalizar") {
  $anterior = Consultar-Release $RefName "Release da versao"
  if ($null -ne $anterior) {
    $eraDraft = [bool]$anterior.isDraft
    if ($Fase -eq "preparar" -and -not $eraDraft) {
      # C-38: release de tag JA PUBLICADA nao e mutada na fase preparar:
      # remover/enviar assets e editar em publico aconteceria ANTES da
      # atestacao do workflow, e uma falha nela deixaria assets novos
      # publicos sem atestacao. O reparo de release publicada segue
      # possivel na fase completa (execucao manual unica, sem etapa de
      # atestacao no meio); no fluxo em fases, inspecione manualmente.
      Write-Host "::error title=Release da versao::Release $RefName ja esta publicada; a fase preparar nao altera release publica (C-38). Inspecione e ajuste manualmente se necessario."
      exit 1
    }
    Write-Host "Release $RefName ja existe (draft=$eraDraft); completando os assets."
    Remover-AssetsEstranhos $RefName $anterior "Release da versao"
    Enviar-Assets $RefName "Release da versao"
    & $ExecutavelGh release edit $RefName --title "RESET EXPLODE $Versao (versão $RefName)" --notes-file NOTAS-RELEASE.md --latest
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao atualizar titulo/notas."; exit 1 }
    if ($eraDraft) { [void](Conferir-AssetsRecebidos $RefName $true "Release da versao") }
  } else {
    & $ExecutavelGh release create $RefName @script:ArquivosAssets --verify-tag --draft --title "RESET EXPLODE $Versao (versão $RefName)" --notes-file NOTAS-RELEASE.md
    if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao criar a release em draft."; exit 1 }
    [void](Conferir-AssetsRecebidos $RefName $true "Release da versao")
  }
  Write-Host "Release $RefName preparada e conferida (digest dos seis assets)."
  if ($Fase -eq "preparar") { exit 0 }
}

$anterior = Consultar-Release $RefName "Release da versao"
if ($null -eq $anterior) {
  Write-Host "::error title=Release da versao::Sem release preparada; rode a fase preparar antes de finalizar."
  exit 1
}
if ([bool]$anterior.isDraft) {
  [void](Conferir-AssetsRecebidos $RefName $true "Release da versao")
  & $ExecutavelGh release edit $RefName --draft=false --latest
  if ($LASTEXITCODE -ne 0) { Write-Host "::error title=Release da versao::Falha ao tirar a release do draft."; exit 1 }
}
[void](Conferir-AssetsRecebidos $RefName $false "Release da versao")
Write-Host "Release da versao publicada e conferida (estado e digest dos assets)."
exit 0
