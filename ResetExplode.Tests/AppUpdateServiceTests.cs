using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Atualização automática (GAB-7), download e troca: o executável
/// baixado só é aceito se for PE da arquitetura certa declarando a
/// FileVersion da release, e o hash de arquivo é o SHA-256 padrão.
/// A troca em si (renames, ajudante, marcador) é validada no PC após a
/// primeira publicação; aqui ficam as guardas determinísticas.
/// </summary>
public sealed class AppUpdateServiceTests : IDisposable
{
    private readonly string _dir = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(),
            "resetexplode-update-tests-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); }
        catch (IOException) { /* resíduo de teste no %TEMP% */ }
    }

    [Fact]
    public void Sha256DeArquivo_ConfereComVetorConhecido()
    {
        string path = Path.Combine(_dir, "abc.bin");
        File.WriteAllBytes(path, "abc"u8.ToArray());
        Assert.Equal(
            "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad",
            AppUpdateService.Sha256OfFile(path));
    }

    [Fact]
    public void ExecutavelBaixado_LixoEPequenoSaoRecusados()
    {
        string garbage = Path.Combine(_dir, "lixo.exe");
        File.WriteAllBytes(garbage, new byte[2 * 1024 * 1024]);
        Assert.Throws<InvalidOperationException>(() =>
            AppUpdateService.VerifyExecutable(garbage, new Version(0, 18, 0), true));

        string small = Path.Combine(_dir, "pequeno.exe");
        File.WriteAllBytes(small, "MZ"u8.ToArray());
        Assert.Throws<InvalidOperationException>(() =>
            AppUpdateService.VerifyExecutable(small, new Version(0, 18, 0), true));
    }

    [Fact]
    public void ExecutavelBaixado_PeDeOutraArquiteturaEhRecusado()
    {
        // MZ + cabeçalho PE mínimo declarando x86, conferido como x64.
        var bytes = new byte[2 * 1024 * 1024];
        bytes[0] = (byte)'M';
        bytes[1] = (byte)'Z';
        BitConverter.GetBytes(0x80).CopyTo(bytes, 0x3C);
        bytes[0x80] = (byte)'P';
        bytes[0x81] = (byte)'E';
        BitConverter.GetBytes((ushort)0x014C).CopyTo(bytes, 0x84);
        string path = Path.Combine(_dir, "x86.exe");
        File.WriteAllBytes(path, bytes);
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() =>
            AppUpdateService.VerifyExecutable(path, new Version(0, 18, 0), true));
        Assert.Contains("arquitetura", ex.Message);
    }

    [Fact]
    public void VersaoAtual_EhTresComponentes()
    {
        Version current = AppUpdateService.CurrentVersion;
        Assert.True(current.Major >= 0 && current.Minor >= 0 && current.Build >= 0);
        Assert.Equal(-1, current.Revision);
    }

    [Fact]
    public void Journal_IlegivelOuAusenteNaoTrava()
    {
        // Sem journal gravado nesta máquina de teste (ou com um antigo),
        // a leitura nunca lança: reconciliação é fail-open para abrir.
        _ = AppUpdateSwap.ReadJournal();
        AppUpdateSwap.ReconcileOnStartup(justUpdated: false);
    }
}
