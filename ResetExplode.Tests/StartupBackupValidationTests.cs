using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Restauração de inicialização fail-closed: só o formato que o próprio
/// Remove produz é restaurável. settings.json plantado não vira
/// persistência em HKLM nem sobrescrita de arquivo arbitrário.
/// </summary>
public sealed class StartupBackupValidationTests
{
    private const string Backup = @"C:\Users\Ana\AppData\Roaming\ResetExplode\Startup";
    private const string UserStartup =
        @"C:\Users\Ana\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup";
    private const string CommonStartup =
        @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Startup";

    private static bool Ok(StartupBackup b) =>
        StartupManager.IsRestorable(b, Backup, UserStartup, CommonStartup);

    [Fact]
    public void Registro_ValidoPassaEPlantadoNao()
    {
        Assert.True(Ok(new StartupBackup
        {
            Kind = "Run", Name = "App", Command = @"C:\Apps\app.exe -min",
        }));
        Assert.True(Ok(new StartupBackup
        {
            Kind = "Run32", Machine = true, Name = "App",
            Command = @"C:\Apps\app.exe",
        }));
        // Run32 sem máquina não é formato que o Remove produz.
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Run32", Name = "App", Command = @"C:\Apps\app.exe",
        }));
        // Tipo fora da lista fechada, comando vazio/gigante, campos cruzados.
        Assert.False(Ok(new StartupBackup
        {
            Kind = "RunOnce", Machine = true, Name = "App",
            Command = @"C:\Apps\app.exe",
        }));
        Assert.False(Ok(new StartupBackup { Kind = "Run", Name = "App" }));
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Run", Name = "App", Command = new string('a', 4097),
        }));
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Run", Name = "App", Command = @"C:\Apps\app.exe",
            Original = @"C:\Windows\System32\algo.exe",
        }));
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Run", Name = "", Command = @"C:\Apps\app.exe",
        }));
    }

    [Fact]
    public void Pasta_SoCopiaCarimbadaParaPastaInicializar()
    {
        Assert.True(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "App",
            Backup = Backup + @"\20261214-081500-App.lnk",
            Original = UserStartup + @"\App.lnk",
        }));
        Assert.True(Ok(new StartupBackup
        {
            Kind = "Folder", Machine = true, Name = "App",
            Backup = Backup + @"\20261214-081500-App.lnk",
            Original = CommonStartup + @"\App.lnk",
        }));
        // Original fora da pasta Inicializar: sobrescrita arbitrária.
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "App",
            Backup = Backup + @"\20261214-081500-App.lnk",
            Original = @"C:\Windows\System32\App.lnk",
        }));
        // Cópia fora da pasta de backup, subpasta, sem carimbo, nome trocado.
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "App",
            Backup = @"C:\Temp\20261214-081500-App.lnk",
            Original = UserStartup + @"\App.lnk",
        }));
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "App",
            Backup = Backup + @"\sub\20261214-081500-App.lnk",
            Original = UserStartup + @"\App.lnk",
        }));
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "App",
            Backup = Backup + @"\App.lnk",
            Original = UserStartup + @"\App.lnk",
        }));
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "App",
            Backup = Backup + @"\20261214-081500-Outro.lnk",
            Original = UserStartup + @"\App.lnk",
        }));
        // Travessia com .. não escapa da pasta de backup.
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "App",
            Backup = Backup + @"\..\20261214-081500-App.lnk",
            Original = UserStartup + @"\App.lnk",
        }));
        // Máquina com original na pasta do usuário (e vice-versa) não passa.
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Machine = true, Name = "App",
            Backup = Backup + @"\20261214-081500-App.lnk",
            Original = UserStartup + @"\App.lnk",
        }));
        Assert.False(Ok(new StartupBackup
        {
            Kind = "Folder", Name = "desktop",
            Backup = Backup + @"\20261214-081500-desktop.ini",
            Original = UserStartup + @"\desktop.ini",
        }));
    }

    [Fact]
    public void Restore_BackupSumido_LancaEmVezDeSucessoFalso()
    {
        string backup = Path.Combine(StartupManager.BackupFolder,
            "20261216-120000-atalho.lnk");
        var b = new StartupBackup
        {
            Kind = "Folder",
            Name = "atalho",
            Backup = backup,
            Original = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "atalho.lnk"),
        };
        if (File.Exists(backup)) return; // não mexer em backup real
        Assert.Throws<InvalidOperationException>(
            () => StartupManager.Restore(b));
    }
}
