# Monta os zips da release e as notas (só a seção da versão atual do
# NOVIDADES.md). Extraído do publicar.yml para ser testável com
# fixtures (testar-montar-pacotes.ps1). SBOM e hashes têm scripts
# próprios (gerar-sbom.ps1, hashes.ps1).
param(
  [Parameter(Mandatory = $true)][string]$Versao,
  [Parameter(Mandatory = $true)][string]$Curta,
  [string]$Sha = "",
  [string]$Raiz = "."
)

$ErrorActionPreference = "Stop"
function Falhar([string]$Titulo, [string]$Mensagem) {
  Write-Host "::error title=$Titulo::$Mensagem"
  exit 1
}
function Caminho([string]$Relativo) { Join-Path $Raiz $Relativo }

foreach ($doc in @("LEIA-ME.txt", "LICENSE", "THIRD-PARTY-NOTICES.txt", "PRIVACY.md")) {
  if (-not (Test-Path (Caminho $doc))) { Falhar "Documento ausente" "$doc nao encontrado" }
}
foreach ($exe in @("dist/ResetExplode.exe", "dist32/ResetExplode.exe")) {
  if (-not (Test-Path (Caminho $exe))) { Falhar "Executavel ausente" "$exe nao encontrado" }
}

Copy-Item (Caminho "LEIA-ME.txt") (Caminho "dist/LEIA-ME.txt") -Force
Copy-Item (Caminho "LICENSE") (Caminho "dist/LICENSE.txt") -Force
Copy-Item (Caminho "THIRD-PARTY-NOTICES.txt") (Caminho "dist/THIRD-PARTY-NOTICES.txt") -Force
Copy-Item (Caminho "PRIVACY.md") (Caminho "dist/PRIVACY.md") -Force
Compress-Archive -Force -Path (Caminho "dist/ResetExplode.exe"), (Caminho "dist/LEIA-ME.txt"),
  (Caminho "dist/LICENSE.txt"), (Caminho "dist/THIRD-PARTY-NOTICES.txt"),
  (Caminho "dist/PRIVACY.md") -DestinationPath (Caminho "ResetExplode.zip")
Copy-Item (Caminho "dist32/ResetExplode.exe") (Caminho "dist32/ResetExplode-x86.exe") -Force
Compress-Archive -Force -Path (Caminho "dist32/ResetExplode-x86.exe"), (Caminho "dist/LEIA-ME.txt"),
  (Caminho "dist/LICENSE.txt"), (Caminho "dist/THIRD-PARTY-NOTICES.txt"),
  (Caminho "dist/PRIVACY.md") -DestinationPath (Caminho "ResetExplode-x86.zip")

# Notas da release: versão, commit e só a seção da versão atual, com o
# título conferido por igualdade (v0.17 não casa a seção da v0.170).
$cabecalho = "Versao $Versao - commit $Sha`nConfira o download com o SHA256SUMS.txt desta release (Get-FileHash no PowerShell).`n`n"
$secoes = (Get-Content (Caminho "NOVIDADES.md") -Raw) -split "(?m)(?=^## Novidades da v)"
$atual = $secoes | Where-Object {
  (($_ -split "`n")[0]).Trim() -eq "## Novidades da v$Curta"
} | Select-Object -First 1
if (-not $atual) {
  Falhar "Novidades ausentes" "Secao da v$Curta nao encontrada no NOVIDADES.md."
}
($cabecalho + $atual.Trim() + "`n") | Out-File (Caminho "NOTAS-RELEASE.md") -Encoding utf8
Write-Host "Pacotes e notas montados para a versao $Versao."
exit 0
