using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 3C-F3 (o FLUXO NA TELA): a oferta,
/// os textos de resultado e a remoção como FUNÇÕES PURAS do
/// estado verificado, em ShellPresentation (o lugar das frases
/// da casca) — desenho em hidden_files/servico-sensores/
/// DESENHO-3C-FINAL.md (§3.2, §3.3 e §4 fatia 3C-F3). A prova
/// NÃO toca XAML além da estrutura que fixa abaixo, NÃO chama
/// SCM, NÃO eleva e NÃO instala nada: o PC do Gabriel fica
/// intocado e tudo é provado em processo.
///
/// Contrato que esta guarda fixa (escolhas registradas no
/// checkpoint, onde o desenho não fixava nome nem formato):
/// - ShellPresentation ganha, todos internos e estáticos:
///   - o enum ANINHADO SensorServiceOfferKind { None,
///     InstallPawnIo, InstallService, RepairService } (molde do
///     OverlayStatusKind, que já mora aninhado na apresentação);
///   - SensorServiceOfferKindFor(SensorServiceStatus, bool
///     pawnIoInstalled): a OFERTA certa por estado verificado —
///     NotInstalled ⇒ InstallService; Stopped ⇒ RepairService;
///     Running ⇒ None (a CPU já vem pelo serviço, nenhuma oferta
///     de instalação). Sem o PawnIO, a oferta principal é
///     InstallPawnIo em qualquer estado sem serviço lendo: é a
///     peça que destrava primeiro (fase A do §3.2, pela
///     instância comum) e o texto dela NÃO promete CPU lendo
///     antes de as duas peças existirem;
///   - SensorServiceOfferText(SensorServiceOfferKind) ⇒
///     (string Title, string Text) (molde do VolumeArrived):
///     None ⇒ ("", ""); InstallService explica o que instala
///     (cópia em Arquivos de Programas, serviço que roda com o
///     Windows como SYSTEM, remoção em Ajustes); RepairService
///     se anuncia como reparo; InstallPawnIo nomeia o PawnIO
///     como primeiro passo ("depois" vem o serviço) e nunca
///     contém "instalado";
///   - SensorServiceStepText(SensorServiceInstallStep): o nome
///     de tela de cada um dos sete passos do plano — não vazio
///     e distinto passo a passo; é ESTE nome que o texto de
///     falha usa, nunca o nome técnico do enum;
///   - SensorServiceInstallResultText(SensorServiceStatus,
///     bool loteFrescoDoServico, SensorServiceInstallReport):
///     o texto DEPOIS da tentativa, função pura do estado
///     verificado e do relatório REAL do executor (fatia
///     3C-F2). Sucesso ("instalado" + a CPU lendo sem abrir
///     como administrador) SÓ existe para relatório limpo
///     (Succeeded) E Running E lote fresco pelo pipe — qualquer
///     outra combinação é pendência honesta por estado (Running
///     sem lote fresco: "ainda não respondeu"; Stopped:
///     "parado"; NotInstalled: "não está registrado"), nenhuma
///     contendo "instalado". Relatório com FailedStep ⇒ o texto
///     nomeia a etapa pelo SensorServiceStepText e traz o
///     FailureReason dela; relatório com RefusalReason ⇒ o
///     texto traz o motivo da recusa, verbatim;
///   - SensorServiceRemovalOffered(SensorServiceStatus) ⇒ bool:
///     a remoção só é ofertada em Ajustes quando o serviço
///     EXISTE (Stopped ou Running); NotInstalled ⇒ nenhuma
///     oferta de remoção.
/// - Pureza por construção: ShellPresentation segue estática e
///   SEM campos declarados (nenhum estado escondido), e as
///   assinaturas acima só recebem estado verificado (estado do
///   serviço, PawnIO presente?, lote fresco?, relatório) —
///   nenhum texto de sucesso é alcançável a partir de estado
///   não verificado, o que a matriz desta guarda enumera.
/// - Fonte (molde das guardas de rodízio da casa): o executor só
///   é chamado de dentro dos handlers de clique — o corpo de
///   BtnFixCpuSensors_Click oferece o serviço pelo token
///   InstallSensorService, MANTÉM alcançáveis o elevar-desta-vez
///   (ReadCpuSensors) e a oferta atual do PawnIO pelo winget
///   (namazso.PawnIO), decide pelo Privilege.IsElevated (o
///   clique repetido já elevado é quem executa) e mostra o
///   resultado pelo SensorServiceInstallResultText; em Ajustes,
///   o botão BtnRemoveSensorService (na PageSettings) chama
///   BtnRemoveSensorService_Click, que usa o token
///   RemoveSensorService, o ExecuteRemove elevado e a oferta
///   pura SensorServiceRemovalOffered pra visibilidade. Fora
///   desses dois corpos, MainWindow.xaml.cs NÃO menciona o
///   executor — em especial o aviso do contexto pendente na
///   abertura segue sendo só aviso ("repita a ação para
///   continuar"): a instância elevada NUNCA executa ao abrir.
/// </summary>
public sealed class ServicoSensoresFluxoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private const string MotivoDaCriacao = "motivo simulado da criação";
    private const string MotivoDaRecusa = "motivo simulado de recusa";

    // ---------- relatórios construídos (o tipo real da 3C-F2) ----------

    private static SensorServiceInstallReport RelatorioSucesso() => new(
        new[]
        {
            new SensorServiceStepOutcome(SensorServiceInstallStep.CopyServiceBinary, true, null),
            new SensorServiceStepOutcome(SensorServiceInstallStep.CreateService, true, null),
            new SensorServiceStepOutcome(SensorServiceInstallStep.StartService, true, null),
        },
        FailedStep: null, RefusalReason: null);

    private static SensorServiceInstallReport RelatorioFalha() => new(
        new[]
        {
            new SensorServiceStepOutcome(SensorServiceInstallStep.CopyServiceBinary, true, null),
            new SensorServiceStepOutcome(SensorServiceInstallStep.CreateService, false, MotivoDaCriacao),
        },
        SensorServiceInstallStep.CreateService, RefusalReason: null);

    private static SensorServiceInstallReport RelatorioRecusa() => new(
        Array.Empty<SensorServiceStepOutcome>(), FailedStep: null, MotivoDaRecusa);

    // ---------- 1. a oferta certa por estado verificado ----------

    // NotInstalled ⇒ INSTALAR; Stopped ⇒ REPARAR; Running ⇒
    // NENHUMA oferta de instalação (a CPU já vem pelo serviço).
    // Sem PawnIO, a oferta principal é o PawnIO — a peça que
    // destrava primeiro, pela instância comum (duas fases).
    [Fact]
    public void OfertaPorEstado_InstalaReparaOuNenhuma_PawnIoDestravPrimeiro()
    {
        Assert.Equal(
            ShellPresentation.SensorServiceOfferKind.InstallService,
            ShellPresentation.SensorServiceOfferKindFor(
                SensorServiceStatus.NotInstalled, pawnIoInstalled: true));
        Assert.Equal(
            ShellPresentation.SensorServiceOfferKind.RepairService,
            ShellPresentation.SensorServiceOfferKindFor(
                SensorServiceStatus.Stopped, pawnIoInstalled: true));
        Assert.Equal(
            ShellPresentation.SensorServiceOfferKind.None,
            ShellPresentation.SensorServiceOfferKindFor(
                SensorServiceStatus.Running, pawnIoInstalled: true));
        Assert.Equal(
            ShellPresentation.SensorServiceOfferKind.None,
            ShellPresentation.SensorServiceOfferKindFor(
                SensorServiceStatus.Running, pawnIoInstalled: false));
        Assert.Equal(
            ShellPresentation.SensorServiceOfferKind.InstallPawnIo,
            ShellPresentation.SensorServiceOfferKindFor(
                SensorServiceStatus.NotInstalled, pawnIoInstalled: false));
        Assert.Equal(
            ShellPresentation.SensorServiceOfferKind.InstallPawnIo,
            ShellPresentation.SensorServiceOfferKindFor(
                SensorServiceStatus.Stopped, pawnIoInstalled: false));
    }

    // ---------- 2. os textos da oferta ----------

    // Instalar: o texto diz O QUE instala (a cópia em Arquivos
    // de Programas), COMO roda (serviço do Windows, como
    // SYSTEM) e COMO sai (remoção em Ajustes) — o texto claro
    // do MAPA §2.3, antes de qualquer clique.
    [Fact]
    public void OfertaInstalar_TextoExplicaOQueInstalaComoRodaEComoRemove()
    {
        var (title, text) = ShellPresentation.SensorServiceOfferText(
            ShellPresentation.SensorServiceOfferKind.InstallService);

        Contem("Instalar", title);
        Contem("Arquivos de Programas", text);
        Contem("SYSTEM", text);
        Contem("Ajustes", text);
    }

    // Reparar: anuncia reparo e tem corpo — nunca recria nem
    // promete instalação nova.
    [Fact]
    public void OfertaReparar_TituloDeReparoETextoNaoVazio()
    {
        var (title, text) = ShellPresentation.SensorServiceOfferText(
            ShellPresentation.SensorServiceOfferKind.RepairService);

        Contem("Reparar", title);
        Assert.False(string.IsNullOrWhiteSpace(text));
    }

    // PawnIO primeiro: o texto nomeia o PawnIO como o passo de
    // agora e o serviço como o de depois — e NÃO promete CPU
    // lendo nem fala em "instalado": sem as duas peças, nada de
    // conclusão.
    [Fact]
    public void OfertaPawnIo_PrimeiroPassoSemPromessaDeCpu()
    {
        var (title, text) = ShellPresentation.SensorServiceOfferText(
            ShellPresentation.SensorServiceOfferKind.InstallPawnIo);

        Contem("PawnIO", title);
        Contem("PawnIO", text);
        Contem("depois", text);
        Contem("serviço", text);
        NaoContem("instalado", text);
    }

    // Sem oferta (Running): sem título e sem texto — a tela não
    // inventa oferta onde o serviço já entrega.
    [Fact]
    public void OfertaNenhuma_TituloETextoVazios()
    {
        var oferta = ShellPresentation.SensorServiceOfferText(
            ShellPresentation.SensorServiceOfferKind.None);

        Assert.Equal("", oferta.Title);
        Assert.Equal("", oferta.Text);
    }

    // ---------- 3. o nome de tela de cada passo ----------

    // Os sete passos do plano têm nome de tela próprio: nenhum
    // vazio e nenhum repetido — é este nome que a falha mostra.
    [Fact]
    public void PassosDoPlano_TextosDeTelaDistintosENaoVazios()
    {
        var textos = new HashSet<string>(StringComparer.Ordinal);
        foreach (SensorServiceInstallStep step in Enum.GetValues<SensorServiceInstallStep>())
        {
            string texto = ShellPresentation.SensorServiceStepText(step);
            Assert.False(string.IsNullOrWhiteSpace(texto),
                "passo sem nome de tela: " + step);
            Assert.True(textos.Add(texto),
                "nome de tela repetido entre passos: " + texto);
        }
        Assert.Equal(7, textos.Count);
    }

    // ---------- 4. o texto de resultado: sucesso só com prova ----------

    // A matriz inteira: estados × lote fresco × relatório. O
    // texto de sucesso ("instalado" + lendo sem administrador)
    // aparece em UMA célula só — relatório limpo, Running e
    // lote fresco. Falha e recusa nomeiam o que houve em
    // qualquer célula; pendência por estado nunca conclui
    // "instalado".
    [Fact]
    public void Resultado_SucessoSoNaCelulaVerificada_MatrizInteira()
    {
        SensorServiceInstallReport[] relatorios =
            { RelatorioSucesso(), RelatorioFalha(), RelatorioRecusa() };
        SensorServiceStatus[] estados =
        {
            SensorServiceStatus.NotInstalled,
            SensorServiceStatus.Stopped,
            SensorServiceStatus.Running,
        };

        foreach (SensorServiceInstallReport relatorio in relatorios)
        foreach (SensorServiceStatus estado in estados)
        foreach (bool loteFresco in new[] { false, true })
        {
            string texto = ShellPresentation.SensorServiceInstallResultText(
                estado, loteFresco, relatorio);
            Assert.False(string.IsNullOrWhiteSpace(texto));

            if (relatorio.RefusalReason is not null)
            {
                Assert.Contains(MotivoDaRecusa, texto);
                continue;
            }
            if (relatorio.FailedStep is not null)
            {
                Contem(
                    ShellPresentation.SensorServiceStepText(
                        SensorServiceInstallStep.CreateService),
                    texto);
                Assert.Contains(MotivoDaCriacao, texto);
                continue;
            }

            bool celulaVerificada =
                estado == SensorServiceStatus.Running && loteFresco;
            if (celulaVerificada)
            {
                Contem("instalado", texto);
                Contem("sem abrir como administrador", texto);
            }
            else
            {
                NaoContem("instalado", texto);
            }
        }
    }

    // Pendência honesta por estado, com relatório limpo: o
    // texto diz o que falta, no nome do estado — Running sem
    // lote fresco é pipe mudo ("ainda não respondeu"), Stopped
    // é serviço parado, NotInstalled é serviço que não aparece
    // registrado. Nenhum conclui "instalado".
    [Fact]
    public void Resultado_PendenciaPorEstado_NomeiaOFaltaSemConcluir()
    {
        SensorServiceInstallReport sucesso = RelatorioSucesso();

        string rodandoMudo = ShellPresentation.SensorServiceInstallResultText(
            SensorServiceStatus.Running, loteFrescoDoServico: false, sucesso);
        Contem("ainda não respondeu", rodandoMudo);
        NaoContem("instalado", rodandoMudo);

        string parado = ShellPresentation.SensorServiceInstallResultText(
            SensorServiceStatus.Stopped, loteFrescoDoServico: false, sucesso);
        Contem("parado", parado);
        NaoContem("instalado", parado);

        string ausente = ShellPresentation.SensorServiceInstallResultText(
            SensorServiceStatus.NotInstalled, loteFrescoDoServico: false, sucesso);
        Contem("não está registrado", ausente);
        NaoContem("instalado", ausente);
    }

    // Falha do executor: o texto nomeia a etapa que falhou pelo
    // nome de tela dela e traz o motivo do relatório real —
    // nunca um "deu erro" genérico.
    [Fact]
    public void Resultado_FalhaDoExecutor_NomeiaEtapaEMotivoDoRelatorio()
    {
        string texto = ShellPresentation.SensorServiceInstallResultText(
            SensorServiceStatus.NotInstalled, loteFrescoDoServico: false,
            RelatorioFalha());

        Contem(
            ShellPresentation.SensorServiceStepText(
                SensorServiceInstallStep.CreateService),
            texto);
        Assert.Contains(MotivoDaCriacao, texto);
    }

    // Recusa do executor (o PawnIO no plano elevado, §3.2): o
    // texto mostra o motivo da recusa como ele veio.
    [Fact]
    public void Resultado_RecusaDoExecutor_MostraOMotivoVerbatim()
    {
        string texto = ShellPresentation.SensorServiceInstallResultText(
            SensorServiceStatus.NotInstalled, loteFrescoDoServico: false,
            RelatorioRecusa());

        Assert.Contains(MotivoDaRecusa, texto);
    }

    // ---------- 5. a remoção em Ajustes ----------

    // A remoção só é ofertada quando o serviço EXISTE: Stopped
    // ou Running ⇒ sim; NotInstalled ⇒ nenhuma oferta.
    [Fact]
    public void Remocao_OfertadaSoQuandoOServicoExiste()
    {
        Assert.False(ShellPresentation.SensorServiceRemovalOffered(
            SensorServiceStatus.NotInstalled));
        Assert.True(ShellPresentation.SensorServiceRemovalOffered(
            SensorServiceStatus.Stopped));
        Assert.True(ShellPresentation.SensorServiceRemovalOffered(
            SensorServiceStatus.Running));
    }

    // ---------- 6. pureza por reflexão/assinatura ----------

    // Os textos são funções puras do estado: ShellPresentation
    // segue estática e SEM campo declarado (nenhum estado
    // escondido decide texto), o enum da oferta é o aninhado
    // com exatamente os quatro membros, e cada função nova é
    // estática, interna e declarada, recebendo SÓ estado
    // verificado nas assinaturas do contrato.
    [Fact]
    public void Superficie_TextosPurosDoEstadoPorReflexao()
    {
        Type shell = typeof(ShellPresentation);
        Assert.True(shell.IsAbstract);
        Assert.True(shell.IsSealed);
        Assert.Empty(shell.GetFields(
            BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.DeclaredOnly));

        Type kind = typeof(ShellPresentation.SensorServiceOfferKind);
        Assert.True(kind.IsEnum);
        Assert.Equal(typeof(ShellPresentation), kind.DeclaringType);
        string[] membros = Enum.GetNames(kind);
        Array.Sort(membros);
        Assert.Equal(
            new[] { "InstallPawnIo", "InstallService", "None", "RepairService" },
            membros);

        MethodInfo oferta = MetodoDeclarado(shell, "SensorServiceOfferKindFor");
        Assert.True(oferta.IsStatic);
        Assert.True(oferta.IsAssembly);
        Assert.Equal(kind, oferta.ReturnType);
        Assert.Equal(
            new[] { typeof(SensorServiceStatus), typeof(bool) },
            Array.ConvertAll(oferta.GetParameters(), p => p.ParameterType));

        MethodInfo textoOferta = MetodoDeclarado(shell, "SensorServiceOfferText");
        Assert.True(textoOferta.IsStatic);
        Assert.True(textoOferta.IsAssembly);
        Assert.Equal(typeof((string, string)), textoOferta.ReturnType);
        Assert.Equal(
            new[] { kind },
            Array.ConvertAll(textoOferta.GetParameters(), p => p.ParameterType));

        MethodInfo textoPasso = MetodoDeclarado(shell, "SensorServiceStepText");
        Assert.True(textoPasso.IsStatic);
        Assert.True(textoPasso.IsAssembly);
        Assert.Equal(typeof(string), textoPasso.ReturnType);
        Assert.Equal(
            new[] { typeof(SensorServiceInstallStep) },
            Array.ConvertAll(textoPasso.GetParameters(), p => p.ParameterType));

        MethodInfo resultado = MetodoDeclarado(shell, "SensorServiceInstallResultText");
        Assert.True(resultado.IsStatic);
        Assert.True(resultado.IsAssembly);
        Assert.Equal(typeof(string), resultado.ReturnType);
        Assert.Equal(
            new[]
            {
                typeof(SensorServiceStatus), typeof(bool),
                typeof(SensorServiceInstallReport),
            },
            Array.ConvertAll(resultado.GetParameters(), p => p.ParameterType));

        MethodInfo remocao = MetodoDeclarado(shell, "SensorServiceRemovalOffered");
        Assert.True(remocao.IsStatic);
        Assert.True(remocao.IsAssembly);
        Assert.Equal(typeof(bool), remocao.ReturnType);
        Assert.Equal(
            new[] { typeof(SensorServiceStatus) },
            Array.ConvertAll(remocao.GetParameters(), p => p.ParameterType));
    }

    // ---------- 7. fonte: o fluxo na tela ----------

    // O handler dos sensores (o CORRIGIR do aviso e o
    // BtnDashElevate caem nele): oferece o serviço pelo token
    // InstallSensorService a partir da oferta pura, MANTÉM o
    // elevar-desta-vez (ReadCpuSensors) e a oferta atual do
    // PawnIO pelo winget, decide pelo Privilege.IsElevated —
    // o clique repetido já elevado é quem chama o executor —
    // e mostra o desfecho pelo texto puro de resultado.
    [Fact]
    public void Fonte_Handler_OfereceServicoMantemCaminhosEExecutaElevado()
    {
        string corpo = Corpo(
            Codigo("MainWindow.xaml.cs"),
            "private void BtnFixCpuSensors_Click(object sender, RoutedEventArgs e)");

        Assert.Contains("SensorServiceOfferKindFor", corpo);
        Assert.Contains("AdminAction.InstallSensorService", corpo);
        Assert.Contains("AdminAction.ReadCpuSensors", corpo);
        Assert.Contains("namazso.PawnIO", corpo);
        Assert.Contains("Privilege.IsElevated", corpo);
        Assert.Contains("SensorServiceInstaller.ExecuteInstall", corpo);
        Assert.Contains("SensorServiceInstallResultText", corpo);
    }

    // Ajustes: o botão de remover mora na PageSettings, chama o
    // handler próprio, e o handler usa o token
    // RemoveSensorService, o ExecuteRemove e a decisão elevada;
    // a visibilidade da oferta passa pela função pura.
    [Fact]
    public void Fonte_Ajustes_BotaoRemoverComTokenExecutorEOfertaPura()
    {
        XElement pagina = Pagina();
        XElement botao = pagina.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == "BtnRemoveSensorService");
        Assert.Equal(Xaml + "Button", botao.Name);
        Assert.Equal("BtnRemoveSensorService_Click", Attr(botao, "Click"));

        string fonte = Codigo("MainWindow.xaml.cs");
        string corpo = Corpo(
            fonte,
            "private void BtnRemoveSensorService_Click(object sender, RoutedEventArgs e)");
        Assert.Contains("AdminAction.RemoveSensorService", corpo);
        Assert.Contains("SensorServiceInstaller.ExecuteRemove", corpo);
        Assert.Contains("Privilege.IsElevated", corpo);
        Assert.Contains("SensorServiceRemovalOffered(", fonte);
    }

    // O executor SÓ é alcançável dos dois handlers de clique:
    // fora dos corpos deles, MainWindow.xaml.cs não menciona o
    // executor — nem no construtor, nem no aviso do contexto
    // pendente. A instância elevada NÃO executa ao abrir: o
    // aviso "repita a ação para continuar" segue sendo só
    // aviso (âncora que já vale hoje e não pode regredir).
    [Fact]
    public void Fonte_ExecutorSoNosHandlers_InstanciaElevadaNaoExecutaAoAbrir()
    {
        string fonte = Codigo("MainWindow.xaml.cs");
        Assert.Contains("repita a ação para continuar", fonte);

        string resto = RemoverCorpo(
            RemoverCorpo(fonte,
                "private void BtnFixCpuSensors_Click(object sender, RoutedEventArgs e)"),
            "private void BtnRemoveSensorService_Click(object sender, RoutedEventArgs e)");
        Assert.DoesNotContain("SensorServiceInstaller", resto);
    }

    // ---------- auxiliares ----------

    private static void Contem(string trecho, string texto) =>
        Assert.True(
            texto.Contains(trecho, StringComparison.OrdinalIgnoreCase),
            $"esperava \"{trecho}\" em: {texto}");

    private static void NaoContem(string trecho, string texto) =>
        Assert.False(
            texto.Contains(trecho, StringComparison.OrdinalIgnoreCase),
            $"não esperava \"{trecho}\" em: {texto}");

    private static MethodInfo MetodoDeclarado(Type tipo, string nome)
    {
        MethodInfo? metodo = tipo.GetMethod(nome,
            BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Instance | BindingFlags.Static
            | BindingFlags.DeclaredOnly);
        Assert.NotNull(metodo);
        return metodo!;
    }

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSettings");

    private static string Attr(XElement e, string nome) =>
        e.Attribute(nome)?.Value ?? "";

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    // O corpo { ... } de um método, por casamento de chaves a
    // partir da assinatura (o molde das guardas de Ajustes).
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

    // A fonte SEM o corpo de um método (da assinatura ao fecha-
    // chaves correspondente): o que sobra é onde o executor
    // NÃO pode aparecer.
    private static string RemoverCorpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0)
                return fonte[..i] + fonte[(j + 1)..];
        }
        throw new InvalidOperationException(assinatura);
    }
}
