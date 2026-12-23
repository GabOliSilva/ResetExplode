# Monta os zips da release e as notas (só a seção da versão atual do
# NOVIDADES.md). Extraído do publicar.yml para ser testável com
# fixtures (testar-montar-pacotes.ps1). SBOM e hashes têm scripts
# próprios (gerar-sbom.ps1, hashes.ps1).
param(
  [Parameter(Mandatory = $true)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Versao,
  [Parameter(Mandatory = $true)][string]$Curta,
  [string]$Sha = "",
  # Versao EXATA do SDK .NET que construiu os binarios (dotnet
  # --version no workflow), registrada nas notas da release
  # (MF-RELEASE-REPRODUTIBILIDADE, E3-08/F2): o global.json anda por
  # faixa (rollForward latestFeature), entao sem este registro duas
  # builds distantes no tempo nao dizem com qual SDK foram feitas.
  [string]$Sdk = "",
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

# Tetos definitivos de tamanho (MF-RELEASE-TETO-PACOTE, E3-08/F1), cada
# um com o referente nomeado: o teto antigo de 150 MB nao dizia qual
# arquivo media, e o ensaio do E3-08 (main bf709a2) mediu os dois lados:
# o zip de download x64 tem 84.370.697 bytes e o executavel solto x64 tem
# 200.580.373 bytes. Os tetos abaixo sao a medida do ensaio com folga de
# cerca de 25% para crescimento normal; estourar um deles e decisao
# explicita (revisar o teto nesta tabela), nao acidente silencioso.
# As variaveis de ambiente RESET_TETO_*_BYTES existem so para as fixtures
# exercitarem a recusa sem gerar arquivos gigantes; sem elas, vale o teto.
function TetoBytes([string]$Ambiente, [long]$Padrao) {
  $bruto = [Environment]::GetEnvironmentVariable($Ambiente)
  if ([string]::IsNullOrWhiteSpace($bruto)) { return $Padrao }
  $valor = 0L
  if (-not [long]::TryParse($bruto, [ref]$valor) -or $valor -le 0) {
    Falhar "Teto de tamanho invalido" "$Ambiente='$bruto' nao e um numero de bytes positivo."
  }
  return $valor
}
$tetos = @(
  @{ Arquivo = "dist/ResetExplode.exe"; Referente = "executavel solto x64 (dist/ResetExplode.exe)"; Teto = (TetoBytes "RESET_TETO_EXE_X64_BYTES" 251658240) },
  @{ Arquivo = "dist32/ResetExplode-x86.exe"; Referente = "executavel solto x86 (dist32/ResetExplode-x86.exe)"; Teto = (TetoBytes "RESET_TETO_EXE_X86_BYTES" 214958080) },
  @{ Arquivo = "ResetExplode.zip"; Referente = "zip de download x64 (ResetExplode.zip)"; Teto = (TetoBytes "RESET_TETO_ZIP_X64_BYTES" 110100480) },
  @{ Arquivo = "ResetExplode-x86.zip"; Referente = "zip de download x86 (ResetExplode-x86.zip)"; Teto = (TetoBytes "RESET_TETO_ZIP_X86_BYTES" 92274688) }
)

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

# Conferencia dos tetos: cada artefato e medido contra o teto do seu
# referente nomeado, e a recusa diz qual referente estourou e por quanto.
foreach ($item in $tetos) {
  $tamanho = (Get-Item (Caminho $item.Arquivo)).Length
  Write-Host "$($item.Referente): $tamanho bytes (teto $($item.Teto))."
  if ($tamanho -gt $item.Teto) {
    Falhar "Teto de tamanho do pacote" "$($item.Referente) tem $tamanho bytes e estourou o teto de $($item.Teto) bytes (MF-RELEASE-TETO-PACOTE, medida do ensaio E3-08). Revisar o teto na tabela de tetos do montar-pacotes.ps1 e uma decisao explicita, nao um acidente."
  }
}

# Notas da release: versão, commit e só a seção da versão atual, com o
# título conferido por igualdade (v0.17 não casa a seção da v0.170).
if ($Sdk -and $Sdk -notmatch '^[0-9]+\.[0-9]+\.[0-9]+([-.+][0-9A-Za-z.+-]+)?$') {
  Falhar "SDK invalido" "Sdk '$Sdk' nao e uma versao exata de SDK (esperado algo como 8.0.404, a saida de dotnet --version)."
}
$linhaSdk = if ($Sdk) { "SDK .NET usado no build: $Sdk`n" } else { "" }
$cabecalho = "Versao $Versao - commit $Sha`n${linhaSdk}Confira o download com o SHA256SUMS.txt desta release (Get-FileHash no PowerShell).`n`n"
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
