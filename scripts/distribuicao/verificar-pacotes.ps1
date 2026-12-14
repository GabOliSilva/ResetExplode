# Verificação dos pacotes antes de publicar: conteúdo exato dos zips,
# arquitetura PE (com assinaturas MZ/PE), versão gravada nos exes e
# estrutura do SBOM. Extraído do publicar.yml para ser testável com
# fixtures (testar-verificar-pacotes.ps1). Hashes ficam no hashes.ps1.
param(
  [Parameter(Mandatory = $true)][ValidatePattern('^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$')][string]$Versao,
  [Parameter(Mandatory = $true)][ValidatePattern('^[0-9a-f]{40}$')][string]$Sha,
  [string]$Raiz = ".",
  [int]$MinDrivers = 41,
  # Fixture com PE falso não tem FileVersion: só os testes usam isto.
  [switch]$PularVersaoExe
)

$ErrorActionPreference = "Stop"
function Falhar([string]$Titulo, [string]$Mensagem) {
  Write-Host "::error title=$Titulo::$Mensagem"
  exit 1
}
function Caminho([string]$Relativo) { Join-Path $Raiz $Relativo }

# Zips: conjunto exato de entradas na raiz do zip (pasta interna reprova;
# antes só o Name era conferido e "pasta/ResetExplode.exe" passava).
Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach ($zip in @("ResetExplode.zip", "ResetExplode-x86.zip")) {
  $arquivo = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path (Caminho $zip)))
  try {
    $nomes = @($arquivo.Entries | ForEach-Object { $_.FullName })
    $exeEsperado = if ($zip -like "*x86*") { "ResetExplode-x86.exe" } else { "ResetExplode.exe" }
    $esperadosZip = @($exeEsperado, "LEIA-ME.txt", "LICENSE.txt", "THIRD-PARTY-NOTICES.txt", "PRIVACY.md", "SECURITY.md")
    if ($nomes.Count -ne $esperadosZip.Count -or
        @($esperadosZip | Where-Object { $nomes -notcontains $_ }).Count -gt 0) {
      Falhar "Zip incompleto" "$zip contem $($nomes -join ', '); esperado $($esperadosZip -join ', ')"
    }
    # Conteúdo, não só nomes: cada entrada precisa ser byte a byte o
    # arquivo avulso correspondente, senão quem extrai o zip confere
    # contra o SHA256SUMS.txt e vê divergência.
    foreach ($entrada in $arquivo.Entries) {
      $origem = if ($entrada.FullName -eq "ResetExplode-x86.exe") {
        Caminho "dist32/ResetExplode-x86.exe"
      } else { Caminho ("dist/" + $entrada.FullName) }
      $hashArquivo = (Get-FileHash $origem -Algorithm SHA256).Hash
      $fluxo = $entrada.Open()
      try {
        $sha256Obj = [System.Security.Cryptography.SHA256]::Create()
        try { $hashEntrada = [System.BitConverter]::ToString($sha256Obj.ComputeHash($fluxo)).Replace("-", "") }
        finally { $sha256Obj.Dispose() }
      } finally { $fluxo.Dispose() }
      if ($hashEntrada -ne $hashArquivo) {
        Falhar "Zip divergente" "$zip/$($entrada.FullName) difere do arquivo avulso $origem"
      }
    }
  } finally { $arquivo.Dispose() }
}

# Arquitetura do executável (PE): x64 = 0x8664, x86 = 0x14c, com as
# assinaturas MZ e PE conferidas (antes qualquer arquivo com os bytes
# certos no offset passava).
foreach ($par in @(@("dist/ResetExplode.exe", 0x8664), @("dist32/ResetExplode-x86.exe", 0x14c))) {
  $bytes = [System.IO.File]::ReadAllBytes((Resolve-Path (Caminho $par[0])))
  if ($bytes.Length -lt 0x40 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) {
    Falhar "Executavel invalido" "$($par[0]) sem assinatura MZ"
  }
  $pe = [System.BitConverter]::ToInt32($bytes, 0x3c)
  if ($pe -lt 0 -or $pe + 6 -gt $bytes.Length -or
      $bytes[$pe] -ne 0x50 -or $bytes[$pe + 1] -ne 0x45 -or
      $bytes[$pe + 2] -ne 0 -or $bytes[$pe + 3] -ne 0) {
    Falhar "Executavel invalido" "$($par[0]) sem assinatura PE"
  }
  $maquina = [System.BitConverter]::ToUInt16($bytes, $pe + 4)
  if ($maquina -ne $par[1]) {
    Falhar "Arquitetura divergente" "$($par[0]) maquina 0x$($maquina.ToString('x')), esperado 0x$($par[1].ToString('x'))"
  }
}

# Versão gravada nos executáveis precisa bater com a do csproj, com
# fronteira de ponto (0.17.0 casa 0.17.0.0, não 0.17.01).
if (-not $PularVersaoExe) {
  foreach ($exe in @("dist/ResetExplode.exe", "dist32/ResetExplode-x86.exe")) {
    $fileVersion = (Get-Item (Caminho $exe)).VersionInfo.FileVersion
    if (-not $fileVersion -or
        ($fileVersion -ne $Versao -and -not $fileVersion.StartsWith($Versao + "."))) {
      Falhar "Versao do exe divergente" "$exe FileVersion '$fileVersion', esperado $Versao"
    }
  }
}

# SBOM precisa ser JSON SPDX legível, com pacotes descritos.
$sbom = Get-Content (Caminho "sbom.spdx.json") -Raw | ConvertFrom-Json
$idsSbom = @($sbom.packages | ForEach-Object { $_.SPDXID })
$idsUnicos = @($idsSbom | Select-Object -Unique)
$idsArquivos = @($sbom.files | ForEach-Object { $_.SPDXID })
$idsTodos = $idsSbom + $idsArquivos
$refsQuebradas = @($sbom.relationships | Where-Object {
  $idsTodos -notcontains $_.spdxElementId -or $idsTodos -notcontains $_.relatedSpdxElement })
$nomesSbom = @($sbom.packages | ForEach-Object { $_.name })
# Conjunto exato do runtime: NETCore + WindowsDesktop nos dois RIDs.
# Antes bastava um de cada familia (de qualquer RID) e um SBOM sem
# os packs x86 passava.
$runtimeEsperado = @(
  "runtimepack.Microsoft.NETCore.App.Runtime.win-x64",
  "runtimepack.Microsoft.NETCore.App.Runtime.win-x86",
  "runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64",
  "runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x86")
$runtimePresente = @($nomesSbom | Where-Object { $_ -like "runtimepack.*" } | Sort-Object)
$temRuntime = ($runtimePresente.Count -eq $runtimeEsperado.Count) -and
  @($runtimeEsperado | Where-Object { $runtimePresente -notcontains $_ }).Count -eq 0
$raizSbom = @($sbom.packages | Where-Object { $_.SPDXID -eq "SPDXRef-Package-RESET-EXPLODE" })
$raizOk = $raizSbom.Count -eq 1 -and $raizSbom[0].versionInfo -eq $Versao
$idsArquivosUnicos = @($idsArquivos | Select-Object -Unique)
$idsTodosUnicos = @($idsTodos | Select-Object -Unique)
$checksumsRuins = @()
foreach ($pacote in @($sbom.packages)) {
  if (-not $pacote.downloadLocation -or -not $pacote.versionInfo -or
      -not $pacote.licenseConcluded -or -not $pacote.supplier) { $checksumsRuins += $pacote.name; continue }
  if ($pacote.downloadLocation -like "https://api.nuget.org/*") {
    $purl = @($pacote.externalRefs | Where-Object { $_.referenceType -eq "purl" })
    $sha512 = @($pacote.checksums | Where-Object {
      $_.algorithm -eq "SHA512" -and $_.checksumValue -match "^[0-9a-f]{128}$" })
    if ($purl.Count -ne 1 -or $sha512.Count -ne 1) { $checksumsRuins += $pacote.name }
  }
}
foreach ($arquivoSbom in @($sbom.files)) {
  $sha256 = @($arquivoSbom.checksums | Where-Object {
    $_.algorithm -eq "SHA256" -and $_.checksumValue -match "^[0-9a-f]{64}$" })
  if (-not $arquivoSbom.fileName -or $sha256.Count -ne 1 -or
      -not $arquivoSbom.licenseConcluded) { $checksumsRuins += $arquivoSbom.SPDXID }
}
if ($idsArquivos.Count -ne $MinDrivers -or -not $temRuntime -or -not $raizOk -or
    $sbom.spdxVersion -ne "SPDX-2.3" -or @($sbom.packages).Count -le 1 -or
    $idsUnicos.Count -ne $idsSbom.Count -or
    $idsArquivosUnicos.Count -ne $idsArquivos.Count -or
    $idsTodosUnicos.Count -ne $idsTodos.Count -or
    $checksumsRuins.Count -gt 0 -or
    $sbom.documentNamespace -cne "https://github.com/GabOliSilva/ResetExplode/sbom/$Sha" -or
    $sbom.name -cne "RESET-EXPLODE-$Versao" -or
    @($sbom.hasDescribes) -notcontains "SPDXRef-Package-RESET-EXPLODE" -or
    $refsQuebradas.Count -gt 0) {
  Falhar "SBOM invalido" "sbom.spdx.json sem drivers embutidos, sem runtime, sem SPDX-2.3, com SPDXID duplicado, checksum/campo invalido ($($checksumsRuins -join ', ')), namespace divergente, sem pacote-raiz ou com relacao quebrada"
}
# Notas da release: são atestadas e viram o corpo da release, mas nunca
# eram lidas aqui — notas vazias, de outra versão/commit ou sem a seção
# da versão passavam. Cabeçalho exato do montar-pacotes.ps1.
$notasCaminho = Caminho "NOTAS-RELEASE.md"
if (-not (Test-Path $notasCaminho) -or (Get-Item $notasCaminho).Length -eq 0) {
  Falhar "Notas ausentes ou vazias" "NOTAS-RELEASE.md nao encontrado ou vazio"
}
$notas = Get-Content $notasCaminho -Raw
$linhasNotas = $notas -split "`n"
$curta = ($Versao -split '\.')[0..1] -join '.'
if ($linhasNotas[0].Trim() -notmatch "^Versao $([regex]::Escape($Versao)) - commit [0-9a-f]{40}$") {
  Falhar "Notas divergentes" "cabecalho das notas nao e da versao $Versao com commit"
}
if ($linhasNotas[0].Trim() -ne "Versao $Versao - commit $Sha") {
  Falhar "Notas divergentes" "commit das notas difere do commit conferido"
}
$tituloSecao = "## Novidades da v$curta"
$indiceSecao = -1
for ($i = 0; $i -lt $linhasNotas.Count; $i++) {
  if ($linhasNotas[$i].Trim() -eq $tituloSecao) { $indiceSecao = $i; break }
}
$corpoSecao = if ($indiceSecao -ge 0) {
  ($linhasNotas[($indiceSecao + 1)..($linhasNotas.Count - 1)] -join "`n").Trim()
} else { "" }
if ($indiceSecao -lt 0 -or $corpoSecao.Length -eq 0) {
  Falhar "Notas divergentes" "secao '$tituloSecao' ausente ou vazia nas notas"
}
# Documentos avulsos ao lado dos zips também não podem estar vazios.
foreach ($doc in @("dist/LEIA-ME.txt", "dist/LICENSE.txt",
    "dist/THIRD-PARTY-NOTICES.txt", "dist/PRIVACY.md", "dist/SECURITY.md")) {
  if (-not (Test-Path (Caminho $doc)) -or (Get-Item (Caminho $doc)).Length -eq 0) {
    Falhar "Documento ausente ou vazio" "$doc nao encontrado ou vazio"
  }
}
Write-Host "Pacotes, arquiteturas, versoes, SBOM e notas conferidos."
exit 0
