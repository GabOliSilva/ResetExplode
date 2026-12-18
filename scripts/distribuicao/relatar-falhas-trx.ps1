# Anota no log do Actions cada teste que falhou (nome + mensagem do
# TRX), para a falha ser legível sem baixar artefato. Compartilhado
# entre ci.yml e publicar.yml. Sem TRX ou sem falha, não anota nada.
# Percorre todos os TRX da pasta: mais de um arquivo não esconde as
# falhas dos demais. TRX ilegível é ignorado em silêncio: este script
# roda no meio do step de testes e nunca pode quebrar nem mascarar
# o resultado dele.
# Nao chama exit: roda no meio do step de testes, que decide o codigo.
param([string]$PastaResultados = "TestResults")

$arquivos = Get-ChildItem $PastaResultados -Filter *.trx -Recurse -ErrorAction SilentlyContinue
foreach ($trx in $arquivos) {
  try {
    [xml]$x = Get-Content $trx.FullName -ErrorAction Stop
    $ns = @{ t = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010' }
    Select-Xml -Xml $x -Namespace $ns -XPath "//t:UnitTestResult[@outcome='Failed']" | ForEach-Object {
      $n = $_.Node
      $msg = ($n.Output.ErrorInfo.Message -replace '\s+', ' ')
      Write-Host "::error title=Teste falhou::$($n.testName) - $msg"
    }
  } catch {
    # TRX parcial ou corrompido: sem anotação e sem erro.
  }
}
