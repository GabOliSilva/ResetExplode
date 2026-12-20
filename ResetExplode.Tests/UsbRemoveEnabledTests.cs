using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Régua de habilitação do botão REMOVER SELECIONADOS (Portas):
/// predicado puro sobre a lista COMPLETA (nunca sobre Shown) e guardas
/// de fonte do nascimento desabilitado, da assinatura de
/// PropertyChanged e da regressão do EnableRestoringFocus direto no
/// fim da remoção. Spec: batedor-portas-usb-biblioteca-stress.md §A.5.
/// </summary>
public sealed class UsbRemoveEnabledTests
{
    private static UsbDevice Dev(bool present, bool selected,
        string? port = null, string? maker = null) =>
        new() { Present = present, Selected = selected, Port = port, Maker = maker };

    // P1 — lista vazia: nada removível.
    [Fact]
    public void P1_ListaVazia_Falso()
    {
        Assert.False(UsbScanRules.AnyRemovableSelected(new List<UsbDevice>()));
    }

    // P2 — um fantasma marcado: removível.
    [Fact]
    public void P2_FantasmaMarcado_Verdadeiro()
    {
        var list = new List<UsbDevice> { Dev(present: false, selected: true) };
        Assert.True(UsbScanRules.AnyRemovableSelected(list));
    }

    // P3 — presente marcado NÃO conta (é a metade !Present da régua).
    [Fact]
    public void P3_PresenteMarcadoNaoConta()
    {
        var list = new List<UsbDevice>
        {
            Dev(present: false, selected: false),
            Dev(present: true, selected: true),
        };
        Assert.False(UsbScanRules.AnyRemovableSelected(list));
    }

    // P4 — fantasma marcado FORA de Shown (irrelevante, sem "mostrar
    // todos") continua removível: a régua é sobre a lista completa.
    [Fact]
    public void P4_MarcadoEscondidoPeloFiltro_ContinuaRemovivel()
    {
        var list = new List<UsbDevice>
        {
            Dev(present: false, selected: true), // sem porta nem fabricante: irrelevante
        };
        var sel = UsbScanRules.Select(list, showAll: false);
        Assert.Empty(sel.Shown);
        Assert.True(UsbScanRules.AnyRemovableSelected(list));
    }

    // P5 — rajada de PreserveSelection (o setter dispara sempre) é
    // idempotente: aplicar 2x deixa o estado igual ao de 1x.
    [Fact]
    public void P5_PreserveSelectionDuasVezes_Idempotente()
    {
        var antes = new List<UsbDevice>
        {
            new() { InstanceId = "USB\\VID_1", Selected = true },
            new() { InstanceId = "USB\\VID_2", Selected = false },
        };
        List<UsbDevice> Nova() => new()
        {
            new() { InstanceId = "USB\\VID_1", Selected = false },
            new() { InstanceId = "USB\\VID_2", Selected = true },
        };
        var uma = Nova();
        UsbScanRules.PreserveSelection(antes, uma);
        var duas = Nova();
        UsbScanRules.PreserveSelection(antes, duas);
        UsbScanRules.PreserveSelection(antes, duas);
        Assert.Equal(uma.Select(d => d.Selected), duas.Select(d => d.Selected));
        Assert.True(duas[0].Selected);
        Assert.False(duas[1].Selected);
    }

    // G1 — o botão nasce desabilitado no XAML (quem habilita é a régua).
    [Fact]
    public void G1_BotaoRemove_NasceDesabilitado()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        int i = xaml.IndexOf("x:Name=\"BtnUsbRemove\"", StringComparison.Ordinal);
        Assert.True(i >= 0, "BtnUsbRemove existe");
        int fim = xaml.IndexOf("/>", i, StringComparison.Ordinal);
        string bloco = xaml.Substring(i, fim - i);
        Assert.Contains("IsEnabled=\"False\"", bloco);
        Assert.Contains("OutlineButton", bloco);
    }

    // G2 — a regressão não volta: nada de EnableRestoringFocus direto
    // no botão; a régua e a assinatura de PropertyChanged existem.
    [Fact]
    public void G2_SemEnableDireto_ComReguaEAssinatura()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.DoesNotContain("EnableRestoringFocus(BtnUsbRemove)", cs);
        Assert.Contains("UpdateUsbRemoveEnabled()", cs);
        Assert.Contains("SetEnabledKeepingFocus(BtnUsbRemove", cs);
        Assert.Contains("UsbScanRules.AnyRemovableSelected(_usb)", cs);
        Assert.Contains("PropertyChanged += UsbDevice_SelectedChanged", cs);
        Assert.Contains("nameof(UsbDevice.Selected)", cs);
    }
}
