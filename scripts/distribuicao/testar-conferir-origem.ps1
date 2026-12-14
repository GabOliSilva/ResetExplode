# Fixtures do conferir-origem.ps1: exercita sucesso e cada recusa em
# pastas temporárias, sem tocar no repositório nem publicar nada.
# Roda no CI (ci.yml) e pode ser rodado à mão com pwsh.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "conferir-origem.ps1"
$falhas = 0

function Nova-Fixture([string]$Versao, [string]$Novidades, [string]$Readme) {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-conf-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path $pasta | Out-Null
  "<Project><PropertyGroup><Version>$Versao</Version></PropertyGroup></Project>" |
    Out-File (Join-Path $pasta "ResetExplode.csproj") -Encoding utf8
  $Novidades | Out-File (Join-Path $pasta "NOVIDADES.md") -Encoding utf8
  $Readme | Out-File (Join-Path $pasta "README.md") -Encoding utf8
  "RESET EXPLODE v0.17" | Out-File (Join-Path $pasta "LEIA-ME.txt") -Encoding utf8
  return $pasta
}

function Caso([string]$Nome, [int]$Esperado, [hashtable]$ArgsCaso) {
  $argumentos = @("-NoProfile", "-File", $script)
  foreach ($chave in $ArgsCaso.Keys) { $argumentos += "-$chave"; $argumentos += [string]$ArgsCaso[$chave] }
  $saida = & pwsh @argumentos 2>&1 | Out-String
  $codigo = $LASTEXITCODE
  if ($codigo -ne $Esperado) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado, veio $codigo. Saida: $saida"
    $script:falhas++
  } else {
    Write-Host "OK $Nome (exit $codigo)"
  }
}

$boa = Nova-Fixture "0.17.0" "## Novidades da v0.17" "# RESET EXPLODE v0.17"
$envFile = Join-Path $boa "env.txt"
Caso "main simular aceita" 0 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $boa; GithubEnv = $envFile }
if (-not (Select-String -Path $envFile -Pattern "^VERSAO=0\.17\.0$" -Quiet)) {
  Write-Host "::error title=Fixture falhou::VERSAO nao gravada no GITHUB_ENV"
  $falhas++
}
Caso "tag curta aceita" 0 @{ Modo = "publicar"; Confirmar = "PUBLICAR"; Ref = "refs/tags/v0.17"; RefName = "v0.17"; Raiz = $boa }
Caso "tag completa aceita" 0 @{ Modo = "publicar"; Confirmar = "PUBLICAR"; Ref = "refs/tags/v0.17.0"; RefName = "v0.17.0"; Raiz = $boa }
Caso "confirmacao errada recusa" 1 @{ Modo = "publicar"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $boa }
Caso "confirmacao vazia recusa" 1 @{ Modo = "simular"; Confirmar = ""; Ref = "refs/heads/main"; Raiz = $boa }
Caso "confirmacao minuscula recusa" 1 @{ Modo = "publicar"; Confirmar = "publicar"; Ref = "refs/heads/main"; Raiz = $boa }
Caso "modo invalido recusa" 1 @{ Modo = "lancar"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $boa }
Caso "branch qualquer recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/muse/x"; Raiz = $boa }
Caso "tag divergente recusa" 1 @{ Modo = "publicar"; Confirmar = "PUBLICAR"; Ref = "refs/tags/v0.16"; RefName = "v0.16"; Raiz = $boa }

$novidadesRuins = Nova-Fixture "0.17.0" "## Novidades da v0.16" "# RESET EXPLODE v0.17"
Caso "novidades divergentes recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $novidadesRuins }

$readmeRuim = Nova-Fixture "0.17.0" "## Novidades da v0.17" "# RESET EXPLODE"
Caso "readme sem versao recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $readmeRuim }

$readme170 = Nova-Fixture "0.17.0" "## Novidades da v0.17" "# RESET EXPLODE v0.170"
Caso "readme v0.170 recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $readme170 }

$readmeCompleto = Nova-Fixture "0.17.0" "## Novidades da v0.17" "# RESET EXPLODE v0.17.0"
Caso "readme v0.17.0 aceita" 0 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $readmeCompleto }

Caso "ref e refname trocados recusa" 1 @{ Modo = "publicar"; Confirmar = "PUBLICAR"; Ref = "refs/tags/v9.9"; RefName = "v0.17"; Raiz = $boa }
foreach ($versaoRuim in @("0.17", "0.17.0.1", "01.17.0", "0.17.0-beta")) {
  $fixtureRuim = Nova-Fixture $versaoRuim "## Novidades da v0.17" "# RESET EXPLODE v0.17"
  Caso "versao $versaoRuim recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $fixtureRuim }
  Remove-Item $fixtureRuim -Recurse -Force -ErrorAction SilentlyContinue
}
$readmeToken = Nova-Fixture "0.17.0" "## Novidades da v0.17" "# RESET EXPLODE v0.17.999"
Caso "readme v0.17.999 recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $readmeToken }
Remove-Item $readmeToken -Recurse -Force -ErrorAction SilentlyContinue

$leiaMeRuim = Nova-Fixture "0.17.0" "## Novidades da v0.17" "# RESET EXPLODE v0.17"
"RESET EXPLODE v0.16" | Out-File (Join-Path $leiaMeRuim "LEIA-ME.txt") -Encoding utf8
Caso "leia-me divergente recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $leiaMeRuim }
Remove-Item $leiaMeRuim -Recurse -Force -ErrorAction SilentlyContinue

$semLeiaMe = Nova-Fixture "0.17.0" "## Novidades da v0.17" "# RESET EXPLODE v0.17"
Remove-Item (Join-Path $semLeiaMe "LEIA-ME.txt") -Force
Caso "sem leia-me recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $semLeiaMe }
Remove-Item $semLeiaMe -Recurse -Force -ErrorAction SilentlyContinue
Caso "sha curto recusa" 1 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $boa; Sha = "abc123" }
Caso "sha completo aceita" 0 @{ Modo = "simular"; Confirmar = "SIMULAR"; Ref = "refs/heads/main"; Raiz = $boa; Sha = ("a" * 40) }

foreach ($pasta in @($boa, $novidadesRuins, $readmeRuim, $readme170, $readmeCompleto)) {
  Remove-Item $pasta -Recurse -Force -ErrorAction SilentlyContinue
}
if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures do conferir-origem passaram."
exit 0
