using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente MEU PC da Onda Excelência Visual (ficha 2: Minha máquina,
/// Sensores, Componentes e Energia) contra a gramática Mac aprovada.
/// Guarda-primeiro: cada fato abaixo reprova o estado medido na ficha
/// (main 675f82e) e só passa com a correção desta frente. Itens já
/// conformes pela fundação (raio 14 do cartão, chip 12,5, valor do
/// sensor em mono 28, pílula SEM LEITURA com ponto) NÃO são
/// re-afirmados aqui — a evidência deles está registrada na PR.
/// Divergentes nomeados (não implementados de propósito): a
/// composição herói+stats da Energia (§4.3 da ficha) esbarra na
/// decisão P-E1 pendente de Gabriel (destino das métricas no estado
/// vazio) — nenhuma métrica é criada, removida ou reordenada; o
/// agrupamento recolhível dos sensores ao vivo da GPU (§3.3.2)
/// exige trocar a fiação da vista no código, fora do escopo visual
/// desta frente; a separação das ressalvas do USB em foot-note
/// (§1.3.5) exige mudar o produtor das strings no coletor.
/// Correção do veto do Fiscal 1001 (F1–F6), nomeados aqui também:
/// o "Medido nos testes" (§1.3.4) é PARCIAL — linhas com filete e
/// respiro 11 entregues, mas a anatomia bench-row (rótulo 14 à
/// esquerda, valor mono 600 à direita, sem o prefixo `• `) falta:
/// as medições chegam como string única ("Rótulo: valor") de
/// NotebookProfile (IReadOnlyList<string>) e dividi-las exige tipo
/// estruturado novo no produtor, fora do escopo seguro desta
/// correção; o reagrupamento da GPU 8 -> 2 cartões (§3.3.1) exige
/// reagrupar o produtor das seções; o botão EXPORTAR RELATÓRIO
/// (§1.3.1) NÃO desce ao cartão-herói porque o NotebookCard é o
/// elemento renderizado em PNG por BtnNotebookPng_Click — um botão
/// dentro dele entraria na imagem salva (regressão de comportamento
/// aprovado); ele permanece no cabeçalho da página, ao lado do H1.
/// </summary>
public sealed class MeuPcExcelenciaTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XDocument Tema() =>
        XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));

    private static XElement Pagina(XDocument janela, string nome) =>
        janela.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static XElement Modelo(XDocument doc, string chave) =>
        doc.Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value == chave);

    private static bool DentroDe(XElement ancestral, XElement elemento) =>
        elemento.Ancestors().Contains(ancestral);

    // Cartão da casa nas duas formas vigentes: o Border no
    // GlassCard e, desde a camada de sofisticação do rodízio de
    // 2026-12-23, o ContentControl no ElevatedCardFrame (cartões
    // principais). Os fatos abaixo vigiam o bloco morar num
    // cartão — a forma do cartão é da camada visual.
    private static bool EhCartaoDaCasa(XElement e) =>
        (e.Name == Xaml + "Border"
            && (e.Attribute("Style")?.Value ?? "").Contains("GlassCard"))
        || (e.Name == Xaml + "ContentControl"
            && (e.Attribute("Style")?.Value ?? "").Contains("ElevatedCardFrame"));

    private static bool TemAncestralCartao(XElement elemento) =>
        elemento.Ancestors().Any(EhCartaoDaCasa);

    // Bloco que mora num cartão próprio: o cartão pode ser o
    // ancestral do bloco (configuração, categorias) ou o invólucro
    // interno do painel (aguenta/limites/medidos/USB, cujo painel
    // liga/desliga a visibilidade por fora do cartão).
    private static bool TemCartaoProprio(XElement elemento) =>
        TemAncestralCartao(elemento) ||
        elemento.Descendants().Any(EhCartaoDaCasa);

    // ---------- Minha máquina ----------

    [Fact]
    public void MinhaMaquina_Heroi_ModeloEm30NoRaioDoHeroi()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        var cartao = PorNome(pagina, "NotebookCard");
        // Ficha §1.1/§1.3.1: o modelo é o H1 do herói (30) e o herói
        // tem o raio 20 da referência (token RadiusModal da casa).
        Assert.Equal("{StaticResource RadiusModal}",
            cartao.Attribute("CornerRadius")?.Value);
        var modelo = PorNome(pagina, "NotebookModel");
        Assert.True(DentroDe(cartao, modelo));
        Assert.Equal("30", modelo.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void MinhaMaquina_Heroi_StatusViraMetaDe12EHeadlineSobe()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        var cartao = PorNome(pagina, "NotebookCard");
        // Ficha §1.1: a linha de estado solta (14) é absorvida pelo
        // herói como meta de 12; o veredito (NotebookHeadline) sai do
        // meio do monolito para o herói.
        var status = PorNome(pagina, "NotebookStatus");
        Assert.True(DentroDe(cartao, status),
            "NotebookStatus continua solto fora do cartão-herói");
        Assert.Equal("12", status.Attribute("FontSize")?.Value);
        Assert.True(DentroDe(cartao, PorNome(pagina, "NotebookHeadline")),
            "NotebookHeadline continua enterrado fora do herói");
    }

    [Fact]
    public void MinhaMaquina_Secoes_ForaDoMonolitoEmCartoesProprios()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        var monolito = PorNome(pagina, "NotebookCard");
        // Ficha §1.1: um cartão por assunto — configuração, aguenta,
        // limites, medido e USB saem do cartão único de 6 seções e
        // cada bloco mora no seu cartão agrupado.
        foreach (string nome in new[]
                 {
                     "NotebookConfig", "NotebookCapacitiesPanel",
                     "NotebookLimitsPanel", "NotebookMeasurementsPanel",
                     "NotebookUsbPanel",
                 })
        {
            var bloco = PorNome(pagina, nome);
            Assert.False(DentroDe(monolito, bloco),
                $"{nome} continua dentro do cartão monolito");
            Assert.True(TemCartaoProprio(bloco),
                $"{nome} não ganhou cartão próprio");
        }
    }

    [Fact]
    public void MinhaMaquina_Configuracao_Rotulo12Valor600Celula16()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        var config = PorNome(pagina, "NotebookConfig");
        var celula = config.Descendants(Xaml + "Border").Single();
        // Ficha §1.1 (T1/T3): rótulo de campo 14 -> 12, valor ganha
        // peso 600 e a célula respira 16 na vertical.
        Assert.Equal("0,16,16,16", celula.Attribute("Padding")?.Value);
        var rotulo = celula.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Key}");
        Assert.Equal("12", rotulo.Attribute("FontSize")?.Value);
        var valor = celula.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        Assert.Equal("SemiBold", valor.Attribute("FontWeight")?.Value);
    }

    [Fact]
    public void MinhaMaquina_Listas_LinhasComFileteDe11()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        // Ficha §1.3.3/§1.3.4: bullet solto vira linha agrupada com
        // filete e respiro 11 (anatomia bench-row da referência).
        foreach (string nome in new[]
                 { "NotebookCapacities", "NotebookLimits", "NotebookMeasurements" })
        {
            var lista = PorNome(pagina, nome);
            var linha = lista.Descendants(Xaml + "Border").First();
            Assert.Equal("0,11", linha.Attribute("Padding")?.Value);
            Assert.Equal("0,0,0,1", linha.Attribute("BorderThickness")?.Value);
        }
    }

    [Fact]
    public void MinhaMaquina_Detalhes_CategoriasNoMesmoCartaoAgrupado()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        // Ficha §1.1: a lista de categorias sai solta sobre o fundo
        // e entra num cartão agrupado, ao lado da folha de detalhes.
        var categorias = PorNome(pagina, "InfoCategories");
        Assert.True(TemAncestralCartao(categorias),
            "InfoCategories continua solta, sem cartão");
    }

    [Fact]
    public void MinhaMaquina_Detalhes_FolhaComCelulaDe16()
    {
        // Ficha §1.1 (T3): a folha chave/valor (InfoNode) respira 16
        // na vertical (era 10).
        var folha = Janela().Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute("DataType")?.Value == "{x:Type local:InfoNode}");
        var borda = folha.Descendants(Xaml + "Border")
            .Single(e => e.Attribute(X + "Name")?.Value == "leaf");
        Assert.Equal("0,16", borda.Attribute("Padding")?.Value);
        // Ficha §1.1, segunda metade do delta (veto 1001 F3): a
        // chave ganha PESO — SemiBold sobre o Muted — para não
        // continuar no mesmo degrau visual do valor.
        var chave = borda.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Header}");
        Assert.Equal("SemiBold", chave.Attribute("FontWeight")?.Value);
    }

    [Fact]
    public void MinhaMaquina_Unidade_AnelEm20EMetaEm12()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        var unidades = PorNome(pagina, "DriveCards");
        // Ficha §1.1: o % do anel é leitura em destaque (14 -> 20
        // mono) e a meta desce ao degrau de 12.
        var anel = unidades.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding UsedPercent}");
        Assert.Equal("20", anel.Attribute("FontSize")?.Value);
        var meta = unidades.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Meta}");
        Assert.Equal("12", meta.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void MinhaMaquina_SemModelo_NotaDeRodapeEm12()
    {
        var pagina = Pagina(Janela(), "PageSystem");
        // Ficha §1.1: nota solta de 14 vira foot-note de 12.
        var nota = PorNome(pagina, "NotebookNoModelText");
        Assert.Equal("12", nota.Attribute("FontSize")?.Value);
    }

    // ---------- Sensores ----------

    [Fact]
    public void Sensores_Grupo_ViraCartaoAgrupado()
    {
        var pagina = Pagina(Janela(), "PageSensors");
        // Ficha §2.2: o grupo deixa de ser linha de texto solta sobre
        // o fundo e vira cartão agrupado (GlassCard) em volta do
        // alternador e dos itens — sem tocar na lógica de
        // expandir/recolher (guarda D1, PR #1250).
        var modelo = pagina.Descendants(Xaml + "ControlTemplate")
            .Single(e => e.Attribute("TargetType")?.Value == "{x:Type GroupItem}");
        // Camada de sofisticação (rodízio de 2026-12-23): o cartão
        // do grupo é o cartão ELEVADO da casa (ContentControl no
        // ElevatedCardFrame) — o fato vigiado é o grupo morar num
        // cartão agrupado, não o tipo do elemento.
        Assert.Contains(modelo.Descendants(),
            b => EhCartaoDaCasa(b));
        var contagem = pagina.Descendants(Xaml + "TextBlock")
            .Single(e => (e.Attribute("Text")?.Value ?? "")
                .Contains("SensorGroupCount"));
        Assert.Equal("12", contagem.Attribute("FontSize")?.Value);
        // Ficha §2.2 (veto 1001 F3): a célula do cabeçalho do grupo
        // — onde mora o chevron — respira 24 na horizontal (a entrega
        // original parou em 20).
        var cartaoGrupo = modelo.Descendants()
            .First(EhCartaoDaCasa);
        Assert.Equal("24,2,24,14", cartaoGrupo.Attribute("Padding")?.Value);
    }

    [Fact]
    public void Sensores_Cartao_Padding20Detalhe13Rodape13Pilula12()
    {
        var cartao = Modelo(Janela(), "SensorCardTemplate");
        var borda = cartao.Descendants(Xaml + "Border").First();
        // Ficha §2.2: padding do stat 16 -> 20; gutter da grade
        // 6 -> 16 (margem 8+8); detalhe 14 -> 13; rodapé
        // (mín./máx. e categoria) 14 -> 13; texto da pílula
        // SEM LEITURA na anatomia da casa (12/600, padding 10,3).
        Assert.Equal("20", borda.Attribute("Padding")?.Value);
        Assert.Equal("8,0,8,16", borda.Attribute("Margin")?.Value);
        var detalhe = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Detail}");
        Assert.Equal("13", detalhe.Attribute("FontSize")?.Value);
        foreach (string nome in new[] { "RangeText", "CategoryText" })
        {
            var bloco = PorNome(cartao, nome);
            Assert.Equal("13", bloco.Attribute("FontSize")?.Value);
        }
        var pilula = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "SEM LEITURA");
        Assert.Equal("12", pilula.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Sensores_BotoesExpandirRecolher_CaixaAltaDaCasa()
    {
        var pagina = Pagina(Janela(), "PageSensors");
        // Ficha §2.2: os botões seguem o padrão das páginas-irmãs —
        // caixa alta e padding 16,8 (eram caixa mista, 12,5).
        foreach (var (nome, texto) in new[]
                 {
                     ("BtnSensorExpandAll", "EXPANDIR TUDO"),
                     ("BtnSensorCollapseAll", "RECOLHER TUDO"),
                 })
        {
            var botao = PorNome(pagina, nome);
            Assert.Equal(texto, botao.Attribute("Content")?.Value);
            Assert.Equal("16,8", botao.Attribute("Padding")?.Value);
        }
    }

    [Fact]
    public void Sensores_VazioDaBusca_Em13()
    {
        var pagina = Pagina(Janela(), "PageSensors");
        var vazio = PorNome(pagina, "SensorEmpty");
        Assert.Equal("13", vazio.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Sensores_Sessao_RespiroDePainelEIntroEm13()
    {
        var pagina = Pagina(Janela(), "PageSensors");
        // Ficha §2.2: o cartão da sessão respira como painel (24) e
        // o parágrafo corrido do corpo desce ao sub de 13.
        var expansor = PorNome(pagina, "SessionExpander");
        Assert.Equal("24,16", expansor.Attribute("Padding")?.Value);
        var corpo = PorNome(pagina, "SessionBody");
        Assert.Equal("24,20,24,24", corpo.Attribute("Padding")?.Value);
        var intro = PorNome(pagina, "SessionIntro");
        Assert.Equal("13", intro.Attribute("FontSize")?.Value);
    }

    // ---------- Componentes ----------

    [Fact]
    public void Componentes_GpuDestaque_Nome30Sub13FabricanteEmPilula()
    {
        var pagina = Pagina(Janela(), "PageComponents");
        // Ficha §3.1/§3.3.1: o destaque vira herói enxuto — nome em
        // 30, subtítulo em 13 e o fabricante na pílula da casa.
        Assert.Equal("30", PorNome(pagina, "GpuName")
            .Attribute("FontSize")?.Value);
        Assert.Equal("13", PorNome(pagina, "GpuSubtitle")
            .Attribute("FontSize")?.Value);
        var marca = PorNome(pagina, "GpuVendor");
        Assert.Contains("StatePillText",
            marca.Attribute("Style")?.Value ?? "");
        Assert.Contains(marca.Ancestors(Xaml + "Border"),
            b => (b.Attribute("Style")?.Value ?? "").Contains("StatePill"));
    }

    [Fact]
    public void Componentes_GpuTile_Rotulo12Celula16Valor600()
    {
        var campo = Modelo(Janela(), "GpuTile");
        var borda = campo.Descendants(Xaml + "Border").First();
        // Ficha §3.1 (T1/T3): rótulo 14 -> 12, célula 10 -> 16,
        // valor mono ganha 600.
        Assert.Equal("0,16,18,16", borda.Attribute("Padding")?.Value);
        var rotulo = campo.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Header}");
        Assert.Equal("12", rotulo.Attribute("FontSize")?.Value);
        var valor = campo.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        Assert.Equal("SemiBold", valor.Attribute("FontWeight")?.Value);
    }

    [Fact]
    public void Componentes_GpuSection_Respiro24EPaddingDePainel()
    {
        var secao = Modelo(Janela(), "GpuSection");
        var borda = secao.Descendants(Xaml + "Border").First();
        // Ficha §3.1 (T2): o respiro entre seções sai de 14 para 24
        // e o cartão respira como painel.
        Assert.Equal("0,0,0,24", borda.Attribute("Margin")?.Value);
        Assert.Equal("24,20,24,16", borda.Attribute("Padding")?.Value);
    }

    [Fact]
    public void Componentes_HealthCard_Titulo15PilulaDaCasaMetricas16()
    {
        var cartao = Modelo(Janela(), "HealthCard");
        // Ficha §3.1 (T4): título 16 -> 15; o selo vira a pílula
        // única da casa (texto StatePillText 12/600 + ponto de 6);
        // métricas com rótulo 12 e célula 16.
        var titulo = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Title}");
        Assert.Equal("15", titulo.Attribute("FontSize")?.Value);
        var selo = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding VerdictText}");
        Assert.Contains("StatePillText",
            selo.Attribute("Style")?.Value ?? "");
        Assert.Contains(cartao.Descendants(Xaml + "Style"),
            st => (st.Attribute("BasedOn")?.Value ?? "").Contains("StatePillDot"));
        var metrica = cartao.Descendants(Xaml + "Border")
            .Where(b => b.Descendants(Xaml + "TextBlock")
                .Any(e => e.Attribute("Text")?.Value == "{Binding Key}"))
            .MinBy(b => b.Descendants().Count())!;
        Assert.Equal("0,16,16,16", metrica.Attribute("Padding")?.Value);
        var rotulo = metrica.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Key}");
        Assert.Equal("12", rotulo.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Componentes_NotasDeRodape_Em12()
    {
        var pagina = Pagina(Janela(), "PageComponents");
        // Ficha §3.1: as notas (S.M.A.R.T. e teste de rede) têm o
        // mesmo corpo do texto principal (14) — viram foot-note 12.
        foreach (string nome in new[] { "DiskFootnote", "NetFootnote" })
            Assert.Equal("12", PorNome(pagina, nome)
                .Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Componentes_Rede_BarraDeProgressoEm6()
    {
        var pagina = Pagina(Janela(), "PageComponents");
        // Ficha §3.1: a barra do teste de rede sai de 3 para os 6 da
        // gramática (só nesta página; o estilo ThinProgress é da casa).
        Assert.Equal("6", PorNome(pagina, "NetProgress")
            .Attribute("Height")?.Value);
    }

    // ---------- Energia ----------

    [Fact]
    public void Energia_Cabecalho_EyebrowDoGrupoERespiro24()
    {
        var pagina = Pagina(Janela(), "PageEnergy");
        // Ficha §4.1: Energia é a única página do grupo sem o
        // eyebrow "MEU PC" das irmãs; o cabeçalho respira 24.
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value == "MEU PC" &&
            (e.Attribute("Style")?.Value ?? "").Contains("Eyebrow"));
        var cabecalho = pagina.Descendants(Xaml + "Grid").First();
        Assert.Equal("0,0,0,24", cabecalho.Attribute("Margin")?.Value);
    }

    [Fact]
    public void Energia_NotaWmi_ViraFootnoteDe12()
    {
        var pagina = Pagina(Janela(), "PageEnergy");
        // Ficha §4.1: a nota WMI/PSU sai de 14 para foot-note 12.
        Assert.Equal("12", PorNome(pagina, "EnergyFootnote")
            .Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Energia_CardTemplate_Titulo15PilulaDaCasaMetricas()
    {
        var cartao = Modelo(Tema(), "CardTemplate");
        // Ficha §4.1 (T4/T1/T3): título 16 -> 15 e padding de painel
        // 24; o selo de veredito vira a pílula única da casa (texto
        // 12/600, padding 10,3, ponto de 6, raio total) — sem tocar
        // no gatilho que some com o selo vazio (E-A) nem nas
        // métricas em si (P-E1 pendente: nada criado, removido ou
        // reordenado); as linhas de métrica ganham rótulo 12,
        // célula 16 e valor 600.
        // Camada de sofisticação (rodízio de 2026-12-23): a raiz
        // do CardTemplate é o cartão ELEVADO (ContentControl) —
        // o fato vigiado é o padding de painel da raiz do modelo.
        var borda = cartao.Elements().First();
        Assert.Equal("24", borda.Attribute("Padding")?.Value);
        var titulo = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Title}");
        Assert.Equal("15", titulo.Attribute("FontSize")?.Value);
        var selo = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding VerdictText}");
        Assert.Contains("StatePillText",
            selo.Attribute("Style")?.Value ?? "");
        var pilula = selo.Ancestors(Xaml + "Border").First();
        Assert.Equal("10,3", pilula.Attribute("Padding")?.Value);
        Assert.Contains("RadiusPill",
            pilula.Attribute("CornerRadius")?.Value ?? "");
        Assert.Contains(cartao.Descendants(Xaml + "Style"),
            st => (st.Attribute("BasedOn")?.Value ?? "").Contains("StatePillDot"));
        // Veto 1001 F2(b): o FUNDO tingido da pílula também é
        // amarrado — o estilo da borda da pílula declara o Setter
        // Background = PillNeutralSoft; sem isto a guarda aceitaria
        // a pílula perder o fundo que a frente vende como fechada.
        var estiloPilula = pilula.Descendants(Xaml + "Style").First();
        Assert.Contains(estiloPilula.Descendants(Xaml + "Setter"),
            st => st.Attribute("Property")?.Value == "Background"
               && (st.Attribute("Value")?.Value ?? "").Contains("PillNeutralSoft"));
        var metrica = cartao.Descendants(Xaml + "Border")
            .Where(b => b.Descendants(Xaml + "TextBlock")
                .Any(e => e.Attribute("Text")?.Value == "{Binding Key}"))
            .MinBy(b => b.Descendants().Count())!;
        Assert.Equal("0,16,16,16", metrica.Attribute("Padding")?.Value);
        var rotulo = metrica.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Key}");
        Assert.Equal("12", rotulo.Attribute("FontSize")?.Value);
        var valor = metrica.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        Assert.Equal("SemiBold", valor.Attribute("FontWeight")?.Value);
    }

    [Fact]
    public void Transversal_Respiro24_RecomendarECardTemplateDaEnergia()
    {
        // Veto 1001 F4: a afirmação transversal "T2 (respiro 24)
        // fechado" era falsa — dois cartões do grupo Meu PC seguiam
        // com Margin inferior 14. Amarrados aqui pelo nome/rótulo:
        // o cartão RECOMENDAR A UM AMIGO (Minha máquina) e o
        // CardTemplate da Energia (Theme.xaml).
        var pagina = Pagina(Janela(), "PageSystem");
        var recomendar = pagina.Descendants()
            .Single(b => EhCartaoDaCasa(b) && b.Descendants(Xaml + "TextBlock")
                .Any(e => e.Attribute("Text")?.Value == "RECOMENDAR A UM AMIGO"));
        Assert.Equal("0,0,0,24", recomendar.Attribute("Margin")?.Value);
        var cartao = Modelo(Tema(), "CardTemplate");
        // Raiz do modelo nas duas formas (ver o fato da Energia
        // acima): a margem vigiada é a da raiz do CardTemplate.
        var borda = cartao.Elements().First();
        Assert.Equal("0,0,0,24", borda.Attribute("Margin")?.Value);
        // Autoanálise da correção (varredura própria, além dos dois
        // cartões nomeados pelo Fiscal): em Componentes, o cartão de
        // destaque da GPU e o cartão SENSORES AO VIVO também seguiam
        // com Margin inferior 14 — mesma exceção viva ao T2.
        var componentes = Pagina(Janela(), "PageComponents");
        var destaque = componentes.Descendants()
            .Single(b => EhCartaoDaCasa(b) && b.Descendants(Xaml + "TextBlock")
                .Any(e => e.Attribute(X + "Name")?.Value == "GpuName"));
        Assert.Equal("0,0,0,24", destaque.Attribute("Margin")?.Value);
        var aoVivo = componentes.Descendants()
            .Single(b => EhCartaoDaCasa(b) && b.Descendants(Xaml + "TextBlock")
                .Any(e => e.Attribute("Text")?.Value == "SENSORES AO VIVO"));
        Assert.Equal("0,0,0,24", aoVivo.Attribute("Margin")?.Value);
        // F8/B1-R2-1 (rodada 2 do Fiscal 1001 sobre a #1257): o
        // cartão ONDE PROCURAR O MESMO MODELO já estava com 24 no
        // XAML, mas fora desta guarda, embora o corpo da PR o
        // listasse entre os cartões "amarrados". Amarrado aqui
        // pelo rótulo, como os demais deste fato.
        var ondeProcurar = pagina.Descendants()
            .Single(b => EhCartaoDaCasa(b) && b.Descendants(Xaml + "TextBlock")
                .Any(e => e.Attribute("Text")?.Value == "ONDE PROCURAR O MESMO MODELO"));
        Assert.Equal("0,0,0,24", ondeProcurar.Attribute("Margin")?.Value);
    }
}
