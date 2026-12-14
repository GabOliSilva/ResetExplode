# Fixtures do publicar-local.ps1 (staging/rollback do publicar.bat):
# dotnet e taskkill falsos, exe falso compilado de verdade (a prova
# --versao/FileVersion e o objeto do teste, sem seam no script de
# producao). Roda no CI e no publicar.yml, antes do restore.
$ErrorActionPreference = "Stop"
$PSNativeCommandUseErrorActionPreference = $false
$script = Join-Path $PSScriptRoot "publicar-local.ps1"
$falhas = 0

function Conferir([string]$Nome, [bool]$Condicao, [string]$Detalhe = "") {
  if ($Condicao) { Write-Host "OK $Nome" }
  else {
    $resumo = ($Detalhe -replace "\s+", " ")
    if ($resumo.Length -gt 600) { $resumo = $resumo.Substring(0, 600) }
    Write-Host "::error title=Fixture falhou::$Nome $resumo"
    $script:falhas++
  }
}

$raizTemp = Join-Path ([System.IO.Path]::GetTempPath()) ("re-publocal-" + [guid]::NewGuid().ToString("N"))
$fonte = Join-Path $raizTemp "fonte"
$destino = Join-Path $raizTemp "ResetExplode-dist"
New-Item -ItemType Directory -Path $fonte -Force | Out-Null

# Fonte falsa: csproj minimo com a versao e os documentos do pacote.
@"
<Project>
  <PropertyGroup>
    <Version>0.17.0</Version>
  </PropertyGroup>
</Project>
"@ | Out-File (Join-Path $fonte "ResetExplode.csproj") -Encoding ascii
foreach ($doc in @("LEIA-ME.txt", "LICENSE", "THIRD-PARTY-NOTICES.txt", "PRIVACY.md", "SECURITY.md")) {
  "conteudo de $doc" | Out-File (Join-Path $fonte $doc) -Encoding ascii
}

# Exe falso real: responde --versao e tem FileVersion, nas duas versoes.
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
  Write-Host "::error title=Fixture falhou::csc.exe do .NET Framework nao encontrado em $csc"
  exit 1
}
function Novo-ExeFalso([string]$Versao, [string]$Saida) {
  $fonteCs = Join-Path $raizTemp "exe-$Versao.cs"
  @"
using System;
using System.Reflection;
[assembly: AssemblyFileVersion("$Versao.0")]
class P { static int Main(string[] a) { Console.WriteLine("RESET EXPLODE $Versao"); return 0; } }
"@ | Out-File $fonteCs -Encoding ascii
  & $csc /nologo /out:$Saida $fonteCs | Out-Null
  if ($LASTEXITCODE -ne 0) { throw "csc falhou para $Saida" }
}
$exeNovo = Join-Path $raizTemp "exe-novo.exe"
$exeVelho = Join-Path $raizTemp "exe-velho.exe"
Novo-ExeFalso "0.17.0" $exeNovo
Novo-ExeFalso "0.16.0" $exeVelho

# dotnet falso: restore ok; publish escreve o exe falso no -o (e a DLL
# do iCUE no win-x64 se o cenario pedir). Falhas por variavel de
# ambiente: FAKE_FALHAR=restore|publish, FAKE_EXE=velho, FAKE_SEM_DLL=1.
$dotnetFalso = Join-Path $raizTemp "dotnet-falso.ps1"
@'
$ErrorActionPreference = "Stop"
# Padrao do repo para executavel falso .ps1: return + LASTEXITCODE,
# nunca exit (encerraria o script que chamou).
if ($args[0] -eq "restore") {
  if ($env:FAKE_FALHAR -eq "restore") { Write-Host "restore falso falhou"; $global:LASTEXITCODE = 1; return }
  if ($args -notcontains "--locked-mode") { Write-Host "restore sem --locked-mode"; $global:LASTEXITCODE = 2; return }
  $global:LASTEXITCODE = 0; return
}
if ($args[0] -eq "publish") {
  foreach ($flag in @("-p:PublishSingleFile=true", "-p:RestoreLockedMode=true", "--self-contained")) {
    if ($args -notcontains $flag) { Write-Host "publish sem $flag"; $global:LASTEXITCODE = 2; return }
  }
  $o = $args[[array]::IndexOf($args, "-o") + 1]
  if ($o -notlike "*.staging-*") { Write-Host "publish fora do staging: $o"; $global:LASTEXITCODE = 2; return }
  New-Item -ItemType Directory -Path $o -Force | Out-Null
  $exe = if ($env:FAKE_EXE -eq "velho") { $env:FAKE_EXE_VELHO } else { $env:FAKE_EXE_NOVO }
  Copy-Item $exe (Join-Path $o "ResetExplode.exe")
  if ($args -contains "win-x64" -and $env:FAKE_SEM_DLL -ne "1") {
    "dll-falsa" | Out-File (Join-Path $o "iCUESDK.x64_2019.dll") -Encoding ascii
  }
  if ($env:FAKE_FALHAR -eq "publish") { Write-Host "publish falso falhou"; $global:LASTEXITCODE = 1; return }
  $global:LASTEXITCODE = 0; return
}
$global:LASTEXITCODE = 2
'@ | Out-File $dotnetFalso -Encoding ascii

# taskkill falso: registra os argumentos, um por linha.
$taskkillFalso = Join-Path $raizTemp "taskkill-falso.ps1"
@'
($args -join " ") | Out-File $env:FAKE_TASKKILL_LOG -Encoding ascii -Append
$global:LASTEXITCODE = 0
'@ | Out-File $taskkillFalso -Encoding ascii
$logTaskkill = Join-Path $raizTemp "taskkill.log"
$env:FAKE_EXE_NOVO = $exeNovo
$env:FAKE_EXE_VELHO = $exeVelho
$env:FAKE_TASKKILL_LOG = $logTaskkill

function Rodar([string]$Arquitetura) {
  $saida = & pwsh -NoProfile -File $script -Arquitetura $Arquitetura `
    -Raiz $fonte -Destino $destino `
    -ExecutavelDotnet $dotnetFalso -ExecutavelTaskkill $taskkillFalso 2>&1 | Out-String
  return @{ Codigo = $LASTEXITCODE; Saida = $saida }
}

function Snapshot-Destino {
  $mapa = @{}
  if (Test-Path $destino) {
    foreach ($f in Get-ChildItem $destino -File) {
      $mapa[$f.Name] = (Get-FileHash $f.FullName -Algorithm SHA256).Hash
    }
  }
  return $mapa
}

function Mesmo-Snapshot($A, $B) {
  if ($A.Count -ne $B.Count) { return $false }
  foreach ($k in $A.Keys) { if ($B[$k] -ne $A[$k]) { return $false } }
  return $true
}

function Sem-Residuo {
  $sobras = Get-ChildItem $raizTemp -Directory |
    Where-Object { $_.Name -like "ResetExplode-dist.*" }
  return -not $sobras
}

# 1) x64 sem dist previo: sucesso, conjunto exato, hashes conferem.
$r = Rodar "x64"
Conferir "x64 sem dist previo" ($r.Codigo -eq 0) $r.Saida
$nomes = (Get-ChildItem $destino -File).Name | Sort-Object
$esperados = @("iCUESDK.x64_2019.dll", "LEIA-ME.txt", "LICENSE.txt", "PRIVACY.md",
  "ResetExplode.exe", "SECURITY.md", "SHA256SUMS.txt", "THIRD-PARTY-NOTICES.txt") | Sort-Object
Conferir "conjunto exato x64" (($nomes -join ",") -eq ($esperados -join ",")) ($nomes -join ",")
$sums = Get-Content (Join-Path $destino "SHA256SUMS.txt")
Conferir "sums com exe e dll" (($sums -join "`n") -match "ResetExplode\.exe" -and
  ($sums -join "`n") -match "iCUESDK") ($sums -join ";")
$hashExe = (Get-FileHash (Join-Path $destino "ResetExplode.exe") -Algorithm SHA256).Hash.ToLower()
Conferir "hash do exe confere" (($sums -join "`n") -match $hashExe)
Conferir "taskkill so no exe x64" ((Get-Content $logTaskkill -Raw) -match "/f /im ResetExplode\.exe")
Conferir "sem staging/backup apos sucesso" (Sem-Residuo)
$antes = Snapshot-Destino

# 2) publish falha: rollback, dist identico, taskkill nao chamado.
Remove-Item $logTaskkill -Force
$env:FAKE_FALHAR = "publish"
$r = Rodar "x64"
$env:FAKE_FALHAR = ""
Conferir "publish falho recusa" ($r.Codigo -ne 0) $r.Saida
Conferir "rollback apos publish falho" (Mesmo-Snapshot $antes (Snapshot-Destino))
Conferir "taskkill nao chamado na falha" (-not (Test-Path $logTaskkill))
Conferir "sem staging apos falha" (Sem-Residuo)

# 3) --versao errada no exe novo: rollback.
$env:FAKE_EXE = "velho"
$r = Rodar "x64"
$env:FAKE_EXE = ""
Conferir "versao errada recusa" ($r.Codigo -ne 0) $r.Saida
Conferir "rollback apos versao errada" (Mesmo-Snapshot $antes (Snapshot-Destino))

# 4) restore falha: rollback.
$env:FAKE_FALHAR = "restore"
$r = Rodar "x64"
$env:FAKE_FALHAR = ""
Conferir "restore falho recusa" ($r.Codigo -ne 0) $r.Saida
Conferir "rollback apos restore falho" (Mesmo-Snapshot $antes (Snapshot-Destino))

# 5) x86 preserva exe x64 e DLL byte a byte; taskkill so no x86.
Remove-Item $logTaskkill -Force -ErrorAction SilentlyContinue
$r = Rodar "x86"
Conferir "x86 com dist x64" ($r.Codigo -eq 0) $r.Saida
$depois = Snapshot-Destino
Conferir "x64 preservado no x86" ($depois["ResetExplode.exe"] -eq $antes["ResetExplode.exe"])
Conferir "dll preservada no x86" ($depois["iCUESDK.x64_2019.dll"] -eq $antes["iCUESDK.x64_2019.dll"])
Conferir "exe x86 presente" ($depois.ContainsKey("ResetExplode-x86.exe"))
$sums = (Get-Content (Join-Path $destino "SHA256SUMS.txt")) -join "`n"
Conferir "sums com os dois exes e dll" ($sums -match "ResetExplode-x86\.exe" -and
  $sums -match "ResetExplode\.exe" -and $sums -match "iCUESDK") $sums
Conferir "taskkill so no exe x86" ((Get-Content $logTaskkill -Raw) -match "/f /im ResetExplode-x86\.exe")
$antes = Snapshot-Destino

# 6) x64 sem DLL no publish: DLL velha nao carrega, x86 preservado.
$env:FAKE_SEM_DLL = "1"
$r = Rodar "x64"
$env:FAKE_SEM_DLL = ""
Conferir "x64 sem dll no publish" ($r.Codigo -eq 0) $r.Saida
$depois = Snapshot-Destino
Conferir "dll velha fora do novo dist" (-not $depois.ContainsKey("iCUESDK.x64_2019.dll"))
Conferir "x86 preservado no x64" ($depois["ResetExplode-x86.exe"] -eq $antes["ResetExplode-x86.exe"])
$antes = Snapshot-Destino

# 7) Outra arquitetura em versao velha: recusa no pre-voo, intacto.
Copy-Item $exeVelho (Join-Path $destino "ResetExplode-x86.exe") -Force
$comVelho = Snapshot-Destino
$r = Rodar "x64"
Conferir "outra arquitetura velha recusa" ($r.Codigo -ne 0) $r.Saida
Conferir "intacto apos outra velha" (Mesmo-Snapshot $comVelho (Snapshot-Destino))
Copy-Item $exeNovo (Join-Path $destino "ResetExplode-x86.exe") -Force
$antes = Snapshot-Destino

# 8) Residuo desconhecido e subpasta: recusa sem tocar.
"estranho" | Out-File (Join-Path $destino "estranho.txt") -Encoding ascii
$r = Rodar "x64"
Conferir "residuo desconhecido recusa" ($r.Codigo -ne 0) $r.Saida
Conferir "residuo continua la" (Test-Path (Join-Path $destino "estranho.txt"))
Remove-Item (Join-Path $destino "estranho.txt") -Force
New-Item -ItemType Directory -Path (Join-Path $destino "sub") | Out-Null
$r = Rodar "x64"
Conferir "subpasta recusa" ($r.Codigo -ne 0) $r.Saida
Remove-Item (Join-Path $destino "sub") -Recurse -Force
Conferir "intacto apos residuo/subpasta" (Mesmo-Snapshot $antes (Snapshot-Destino))

# 9) Documento ausente na fonte: recusa sem tocar.
Rename-Item (Join-Path $fonte "PRIVACY.md") "PRIVACY.md.bak"
$r = Rodar "x64"
Rename-Item (Join-Path $fonte "PRIVACY.md.bak") "PRIVACY.md"
Conferir "documento ausente recusa" ($r.Codigo -ne 0) $r.Saida
Conferir "intacto apos documento ausente" (Mesmo-Snapshot $antes (Snapshot-Destino))

# 10) Arquitetura invalida: ValidateSet recusa.
$r = Rodar "arm64"
Conferir "arquitetura invalida recusa" ($r.Codigo -ne 0) $r.Saida
Conferir "sem staging no fim" (Sem-Residuo)

Remove-Item $raizTemp -Recurse -Force -ErrorAction SilentlyContinue
if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de publicar-local passaram."
exit 0
