using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-AUTOUPDATE-PADRAO (D-S15-7): a decisão permanente F20/C-34 manda a
/// atualização automática DESLIGADA por padrão e dormente até a primeira
/// publicação manual. Estes testes fixam o padrão nos três pontos onde
/// ele nasce: configurações novas, importação de arquivo antigo sem o
/// campo e exportação das configurações padrão.
/// </summary>
public sealed class AutoUpdatePadraoTests
{
    [Fact]
    public void ConfiguracaoNova_AutoUpdateDesligadaPorPadrao()
    {
        Assert.False(new AppSettings().AutoUpdateEnabled);
    }

    [Fact]
    public void Exportacao_DeConfiguracaoNova_RegistraAutoUpdateDesligada()
    {
        string json = SettingsTransfer.Export(new AppSettings());
        Assert.Contains("\"atualizacaoAutomatica\": false", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Importacao_ArquivoSemOCampo_AutoUpdateDesligada()
    {
        string json = SettingsTransfer.Export(new AppSettings { AutoUpdateEnabled = true })
            .Replace("\"atualizacaoAutomatica\": true,", "", StringComparison.Ordinal);
        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out string error), error);
        Assert.False(parsed!.AutoUpdateEnabled);
    }

    [Fact]
    public void Importacao_ArquivoComOCampoLigado_RespeitaAEscolha()
    {
        string json = SettingsTransfer.Export(new AppSettings { AutoUpdateEnabled = true });
        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out string error), error);
        Assert.True(parsed!.AutoUpdateEnabled);
    }
}
