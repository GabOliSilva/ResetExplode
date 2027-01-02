using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S15 da Onda Excelência Visual (ficha de Ajustes remedida
/// contra a main 6fad96b em especificacao-s15-ajustes.md): a página
/// fecha 7 itens — respiro da casa (o teto próprio de 880 virou o
/// teto da casa, 1280, no rodízio de 2026-12-23, defeito 5: em
/// janela maximizada a página espremia à esquerda com ~40% de vão),
/// respiro 18,13 das linhas, as 4 pílulas na forma da casa
/// (StatePill*/StatePillDot*/StatePillText, com a troca de Style em
/// RefreshSettingsPills no lugar dos pincéis soltos), linha de estado
/// da atualização no degrau 13, rodapé nomeado em 12/Faint e a
/// caixa-sentença do botão de verificar em TODOS os lugares (XAML e
/// os três SetActionState de MainWindow.Update.cs — é no finally que
/// a caixa alta voltava). Guardas ancoradas por elemento nomeado
/// dentro do recorte da PageSettings: presença solta não conta.
/// Fora da frente, nomeado na especificação: #31 (pílula Desktop da
/// Bateria — sinal rigoroso indisponível na página sem custo novo,
/// spec §5.2, D-S15-1), #14 (migração CardFrame, frente própria,
/// D-S15-3), #17 (degrau da casa 15/600, D-S15-4), #26 (gramática
/// D3b da casa, D-S15-2), rótulos de cancelar (padrão transversal,
/// D-S15-5) e a classe C de fundação (#03/#06/#07/#10/#12/#19/#23/#24).
/// </summary>
public sealed class AjustesPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSettings");

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Attr(XElement e, string nome) =>
        e.Attribute(nome)?.Value ?? "";

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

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
    public void Pagina_SemTetoNaLarguraDasIrmasERespiroDaCasa()
    {
        // Fiscal 1001 D2: o painel ancorado e o FILHO DIRETO do
        // ScrollViewer da pagina (unico) — com First() solto, um
        // involucro plantado com os valores certos mascarava o real.
        // Rodízio defeito 5 (2026-12-23): teto 880 → 1280, o da casa.
        // Revalidação de 2026-12-24 (defeito 6): o Gabriel mandou
        // igualar a largura às irmãs Sensores/Componentes, que não
        // têm teto — teto e centramento saíram da raiz; em janela
        // maximizada a página usa a largura toda. O respiro fica.
        // Guarda da frente: RevalidacaoAjustesLarguraGuardTests.
        XElement painel = Pagina().Elements(Xaml + "StackPanel").Single();
        Assert.Equal("32,24,32,40", Attr(painel, "Margin"));
        Assert.Equal("", Attr(painel, "MaxWidth"));
        Assert.Equal("", Attr(painel, "HorizontalAlignment"));
    }

    [Fact]
    public void Linhas_Respiro18_13EmTodosOsBlocos()
    {
        // Fiscal 1001 D2: a contagem mora DENTRO dos cartoes
        // GlassCard — elemento plantado fora deles nao compensa bloco
        // degradado, e bloco degradado dentro deles derruba a conta.
        // Eram 5 cartoes e 8 blocos ate a fatia 3C-F3 do servico de
        // sensores, que acrescentou a secao SERVICO DE SENSORES
        // (cartao proprio com a linha de estado + o botao Remover,
        // no mesmo respiro 18,13): 6 cartoes e 9 blocos.
        XElement pagina = Pagina();
        var cartoes = pagina.Descendants(Xaml + "Border")
            .Where(e => Attr(e, "Style") == "{StaticResource GlassCard}")
            .ToList();
        Assert.Equal(6, cartoes.Count);
        // Bloco de linha = Margin 18,X,18,X (4 partes, 1a e 3a = 18);
        // as divisorias 18,0,0,0 dos cartoes nao sao blocos de linha.
        var blocos = cartoes.SelectMany(c => c.Descendants())
            .Where(e =>
            {
                string[] partes = Attr(e, "Margin").Split(',');
                return partes.Length == 4 && partes[0] == "18" && partes[2] == "18";
            })
            .ToList();
        Assert.Equal(9, blocos.Count);
        Assert.All(blocos, e => Assert.Equal("18,13,18,13", Attr(e, "Margin")));
    }

    [Fact]
    public void PilulasFixas_OkDaCasaComPontoETexto()
    {
        XElement pagina = Pagina();
        foreach (string nome in new[] { "PillThermal", "PillResource" })
        {
            XElement pilula = PorNome(pagina, nome);
            Assert.Equal(Xaml + "Border", pilula.Name);
            Assert.Equal("{StaticResource StatePillOk}", Attr(pilula, "Style"));
            Assert.True(pilula.Attribute("Background") is null,
                $"{nome} não pode forçar Background local: vale o do StatePillOk");
            Assert.True(pilula.Attribute("CornerRadius") is null,
                $"{nome} não pode forçar CornerRadius local: vale o raio 999 do StatePill");
            Assert.True(pilula.Attribute("Padding") is null,
                $"{nome} não pode forçar Padding local: vale o do StatePill");
            // Revisão externa (Codex) furo A: o painel interno da
            // pílula nunca era olhado — Orientation="Vertical" (ou
            // a AUSÊNCIA do atributo, pois o padrão do StackPanel
            // é Vertical) empilha ponto e texto com a guarda verde.
            // O painel é o filho único da borda e a orientação é
            // Horizontal presente e exata.
            XElement painel = pilula.Elements().Single();
            Assert.Equal(Xaml + "StackPanel", painel.Name);
            Assert.Equal("Horizontal", Attr(painel, "Orientation"));
            // Fiscal 1001 D3/Auditor: contagem exata dos filhos —
            // Single com predicado admitia elemento extra plantado.
            var pontos = pilula.Descendants(Xaml + "Border").ToList();
            var textos = pilula.Descendants(Xaml + "TextBlock").ToList();
            Assert.Single(pontos);
            Assert.Single(textos);
            Assert.Equal("{StaticResource StatePillDotOk}", Attr(pontos[0], "Style"));
            Assert.True(pontos[0].Attribute("Background") is null,
                $"{nome}: o ponto nao pode forcar Background local");
            Assert.Equal("{StaticResource StatePillText}", Attr(textos[0], "Style"));
            Assert.Equal("Ativo", Attr(textos[0], "Text"));
            Assert.True(textos[0].Attribute("FontSize") is null,
                $"{nome}: o texto nao pode forcar FontSize local");
            Assert.True(textos[0].Attribute("Foreground") is null,
                $"{nome}: o texto nao pode forcar Foreground local");
        }
    }

    [Fact]
    public void PilulasDinamicas_NascemNeutrasComPontoNomeado()
    {
        XElement pagina = Pagina();
        foreach ((string pilula, string ponto, string texto, string rotulo) in new[]
        {
            ("PillSentinel", "PillSentinelDot", "PillSentinelText", "Desligada"),
            ("PillLow", "PillLowDot", "PillLowText", "Modo completo ativo"),
        })
        {
            XElement borda = PorNome(pagina, pilula);
            Assert.Equal("{StaticResource StatePillNeutral}", Attr(borda, "Style"));
            Assert.True(borda.Attribute("Background") is null,
                $"{pilula} não pode nascer com Background local: vale o do StatePillNeutral");
            Assert.True(borda.Attribute("CornerRadius") is null,
                $"{pilula} não pode forçar CornerRadius local (o raio 9 antigo nao volta)");
            Assert.True(borda.Attribute("Padding") is null,
                $"{pilula} não pode forçar Padding local: vale o do StatePill");
            // Revisão externa (Codex) furo A: idem às pílulas
            // fixas — o painel interno é o filho único da borda e
            // nasce Horizontal exato (sem o atributo, o padrão do
            // StackPanel é Vertical e empilha ponto e texto).
            XElement painel = borda.Elements().Single();
            Assert.Equal(Xaml + "StackPanel", painel.Name);
            Assert.Equal("Horizontal", Attr(painel, "Orientation"));
            XElement pontoEl = PorNome(borda, ponto);
            Assert.Equal("{StaticResource StatePillDotNeutral}", Attr(pontoEl, "Style"));
            Assert.True(pontoEl.Attribute("Background") is null,
                $"{ponto} não pode forçar Background local: vale o do StatePillDotNeutral");
            XElement textoEl = PorNome(borda, texto);
            Assert.Equal("{StaticResource StatePillText}", Attr(textoEl, "Style"));
            Assert.Equal(rotulo, Attr(textoEl, "Text"));
            Assert.True(textoEl.Attribute("FontSize") is null,
                $"{texto} não pode forçar FontSize local: vale o do StatePillText");
            Assert.True(textoEl.Attribute("Foreground") is null,
                $"{texto} não pode forçar Foreground local: a cor vem do estilo da pílula");
        }
    }

    [Fact]
    public void PilulasDinamicas_RefreshTrocaEstiloNaoPincel()
    {
        string ajudante = Corpo(Codigo("MainWindow.History.cs"),
            "private void RefreshSettingsPills()");
        // Fiscal 1001 D4 (rodada 3): a contagem roda sobre o
        // ajudante SEM comentarios (linha // e bloco /* */ fora) —
        // atribuicao comentada nao conta como viva; e o veto de
        // pincel cobre tambem os PONTOS das pilulas dinamicas.
        string vivas = System.Text.RegularExpressions.Regex.Replace(
            ajudante, @"/\*.*?\*/", "",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        // Rodada 4 do Fiscal: cortar cada linha no PRIMEIRO //
        // (nada apos ele executa; nenhum literal deste ajudante
        // contem //, entao o corte e seguro) — linha que comeca
        // com "; //" nao escapa mais pela posicao do comentario.
        vivas = string.Join("\n", vivas.Split('\n')
            .Select(l =>
            {
                int corte = l.IndexOf("//", StringComparison.Ordinal);
                return corte >= 0 ? l[..corte] : l;
            }));
        // Fiscal 1001 rodada 7 (N7): grafia sem espaco (ou com
        // espaco duplo/tab/quebra) ao redor do ponto e do =
        // escapava das cadeias contadas. As contagens rodam sobre
        // o texto NORMALIZADO (espacos colapsados; ponto e =
        // colados na forma unica) — nenhum literal deste ajudante
        // contem ponto ou =, entao a normalizacao e segura aqui.
        vivas = System.Text.RegularExpressions.Regex.Replace(vivas, @"\s+", " ");
        vivas = System.Text.RegularExpressions.Regex.Replace(vivas, @"\s*\.\s*", ".");
        // Revisão externa (Codex) furo C: as ORIGENS dos dois
        // booleanos não eram fixadas — trocar ChkSentinel por
        // ChkLowMode (e vice-versa) invertia os estados das
        // pílulas com a guarda verde (este arquivo nem mencionava
        // os dois CheckBox). A captura roda AQUI, antes da
        // normalização do '=' abaixo (que desdobraria o '==' das
        // origens): neste texto cada linha de origem tem de
        // aparecer exatamente 1 vez.
        string origens = vivas;
        vivas = System.Text.RegularExpressions.Regex.Replace(vivas, @"\s*=\s*", " = ");
        foreach (string linha in new[]
        {
            "PillSentinel.Style = (Style)FindResource(sentinel ? \"StatePillOk\" : \"StatePillNeutral\")",
            "PillSentinelDot.Style = (Style)FindResource(sentinel ? \"StatePillDotOk\" : \"StatePillDotNeutral\")",
            "PillLow.Style = (Style)FindResource(low ? \"StatePillOk\" : \"StatePillNeutral\")",
            "PillLowDot.Style = (Style)FindResource(low ? \"StatePillDotOk\" : \"StatePillDotNeutral\")",
        })
            Assert.Equal(1, vivas.Split(linha).Length - 1);
        foreach (string origem in new[]
        {
            "bool sentinel = ChkSentinel.IsChecked == true",
            "bool low = ChkLowMode.IsChecked == true",
        })
            Assert.Equal(1, origens.Split(origem).Length - 1);
        // Revisão externa (Codex) furo B: as contagens acima
        // medem PRESENÇA textual, não ALCANCABILIDADE — embrulhar
        // as 4 atribuições num bloco morto (if (false) { ... })
        // mantinha cada cadeia contada 1 vez e a guarda verde sem
        // nada executar. Duas travas novas: (1) cada uma das 4
        // cadeias mora no NÍVEL SUPERIOR do corpo do método —
        // profundidade de chaves 1 a partir da chave do método,
        // sobre o mesmo texto vivo normalizado; (2) veto seco à
        // condição morta literal no ajudante inteiro, em qualquer
        // grafia de espaços (a busca roda sobre o ajudante sem
        // NENHUM espaço, então if(false, if (false e quebras de
        // linha no meio caem na mesma cadeia).
        foreach (string linha in new[]
        {
            "PillSentinel.Style = (Style)FindResource(sentinel ? \"StatePillOk\" : \"StatePillNeutral\")",
            "PillSentinelDot.Style = (Style)FindResource(sentinel ? \"StatePillDotOk\" : \"StatePillDotNeutral\")",
            "PillLow.Style = (Style)FindResource(low ? \"StatePillOk\" : \"StatePillNeutral\")",
            "PillLowDot.Style = (Style)FindResource(low ? \"StatePillDotOk\" : \"StatePillDotNeutral\")",
        })
        {
            int pos = vivas.IndexOf(linha, StringComparison.Ordinal);
            Assert.True(pos >= 0, linha);
            int prof = 0;
            for (int j = 0; j < pos; j++)
            {
                if (vivas[j] == '{') prof++;
                else if (vivas[j] == '}') prof--;
            }
            Assert.Equal(1, prof);
        }
        string semEspacos = System.Text.RegularExpressions.Regex.Replace(
            ajudante, @"\s+", "");
        Assert.DoesNotContain("if(false", semEspacos);
        Assert.DoesNotContain("while(false", semEspacos);
        // Fiscal 1001 rodada 4 (N4): presenca nao basta — EXCLUSIVIDADE.
        // Uma segunda atribuicao de Style a qualquer uma das quatro
        // pecas (ex.: forcando o neutro no fim do ajudante) anulava a
        // troca com a guarda verde; o prefixo de cada alvo conta 1.
        foreach (string alvo in new[]
        {
            "PillSentinel.Style =", "PillSentinelDot.Style =",
            "PillLow.Style =", "PillLowDot.Style =",
        })
            Assert.Equal(1, vivas.Split(alvo).Length - 1);
        // Fiscal 1001 rodada 13 (N13): delegacao para metodo
        // vizinho FORA do ajudante (mesmo arquivo, mesma classe
        // parcial) escapava de todas as contagens — o recorte do
        // ajudante nao mede o que ele CHAMA. As contagens das
        // cadeias completas e dos prefixos dos quatro alvos sao
        // estendidas para alem do ajudante, com o mesmo processo
        // de limpeza e normalizacao. O total de ".Style =" NAO e
        // estendido: o arquivo real tem 7 (outros alvos), ele
        // fica no recorte do ajudante.
        // Fiscal 1001 rodada 14 (N14): a delegacao para OUTRO
        // arquivo da mesma classe parcial (ex.: o metodo
        // sabotador em MainWindow.Update.cs) escapava do recorte
        // de um arquivo so. O recorte estendido e o CONJUNTO dos
        // arquivos da classe parcial MainWindow, derivados por
        // PADRAO DE NOME (MainWindow.*.cs — inclui o
        // MainWindow.xaml.cs e os MainWindow.<Parte>.cs), nao
        // lista fixa: arquivo parcial novo entra sozinho na
        // conta. Sem falso positivo, conferido: no conjunto real
        // cada alvo aparece exatamente 1 vez (so no ajudante) e
        // zero nos demais arquivos parciais.
        string conjuntoBruto = string.Join("\n",
            Directory.GetFiles(Raiz, "MainWindow.*.cs")
                .OrderBy(c => c, StringComparer.Ordinal)
                .Select(c => File.ReadAllText(c)));
        string arquivoVivo = conjuntoBruto;
        arquivoVivo = System.Text.RegularExpressions.Regex.Replace(
            arquivoVivo, @"/\*.*?\*/", "",
            System.Text.RegularExpressions.RegexOptions.Singleline);
        arquivoVivo = string.Join("\n", arquivoVivo.Split('\n')
            .Select(l =>
            {
                int corte = l.IndexOf("//", StringComparison.Ordinal);
                return corte >= 0 ? l[..corte] : l;
            }));
        arquivoVivo = System.Text.RegularExpressions.Regex.Replace(arquivoVivo, @"\s+", " ");
        arquivoVivo = System.Text.RegularExpressions.Regex.Replace(arquivoVivo, @"\s*\.\s*", ".");
        arquivoVivo = System.Text.RegularExpressions.Regex.Replace(arquivoVivo, @"\s*=\s*", " = ");
        foreach (string linha in new[]
        {
            "PillSentinel.Style = (Style)FindResource(sentinel ? \"StatePillOk\" : \"StatePillNeutral\")",
            "PillSentinelDot.Style = (Style)FindResource(sentinel ? \"StatePillDotOk\" : \"StatePillDotNeutral\")",
            "PillLow.Style = (Style)FindResource(low ? \"StatePillOk\" : \"StatePillNeutral\")",
            "PillLowDot.Style = (Style)FindResource(low ? \"StatePillDotOk\" : \"StatePillDotNeutral\")",
        })
            Assert.Equal(1, arquivoVivo.Split(linha).Length - 1);
        foreach (string alvo in new[]
        {
            "PillSentinel.Style =", "PillSentinelDot.Style =",
            "PillLow.Style =", "PillLowDot.Style =",
        })
            Assert.Equal(1, arquivoVivo.Split(alvo).Length - 1);
        // Fiscal 1001 rodada 6 (N6): apelido local (Border a1 =
        // PillSentinel; a1.Style = ...) escapava das contagens
        // nomeadas — defesa em profundidade: o ajudante inteiro
        // tem exatamente 4 atribuicoes ".Style =", uma por peca.
        Assert.Equal(4, vivas.Split(".Style =").Length - 1);
        Assert.DoesNotContain("PillOkSoft", ajudante);
        Assert.DoesNotContain("GlassFloating", ajudante);
        Assert.DoesNotContain("PillSentinel.Background", ajudante);
        Assert.DoesNotContain("PillLow.Background", ajudante);
        Assert.DoesNotContain("PillSentinelDot.Background", ajudante);
        Assert.DoesNotContain("PillLowDot.Background", ajudante);
        Assert.DoesNotContain("PillSentinelText.Foreground", ajudante);
        Assert.DoesNotContain("PillLowText.Foreground", ajudante);
        Assert.DoesNotContain("new SolidColorBrush", ajudante);
        // Fiscal 1001 rodada 5 (N5): Style e fachada de
        // SetValue(StyleProperty) — gravar a propriedade por essa
        // via anulava a troca com a guarda verde. O ajudante real
        // nao usa nenhum dos dois: veto seco, sem falso positivo.
        Assert.DoesNotContain("SetValue", ajudante);
        Assert.DoesNotContain("StyleProperty", ajudante);
        // Fiscal 1001 rodada 8 (N8): sombreamento de recurso —
        // gravar Resources["StatePillOk"] = neutro dentro do
        // ajudante faria o FindResource devolver o objeto errado
        // com as 4 atribuicoes intactas. O ajudante real nao
        // escreve recurso nenhum: veto seco (largo, ver abaixo).
        // Rodada 9 do Fiscal (N9): apelido do dicionario
        // (var sombra = Resources; sombra[...] = ...) escapava
        // dos vetos por grafia — o veto e a PALAVRA inteira.
        // Sem falso positivo: o ajudante real nao contem
        // "Resources" (so FindResource/PillResource, singular).
        Assert.DoesNotContain("Resources", ajudante);
        // Fiscal 1001 rodada 10 (N10): reflexao — gravar o Style
        // via GetProperty("Style").SetMethod.Invoke escapava de
        // todas as contagens e vetos. O ajudante real nao usa
        // reflexao nenhuma: veto seco as tres cadeias.
        Assert.DoesNotContain("GetProperty", ajudante);
        Assert.DoesNotContain("SetMethod", ajudante);
        Assert.DoesNotContain("Invoke(", ajudante);
        // Fiscal 1001 rodada 11 (N11): delegado gravador montado
        // por arvore de expressao compilada (Expression.Property +
        // Assign + Lambda.Compile) chamava o acessor de escrita
        // do Style sem nenhuma das cadeias vetadas. O ajudante
        // real nao usa expressao nenhuma: veto seco as tres.
        Assert.DoesNotContain("Expression", ajudante);
        Assert.DoesNotContain("Assign(", ajudante);
        Assert.DoesNotContain("Compile(", ajudante);
        // Fiscal 1001 rodada 12 (N12): sobrescrita pelo canal de
        // valor corrente — SetCurrentValue com o identificador
        // resolvido por DependencyPropertyDescriptor.FromName
        // mudava o valor efetivo do Style sem nenhuma cadeia
        // vetada. O ajudante real nao usa esse canal: veto seco.
        Assert.DoesNotContain("SetCurrentValue", ajudante);
        Assert.DoesNotContain("FromName", ajudante);
        Assert.DoesNotContain("DependencyPropertyDescriptor", ajudante);
        // Fiscal 1001 rodada 15 (N15): delegacao para outro
        // arquivo parcial pelo canal de propriedade de
        // dependencia (SetValue(StyleProperty, ...) no metodo
        // chamado) escapava porque as rodadas 13/14 estenderam
        // so as CONTAGENS — os vetos nunca sairam do ajudante, e
        // esse canal nao produz nenhuma cadeia contada. Os vetos
        // sao estendidos ao texto bruto do CONJUNTO parcial, mas
        // SO no subconjunto com ocorrencia ZERO medida no
        // conjunto real (sem falso positivo): a pedra-chave
        // StyleProperty (todo canal por propriedade de
        // dependencia precisa dela ou de FromName/
        // DependencyPropertyDescriptor), os 6 vetos de pincel
        // das pecas nomeadas, GlassFloating, Resources,
        // GetProperty, SetMethod, SetCurrentValue, FromName,
        // DependencyPropertyDescriptor, Expression, Assign( e
        // Compile(. NAO estendidos, por falso positivo medido no
        // conjunto real: SetValue (2 legitimos em
        // MainWindow.Integ.cs), Invoke( (17 legitimos de
        // Dispatcher), new SolidColorBrush (4 legitimos) e
        // PillOkSoft (3 legitimos em MainWindow.Dash.cs) — esses
        // seguem no recorte do ajudante, e fora dele ficam
        // cobertos pelas cadeias-companheiras estendidas.
        Assert.DoesNotContain("StyleProperty", conjuntoBruto);
        Assert.DoesNotContain("PillSentinel.Background", conjuntoBruto);
        Assert.DoesNotContain("PillLow.Background", conjuntoBruto);
        Assert.DoesNotContain("PillSentinelDot.Background", conjuntoBruto);
        Assert.DoesNotContain("PillLowDot.Background", conjuntoBruto);
        Assert.DoesNotContain("PillSentinelText.Foreground", conjuntoBruto);
        Assert.DoesNotContain("PillLowText.Foreground", conjuntoBruto);
        Assert.DoesNotContain("GlassFloating", conjuntoBruto);
        Assert.DoesNotContain("Resources", conjuntoBruto);
        Assert.DoesNotContain("GetProperty", conjuntoBruto);
        Assert.DoesNotContain("SetMethod", conjuntoBruto);
        Assert.DoesNotContain("SetCurrentValue", conjuntoBruto);
        Assert.DoesNotContain("FromName", conjuntoBruto);
        Assert.DoesNotContain("DependencyPropertyDescriptor", conjuntoBruto);
        Assert.DoesNotContain("Expression", conjuntoBruto);
        Assert.DoesNotContain("Assign(", conjuntoBruto);
        Assert.DoesNotContain("Compile(", conjuntoBruto);
        // Fiscal 1001 rodada 16 (N16): o canal de reflexão por
        // CAMPO/metodo escapava dos vetos estendidos — o sabotador
        // resolve o identificador da propriedade com
        // GetField("Style" + "Property") (a concatenação impede a
        // cadeia contígua "StyleProperty", que segue vetada) ou o
        // acessor com GetMethod("set_Style"), ambos via BindingFlags.
        // Nenhum dos quatro tem ocorrência legítima no conjunto real
        // (medido: zero), então o veto seco se estende aos quatro,
        // no mesmo texto bruto do conjunto parcial. NÃO estendidos,
        // por falso positivo medido: GetValue (11 legítimos) e
        // Invoke( (17 de Dispatcher) — seguem cobertos pelas
        // cadeias-companheiras vetadas acima.
        Assert.DoesNotContain("GetField", conjuntoBruto);
        Assert.DoesNotContain("GetMethod", conjuntoBruto);
        Assert.DoesNotContain("set_Style", conjuntoBruto);
        Assert.DoesNotContain("BindingFlags", conjuntoBruto);
    }

    [Fact]
    public void LinhaDeEstadoDaAtualizacao_Degrau13()
    {
        XElement pagina = Pagina();
        XElement status = PorNome(pagina, "UpdateStatusText");
        Assert.Equal("13", Attr(status, "FontSize"));
        Assert.Equal("{DynamicResource Muted}", Attr(status, "Foreground"));
        XElement ponto = PorNome(pagina, "UpdateStatusDot");
        Assert.Equal("●", Attr(ponto, "Text"));
        Assert.Equal("13", Attr(ponto, "FontSize"));
        Assert.Equal("{DynamicResource Success}", Attr(ponto, "Foreground"));
        // O ponto e o status são irmãos no mesmo StackPanel da linha.
        Assert.Same(ponto.Parent, status.Parent);
    }

    [Fact]
    public void Rodape_Nomeado12Faint()
    {
        XElement pagina = Pagina();
        XElement rodape = PorNome(pagina, "SettingsFootNote");
        Assert.Equal("12", Attr(rodape, "FontSize"));
        Assert.Equal("{DynamicResource Faint}", Attr(rodape, "Foreground"));
        Assert.Equal("0,26,0,0", Attr(rodape, "Margin"));
        // Fiscal 1001 D6: texto INTEGRAL (as duas frases) e posicao —
        // o rodape e o ultimo TextBlock da pagina, depois dos cartoes.
        Assert.Equal(
            "Tudo fica neste PC, sem telemetria externa. Cada mudança vale na hora e é lembrada na próxima abertura.",
            Attr(rodape, "Text"));
        XElement ultimo = pagina.Descendants(Xaml + "TextBlock").Last();
        Assert.Same(rodape, ultimo);
    }

    [Fact]
    public void Verificar_CaixaSentencaNoXamlENosTresSetActionState()
    {
        XElement botao = PorNome(Pagina(), "BtnCheckUpdate");
        Assert.Equal("Verificar atualização", Attr(botao, "Content"));
        Assert.Equal("{StaticResource OutlineButton}", Attr(botao, "Style"));
        Assert.Equal("BtnCheckUpdate_Click", Attr(botao, "Click"));
        Assert.Equal("Verificar atualização do RESET EXPLODE agora",
            Attr(botao, "AutomationProperties.Name"));

        string upd = Codigo("MainWindow.Update.cs");
        Assert.DoesNotContain("\"VERIFICAR ATUALIZAÇÃO\"", upd);
        Assert.Equal(3, upd.Split("\"Verificar atualização\"").Length - 1);
        // As três ocorrências são o rótulo de repouso de SetActionState
        // do BtnCheckUpdate (abertura, transição p/ download, finally),
        // nesta ordem no arquivo.
        int anterior = -1;
        for (int k = 0; k < 3; k++)
        {
            int pos = upd.IndexOf(
                "SetActionState(BtnCheckUpdate,", anterior + 1,
                StringComparison.Ordinal);
            Assert.True(pos > anterior, "SetActionState(BtnCheckUpdate) #" + k);
            int rotulo = upd.IndexOf("\"Verificar atualização\"",
                pos, StringComparison.Ordinal);
            int seguinte = upd.IndexOf("SetActionState(", pos + 1,
                StringComparison.Ordinal);
            Assert.True(rotulo > pos && (seguinte < 0 || rotulo < seguinte),
                "o rótulo de repouso em caixa-sentença precisa morar na chamada #" + k);
            anterior = pos;
        }
    }
}
