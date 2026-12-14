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
$assets = '"assets":[{"name":"ResetExplode.zip"},{"name":"ResetExplode-x86.zip"},{"name":"ResetExplode.exe"},{"name":"ResetExplode-x86.exe"},{"name":"SHA256SUMS.txt"},{"name":"sbom.spdx.json"}]'
function Contar([string]$nome) {
  $f = Join-Path $dir $nome
  $n = if (Test-Path $f) { [int](Get-Content $f) } else { 0 }
  $n++; Set-Content $f $n; return $n
}
if ($chamada -like "release view latest*") {
  $n = Contar "view-latest"
  if ($cenario -eq "latest-json-invalido") { Write-Output "nao e json"; $global:LASTEXITCODE = 0; return }
  if ($cenario -eq "latest-sem-campos") { Write-Output "{}"; $global:LASTEXITCODE = 0; return }
  if ($cenario -eq "latest-erro") { Write-Error "erro de rede"; $global:LASTEXITCODE = 1; return }
  if (($cenario -eq "latest-sem-release" -or $cenario -eq "latest-orfa-erro") -and $n -eq 1) {
    Write-Error "release not found"; $global:LASTEXITCODE = 1; return
  }
  if ($cenario -eq "latest-mesmo-commit" -and $n -eq 1) {
    Write-Output "{`"targetCommitish`":`"abc123`",$assets}"; $global:LASTEXITCODE = 0; return
  }
  Write-Output "{`"targetCommitish`":`"abc123`",$assets}"; $global:LASTEXITCODE = 0; return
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
  if ($cenario -eq "tag-nova" -and $n -eq 1) {
    Write-Error "release not found"; $global:LASTEXITCODE = 1; return
  }
  Write-Output "{$assets}"; $global:LASTEXITCODE = 0; return
}
$global:LASTEXITCODE = 0
'@

function Caso([string]$Nome, [string]$Cenario, [string]$Modo, [int]$Esperado,
              [string]$DeveConter, [string]$NaoDeveConter) {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-rel-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path $pasta -Force | Out-Null
  $gh = Join-Path $pasta "gh-falso.ps1"
  $ghFalso | Out-File $gh -Encoding utf8
  $env:FIXTURE_DIR = $pasta
  $env:FIXTURE_CENARIO = $Cenario
  $saida = & pwsh -NoProfile -File $script -Modo $Modo -Versao "0.17.0" `
    -Sha "abc123" -RefName "v0.17" -Repositorio "GabOliSilva/ResetExplode" `
    -ExecutavelGh $gh 2>&1 | Out-String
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

Caso "latest sem release cria" "latest-sem-release" "latest" 0 "release create latest" "release delete latest"
Caso "latest mesmo commit repara" "latest-mesmo-commit" "latest" 0 "release upload latest" "release create latest"
Caso "latest erro de api nao vira sem release" "latest-erro" "latest" 1 "" "release create latest"
Caso "latest tag orfa erro de api recusa" "latest-orfa-erro" "latest" 1 "" "release create latest"
Caso "tag nova cria com verify-tag" "tag-nova" "tag" 0 "--verify-tag" "release upload v0.17"
Caso "tag existente repara" "tag-existe" "tag" 0 "release upload v0.17" "release create v0.17"
Caso "tag movida recusa" "tag-movida" "tag" 1 "" "release create v0.17"
Caso "latest json invalido nao apaga" "latest-json-invalido" "latest" 1 "" "release delete latest"
Caso "latest sem campos nao apaga" "latest-sem-campos" "latest" 1 "" "release delete latest"
Caso "tag json invalido recusa" "tag-json-invalido" "tag" 1 "" "release create v0.17"

Remove-Item Env:FIXTURE_DIR, Env:FIXTURE_CENARIO -ErrorAction SilentlyContinue
if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de publicar-release passaram."
exit 0
