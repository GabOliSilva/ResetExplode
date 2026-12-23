using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-DESINSTALACAO-DOC (E3-04/L1 da Etapa 3): o LEIA-ME so dizia
/// "apague a pasta de dados" e nao listava o que FICA depois da
/// remocao nem o aviso mais importante da saida. Esta guarda trava
/// os itens da especificacao do E3-04 §2.4 no texto que o usuario
/// recebe no pacote:
/// 1) a secao de remocao existe e abre com o aviso do desfazer
///    (ajuste aplicado NAO e desfeito pela remocao; desfazer e
///    dentro do programa, antes de apagar);
/// 2) o que fica esta nomeado: a extracao em %TEMP%\.net, os
///    drivers seriais do Maker (ficam, corretamente) e as
///    exportacoes em Documentos\ResetExplode-Drivers;
/// 3) o que nunca fica esta afirmado: nenhum servico, driver
///    proprio, chave de inicializacao ou tarefa do programa.
/// </summary>
public sealed class DesinstalacaoDocTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string LeiaMe() =>
        File.ReadAllText(Path.Combine(Raiz, "LEIA-ME.txt"));

    [Fact]
    public void LeiaMe_RemocaoComecaPeloAvisoDoDesfazer()
    {
        string texto = LeiaMe();
        int secao = texto.IndexOf("COMO REMOVER", StringComparison.Ordinal);
        Assert.True(secao >= 0, "secao COMO REMOVER ausente do LEIA-ME");
        int desfazer = texto.IndexOf(
            "desfaça tudo por lá ANTES", StringComparison.Ordinal);
        int apagar = texto.IndexOf(
            "apague a pasta onde está o ResetExplode.exe",
            StringComparison.Ordinal);
        Assert.True(desfazer > secao && apagar > desfazer,
            "o aviso do desfazer precisa vir antes das instrucoes de apagar");
        Assert.Contains("NÃO é desfeito pela remoção", texto);
    }

    [Fact]
    public void LeiaMe_RemocaoNomeiaOQueFicaEOQueNuncaFica()
    {
        string texto = LeiaMe();
        Assert.Contains("%TEMP%\\.net\\ResetExplode", texto);
        Assert.Contains("Documentos\\ResetExplode-Drivers", texto);
        Assert.Contains("drivers dos seus dispositivos", texto);
        Assert.Contains("winget uninstall namazso.PawnIO", texto);
        Assert.Contains("não cria serviço, driver próprio", texto);
    }
}
