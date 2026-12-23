# Reprodutibilidade do build (MF-RELEASE-REPRODUTIBILIDADE, E3-08/F2):
# compara o SHA-256 dos executaveis de DOIS builds do mesmo commit
# (x64 e x86). O ensaio do E3-08 provou integridade (o pacote confere
# consigo mesmo), mas reprodutibilidade era presumida: nenhum passo
# construia duas vezes e comparava os bytes. Divergencia aqui nao e
# ruido para ignorar: recusa nomeando o referente e os dois hashes, e
# vira investigacao registrada, nao silencio. Testavel com fixtures
# (testar-comparar-reprodutibilidade.ps1); usado pelo publicar.yml no
# modo simular, com o segundo build publicado em pastas separadas.
param(
  [Parameter(Mandatory = $true)][string]$X64Primeiro,
  [Parameter(Mandatory = $true)][string]$X64Segundo,
  [Parameter(Mandatory = $true)][string]$X86Primeiro,
  [Parameter(Mandatory = $true)][string]$X86Segundo
)

$ErrorActionPreference = "Stop"
function Falhar([string]$Titulo, [string]$Mensagem) {
  Write-Host "::error title=$Titulo::$Mensagem"
  exit 1
}
function HashDe([string]$Referente, [string]$Caminho) {
  if (-not (Test-Path $Caminho) -or (Get-Item $Caminho).Length -eq 0) {
    Falhar "Build ausente ou vazio" "$Referente nao encontrado ou vazio: $Caminho"
  }
  return (Get-FileHash $Caminho -Algorithm SHA256).Hash.ToLower()
}

$pares = @(
  @{ Referente = "executavel solto x64"; Primeiro = $X64Primeiro; Segundo = $X64Segundo },
  @{ Referente = "executavel solto x86"; Primeiro = $X86Primeiro; Segundo = $X86Segundo }
)
foreach ($par in $pares) {
  $hashPrimeiro = HashDe $par.Referente $par.Primeiro
  $hashSegundo = HashDe $par.Referente $par.Segundo
  Write-Host "$($par.Referente): build 1 SHA-256 $hashPrimeiro; build 2 SHA-256 $hashSegundo."
  if ($hashPrimeiro -ne $hashSegundo) {
    Falhar "Build nao reprodutivel" "$($par.Referente) divergiu entre os dois builds do mesmo commit: build 1 $hashPrimeiro, build 2 $hashSegundo (MF-RELEASE-REPRODUTIBILIDADE). Abrir investigacao a partir deste relatorio; nao publicar a partir de build nao reprodutivel sem decisao registrada."
  }
}
Write-Host "Reprodutibilidade conferida: os dois builds geraram executaveis identicos (x64 e x86)."
exit 0
