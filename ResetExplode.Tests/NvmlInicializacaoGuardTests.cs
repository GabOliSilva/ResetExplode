using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-NVML-INICIALIZACAO (achado N-10 da auditoria de codigo de
/// 2026-12-23, hipotese com mecanismo lido): duas inicializacoes
/// preguicosas estaticas usavam ??= sem sincronizacao — Nvml.Available
/// (_ok ??= nvmlInit) e GameLauncher.StartRecovery (_recovery ??=).
/// Duas threads na primeira chamada podiam executar a inicializacao
/// nativa em corrida, ou disparar a recuperacao duas vezes. A correcao
/// e uma trava dedicada em cada sitio: a inicializacao acontece uma
/// unica vez e as chamadas seguintes so leem o resultado pronto.
/// </summary>
public sealed class NvmlInicializacaoGuardTests
{
    private static string Fonte(string arquivo) => File.ReadAllText(
        Path.Combine(GuardasContencaoTests.RaizPublica(), arquivo))
        .Replace("\r\n", "\n");

    private static string Trecho(string fonte, string inicio, string fim)
    {
        int i = fonte.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, "trecho nao encontrado: " + inicio);
        int f = fonte.IndexOf(fim, i, StringComparison.Ordinal);
        Assert.True(f > i, "fim do trecho nao encontrado: " + fim);
        return fonte[i..f];
    }

    [Fact]
    public void NvmlInicializaSobTravaDedicada()
    {
        string fonte = Fonte("Nvml.cs");
        Assert.Contains("private static readonly object _initGate", fonte);
        string getter = Trecho(fonte,
            "public static bool Available", "internal static bool Call");
        Assert.Contains("lock (_initGate)", getter);
        Assert.Contains("_ok ??= Call(() => nvmlInit());", getter);
    }

    [Fact]
    public void RecuperacaoDoLauncherDisparaSobTravaDedicada()
    {
        string fonte = Fonte("GameLauncher.cs");
        Assert.Contains("private static readonly object _recoveryGate", fonte);
        string metodo = Trecho(fonte,
            "public static void StartRecovery()", "RecoverPendingRestoreAsync()");
        Assert.Contains("lock (_recoveryGate)", metodo);
        Assert.Contains("_recovery ??= Task.Run(RecoverPendingRestoreAsync);", metodo);
    }
}
