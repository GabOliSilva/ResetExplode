# Comparacao de capturas visuais contra a referencia aprovada
# (MF-CAPTURA-PORTAO-AVISO, E3-03 secao 4): pixel a pixel, por pagina, com
# mascara nomeada e tolerancia. A referencia e o artefato "capturas" de
# uma execucao do Visual QA sobre uma main aprovada no rodizio,
# identificada pelo run id (o workflow baixa e passa as duas pastas).
#
# Mascara nomeada (unica hoje): PageDash.png, caixa x 661..713,
# y 538..572 (inclusivo) - o ruido medido pelo experimento do E3-03:
# 106 pixels (0,010% da pagina) confinados a essa caixa de 53x35 px,
# compativel com o texto dinamico do timer de 1 s que o proprio codigo
# declara. Diferenca DENTRO da mascara e relatada, nunca alarme.
# Mascara nova exige justificativa na PR que a pede.
#
# Tolerancia: diferencas fora da mascara ate 0,02% dos pixels da
# pagina sao relatadas sem alarme; acima disso, ou qualquer diferenca
# estrutural (dimensao mudou, pagina sumiu ou apareceu), e ALARME.
#
# Modo aviso (fase atual): alarme vira ::warning e o script sai 0 -
# relata sem reprovar. Modo bloqueio: alarme sai 1. Erro de uso
# (pasta ausente, PNG ilegivel) sai 1 nos dois modos: ferramenta
# quebrada nao e alarme visual, e falha de verdade.
# Testavel com fixtures (testar-comparar-capturas.ps1).
param(
  [Parameter(Mandatory = $true)][string]$Referencia,
  [Parameter(Mandatory = $true)][string]$Atual,
  [string]$Relatorio = "",
  [ValidateSet("aviso", "bloqueio")][string]$Modo = "aviso",
  [double]$ToleranciaPercentual = 0.02
)

$ErrorActionPreference = "Stop"
function Falhar([string]$Titulo, [string]$Mensagem) {
  Write-Host "::error title=$Titulo::$Mensagem"
  exit 1
}
if (-not (Test-Path $Referencia)) { Falhar "Referencia ausente" "pasta da referencia nao encontrada: $Referencia" }
if (-not (Test-Path $Atual)) { Falhar "Captura atual ausente" "pasta da captura atual nao encontrada: $Atual" }
if ($ToleranciaPercentual -lt 0) { Falhar "Tolerancia invalida" "ToleranciaPercentual nao pode ser negativa: $ToleranciaPercentual" }

# Mascara por pagina: nome do arquivo -> caixa inclusiva nomeada.
$mascaras = @{
  "PageDash.png" = @{ Nome = "DashTimer1s"; XMin = 661; XMax = 713; YMin = 538; YMax = 572 }
}

Add-Type -AssemblyName System.Drawing
function LerPixels([string]$Caminho) {
  $bmp = [System.Drawing.Bitmap]::new($Caminho)
  try {
    $largura = $bmp.Width; $altura = $bmp.Height
    $dados = $bmp.LockBits([System.Drawing.Rectangle]::new(0, 0, $largura, $altura),
      [System.Drawing.Imaging.ImageLockMode]::ReadOnly,
      [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
      $bytes = [byte[]]::new($dados.Stride * $altura)
      [System.Runtime.InteropServices.Marshal]::Copy($dados.Scan0, $bytes, 0, $bytes.Length)
      $hash = [System.Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($bytes))
      return @{ Largura = $largura; Altura = $altura; Stride = $dados.Stride; Bytes = $bytes; Hash = $hash }
    } finally { $bmp.UnlockBits($dados) }
  } finally { $bmp.Dispose() }
}

$linhas = [System.Collections.Generic.List[string]]::new()
$alarmes = 0
function Registrar([string]$Linha, [bool]$Alarme) {
  $linhas.Add($Linha)
  if ($Alarme) {
    $script:alarmes++
    Write-Host "::warning title=Alarme visual::$Linha"
  } else {
    Write-Host $Linha
  }
}

# Busca RECURSIVA por nome: o artefato do Visual QA pode trazer os
# PNGs na raiz ou numa subpasta (o upload-artifact preserva a
# estrutura a partir do ancestral comum dos caminhos, que muda
# quando o relatorio entra no artefato) - a primeira execucao real
# do portao (run 51358386588) falhou com "nenhum PNG" por isso.
# Nome repetido em subpastas diferentes e ambiguo: erro de uso.
function ColetarPngs([string]$Pasta, [string]$Rotulo) {
  $mapa = @{}
  foreach ($arq in Get-ChildItem $Pasta -Recurse -Filter *.png) {
    if ($mapa.ContainsKey($arq.Name)) {
      Falhar "PNG duplicado" "$Rotulo tem $($arq.Name) em mais de uma subpasta de $Pasta - comparacao por nome seria ambigua"
    }
    $mapa[$arq.Name] = $arq.FullName
  }
  return $mapa
}
$refMapa = ColetarPngs $Referencia "a referencia"
$atualMapa = ColetarPngs $Atual "a captura atual"
$refPngs = @($refMapa.Keys | Sort-Object)
$atualPngs = @($atualMapa.Keys | Sort-Object)
if ($refPngs.Count -eq 0) { Falhar "Referencia vazia" "nenhum PNG em $Referencia" }
if ($atualPngs.Count -eq 0) { Falhar "Captura atual vazia" "nenhum PNG em $Atual" }

foreach ($nome in $refPngs) {
  if ($atualPngs -notcontains $nome) {
    Registrar "$nome`: pagina existe na referencia e sumiu da captura atual (ALARME estrutural)." $true
  }
}
foreach ($nome in $atualPngs) {
  if ($refPngs -notcontains $nome) {
    Registrar "$nome`: pagina nova, sem referencia aprovada (ALARME estrutural)." $true
  }
}

foreach ($nome in $refPngs) {
  if ($atualPngs -notcontains $nome) { continue }
  $a = LerPixels $refMapa[$nome]
  $b = LerPixels $atualMapa[$nome]
  if ($a.Largura -ne $b.Largura -or $a.Altura -ne $b.Altura) {
    Registrar "$nome`: dimensao mudou de $($a.Largura)x$($a.Altura) para $($b.Largura)x$($b.Altura) (ALARME estrutural)." $true
    continue
  }
  $mascara = $mascaras[$nome]
  $fora = 0; $dentro = 0; $truncado = $false
  if ($a.Hash -eq $b.Hash) {
    # Caminho rapido: bytes dos pixels identicos, contagem zero exata.
  } elseif ($a.Stride -ne $b.Stride) {
    Registrar "$nome`: stride de pixels divergente ($($a.Stride) x $($b.Stride)) com a mesma dimensao (ALARME estrutural)." $true
    continue
  } else {
    # Contagem pixel a pixel com teto: passado o teto, o numero exato
    # nao muda o veredito (ja e muito acima da tolerancia) e a
    # contagem para de custar tempo de runner.
    $tetoContagem = 200000
    for ($y = 0; $y -lt $a.Altura -and -not $truncado; $y++) {
      $linhaBase = $y * $a.Stride
      for ($x = 0; $x -lt $a.Largura; $x++) {
        $i = $linhaBase + $x * 4
        if ($a.Bytes[$i] -ne $b.Bytes[$i] -or $a.Bytes[$i + 1] -ne $b.Bytes[$i + 1] -or
            $a.Bytes[$i + 2] -ne $b.Bytes[$i + 2] -or $a.Bytes[$i + 3] -ne $b.Bytes[$i + 3]) {
          if ($mascara -and $x -ge $mascara.XMin -and $x -le $mascara.XMax -and
              $y -ge $mascara.YMin -and $y -le $mascara.YMax) { $dentro++ } else { $fora++ }
          if (($fora + $dentro) -ge $tetoContagem) { $truncado = $true; break }
        }
      }
    }
  }
  $trechoTruncado = if ($truncado) { " (contagem interrompida no teto de 200000 pixels diferentes)" } else { "" }
  $total = $a.Largura * $a.Altura
  $pct = [math]::Round($fora * 100.0 / $total, 4)
  $trechoMascara = if ($mascara) { ", $dentro dentro da mascara $($mascara.Nome)" } else { "" }
  if ($fora -eq 0) {
    Registrar "$nome`: identica fora de mascara ($fora de $total pixels$trechoMascara$trechoTruncado)." $false
  } elseif ($pct -le $ToleranciaPercentual) {
    Registrar "$nome`: $fora pixels fora de mascara ($pct%, tolerancia $ToleranciaPercentual%$trechoMascara)$trechoTruncado - dentro da tolerancia." $false
  } else {
    Registrar "$nome`: $fora pixels fora de mascara ($pct%, tolerancia $ToleranciaPercentual%$trechoMascara)$trechoTruncado - ALARME." $true
  }
}

$resumo = "Comparacao de capturas: $($refPngs.Count) paginas na referencia, $alarmes alarme(s), modo $Modo."
$linhas.Add($resumo)
Write-Host $resumo
if ($Relatorio) {
  $linhas | Out-File $Relatorio -Encoding utf8
  Write-Host "Relatorio gravado em $Relatorio."
}
if ($alarmes -gt 0 -and $Modo -eq "bloqueio") { exit 1 }
exit 0
