# Monta os zips da release e as notas (só a seção da versão atual do
# NOVIDADES.md). Extraído do publicar.yml para ser testável com
# fixtures (testar-montar-pacotes.ps1). SBOM e hashes têm scripts
# próprios (gerar-sbom.ps1, hashes.ps1).
param(
  [Parameter(Mandatory = $true)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Versao,
  [Parameter(Mandatory = $true)][string]$Curta,
  [string]$Sha = "",
  [string]$Raiz = "."
)

$ErrorActionPreference = "Stop"
# Curta precisa ser maior.menor da propria Versao: 0.17.0 + 0.16
# montava notas da secao errada e so o verificador pegava depois.
if ($Curta -cne (($Versao -split '\.')[0..1] -join '.')) {
  Write-Host "::error title=Versao divergente::Curta '$Curta' nao e maior.menor de '$Versao'."
  exit 1
}
function Falhar([string]$Titulo, [string]$Mensagem) {
  Write-Host "::error title=$Titulo::$Mensagem"
  exit 1
}
function Caminho([string]$Relativo) { Join-Path $Raiz $Relativo }

foreach ($doc in @("LEIA-ME.txt", "LICENSE", "THIRD-PARTY-NOTICES.txt", "PRIVACY.md", "SECURITY.md")) {
  # Existencia nao basta: documento vazio entrava no zip e conferia
  # contra ele mesmo no verificador.
  if (-not (Test-Path (Caminho $doc)) -or (Get-Item (Caminho $doc)).Length -eq 0) {
    Falhar "Documento ausente ou vazio" "$doc nao encontrado ou vazio"
  }
}
foreach ($exe in @("dist/ResetExplode.exe", "dist32/ResetExplode.exe")) {
  if (-not (Test-Path (Caminho $exe)) -or (Get-Item (Caminho $exe)).Length -eq 0) {
    Falhar "Executavel ausente ou vazio" "$exe nao encontrado ou vazio"
  }
}
# Conjunto exato do publish: arquivo extra (ex.: DLL Corsair copiada
# ao publish) era ignorado em silencio, fora de zip/hash/SBOM. Se um
# dia ela for para a release, a trava forca a decisao explicita.
# Os documentos copiados e o exe x86 renomeado entram na allowlist
# para a remontagem (Force) continuar aceita.
$permitidos = @{
  "dist" = @("ResetExplode.exe", "LEIA-ME.txt", "LICENSE.txt",
    "THIRD-PARTY-NOTICES.txt", "PRIVACY.md", "SECURITY.md")
  "dist32" = @("ResetExplode.exe", "ResetExplode-x86.exe")
}
foreach ($pasta in $permitidos.Keys) {
  foreach ($item in Get-ChildItem (Caminho $pasta) -Force) {
    if ($item.PSIsContainer -or $permitidos[$pasta] -notcontains $item.Name) {
      Falhar "Arquivo inesperado no publish" "$pasta/$($item.Name) fora do conjunto da release"
    }
  }
}

Copy-Item (Caminho "LEIA-ME.txt") (Caminho "dist/LEIA-ME.txt") -Force
Copy-Item (Caminho "LICENSE") (Caminho "dist/LICENSE.txt") -Force
Copy-Item (Caminho "THIRD-PARTY-NOTICES.txt") (Caminho "dist/THIRD-PARTY-NOTICES.txt") -Force
Copy-Item (Caminho "PRIVACY.md") (Caminho "dist/PRIVACY.md") -Force
Copy-Item (Caminho "SECURITY.md") (Caminho "dist/SECURITY.md") -Force
Compress-Archive -Force -Path (Caminho "dist/ResetExplode.exe"), (Caminho "dist/LEIA-ME.txt"),
  (Caminho "dist/LICENSE.txt"), (Caminho "dist/THIRD-PARTY-NOTICES.txt"),
  (Caminho "dist/PRIVACY.md"), (Caminho "dist/SECURITY.md") -DestinationPath (Caminho "ResetExplode.zip")
Copy-Item (Caminho "dist32/ResetExplode.exe") (Caminho "dist32/ResetExplode-x86.exe") -Force
Compress-Archive -Force -Path (Caminho "dist32/ResetExplode-x86.exe"), (Caminho "dist/LEIA-ME.txt"),
  (Caminho "dist/LICENSE.txt"), (Caminho "dist/THIRD-PARTY-NOTICES.txt"),
  (Caminho "dist/PRIVACY.md"), (Caminho "dist/SECURITY.md") -DestinationPath (Caminho "ResetExplode-x86.zip")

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
