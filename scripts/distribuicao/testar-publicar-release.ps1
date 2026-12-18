# Fixtures do publicar-release.ps1 com gh falso (script PowerShell
# roteirizado por cenário, registrando cada chamada). É o caminho que
# a simulação nunca exercita. Roda no CI; nada é publicado.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "publicar-release.ps1"
$falhas = 0

$ghFalso = @'
$dir = $env:FIXTURE_DIR
$cenario = $env:FIXTURE_CENARIO
$chamada = $args -join " "
Add-Content (Join-Path $dir "chamadas.log") $chamada
function Assets-Json([bool]$DigestRuim) {
  $mapa = [ordered]@{
    "ResetExplode.zip" = "ResetExplode.zip"
    "ResetExplode-x86.zip" = "ResetExplode-x86.zip"
    "ResetExplode.exe" = "dist/ResetExplode.exe"
    "ResetExplode-x86.exe" = "dist32/ResetExplode-x86.exe"
    "SHA256SUMS.txt" = "SHA256SUMS.txt"
    "sbom.spdx.json" = "sbom.spdx.json"
  }
  $itens = foreach ($nome in $mapa.Keys) {
    $local = Join-Path $dir $mapa[$nome]
    $hash = (Get-FileHash $local -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($DigestRuim -and $nome -eq "ResetExplode.zip") { $hash = "0" * 64 }
    $tamanho = (Get-Item $local).Length
    "{`"name`":`"$nome`",`"size`":$tamanho,`"digest`":`"sha256:$hash`",`"state`":`"uploaded`"}"
  }
  return '"assets":[' + ($itens -join ",") + ']'
}
$assets = Assets-Json $false
function Contar([string]$nome) {
  $f = Join-Path $dir $nome
  $n = if (Test-Path $f) { [int](Get-Content $f) } else { 0 }
  $n++; Set-Content $f $n; return $n
}
if ($chamada -like "release view latest-candidato*") {
  $n = Contar "view-candidato"
  if ($cenario -eq "latest-candidato-publicado") {
    Write-Output "{`"targetCommitish`":`"abc123`",`"isDraft`":false,$assets}"; $global:LASTEXITCODE = 0; return
  }
  if ($cenario -eq "latest-candidato-digest-ruim") {
    $ruim = Assets-Json $true
    Write-Output "{`"targetCommitish`":`"abc123`",`"isDraft`":true,$ruim}"; $global:LASTEXITCODE = 0; return
  }
  if ($cenario -eq "latest-finalizar-sem-candidato" -or
      (($cenario -eq "latest-sem-release" -or $cenario -eq "latest-outro-commit" -or
        $cenario -eq "latest-orfa-erro" -or $cenario -eq "latest-preparar") -and $n -eq 1)) {
    Write-Error "release not found"; $global:LASTEXITCODE = 1; return
  }
  Write-Output "{`"targetCommitish`":`"abc123`",`"isDraft`":true,$assets}"; $global:LASTEXITCODE = 0; return
}
if ($chamada -like "release view latest*") {
  $n = Contar "view-latest"
  if ($cenario -eq "latest-json-invalido") { Write-Output "nao e json"; $global:LASTEXITCODE = 0; return }
  if ($cenario -eq "latest-sem-campos") { Write-Output "{}"; $global:LASTEXITCODE = 0; return }
  if ($cenario -eq "latest-erro") { Write-Error "erro de rede"; $global:LASTEXITCODE = 1; return }
  if (($cenario -eq "latest-sem-release" -or $cenario -eq "latest-orfa-erro" -or
       $cenario -eq "latest-preparar") -and $n -le 2) {
    Write-Error "release not found"; $global:LASTEXITCODE = 1; return
  }
  if ($cenario -eq "latest-outro-commit" -or $cenario -eq "latest-candidato-digest-ruim" -or
      $cenario -eq "latest-candidato-publicado" -or
      $cenario -eq "latest-finalizar-sem-candidato") {
    $alvo = if ($n -ge 3 -and $cenario -eq "latest-outro-commit") { "abc123" } else { "outrosha" }
    Write-Output "{`"targetCommitish`":`"$alvo`",`"isDraft`":false,$assets}"; $global:LASTEXITCODE = 0; return
  }
  Write-Output "{`"targetCommitish`":`"abc123`",`"isDraft`":false,$assets}"; $global:LASTEXITCODE = 0; return
}
if ($chamada -like "api repos/*/git/ref/tags/latest-candidato*") {
  Write-Error "not found"; $global:LASTEXITCODE = 1; return
}
if ($chamada -like "api repos/*/git/ref/tags/latest*") {
  if ($cenario -eq "latest-orfa-erro") { Write-Error "erro de rede"; $global:LASTEXITCODE = 1; return }
  Write-Error "not found"; $global:LASTEXITCODE = 1; return
}
if ($chamada -like "api repos/*/git/ref/tags/v0.17*") {
  if ($cenario -eq "tag-json-invalido") { Write-Output "nao e json"; $global:LASTEXITCODE = 0; return }
  $alvo = if ($cenario -eq "tag-movida") { "outrosha" } else { "abc123" }
  Write-Output "{`"object`":{`"sha`":`"$alvo`",`"type`":`"commit`"}}"
  $global:LASTEXITCODE = 0; return
}
if ($chamada -like "release view v0.17*") {
  $n = Contar "view-tag"
  if (($cenario -eq "tag-nova" -or $cenario -eq "tag-digest-ruim") -and $n -eq 1) {
    Write-Error "release not found"; $global:LASTEXITCODE = 1; return
  }
  if ($cenario -eq "tag-digest-ruim" -and $n -eq 2) {
    $ruim = Assets-Json $true
    Write-Output "{`"isDraft`":true,`"targetCommitish`":`"abc123`",$ruim}"; $global:LASTEXITCODE = 0; return
  }
  $draft = ($cenario -in @("tag-nova", "tag-draft-existe") -and $n -le 4)
  $draftJson = if ($draft) { "true" } else { "false" }
  Write-Output "{`"isDraft`":$draftJson,`"targetCommitish`":`"abc123`",$assets}"; $global:LASTEXITCODE = 0; return
}
$global:LASTEXITCODE = 0
'@

function Caso([string]$Nome, [string]$Cenario, [string]$Modo, [int]$Esperado,
              [string]$DeveConter, [string]$NaoDeveConter, [string]$Fase = "completo") {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-rel-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path $pasta -Force | Out-Null
  $gh = Join-Path $pasta "gh-falso.ps1"
  $ghFalso | Out-File $gh -Encoding utf8
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist") -Force | Out-Null
  New-Item -ItemType Directory -Path (Join-Path $pasta "dist32") -Force | Out-Null
  foreach ($arquivo in @("ResetExplode.zip", "ResetExplode-x86.zip",
      "dist/ResetExplode.exe", "dist32/ResetExplode-x86.exe",
      "SHA256SUMS.txt", "sbom.spdx.json", "NOTAS-RELEASE.md")) {
    "conteudo $arquivo" | Out-File (Join-Path $pasta $arquivo) -Encoding ascii
  }
  $env:FIXTURE_DIR = $pasta
  $env:FIXTURE_CENARIO = $Cenario
  Push-Location $pasta
  try {
    $saida = & pwsh -NoProfile -File $script -Modo $Modo -Versao "0.17.0" `
      -Sha "abc123" -RefName "v0.17" -Repositorio "GabOliSilva/ResetExplode" `
      -ExecutavelGh $gh -Fase $Fase 2>&1 | Out-String
  } finally { Pop-Location }
  $codigo = $LASTEXITCODE
  $log = if (Test-Path (Join-Path $pasta "chamadas.log")) {
    Get-Content (Join-Path $pasta "chamadas.log") -Raw } else { "" }
  $ok = $codigo -eq $Esperado -and
    (-not $DeveConter -or $log -match [regex]::Escape($DeveConter)) -and
    (-not $NaoDeveConter -or $log -notmatch [regex]::Escape($NaoDeveConter))
  if (-not $ok) {
    Write-Host "::error title=Fixture falhou::$Nome - exit $codigo (esperado $Esperado). Chamadas: $log Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $codigo)" }
  Remove-Item $pasta -Recurse -Force -ErrorAction SilentlyContinue
}

Caso "latest sem release promove candidato" "latest-sem-release" "latest" 0 "release edit latest-candidato --tag latest --draft=false --latest" "release create latest ResetExplode"
Caso "latest outro commit substitui via candidato" "latest-outro-commit" "latest" 0 "release delete latest" "release create latest ResetExplode"
Caso "latest mesmo commit completa nao toca" "latest-mesmo-commit" "latest" 0 "" "release upload"
Caso "latest erro de api nao vira sem release" "latest-erro" "latest" 1 "" "release create latest-candidato"
Caso "latest tag orfa erro de api recusa sem promover" "latest-orfa-erro" "latest" 1 "release create latest-candidato" "--tag latest"
Caso "candidato digest divergente nao apaga latest" "latest-candidato-digest-ruim" "latest" 1 "" "release delete latest"
Caso "candidato publicado nao apaga latest" "latest-candidato-publicado" "latest" 1 "" "release delete latest"
Caso "preparar nao promove nem apaga" "latest-preparar" "latest" 0 "release create latest-candidato" "--tag latest" "preparar"
Caso "finalizar sem candidato nao apaga" "latest-finalizar-sem-candidato" "latest" 1 "" "release delete latest" "finalizar"
Caso "tag nova cria draft, confere e publica" "tag-nova" "tag" 0 "RESET EXPLODE 0.17.0 (versão v0.17)" "release upload v0.17"
Caso "tag draft existente retoma e publica" "tag-draft-existe" "tag" 0 "--draft=false --latest" "release create v0.17"
Caso "tag digest divergente nao publica" "tag-digest-ruim" "tag" 1 "release create v0.17" "--draft=false"
Caso "tag existente repara" "tag-existe" "tag" 0 "RESET EXPLODE 0.17.0 (versão v0.17)" "release create v0.17"
Caso "tag publicada em preparar nao muta (C-38)" "tag-existe" "tag" 1 "" "release upload" "preparar"
Caso "tag movida recusa" "tag-movida" "tag" 1 "" "release create v0.17"
Caso "latest json invalido nao apaga" "latest-json-invalido" "latest" 1 "" "release delete latest"
Caso "latest sem campos nao apaga" "latest-sem-campos" "latest" 1 "" "release delete latest"
Caso "tag json invalido recusa" "tag-json-invalido" "tag" 1 "" "release create v0.17"

Remove-Item Env:FIXTURE_DIR, Env:FIXTURE_CENARIO -ErrorAction SilentlyContinue
if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de publicar-release passaram."
exit 0
