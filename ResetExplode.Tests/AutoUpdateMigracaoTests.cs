using System.Text.Json;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-MIGRACAO-AUTOUPDATE (E1-04): a PR #1322 mudou o padrão da
/// atualização automática em código (ligado → desligado, F20/C-34),
/// mas não migrou arquivos existentes — o valor herdado serializado
/// seguia ligado para sempre sem ter sido escolha. A migração única:
/// arquivo herdado (ligado, sem proveniência) desliga + avisa; com
/// proveniência de toque do usuário, intocado; e nunca roda 2 vezes.
/// </summary>
public sealed class AutoUpdateMigracaoTests
{
    private static AppSettings CarregaDeJson(string json) =>
        (JsonSerializer.Deserialize<AppSettings>(json)
            ?? throw new JsonException("vazio")).Sanitize();

    [Fact]
    public void ArquivoHerdado_LigadoSemProveniencia_MigraEAvisa()
    {
        // O settings.json real da era do padrão antigo: a chave veio
        // serializada ligada sem toque de ninguém.
        AppSettings s = CarregaDeJson("""{"AutoUpdateEnabled": true}""");
        Assert.True(s.ApplyAutoUpdateDefaultMigration());
        Assert.False(s.AutoUpdateEnabled);
        Assert.True(s.AutoUpdateDefaultMigrated);
        Assert.True(s.AutoUpdateMigrationNoticePending);
    }

    [Fact]
    public void ArquivoHerdado_LigadoComProveniencia_Intocado()
    {
        AppSettings s = CarregaDeJson(
            """{"AutoUpdateEnabled": true, "UserSetKeys": ["AutoUpdateEnabled"]}""");
        Assert.False(s.ApplyAutoUpdateDefaultMigration());
        Assert.True(s.AutoUpdateEnabled);
        // O carimbo marca mesmo assim: a migração foi considerada.
        Assert.True(s.AutoUpdateDefaultMigrated);
        Assert.False(s.AutoUpdateMigrationNoticePending);
    }

    [Fact]
    public void ArquivoJaDesligado_SoCarimbaSemAviso()
    {
        AppSettings s = CarregaDeJson("""{"AutoUpdateEnabled": false}""");
        Assert.False(s.ApplyAutoUpdateDefaultMigration());
        Assert.False(s.AutoUpdateEnabled);
        Assert.True(s.AutoUpdateDefaultMigrated);
        Assert.False(s.AutoUpdateMigrationNoticePending);
    }

    [Fact]
    public void Migracao_NuncaRodaDuasVezes()
    {
        AppSettings s = CarregaDeJson("""{"AutoUpdateEnabled": true}""");
        Assert.True(s.ApplyAutoUpdateDefaultMigration());
        // O usuário religa depois da migração: é escolha dele e a
        // migração carimbada não pode desligar de novo.
        s.AutoUpdateEnabled = true;
        s.AutoUpdateMigrationNoticePending = false;
        Assert.False(s.ApplyAutoUpdateDefaultMigration());
        Assert.True(s.AutoUpdateEnabled);
        Assert.False(s.AutoUpdateMigrationNoticePending);
    }

    [Fact]
    public void ConfiguracaoNova_NasceCarimbadaPeloUso()
    {
        // Instalação nova não tem herança: a primeira carga considera a
        // migração sem mudar nada nem avisar.
        var s = new AppSettings();
        Assert.False(s.ApplyAutoUpdateDefaultMigration());
        Assert.False(s.AutoUpdateEnabled);
        Assert.True(s.AutoUpdateDefaultMigrated);
        Assert.False(s.AutoUpdateMigrationNoticePending);
    }

    [Fact]
    public void ProvenienciaNula_SaneamentoRecriaEMigra()
    {
        AppSettings s = CarregaDeJson(
            """{"AutoUpdateEnabled": true, "UserSetKeys": null}""");
        Assert.NotNull(s.UserSetKeys);
        Assert.True(s.ApplyAutoUpdateDefaultMigration());
        Assert.False(s.AutoUpdateEnabled);
    }

    [Fact]
    public void Aviso_NomeiaPadraoMudadoEOQueFazer()
    {
        Assert.Contains("foi desligada", AppSettings.AutoUpdateMigrationNotice);
        Assert.Contains("herança da versão antiga", AppSettings.AutoUpdateMigrationNotice);
        Assert.Contains("religar", AppSettings.AutoUpdateMigrationNotice);
    }

    [Fact]
    public void Guarda_LoadAplicaAMigracaoNosDoisCaminhos()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "AppSettings.cs"));
        Assert.Equal(2, fonte.Split("ApplyAutoUpdateDefaultMigration();").Length - 1);
    }

    [Fact]
    public void Guarda_InterfaceExibeOAvisoUnico()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Update.cs"));
        Assert.Contains("AutoUpdateMigrationNoticePending", fonte);
        Assert.Contains("AutoUpdateMigrationNotice", fonte);
    }
}
