# Anota no log do Actions cada teste que falhou (nome + mensagem do
# TRX), para a falha ser legível sem baixar artefato. Compartilhado
# entre ci.yml e publicar.yml. Sem TRX ou sem falha, não anota nada.
# Nao chama exit: roda no meio do step de testes, que decide o codigo.
param([string]$PastaResultados = "TestResults")

$trx = Get-ChildItem $PastaResultados -Filter *.trx -Recurse -ErrorAction SilentlyContinue |
  Select-Object -First 1
if ($trx) {
  [xml]$x = Get-Content $trx.FullName
  $ns = @{ t = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010' }
  Select-Xml -Xml $x -Namespace $ns -XPath "//t:UnitTestResult[@outcome='Failed']" | ForEach-Object {
    $n = $_.Node
    $msg = ($n.Output.ErrorInfo.Message -replace '\s+', ' ')
    Write-Host "::error title=Teste falhou::$($n.testName) - $msg"
  }
}
