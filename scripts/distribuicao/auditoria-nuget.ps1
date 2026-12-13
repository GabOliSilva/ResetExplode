# Auditoria de pacotes NuGet vulneráveis, fail-closed: erro do dotnet,
# saída não reconhecida ou pacote vulnerável reprovam. Compartilhado
# entre ci.yml e publicar.yml (publicação por tag não passa pelo CI).
# Testável com fixtures (testar-auditoria-nuget.ps1) via dotnet falso.
param(
  [string[]]$Projetos = @("ResetExplode.csproj", "ResetExplode.Tests/ResetExplode.Tests.csproj"),
  [string]$ExecutavelDotnet = "dotnet"
)

$ErrorActionPreference = "Continue"
foreach ($proj in $Projetos) {
  $out = & $ExecutavelDotnet list $proj package --vulnerable --include-transitive 2>&1 | Out-String
  $codigo = $LASTEXITCODE
  Write-Host $out
  if ($codigo -ne 0) {
    Write-Host "::error title=Auditoria falhou::$proj - dotnet list saiu com codigo $codigo; auditoria nao pode passar em silencio"
    exit 1
  }
  if ($out -notmatch 'no vulnerable packages' -and $out -notmatch 'has the following vulnerable packages') {
    Write-Host "::error title=Auditoria inconclusiva::$proj - saida da auditoria nao reconhecida"
    exit 1
  }
  if ($out -match 'has the following vulnerable packages') {
    Write-Host "::error title=Pacote vulnerável::$proj tem pacote NuGet vulnerável conhecido"
    exit 1
  }
}
Write-Host "Auditoria NuGet limpa nos projetos: $($Projetos -join ', ')"
exit 0
