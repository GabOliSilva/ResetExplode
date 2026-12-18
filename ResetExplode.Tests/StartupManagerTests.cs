using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Inicialização do Windows: extração do executável da linha de comando e
/// regra binária do StartupApproved (a mesma do Gerenciador de Tarefas).
/// Não lê nem grava o registro.
/// </summary>
public sealed class StartupManagerTests
{
    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" -min", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\Apps\\app.exe /silent", "C:\\Apps\\app.exe")]
    [InlineData("C:\\Apps\\APP.EXE", "C:\\Apps\\APP.EXE")]
    [InlineData("  \"C:\\Apps\\app.exe\"  ", "C:\\Apps\\app.exe")]
    public void ExeFromCommand_ExtraiCaminho(string cmd, string expected) =>
        Assert.Equal(expected, StartupManager.ExeFromCommand(cmd));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"\"")]
    [InlineData("programa-que-nao-existe-xyz.exe -x")]
    public void ExeFromCommand_SemCaminhoConhecidoRetornaNulo(string? cmd) =>
        Assert.Null(StartupManager.ExeFromCommand(cmd));

    [Fact]
    public void ExeFromCommand_ExpandeVariavelDeAmbiente()
    {
        var exe = StartupManager.ExeFromCommand("%SystemRoot%\\System32\\notepad.exe");
        Assert.NotNull(exe);
        Assert.EndsWith("notepad.exe", exe, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain('%', exe);
    }

    [Fact]
    public void ExeFromCommand_NomeDoSystem32Resolve()
    {
        var exe = StartupManager.ExeFromCommand("rundll32.exe shell32.dll,Control_RunDLL");
        Assert.NotNull(exe);
        Assert.EndsWith("rundll32.exe", exe, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[0], true)]
    [InlineData(new byte[] { 2 }, true)]
    [InlineData(new byte[] { 6 }, true)]
    [InlineData(new byte[] { 3 }, false)]
    [InlineData(new byte[] { 7 }, false)]
    public void ApprovedState_SegueRegraDoGerenciadorDeTarefas(byte[]? data, bool expected) =>
        Assert.Equal(expected, StartupManager.ApprovedState(data));

    [Fact]
    public void ApprovedData_AtivadoEDesativado()
    {
        var when = new DateTime(2026, 12, 13, 5, 0, 0, DateTimeKind.Utc);
        var on = StartupManager.ApprovedData(true, when);
        Assert.Equal(12, on.Length);
        Assert.Equal(2, on[0]);
        Assert.True(StartupManager.ApprovedState(on));

        var off = StartupManager.ApprovedData(false, when);
        Assert.Equal(12, off.Length);
        Assert.Equal(3, off[0]);
        Assert.False(StartupManager.ApprovedState(off));
        Assert.Equal(when.ToFileTimeUtc(), BitConverter.ToInt64(off, 4));
    }

    [Theory]
    [InlineData(true, false, "ATIVADO")]
    [InlineData(false, false, "DESATIVADO")]
    [InlineData(true, true, "ARQUIVO NÃO EXISTE")]
    [InlineData(false, true, "ARQUIVO NÃO EXISTE")]
    public void StartupEntry_StatePriorizaArquivoAusente(bool enabled, bool missing, string expected)
    {
        var entry = new StartupEntry { Enabled = enabled, FileMissing = missing };
        Assert.Equal(expected, entry.State);
    }

    [Theory]
    [InlineData(true, false, "NÃO LIDO")]
    [InlineData(false, false, "NÃO LIDO")]
    [InlineData(true, true, "NÃO LIDO")]
    public void StartupEntry_EstadoNaoLidoNuncaViraAtivado(
        bool enabled, bool missing, string expected)
    {
        // C-13: falha ao ler o StartupApproved não pode exibir ATIVADO.
        var entry = new StartupEntry
        {
            Enabled = enabled, FileMissing = missing, ApprovalUnreadable = true,
        };
        Assert.Equal(expected, entry.State);
    }

    [Fact]
    public void StartupEntry_IlegivelTemPrioridadeSobreNaoLido()
    {
        var entry = new StartupEntry
        {
            Enabled = true, Unreadable = true, ApprovalUnreadable = true,
        };
        Assert.Equal("ILEGÍVEL", entry.State);
    }

    [Fact]
    public void TakeCapped_TetoBordasESemEnumerarAlem()
    {
        Assert.Equal(new[] { "a", "b" },
            StartupManager.TakeCapped(new[] { "a", "b" }, 2, out bool exato));
        Assert.False(exato);
        Assert.Equal(new[] { "a", "b" },
            StartupManager.TakeCapped(new[] { "a", "b", "c" }, 2, out bool acima));
        Assert.True(acima);
        Assert.Empty(StartupManager.TakeCapped(new[] { "a" }, 0, out bool zero));
        Assert.True(zero);
        Assert.Empty(StartupManager.TakeCapped(new[] { "a" }, -1, out bool negativo));
        Assert.True(negativo);
        Assert.Empty(StartupManager.TakeCapped(
            Array.Empty<string>(), 5, out bool vazio));
        Assert.False(vazio);

        static IEnumerable<string> ExplodeAlem()
        {
            yield return "a";
            yield return "b";
            yield return "c"; // excedente: detectado sem enumerar além
            throw new InvalidOperationException("enumerou além do teto");
        }
        Assert.Equal(new[] { "a", "b" },
            StartupManager.TakeCapped(ExplodeAlem(), 2, out bool truncado));
        Assert.True(truncado);
    }

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void FolderRestoreBlockReason_Bloqueios(
        bool backupExists, bool originalExists, bool blocked) =>
        Assert.Equal(blocked,
            StartupManager.FolderRestoreBlockReason(backupExists, originalExists) != null);

    [Fact]
    public void FolderRestoreBlockReason_DestinoOcupadoExplicaQueBackupFica()
    {
        // Atalho recriado pelo programa não pode ser apagado em
        // silêncio pela restauração (C-14).
        string? reason = StartupManager.FolderRestoreBlockReason(
            backupExists: true, originalExists: true);
        Assert.Contains("Já existe um atalho", reason);
        Assert.Contains("backup continua guardado", reason);
    }

    [Fact]
    public void CommandText_SoTextoVale()
    {
        Assert.Equal("C:\\app.exe", StartupManager.CommandText("C:\\app.exe"));
        Assert.Null(StartupManager.CommandText(new[] { "a", "b" }));
        Assert.Null(StartupManager.CommandText(new byte[] { 1, 2 }));
        Assert.Null(StartupManager.CommandText(42));
        Assert.Null(StartupManager.CommandText(null));
    }
}
