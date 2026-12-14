namespace ResetExplode;

/// <summary>
/// Resultado do powercfg conferido: código de saída diferente de zero ou
/// timeout nunca é sucesso. Sem isso, ativar/restaurar plano falhava em
/// silêncio e o programa declarava o ajuste desfeito/restaurado — e a
/// restauração ainda apagava o backup com o plano original.
/// </summary>
internal static class PowerCfgRules
{
    internal static string OutputOrThrow(ExternalProcessResult result, string acao)
    {
        if (result.TimedOut)
            throw new InvalidOperationException(
                $"O powercfg não respondeu ao {acao}; nada foi confirmado.");
        if (result.ExitCode != 0)
            throw new InvalidOperationException(
                $"O powercfg falhou ao {acao} (código {result.ExitCode}); nada foi confirmado.");
        return result.Output;
    }
}
