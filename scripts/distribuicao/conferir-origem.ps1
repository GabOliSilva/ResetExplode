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
# SHA informado precisa ser o commit completo: curto/lixo quebraria
# notas, SBOM e atestacao amarrados a ele.
if ($Sha -and $Sha -cnotmatch '^[0-9a-f]{40}$') {
  Falhar "Sha invalido" "Sha '$Sha' fora do formato de commit completo (40 hex minusculos)."
}

$csproj = Join-Path $Raiz "ResetExplode.csproj"
# Exatamente uma <Version>, no formato estrito maior.menor.patch sem
# zero a esquerda nem sufixo: 0.17, 0.17.0.1, 01.17.0 e 0.17.0-beta
# quebravam tarde e confuso (smoke, FileVersion, tag).
$versoes = @(([xml](Get-Content $csproj)).Project.PropertyGroup.Version |
  Where-Object { $_ })
if ($versoes.Count -ne 1) {
  Falhar "Versao ausente" "Esperada exatamente uma Version no csproj, encontradas $($versoes.Count)."
}
$versao = [string]$versoes[0]
if ($versao -cnotmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') {
  Falhar "Versao invalida" "Version '$versao' fora do formato maior.menor.patch estrito."
}
$partesVersao = $versao -split '\.'
$curta = $partesVersao[0..1] -join '.'

if ($Ref -ceq "refs/heads/main") {
  Write-Host "Publicando latest a partir da main, versao $versao, commit $Sha."
} elseif ($Ref -clike "refs/tags/*") {
  # Ref e RefName amarrados: refs/tags/v9.9 com RefName v0.17 nao passa.
  if ($Ref -cne "refs/tags/$RefName") {
    Falhar "Tag divergente" "Ref $Ref nao bate com o nome da tag $RefName."
  }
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
# Titulo exato (curta ou completa): v0.17.999, v0.17abc e titulo
# qualquer contendo o token nao passam.
$titulosAceitos = @(
  "# RESET EXPLODE — v$curta", "# RESET EXPLODE v$curta",
  "# RESET EXPLODE — v$versao", "# RESET EXPLODE v$versao")
if ($titulosAceitos -cnotcontains $tituloReadme) {
  Falhar "README divergente" "Titulo do README e '$tituloReadme', esperado '# RESET EXPLODE — v$curta'."
}

# LEIA-ME viaja no zip sem o NOVIDADES: o titulo precisa dizer a versao
# para o pacote offline se identificar (alem do --versao).
$leiaMe = Join-Path $Raiz "LEIA-ME.txt"
if (-not (Test-Path $leiaMe)) {
  Falhar "LEIA-ME ausente" "LEIA-ME.txt nao encontrado na raiz; ele viaja no zip e precisa identificar a versao."
}
$tituloLeiaMe = (Get-Content $leiaMe -TotalCount 1).Trim()
if ($tituloLeiaMe -cne "RESET EXPLODE v$curta" -and
    $tituloLeiaMe -cne "RESET EXPLODE v$versao") {
  Falhar "LEIA-ME divergente" "Titulo do LEIA-ME e '$tituloLeiaMe', esperado 'RESET EXPLODE v$curta'."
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
