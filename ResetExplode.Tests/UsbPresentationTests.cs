using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura da limpeza USB/COM.</summary>
public sealed class UsbPresentationTests
{
    [Fact]
    public void RelevanciaConectadosEResumo()
    {
        Assert.True(UsbPresentation.IsRelevant("COM3", null));
        Assert.True(UsbPresentation.IsRelevant(null, "FTDI"));
        Assert.False(UsbPresentation.IsRelevant(null, null));
        Assert.Equal("Nenhuma placa ou porta serial conectada.",
            UsbPresentation.ConnectedText(null));
        Assert.Equal("COM3 · Arduino\n— · Teclado", UsbPresentation.ConnectedText(
            new (string?, string)[] { ("COM3", "Arduino"), (null, "Teclado") }));
        Assert.Equal("Nenhum registro antigo encontrado.", UsbPresentation.SummaryText(0, 5));
        Assert.Equal("1 registro antigo na lista (1 dispositivo ausente no total).", UsbPresentation.SummaryText(1, 1));
        Assert.Equal("3 registros antigos na lista (5 dispositivos ausentes no total).",
            UsbPresentation.SummaryText(3, 5));
    }

    [Fact]
    public void BancoCom()
    {
        Assert.Equal("nenhum", UsbPresentation.ComList(null));
        Assert.Equal("COM3, COM4", UsbPresentation.ComList(new[] { 3, 4 }));
        Assert.Equal("2 reservados: COM3, COM4\nEm uso agora: nenhum",
            UsbPresentation.ComDbText(new[] { 3, 4 }, Array.Empty<int>()));
        Assert.Equal(new[] { 4, 5 }, UsbPresentation.FreedNumbers(
            new[] { 3, 4, 4, 5 }, new[] { 3 }));
    }

    [Fact]
    public void Remocao_ConfirmacaoTruncaEResultado()
    {
        var many = Enumerable.Range(1, 15)
            .Select(i => ($"Disp {i}", (string?)null, "Ports")).ToList();
        string confirm = UsbPresentation.RemoveConfirm(many);
        Assert.Contains("Remover 15 registros", confirm);
        Assert.Contains("… e mais 3", confirm);
        Assert.Contains("Disp 1 (Ports)", confirm);
        Assert.DoesNotContain("Disp 13", confirm);
        var comPorta = UsbPresentation.RemoveConfirm(
            new[] { ("Arduino", (string?)"COM3", "Ports") });
        Assert.Contains("  • Arduino\n", comPorta);
        string result = UsbPresentation.RemoveResult(2,
            new[] { "a", "b", "c", "d", "e", "f" });
        Assert.Contains("2 registros removidos. Não removidos: a; b; c; d; e ", result);
        Assert.DoesNotContain("; f", result);
    }

    [Fact]
    public void LiberarCom_ConfirmacaoEResultado()
    {
        string confirm = UsbPresentation.FreeComConfirm(new[] { 4, 5 }, new[] { 3 });
        Assert.Contains("Liberar 2 números COM", confirm);
        Assert.Contains("Liberados: COM4, COM5", confirm);
        Assert.Contains("Mantidos (em uso): COM3", confirm);
        Assert.Contains("Mantidos (em uso): nenhum",
            UsbPresentation.FreeComConfirm(new[] { 4 }, Array.Empty<int>()));
        Assert.StartsWith("Liberados: COM4, COM5.",
            UsbPresentation.FreedText(new[] { 4, 5 }));
    }
}
