# Fixtures do comparar-capturas.ps1: PNGs gerados na hora com
# System.Drawing. Identicas aceitam; diferenca dentro da mascara da
# Dash nao alarma; mutante fora da mascara alarma (aviso sai 0 com
# ::warning, bloqueio sai 1); dimensao mudada, pagina sumida e pagina
# nova alarmam; pasta ausente e erro de uso (sai 1 nos dois modos).
# Roda no CI.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "comparar-capturas.ps1"
$falhas = 0
Add-Type -AssemblyName System.Drawing

function Nova-Png([string]$Caminho, [int]$Largura, [int]$Altura, $Pintar) {
  $bmp = [System.Drawing.Bitmap]::new($Largura, $Altura)
  try {
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
      $g.Clear([System.Drawing.Color]::White)
      if ($Pintar) { & $Pintar $g }
    } finally { $g.Dispose() }
    $bmp.Save($Caminho, [System.Drawing.Imaging.ImageFormat]::Png)
  } finally { $bmp.Dispose() }
}
function Bloco([int]$X, [int]$Y, [int]$Lado) {
  return {
    param($g)
    $g.FillRectangle([System.Drawing.Brushes]::Black, $X, $Y, $Lado, $Lado)
  }.GetNewClosure()
}
function Nova-Pasta([string]$Rotulo) {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-cap-" + $Rotulo + "-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path $pasta -Force | Out-Null
  return $pasta
}
function Caso([string]$Nome, [int]$Esperado, [string]$Trecho, [string]$Ref, [string]$Atual, [string]$Modo) {
  $saida = & pwsh -NoProfile -File $script -Referencia $Ref -Atual $Atual -Modo $Modo 2>&1 | Out-String
  if ($LASTEXITCODE -ne $Esperado -or ($Trecho -and $saida -notmatch [regex]::Escape($Trecho))) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado com '$Trecho', veio exit $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $Esperado)" }
}

# Identicas: aceitam nos dois modos.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
Nova-Png (Join-Path $r "PageSensores.png") 100 100 $null
Nova-Png (Join-Path $a "PageSensores.png") 100 100 $null
Caso "identicas aceitam (aviso)" 0 "identica fora de mascara" $r $a "aviso"
Caso "identicas aceitam (bloqueio)" 0 "identica fora de mascara" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# Mutante DENTRO da mascara da Dash (ponto 670,550, na caixa
# 661..713 x 538..572): nao alarma nem no bloqueio.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
Nova-Png (Join-Path $r "PageDash.png") 1280 820 $null
Nova-Png (Join-Path $a "PageDash.png") 1280 820 (Bloco 670 550 10)
Caso "diferenca dentro da mascara nao alarma (bloqueio)" 0 "dentro da mascara DashTimer1s" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# Mutante FORA da mascara (bloco 30x30 no canto = 900 de 10000 pixels
# = 9%, muito acima da tolerancia de 0,02%): aviso sai 0 relatando,
# bloqueio sai 1.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
Nova-Png (Join-Path $r "PageSensores.png") 100 100 $null
Nova-Png (Join-Path $a "PageSensores.png") 100 100 (Bloco 0 0 30)
Caso "mutante fora da mascara alarma mas aviso nao reprova" 0 "ALARME" $r $a "aviso"
Caso "mutante fora da mascara reprova no bloqueio" 1 "ALARME" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# Mutante na Dash FORA da mascara (canto superior esquerdo): alarma.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
Nova-Png (Join-Path $r "PageDash.png") 1280 820 $null
Nova-Png (Join-Path $a "PageDash.png") 1280 820 (Bloco 0 0 30)
Caso "mutante na Dash fora da mascara alarma (bloqueio)" 1 "ALARME" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# Diferenca pequena fora de mascara, dentro da tolerancia
# (1 pixel em 10000 = 0,01% <= 0,02%): nao alarma.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
Nova-Png (Join-Path $r "PageSensores.png") 100 100 $null
Nova-Png (Join-Path $a "PageSensores.png") 100 100 (Bloco 50 50 1)
Caso "diferenca dentro da tolerancia nao alarma (bloqueio)" 0 "dentro da tolerancia" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# Dimensao mudada: alarme estrutural.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
Nova-Png (Join-Path $r "PageSensores.png") 100 100 $null
Nova-Png (Join-Path $a "PageSensores.png") 120 100 $null
Caso "dimensao mudada alarma (bloqueio)" 1 "dimensao mudou" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# Pagina sumida e pagina nova: alarme estrutural.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
Nova-Png (Join-Path $r "PageSensores.png") 100 100 $null
Nova-Png (Join-Path $a "PageJogos.png") 100 100 $null
Caso "pagina sumida e pagina nova alarmam (bloqueio)" 1 "sumiu da captura atual" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# PNGs numa SUBPASTA da pasta informada (o layout do artefato com o
# relatorio junto): a busca recursiva por nome encontra e compara.
$r = Nova-Pasta "ref"; $a = Nova-Pasta "atual"
$subR = Join-Path $r "capturas"; $subA = Join-Path $a "capturas"
New-Item -ItemType Directory -Path $subR -Force | Out-Null
New-Item -ItemType Directory -Path $subA -Force | Out-Null
Nova-Png (Join-Path $subR "PageSensores.png") 100 100 $null
Nova-Png (Join-Path $subA "PageSensores.png") 100 100 $null
Caso "pngs em subpasta sao encontrados (bloqueio)" 0 "identica fora de mascara" $r $a "bloqueio"
Remove-Item $r -Recurse -Force; Remove-Item $a -Recurse -Force

# Pasta ausente: erro de uso, sai 1 ate no aviso.
$inexistente = Join-Path ([System.IO.Path]::GetTempPath()) ("re-cap-nada-" + [guid]::NewGuid().ToString("N"))
$a = Nova-Pasta "atual"
Nova-Png (Join-Path $a "PageSensores.png") 100 100 $null
Caso "referencia ausente e erro de uso (aviso)" 1 "Referencia ausente" $inexistente $a "aviso"
Remove-Item $a -Recurse -Force

if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de comparar-capturas passaram."
exit 0
