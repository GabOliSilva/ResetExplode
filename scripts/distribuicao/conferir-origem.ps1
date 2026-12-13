# Conferência de confirmação, origem e versão da publicação manual.
# Extraído do publicar.yml para ser testável com fixtures no CI
# (testar-conferir-origem.ps1), sem publicar nada.
# Sai com código 1 e anotação ::error:: em qualquer divergência.
param(
  [Parameter(Mandatory = $true)][ValidateSet("simular", "publicar")][string]$Modo,
  [Parameter(Mandatory = $true)][AllowEmptyString()][string]$Confirmar,
  [Parameter(Mandatory = $true)][string]$Ref,
  [string]$RefName = "",
  [string]$Sha = "",
  [string]$Raiz = ".",
  [string]$GithubEnv = "",
  [string]$GithubOutput = ""
)

$ErrorActionPreference = "Stop"

function Falhar([string]$Titulo, [string]$Mensagem) {
  Write-Host "::error title=$Titulo::$Mensagem"
  exit 1
}

# Comparação exata: "publicar" minúsculo não é a confirmação pedida.
$esperado = if ($Modo -ceq "publicar") { "PUBLICAR" } else { "SIMULAR" }
if ($Confirmar -cne $esperado) {
  Falhar "Confirmacao ausente" "Digite $esperado no campo de confirmacao (modo $Modo)."
}
Write-Host "Modo: $Modo"

$csproj = Join-Path $Raiz "ResetExplode.csproj"
$versao = ([xml](Get-Content $csproj)).Project.PropertyGroup.Version |
  Where-Object { $_ } | Select-Object -First 1
if (-not $versao) { Falhar "Versao ausente" "Version nao encontrada no csproj." }
$partesVersao = $versao -split '\.'
if ($partesVersao.Count -lt 2) { Falhar "Versao invalida" "Version '$versao' sem maior.menor." }
$curta = $partesVersao[0..1] -join '.'

if ($Ref -ceq "refs/heads/main") {
  Write-Host "Publicando latest a partir da main, versao $versao, commit $Sha."
} elseif ($Ref -clike "refs/tags/*") {
  if ($RefName -cne "v$versao" -and $RefName -cne "v$curta") {
    Falhar "Tag divergente" "Tag $RefName nao bate com a versao $versao do csproj."
  }
  Write-Host "Publicando a tag $RefName, versao $versao, commit $Sha."
} else {
  Falhar "Origem recusada" "Publique apenas a partir da main ou de uma tag da versao (atual: $Ref)."
}

# Trava de identidade: NOVIDADES e README precisam falar da mesma
# versão do csproj, para a release não sair com notas de outra.
$primeiraNovidade = (Get-Content (Join-Path $Raiz "NOVIDADES.md") -TotalCount 1).Trim()
if ($primeiraNovidade -cne "## Novidades da v$curta") {
  Falhar "Novidades divergentes" "Primeira secao do NOVIDADES.md e '$primeiraNovidade', esperado '## Novidades da v$curta'."
}
$tituloReadme = (Get-Content (Join-Path $Raiz "README.md") -TotalCount 1).Trim()
# Fronteira de token: v0.170 nao e v0.17 (v0.17.0 continua aceito).
$padraoReadme = "v" + [regex]::Escape($curta) + "(?![0-9])"
if ($tituloReadme -notmatch $padraoReadme) {
  Falhar "README divergente" "Titulo do README e '$tituloReadme', sem a versao v$curta."
}

if ($GithubEnv) {
  "VERSAO=$versao" | Out-File $GithubEnv -Encoding utf8 -Append
  "CURTA=$curta" | Out-File $GithubEnv -Encoding utf8 -Append
}
if ($GithubOutput) {
  "versao=$versao" | Out-File $GithubOutput -Encoding utf8 -Append
}
Write-Host "Origem e versao conferidas: $versao (curta $curta)."
exit 0
