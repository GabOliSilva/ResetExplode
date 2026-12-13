# SHA256SUMS.txt dos pacotes da release: gerar e conferir com conjunto
# EXATO. Linha removida, extra, duplicada ou malformada reprova — antes,
# a reconferência no job release só olhava as linhas presentes, então
# apagar uma linha passava sem checagem. Compartilhado entre o job
# build (gerar + conferir) e o job release (reconferir), testável com
# fixtures (testar-hashes.ps1).
param(
  [Parameter(Mandatory = $true)][ValidateSet("gerar", "conferir")][string]$Modo,
  [string]$Raiz = "."
)

$ErrorActionPreference = "Stop"
# Nome publicado -> caminho no workspace/artefato. Fonte única do mapa
# que antes era copiado em três lugares do publicar.yml.
$caminhos = [ordered]@{
  "ResetExplode.exe"     = "dist/ResetExplode.exe"
  "ResetExplode-x86.exe" = "dist32/ResetExplode-x86.exe"
  "ResetExplode.zip"     = "ResetExplode.zip"
  "ResetExplode-x86.zip" = "ResetExplode-x86.zip"
  "sbom.spdx.json"       = "sbom.spdx.json"
}
$arquivoSums = Join-Path $Raiz "SHA256SUMS.txt"

function Falhar([string]$Titulo, [string]$Mensagem) {
  Write-Host "::error title=$Titulo::$Mensagem"
  exit 1
}

if ($Modo -eq "gerar") {
  # Trunca antes de escrever: reexecução não duplica linhas.
  $linhas = foreach ($nome in $caminhos.Keys) {
    $caminho = Join-Path $Raiz $caminhos[$nome]
    if (-not (Test-Path $caminho) -or (Get-Item $caminho).Length -eq 0) {
      Falhar "Pacote invalido" "$caminho ausente ou vazio"
    }
    (Get-FileHash $caminho -Algorithm SHA256).Hash.ToLower() + "  " + $nome
  }
  $linhas | Out-File $arquivoSums -Encoding ascii
  Write-Host "SHA256SUMS.txt gerado com $($caminhos.Count) arquivos."
  exit 0
}

# conferir
if (-not (Test-Path $arquivoSums)) { Falhar "Hashes ausentes" "SHA256SUMS.txt nao encontrado" }
$esperados = @{}
foreach ($linha in Get-Content $arquivoSums) {
  if ($linha -notmatch '^([0-9a-f]{64})  (.+)$') {
    Falhar "Hash malformado" "Linha invalida em SHA256SUMS.txt: $linha"
  }
  $nome = $Matches[2]
  if ($esperados.ContainsKey($nome)) { Falhar "Hash duplicado" "$nome aparece duas vezes em SHA256SUMS.txt" }
  if (-not $caminhos.Contains($nome)) { Falhar "Hash estranho" "$nome nao e um pacote esperado da release" }
  $esperados[$nome] = $Matches[1]
}
foreach ($nome in $caminhos.Keys) {
  if (-not $esperados.ContainsKey($nome)) {
    Falhar "Hash ausente" "$nome sem linha em SHA256SUMS.txt"
  }
  $caminho = Join-Path $Raiz $caminhos[$nome]
  if (-not (Test-Path $caminho) -or (Get-Item $caminho).Length -eq 0) {
    Falhar "Pacote invalido" "$caminho ausente ou vazio"
  }
  $hash = (Get-FileHash $caminho -Algorithm SHA256).Hash.ToLower()
  if ($esperados[$nome] -ne $hash) {
    Falhar "Hash divergente" "$nome nao confere com SHA256SUMS.txt"
  }
}
Write-Host "Hashes conferidos (conjunto exato de $($caminhos.Count) arquivos)."
exit 0
