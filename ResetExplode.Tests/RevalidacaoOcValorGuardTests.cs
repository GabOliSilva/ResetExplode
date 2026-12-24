using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Revalidação de 2026-12-24, defeito 5 da revisão das capturas
/// (slider do Overclock): a trilha lê fina demais e o pino fica
/// encostado na esquerda com "175 W" ao lado — pino e valor contam
/// histórias diferentes.
/// Causa com evidência: em máquina sem NVML (a RX 570 do Gabriel),
/// InitOc cai no ramo sem handle e nunca alimenta o slider com
/// leitura real: valem os valores de nascença do XAML (mínimo 175,
/// máximo 300, valor 175) e OcPower_Changed escreve "175 W" no
/// rótulo. O número NÃO é leitura da placa dele (o TDP da RX 570 é
/// 150 W); o pino fica no mínimo porque valor = mínimo; e sem
/// preenchimento resta o sliderTrack em LineStrong sob a
/// opacidade 0,6 do desabilitado — o padrão da casa para controle
/// desabilitado, que nos sliders habilitados da Integração é
/// ancorado pelo preenchimento colorido.
/// Correção: o rótulo só mostra número quando há leitura real da
/// placa (PowerValueDisplay com hasReading); sem leitura, mostra
/// "sem leitura" e o medidor não posa de medição. Com leitura
/// (NVIDIA), mínimo/máximo/valor são as restrições e o limite
/// atuais lidos da placa, e a pílula de estado diz "Limite de
/// energia atual X W (padrão Y W)" — o valor é o teto lido, dito
/// como teto lido.
/// </summary>
public sealed class RevalidacaoOcValorGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    private static readonly CultureInfo PtBr = new("pt-BR");

    [Fact]
    public void Rotulo_SemLeitura_NaoMostraNumeroDeNascenca() =>
        Assert.Equal("sem leitura",
            OcPresentation.PowerValueDisplay(175, false, PtBr));

    [Fact]
    public void Rotulo_ComLeitura_MostraOLimiteLido() =>
        Assert.Equal("220 W",
            OcPresentation.PowerValueDisplay(220, true, PtBr));

    [Fact]
    public void Fiacao_ChangedUsaPowerValueDisplayComAFlag()
    {
        string oc = Codigo("MainWindow.Oc.cs");
        Assert.Contains("PowerValueDisplay", oc);
        Assert.Contains("_ocPowerHasReading", oc);
    }

    [Fact]
    public void Fiacao_FlagSoSobeComLeituraRealAplicada()
    {
        string oc = Codigo("MainWindow.Oc.cs");
        int leitura = oc.IndexOf("Nvml.PowerLimitMw(ocGpu) is { } powerLimit",
            StringComparison.Ordinal);
        Assert.True(leitura >= 0);
        int flag = oc.IndexOf("_ocPowerHasReading = true", leitura,
            StringComparison.Ordinal);
        int valor = oc.IndexOf("OcPower.Value = Math.Clamp", leitura,
            StringComparison.Ordinal);
        Assert.True(flag > leitura && valor > flag,
            "a flag de leitura sobe junto da aplicação do limite lido, antes do valor");
    }
}
