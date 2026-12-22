using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PERFIL-PENDENTE (C9 da revisão do Codex, conferida pelo Muse
/// em 2026-12-22): FlushProfileSave limpava _profileSavePending
/// ANTES de _settings.Save(); se a gravação falhasse (ex.: arquivo
/// travado), a flag ficava limpa, só restava o WarnOnce e o
/// fechamento — que só tenta de novo se a flag estiver ligada —
/// perdia as alterações do perfil sem nova tentativa. Estas guardas
/// fixam: a flag só limpa depois de Save() com sucesso e a falha
/// rearma a pendência para a tentativa do fechamento.
/// Sem costura comportamental viável: o método vive na janela WPF.
/// </summary>
public sealed class ProfileSavePendingGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    [Fact]
    public void FlushProfileSave_SoLimpaAPendenciaDepoisDoSave()
    {
        string corpo = Corpo(Ler("MainWindow.Launcher.cs"),
            "internal void FlushProfileSave()");
        int salva = corpo.IndexOf("_settings.Save();", StringComparison.Ordinal);
        int limpa = corpo.IndexOf("_profileSavePending = false;",
            StringComparison.Ordinal);
        Assert.True(salva >= 0, "FlushProfileSave precisa chamar _settings.Save()");
        Assert.True(limpa > salva,
            "a pendência só pode ser limpa depois de Save() concluir com sucesso");
    }

    [Fact]
    public void FlushProfileSave_FalhaNoSave_RearmaAPendencia()
    {
        string corpo = Corpo(Ler("MainWindow.Launcher.cs"),
            "internal void FlushProfileSave()");
        int captura = corpo.IndexOf("catch", StringComparison.Ordinal);
        Assert.True(captura >= 0, "a falha de Save() precisa ser tratada");
        string trechoCatch = corpo[captura..];
        Assert.Contains("_profileSavePending = true;", trechoCatch);
        Assert.Contains("WarnOnce", trechoCatch);
    }

    [Fact]
    public void Fechamento_TentaDeNovoQuandoHaPendencia()
    {
        string janela = Ler("MainWindow.xaml.cs");
        Assert.Contains("if (_profileSavePending) FlushProfileSave();", janela);
    }
}
