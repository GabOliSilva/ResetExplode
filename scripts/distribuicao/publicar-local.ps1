# Publicacao local (publicar.bat): gera o pacote de uma arquitetura em
# pasta de staging irma do destino, prova --versao e hashes la dentro e
# so entao troca pelo ResetExplode-dist. Falha em qualquer ponto antes
# da troca deixa o pacote anterior byte a byte intacto (rollback); a
# outra arquitetura e preservada. Sem zip nem SBOM: nao e identico ao
# pacote da release. Roda no Windows PowerShell 5.1 (chamado pelo .bat)
# e no pwsh (fixture do CI): sintaxe compativel com os dois, mensagens
# ASCII para nao depender de codepage.
param(
  [ValidateSet("x64", "x86")][string]$Arquitetura = "x64",
  [string]$Raiz = "",
  [string]$Destino = "",
  [string]$ExecutavelDotnet = "dotnet",
  [string]$ExecutavelTaskkill = "taskkill"
)
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $false

function Falhar([string]$Mensagem) {
  Write-Host "FALHOU: $Mensagem"
  Write-Host "O pacote anterior em ResetExplode-dist ficou intacto."
  exit 1
}

function Invocar([string]$Comando, [string[]]$Argumentos) {
  # Executavel injetavel da fixture pode ser .ps1: roda em processo
  # filho para o exit dele virar codigo, nao encerrar este script.
  if ($Comando -like "*.ps1") { & pwsh -NoProfile -File $Comando @Argumentos | Out-Host }
  else { & $Comando @Argumentos | Out-Host }
  return $LASTEXITCODE
}

function Provar-Versao([string]$Arquivo, [string]$Nome, [string]$Versao) {
  # Prova do binario: --versao precisa responder a versao exata do
  # csproj. Sem poder executar (x64 num Windows x86), confere o
  # FileVersion e avisa, nunca silencio.
  $esperado = 'RESET EXPLODE ' + $versao
  $saida = ""
  $codigo = 1
  try {
    $saida = (& $Arquivo --versao 2>$null | Out-String).Trim()
    $codigo = $LASTEXITCODE
  } catch { $saida = ""; $codigo = 1 }
  if ($codigo -eq 0 -and $saida -eq $esperado) {
    Write-Host "$Nome respondeu: $saida"
    return
  }
  $fv = (Get-Item $Arquivo).VersionInfo.FileVersion
  if ($fv -eq ($Versao + ".0")) {
    Write-Host "Aviso: $Nome nao executou aqui; FileVersion confere ($fv)."
    return
  }
  Falhar "$Nome nao respondeu $esperado (saida: $saida, FileVersion: $fv). Apague o exe antigo da pasta e gere de novo."
}

if (-not $Raiz) { $Raiz = Join-Path $PSScriptRoot "..\.." }
$Raiz = [System.IO.Path]::GetFullPath($Raiz)
if (-not $Destino) {
  $Destino = Join-Path (Split-Path $Raiz -Parent) "ResetExplode-dist"
}
$Destino = [System.IO.Path]::GetFullPath($Destino)

$rid = if ($Arquitetura -eq "x86") { "win-x86" } else { "win-x64" }
$exe = if ($Arquitetura -eq "x86") { "ResetExplode-x86.exe" } else { "ResetExplode.exe" }
$outroExe = if ($Arquitetura -eq "x86") { "ResetExplode.exe" } else { "ResetExplode-x86.exe" }
$dll = "iCUESDK.x64_2019.dll"
# Documentos do pacote local: origem na raiz -> nome no dist.
$docs = [ordered]@{
  "LEIA-ME.txt" = "LEIA-ME.txt"
  "LICENSE" = "LICENSE.txt"
  "THIRD-PARTY-NOTICES.txt" = "THIRD-PARTY-NOTICES.txt"
  "PRIVACY.md" = "PRIVACY.md"
  "SECURITY.md" = "SECURITY.md"
}
$conhecidos = @("ResetExplode.exe", "ResetExplode-x86.exe", $dll, "SHA256SUMS.txt") + @($docs.Values)

# ---------- Pre-voo somente-leitura: falha aqui nao toca em nada ----------
$csproj = Join-Path $Raiz "ResetExplode.csproj"
if (-not (Test-Path $csproj)) { Falhar "ResetExplode.csproj nao encontrado em $Raiz." }
$versao = ([xml](Get-Content $csproj -Raw)).Project.PropertyGroup.Version |
  Select-Object -First 1
if (-not $versao) { Falhar "Versao nao encontrada no csproj." }
foreach ($origem in $docs.Keys) {
  $f = Join-Path $Raiz $origem
  if (-not (Test-Path $f) -or (Get-Item $f).Length -eq 0) {
    Falhar "Documento ausente ou vazio na fonte: $origem"
  }
}
$destinoExiste = Test-Path $Destino
if ($destinoExiste) {
  $item = Get-Item $Destino
  if (-not $item.PSIsContainer) { Falhar "O destino existe e nao e pasta: $Destino" }
  if ($item.LinkType) { Falhar "O destino e um link ($($item.LinkType)); recuso trocar o link em vez da pasta: $Destino" }
  $subpastas = Get-ChildItem $Destino -Directory
  if ($subpastas) { Falhar "Subpasta inesperada em ResetExplode-dist: $($subpastas.Name -join ', ')" }
  $extras = Get-ChildItem $Destino -File | Where-Object { $conhecidos -notcontains $_.Name }
  if ($extras) { Falhar "Residuo desconhecido em ResetExplode-dist: $($extras.Name -join ', ')" }
  # A outra arquitetura, se ja estiver na pasta, precisa ser da mesma
  # versao: nada de pasta mista sob um SHA256SUMS novo. Conferido ja no
  # pre-voo, antes de gastar o publish.
  $outroAtual = Join-Path $Destino $outroExe
  if (Test-Path $outroAtual) { Provar-Versao $outroAtual $outroExe $versao }
}

# ---------- Staging: tudo nasce e e provado fora do destino ----------
$carimbo = [guid]::NewGuid().ToString("N").Substring(0, 8)
$staging = "$Destino.staging-$carimbo"
$backup = "$Destino.anterior-$carimbo"
$sucesso = $false
try {
  New-Item -ItemType Directory -Path $staging -Force | Out-Null
  $objRelease = Join-Path $Raiz "obj\Release"
  if (Test-Path $objRelease) { Remove-Item $objRelease -Recurse -Force }

  Write-Host "Gerando $exe a partir do codigo atual (staging) ..."
  $codigo = Invocar $ExecutavelDotnet @("restore", $csproj, "--locked-mode", "-nologo", "-v", "q")
  if ($codigo -ne 0) { Falhar "restore travado pelo lockfile." }
  $codigo = Invocar $ExecutavelDotnet @(
    "publish", $csproj, "-c", "Release", "-r", $rid,
    "--self-contained", "true", "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true", "-p:DebugType=None",
    "-p:ContinuousIntegrationBuild=true", "-p:RestoreLockedMode=true",
    "-o", $staging, "-nologo", "-v", "q")
  if ($codigo -ne 0) { Falhar "dotnet publish de $exe." }

  if ($Arquitetura -eq "x86") {
    $gerado = Join-Path $staging "ResetExplode.exe"
    if (-not (Test-Path $gerado)) { Falhar "publish x86 nao gerou ResetExplode.exe no staging." }
    Rename-Item $gerado $exe
  }
  if (-not (Test-Path (Join-Path $staging $exe))) { Falhar "publish nao gerou $exe no staging." }

  # Preserva a outra arquitetura do pacote atual; a DLL do iCUE e x64:
  # no x64 so vale a que veio do publish (velha nao carrega), no x86 a
  # existente e mantida se o publish nao trouxer outra.
  if ($destinoExiste) {
    $outroAtual = Join-Path $Destino $outroExe
    if (Test-Path $outroAtual) { Copy-Item $outroAtual (Join-Path $staging $outroExe) }
    $dllAtual = Join-Path $Destino $dll
    if ($Arquitetura -eq "x86" -and (Test-Path $dllAtual) -and
        -not (Test-Path (Join-Path $staging $dll))) {
      Copy-Item $dllAtual (Join-Path $staging $dll)
    }
  }
  foreach ($origem in $docs.Keys) {
    Copy-Item (Join-Path $Raiz $origem) (Join-Path $staging $docs[$origem])
  }

  # Conjunto exato no staging: residuo do publish reprova aqui, nao no
  # destino ja trocado.
  $subpastas = Get-ChildItem $staging -Directory
  if ($subpastas) { Falhar "Subpasta inesperada no staging: $($subpastas.Name -join ', ')" }
  $extras = Get-ChildItem $staging -File |
    Where-Object { $conhecidos -notcontains $_.Name -or $_.Name -eq "SHA256SUMS.txt" }
  if ($extras) { Falhar "Residuo desconhecido no staging: $($extras.Name -join ', ')" }

  Provar-Versao (Join-Path $staging $exe) $exe $versao
  if (Test-Path (Join-Path $staging $outroExe)) {
    Provar-Versao (Join-Path $staging $outroExe) $outroExe $versao
  }

  # Gera e reconfere os hashes ainda no staging.
  $esperados = @($exe) + @($docs.Values)
  foreach ($extra in @($outroExe, $dll)) {
    if (Test-Path (Join-Path $staging $extra)) { $esperados += $extra }
  }
  foreach ($n in $esperados) {
    $f = Join-Path $staging $n
    if (-not (Test-Path $f) -or (Get-Item $f).Length -eq 0) { Falhar "Ausente ou vazio no staging: $n" }
  }
  $linhas = foreach ($n in $esperados) {
    (Get-FileHash (Join-Path $staging $n) -Algorithm SHA256).Hash.ToLower() + "  " + $n
  }
  $linhas | Out-File (Join-Path $staging 'SHA256SUMS.txt') -Encoding ascii
  foreach ($linha in Get-Content (Join-Path $staging "SHA256SUMS.txt")) {
    $p = $linha -split "  ", 2
    if ((Get-FileHash (Join-Path $staging $p[1]) -Algorithm SHA256).Hash.ToLower() -ne $p[0]) {
      Falhar "Hash divergente: $($p[1])"
    }
  }

  # ---------- Troca com rollback ----------
  # So agora o exe aberto e fechado: falha de build/prova nao derruba o
  # app em uso nem apaga o pacote anterior.
  Write-Host "Fechando $exe se estiver aberto e trocando a pasta ..."
  $null = Invocar $ExecutavelTaskkill @("/f", "/im", $exe)
  $trocou = $false
  try {
    if ($destinoExiste) { Rename-Item $Destino $backup }
    Rename-Item $staging $Destino
    $trocou = $true
  } catch {
    # Rollback da troca: devolve o pacote anterior ao lugar.
    if (-not (Test-Path $Destino) -and (Test-Path $backup)) {
      Rename-Item $backup $Destino
    }
    throw
  }
  if ($trocou -and (Test-Path $backup)) {
    try { Remove-Item $backup -Recurse -Force }
    catch {
      Write-Host "Aviso: pacote novo no lugar, mas nao apaguei o anterior em $backup (exe da outra arquitetura aberto?). Apague a mao."
    }
  }
  $sucesso = $true
} catch {
  if ($_.Exception.Message) { Write-Host "FALHOU: $($_.Exception.Message)" }
  Write-Host "O pacote anterior em ResetExplode-dist ficou intacto."
  exit 1
} finally {
  if (-not $sucesso -and (Test-Path $staging)) {
    Remove-Item $staging -Recurse -Force -ErrorAction SilentlyContinue
  }
}

Write-Host ""
Write-Host "Pronto: $Destino"
$geradoEm = (Get-Item (Join-Path $Destino $exe)).LastWriteTime
Write-Host "Arquivo gerado em $geradoEm (confira se e de agora)"
exit 0
