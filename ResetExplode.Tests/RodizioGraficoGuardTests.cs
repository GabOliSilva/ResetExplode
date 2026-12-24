using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 10 (Visão geral, captura
/// Captura_de_Tela__214.jpg do Gabriel): com a faixa de 5 min
/// selecionada e só ~14 s de leituras, (a) as linhas ficavam
/// espremidas num fiapo na extrema direita do gráfico, com a
/// área quase toda vazia e rótulos de tempo dizendo "-5 min"
/// sem haver 5 min de dados; (b) o cabeçalho mostrava
/// "-18 °C em 14 s" — a leitura de ENTRADA da CPU (transitório
/// de quando a leitura entra, após a elevação) comparada com a
/// atual, fabricando uma queda que não é tendência.
/// Correção: (a) DashChartMath.X usa o passo das amostras
/// presentes na janela parcial (a série ocupa a largura toda)
/// e os rótulos de tempo saem do tempo real coberto; (b) a
/// variação do Header só nasce da sequência final de leituras
/// válidas CONSECUTIVAS e só com período mínimo de 30 s —
/// abaixo disso (ou com lacuna colada no fim), o estado é
/// "coletando…", nunca uma variação fabricada.
/// </summary>
public sealed class RodizioGraficoGuardTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---------- (a) janela parcial ocupa a largura toda ----------

    [Fact]
    public void X_JanelaParcial_PrimeiraAmostraNaEsquerda()
    {
        // Antes: X(0, 15, 300) caía a ~95% da largura (fiapo à
        // direita). A série presente ocupa a área toda.
        Assert.Equal(48, DashChartMath.X(0, 15, 300, 48, 598), precision: 9);
    }

    [Fact]
    public void X_JanelaParcial_UltimaAmostraNaDireita()
    {
        Assert.Equal(646, DashChartMath.X(14, 15, 300, 48, 598), precision: 9);
    }

    [Fact]
    public void X_JanelaCheia_NaoMuda()
    {
        Assert.Equal(48, DashChartMath.X(0, 300, 300, 48, 598), precision: 9);
        Assert.Equal(646, DashChartMath.X(299, 300, 300, 48, 598), precision: 9);
    }

    // ---------- (b) variação só de leituras consecutivas ----------

    [Fact]
    public void Header_TransicaoDeEntrada_NaoGeraVariacao()
    {
        // O caso da captura: 46 amostras sem leitura e então a
        // CPU entra a 64,6 e assenta a 46,6 em 14 s. Antes o
        // cabeçalho dizia "-18 °C em 14 s".
        var cpu = new List<float?>();
        for (int i = 0; i < 46; i++) cpu.Add(null);
        cpu.Add(64.6f);
        for (int i = 0; i < 13; i++) cpu.Add(50f);
        cpu.Add(46.6f);
        var header = DashChartMath.Header(cpu, Array.Empty<float?>(), "temp", 300, Inv);
        Assert.Equal("46.6 °C", header.CpuValue);
        Assert.Equal("coletando…", header.Delta);
    }

    [Fact]
    public void Header_LacunaNoMeio_QuebraASequencia()
    {
        // 40 leituras válidas, uma lacuna, 10 leituras no fim:
        // a sequência final tem 9 s — sem variação, mesmo com
        // histórico válido antes da lacuna.
        var cpu = new List<float?>();
        for (int i = 0; i < 40; i++) cpu.Add(60f);
        cpu.Add(null);
        for (int i = 0; i < 10; i++) cpu.Add(70f);
        var header = DashChartMath.Header(cpu, Array.Empty<float?>(), "temp", 300, Inv);
        Assert.Equal("coletando…", header.Delta);
    }

    [Fact]
    public void Header_SequenciaLonga_MostraVariacaoReal()
    {
        // 61 leituras consecutivas: variação medida na sequência,
        // com o período real dela.
        var cpu = new List<float?> { 60f };
        for (int i = 0; i < 59; i++) cpu.Add(62f);
        cpu.Add(65.5f);
        var header = DashChartMath.Header(cpu, Array.Empty<float?>(), "temp", 300, Inv);
        Assert.Equal("+5.5 °C em 1 min", header.Delta);
    }

    [Fact]
    public void Header_SequenciaLongaAposNulos_BaseNaSequencia()
    {
        // A base é a primeira leitura DA SEQUÊNCIA (após os
        // nulos), e o período é o dela: 31 leituras, 30 s.
        var cpu = new List<float?>();
        for (int i = 0; i < 50; i++) cpu.Add(null);
        cpu.Add(60f);
        for (int i = 0; i < 29; i++) cpu.Add(61f);
        cpu.Add(63f);
        var header = DashChartMath.Header(cpu, Array.Empty<float?>(), "temp", 300, Inv);
        Assert.Equal("+3 °C em 30 s", header.Delta);
    }
}
