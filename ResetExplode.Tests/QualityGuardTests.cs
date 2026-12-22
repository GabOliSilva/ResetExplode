using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas de qualidade: async void só em manipulador de evento (exceção
/// fora dele derrubava o programa) e teto de catch silencioso, que só pode
/// diminuir — falha nova precisa de log ou tratamento.
/// </summary>
public sealed class QualityGuardTests
{
    private static string[] Fontes() =>
        Directory.GetFiles(GuardasContencaoTests.RaizPublica(), "*.cs");

    [Fact]
    public void AsyncVoid_SoEmManipuladorDeEvento()
    {
        foreach (string file in Fontes())
            foreach (string line in File.ReadLines(file))
                if (line.Contains("async void", StringComparison.Ordinal))
                    Assert.Contains("object sender", line);
    }

    [Fact]
    public void CatchSilencioso_NaoCresce()
    {
        // Conta toda grafia de silêncio: catch nu, tipado vazio e só com
        // comentário. O restante é sonda/dispose/cancelamento legítimo e
        // documentado no código; falha nova precisa de log ou tratamento.
        int total = Fontes().Sum(f =>
            Regex.Matches(File.ReadAllText(f),
                @"catch\s*(\([^)]*\))?(\s*when\s*\([^)]*\))?\s*\{\s*(//[^\n]*|/\*.*?\*/)?\s*\}",
                RegexOptions.Singleline).Count);
        Assert.True(total <= 21, $"catch silencioso cresceu para {total} (teto 21)");
    }

    [Fact]
    public void CatchComRetornoSilencioso_NaoCresce()
    {
        // catch { return ...; } também mascara falha (a guarda de catch
        // vazio não via). O restante é sonda legítima documentada
        // (processo que some, janela segura, conversão WMI); falha nova
        // precisa de log ou tratamento. Código de saída ilegível nunca
        // vira 0 = sucesso.
        int total = Fontes().Sum(f =>
            Regex.Matches(File.ReadAllText(f),
                @"catch\s*\{\s*(?:return\b[^;]*;|[A-Za-z_][\w.]*\s*=[^;]*;)\s*\}").Count);
        Assert.True(total <= 12,
            $"catch com retorno silencioso cresceu para {total} (teto 12)");
        string processo = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "ExternalProcess.cs"));
        Assert.DoesNotContain("timedOut ? -1 : 0", processo);
        Assert.Contains("tratado como falha", processo);
    }

    [Fact]
    public void FalhaRealMascarada_DeixaRegistro()
    {
        // Falhas que antes sumiam sem pista (cache corrompido, JSON da
        // release, fluxo de rede morto, sessão de iluminação, winget órfão
        // após cancelamento) precisam continuar deixando registro.
        (string Arquivo, string Trecho)[] esperados =
        {
            ("HowManyFpsClient.cs", "Cache de FPS ilegível"),
            ("CorsairSdkInstaller.cs", "release do SDK Corsair ilegível"),
            ("NetworkTest.cs", "Um fluxo do teste de velocidade falhou"),
            ("LightBackends.cs", "Falha ao assumir dispositivo no OpenRGB"),
            ("LightBackends.cs", "Falha ao enviar cores ao OpenRGB"),
            ("LightBackends.cs", "Falha ao abrir sessão Razer Chroma"),
            ("ExternalProcess.cs", "após timeout/cancelamento"),
            ("DiskBench.cs", "Nenhuma unidade pôde ser lida"),
            ("DiskBench.cs", "apagar o arquivo de teste do benchmark de disco"),
            ("MemoryBench.cs", "apagar a pasta de teste do benchmark de memória"),
            ("MakerDrivers.cs", "apagar os drivers temporários após o pnputil"),
            ("CorsairSdkInstaller.cs", "apagar a pasta temporária do SDK Corsair"),
            ("LightBackends.cs", "Falha ao encerrar a sessão Razer Chroma"),
            ("CorsairSdk.cs", "Falha ao desconectar do iCUE"),
            ("GpuRtBench.cs", "drenar a fila da GPU no benchmark RT"),
            ("MainWindow.Integ.cs", "parar a iluminação no fechamento"),
        };
        foreach (var (arquivo, trecho) in esperados)
            Assert.Contains(trecho, File.ReadAllText(
                Path.Combine(GuardasContencaoTests.RaizPublica(), arquivo)));
    }

    [Fact]
    public void BenchmarkEOtimizar_ContemFalhaERestauraEstado()
    {
        // Handler async void de benchmark/otimização sem contenção deixava
        // timer rodando, sensores pausados, overlay desligado e botão
        // preso: cada um precisa de catch com log/anúncio e restauração
        // em finally (ou catch que não relança, no bench de CPU).
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        string rt = File.ReadAllText(Path.Combine(raiz, "MainWindow.Rt.cs"));
        foreach (string trecho in new[]
        {
            "Benchmark de GPU falhou fora do tratamento interno",
            "Simulação de jogo falhou.",
            "Benchmark de CPU falhou.",
            "Otimização falhou.",
        })
            Assert.Contains(trecho, janela);
        Assert.Contains("Benchmark de ray tracing falhou fora do tratamento interno", rt);
        Assert.True(Regex.Matches(janela, @"finally\s*\{").Count >= 3,
            "restauração em finally sumiu de benchmark/otimização");
        Assert.Contains("finally", rt);
    }

    [Fact]
    public void MakerELauncher_ContemFalhaERestauraEstado()
    {
        // _makerBusy/_lLoading fora de finally travavam a aba para sempre;
        // Steam/Jogar sem catch falhavam sem status, anúncio nem log.
        string raiz = GuardasContencaoTests.RaizPublica();
        string maker = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        string launcher = File.ReadAllText(Path.Combine(raiz, "MainWindow.Launcher.cs"));
        Assert.True(Regex.Matches(maker, @"finally \{[^}]*MakerBusy\(false\); \}").Count >= 5,
            "MakerBusy(false) precisa estar em finally nos handlers do Maker");
        Assert.Contains("Falha ao reinstalar driver serial", maker);
        Assert.Contains("Falha ao instalar o driver embutido", maker);
        // O catch externo do InstallBundledAsync: falha ao reler a lista
        // depois de instalar não pode escapar sem status/anúncio.
        Assert.Contains("Falha ao concluir a instalação dos drivers embutidos", maker);
        Assert.Contains("Nenhum driver embutido foi instalado.", maker);
        Assert.True(Regex.Matches(launcher, @"finally \{ _lLoading = false; \}").Count >= 2,
            "_lLoading precisa voltar a false em finally");
        Assert.Contains("Falha ao aplicar opções de inicialização da Steam", launcher);
        Assert.Contains("Falha ao iniciar/acompanhar o jogo", launcher);
        Assert.Contains("Falha ao adicionar jogo manual", launcher);
        // Checklist de energia: os 5 handlers delegam para um
        // método contido, com log e anúncio de falha.
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("Falha ao registrar o checklist de energia", oc);
    }

    [Fact]
    public void FalhaQueSoIaParaTela_DeixaRegistro()
    {
        // Catch que mostrava o erro na UI mas não logava perdia stack e
        // contexto: drivers, integração, discos, ETW e consulta NVIDIA/AMD.
        string raiz = GuardasContencaoTests.RaizPublica();
        (string Arquivo, string Trecho)[] esperados =
        {
            ("MainWindow.Driver.cs", "Falha ao verificar drivers de GPU"),
            ("MainWindow.Driver.cs", "Falha no backup de drivers"),
            ("MainWindow.Integ.cs", "Falha na ação do OpenRGB"),
            ("MainWindow.Apps.cs", "Falha ao abrir a Microsoft Store"),
            ("MainWindow.Apps.cs", "Falha ao instalar aplicativo"),
            ("MainWindow.DiskScan.cs", "Falha na verificação de superfície do disco"),
            ("MainWindow.Disks.cs", "Falha no benchmark de disco"),
            ("MainWindow.Disks.cs", "Falha ao gerar o relatório exportado"),
            ("MainWindow.Net.cs", "Falha no teste de rede"),
            ("MainWindow.Startup.cs", "Falha ao listar programas de inicialização"),
            ("MainWindow.Startup.cs", "Falha ao restaurar programa de inicialização"),
            ("MainWindow.History.cs", "Falha ao gravar o CSV da sessão"),
            ("MainWindow.Integ.cs", "Falha geral ao conectar a iluminação"),
            ("AppUpdateSwap.cs", "Marcador de confirmação da atualização ilegível"),
            ("CorsairSdkInstaller.cs", "Pacote do SDK Corsair corrompido"),
            ("MainWindow.Integ.cs", "Falha ao baixar/instalar o SDK Corsair"),
            ("DiskHealth.cs", "Falha geral ao ler a saúde dos discos"),
            ("FrameMonitor.cs", "Sessão ETW de frames parou com erro"),
            ("DriverManager.cs", "Falha ao consultar o driver mais recente na NVIDIA"),
            ("DriverManager.cs", "Falha ao consultar o driver mais recente na AMD"),
            ("LightBackends.cs", "Falha ao enviar cor ao Razer Chroma"),
            ("MainWindow.xaml.cs", "Falha nos alertas de bateria"),
            ("MainWindow.xaml.cs", "Falha nos alertas de disco"),
            ("MainWindow.xaml.cs", "Falha ao buscar estimativas de FPS"),
            ("MainWindow.xaml.cs", "Falha ao listar aplicativos instalados"),
            ("MainWindow.xaml.cs", "Falha ao abrir o instalador do PawnIO pelo winget"),
            ("MainWindow.xaml.cs", "Falha ao abrir os sensores"),
            ("MainWindow.xaml.cs", "Falha ao remover registros USB"),
            ("MainWindow.History.cs", "Falha ao exportar o histórico"),
        };
        foreach (var (arquivo, trecho) in esperados)
            Assert.Contains(trecho, File.ReadAllText(Path.Combine(raiz, arquivo)));
    }

    [Fact]
    public void FalhaDeBenchNaoViraSucesso_EOcNaoPrendeUi()
    {
        // Bench de CPU: catch genérico precisa marcar falha e retornar
        // antes de gravar sucesso no histórico. OC: catch genérico com
        // log, senão a exceção prende botão/painéis até reiniciar.
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        int marca = janela.IndexOf("failed = true;", StringComparison.Ordinal);
        int retorno = janela.IndexOf("if (failed)", StringComparison.Ordinal);
        int historico = janela.IndexOf("History.RecordSafe(\"benchmark\"", StringComparison.Ordinal);
        Assert.True(marca >= 0 && retorno > marca && historico > retorno,
            "falha do bench de CPU precisa retornar antes do histórico de sucesso");
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("Verificação de estabilidade falhou.", oc);
        Assert.Contains("Falha ao ler erros de hardware após a verificação.", oc);
    }

    [Fact]
    public void AberturaTardia_NaoRessuscitaAposFechar()
    {
        // Coleta de abertura sem cancelamento terminando depois do
        // Closed escrevia na janela morta e religava a coleta de
        // frames. Continuações conferem _closed e o FrameMonitor
        // descartado não aceita Start novo.
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        int gpu = janela.IndexOf("async Task LoadGpu()", StringComparison.Ordinal);
        int init = janela.IndexOf("InitBottleneckAndOverlay();", gpu, StringComparison.Ordinal);
        int guarda = janela.IndexOf("if (_closed) return;", gpu, StringComparison.Ordinal);
        Assert.True(gpu >= 0 && guarda > gpu && init > guarda,
            "LoadGpu precisa conferir _closed antes de inicializar subsistemas");
        string frame = File.ReadAllText(Path.Combine(raiz, "FrameMonitor.cs"));
        Assert.Contains("if (_disposed || Running) return;", frame);
        Assert.Contains("_disposed = true;", frame);
    }

    [Fact]
    public void FecharJanela_CancelaTodasAsTarefas()
    {
        // O fechamento é o único ponto de encerramento das tarefas longas:
        // cada CTS/bench/timer precisa ser cancelado/parado ali, e driver
        // cancelado não pode aparecer como "Falhou".
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        int inicio = janela.IndexOf("Closed += (_, _) =>", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "handler Closed sumiu");
        string fechamento = janela[inicio..janela.IndexOf("};", inicio, StringComparison.Ordinal)];
        foreach (string trecho in new[]
        {
            "_benchCts?.Cancel()", "_gameBenchCts?.Cancel()", "_netCts?.Cancel()",
            "_ocCts?.Cancel()", "_drvCts?.Cancel()", "_gameFetch?.Cancel()",
            "_launchCts?.Cancel()", "_gpuBench?.Cancel()", "_rtBench?.Cancel()",
            "_benchTimer?.Stop()", "_usbDebounce?.Stop()", "_makerCts?.Cancel()", "ReleaseWuDrivers(_drvWu)", // MF-FECHAMENTO (emenda declarada): a drenagem do diario saiu do Closed para o Closing assincrono (JournalCloseGuardTests); no Closed entra a liberacao dos drivers COM do WU
            "_steamCts?.Cancel()", "_optCts?.Cancel()", "_updateDelayTimer?.Stop()",
        })
            Assert.Contains(trecho, fechamento);
        string driver = File.ReadAllText(Path.Combine(raiz, "MainWindow.Driver.cs"));
        Assert.True(Regex.Matches(driver, "catch \\(OperationCanceledException\\)").Count >= 5,
            "handlers de driver precisam tratar cancelamento sem mascarar como falha");
        string manager = File.ReadAllText(Path.Combine(raiz, "DriverManager.cs"));
        // Windows Update: cancelar entre baixar e instalar é o ponto
        // que impede fechar a janela e instalar depois.
        int baixar = manager.IndexOf("dl.Download();", StringComparison.Ordinal);
        int checarWu = manager.IndexOf("ct.ThrowIfCancellationRequested();", baixar, StringComparison.Ordinal);
        int instalar = manager.IndexOf("inst.Install();", StringComparison.Ordinal);
        Assert.True(baixar >= 0 && checarWu > baixar && instalar > checarWu,
            "Windows Update precisa checar cancelamento entre baixar e instalar");
        int abertura = manager.IndexOf("Process.Start(new ProcessStartInfo(file)", StringComparison.Ordinal);
        int checagem = abertura > 0
            ? manager.LastIndexOf("ct.ThrowIfCancellationRequested();", abertura, StringComparison.Ordinal)
            : -1;
        Assert.True(checagem >= 0 && abertura > checagem,
            "instalador de driver só abre após checar cancelamento");
    }

    [Fact]
    public void CtsDeCampo_EhDescartadoAoTerminar()
    {
        // CTS recriado sem Dispose vazava a cada execução: cada campo
        // precisa do descarte correspondente no mesmo arquivo.
        string raiz = GuardasContencaoTests.RaizPublica();
        (string Arquivo, string Campo, int Minimo)[] casos =
        {
            ("MainWindow.xaml.cs", "_benchCts", 1),
            ("MainWindow.xaml.cs", "_gameBenchCts", 2),
            ("MainWindow.xaml.cs", "_gameFetch", 1),
            ("MainWindow.DiskScan.cs", "_gameBenchCts", 1),
            ("MainWindow.Disks.cs", "_gameBenchCts", 1),
            ("MainWindow.Driver.cs", "_drvCts", 5),
            ("MainWindow.Oc.cs", "_ocCts", 1),
            ("MainWindow.Net.cs", "_netCts", 1),
            ("MainWindow.Launcher.cs", "_launchCts", 1),
            ("MainWindow.Maker.cs", "_makerCts", 6),
            ("MainWindow.Integ.cs", "_sdkCts", 1),
            ("MainWindow.Launcher.cs", "_steamCts", 1),
            ("MainWindow.xaml.cs", "_optCts", 1),
        };
        foreach (var (arquivo, campo, minimo) in casos)
        {
            string fonte = File.ReadAllText(Path.Combine(raiz, arquivo));
            int descartes = Regex.Matches(fonte,
                $@"if \({Regex.Escape(campo)} == \w+\) {Regex.Escape(campo)} = null").Count
                + Regex.Matches(fonte, $@"{Regex.Escape(campo)}\?\.Dispose\(\)").Count;
            Assert.True(descartes >= minimo,
                $"{arquivo}: {campo} sem descarte suficiente ({descartes} < {minimo})");
        }
    }

    [Fact]
    public void Monitores_DescarteIdempotenteSemCorrida()
    {
        // SensorMonitor: Dispose durante a detecção fecha o driver e não
        // marca aberto depois. FrameMonitor: thread captura a sessão
        // local, desassina o evento e aguarda a thread com teto.
        string raiz = GuardasContencaoTests.RaizPublica();
        string sensor = File.ReadAllText(Path.Combine(raiz, "SensorMonitor.cs"));
        Assert.Contains("if (_disposed) { _computer.Close(); return; }", sensor);
        Assert.Contains("if (_open) { _open = false; _computer.Close(); }", sensor);
        string frame = File.ReadAllText(Path.Combine(raiz, "FrameMonitor.cs"));
        Assert.Contains("session.Source.Process()", frame);
        Assert.DoesNotContain("_session.Source.Process()", frame);
        Assert.Contains("session.Source.AllEvents -= OnEvent", frame);
        Assert.Contains("_thread?.Join(TimeSpan.FromSeconds(2))", frame);
        // Descarte atômico: thread do ETW e fechamento disputando a
        // mesma sessão não descartam em dobro.
        Assert.Contains("Interlocked.Exchange(ref _session, null)", frame);
        Assert.DoesNotContain("var session = _session;", frame);
    }

    [Fact]
    public void ParadaDeStress_NaoBloqueiaJanelaNemLiberaCedo()
    {
        // Parada sondada, sem Join na thread da janela (congelava por
        // até nº de threads × 2 s + 3 s a cada tick): "parado" só com
        // nenhuma thread viva; coleta concorrente de discos/bateria
        // podia aplicar resultado velho.
        string raiz = GuardasContencaoTests.RaizPublica();
        string stress = File.ReadAllText(Path.Combine(raiz, "StressTester.cs"));
        Assert.Contains("if (_threads.Any(t => t.IsAlive))", stress);
        Assert.DoesNotContain(".Join(", stress);
        Assert.DoesNotContain("GC.Collect();", stress);
        string burn = File.ReadAllText(Path.Combine(raiz, "GpuBurn.cs"));
        Assert.Contains("if (!_thread.IsAlive) { _thread = null; return true; }", burn);
        Assert.DoesNotContain(".Join(", burn);
        // Verificador OC espera a parada antes do veredito.
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("await WaitStoppedAsync(stress, burn)", oc);
        Assert.DoesNotContain("stress.Stop() && burn.Stop()", oc);
        Assert.Contains("OcGpuResult.Text = OcPresentation.ApplyBlockedText;", oc);
        Assert.DoesNotContain("stress.Stop();\n            burn.Stop();", oc);
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        // "Parado" só depois de confirmar o encerramento: retorno do
        // Stop consumido e estado pendente tentado de novo no tick.
        Assert.Contains("bool cpuStopped = _stress.Stop();", janela);
        Assert.Contains("gpuStopped = _burn.Stop();", janela);
        Assert.Contains("_stressStopPendingReason", janela);
        Assert.Contains("generation != _drivesGeneration", janela);
        Assert.Contains("if (_batteryBusy) return;", janela);
        // Fechamento: ninguém tenta de novo, então a parada não
        // confirmada vira registro em vez de silêncio (D3).
        Assert.Contains("Parada do stress não confirmada no fechamento", janela);
        Assert.Contains("bool gpuStopped = _burn.Stop();", janela);
    }
    [Fact]
    public void PararApps_CancelaInstalacaoAtual()
    {
        // PARAR só marcava a fila e o winget corrente rodava até o
        // timeout de 30 min com CancellationToken.None.
        string raiz = GuardasContencaoTests.RaizPublica();
        string apps = File.ReadAllText(Path.Combine(raiz, "MainWindow.Apps.cs"));
        Assert.DoesNotContain("InstallAsync(app, CancellationToken.None)", apps);
        Assert.Contains("_appsCts?.Cancel()", apps);
        Assert.Contains("catch (OperationCanceledException)", apps);
        Assert.Contains("_appsCts?.Cancel()",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs")));
    }

    [Fact]
    public void Maker_CancelaEntreEtapasEFecharCancela()
    {
        // Maker não tinha CTS: fechar a janela deixava pnputil/winget
        // órfãos e o "instalar todos" não parava entre um chip e outro.
        string raiz = GuardasContencaoTests.RaizPublica();
        string maker = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        Assert.DoesNotContain("CancellationToken.None", maker);
        Assert.Contains("_makerCts = new CancellationTokenSource()", maker);
        Assert.Contains("cts.Token.ThrowIfCancellationRequested()", maker);
        Assert.Contains("_makerCts?.Cancel()",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs")));
        string drivers = File.ReadAllText(Path.Combine(raiz, "MakerDrivers.cs"));
        // Etapa destrutiva não é morta no meio: remoção, instalação e
        // redetecção rodam com None; cancelar vale entre as etapas.
        Assert.Contains("/scan-devices\", CancellationToken.None", drivers);
        Assert.Contains("/delete-driver {p.PublishedName} /uninstall /force\", CancellationToken.None", drivers);
        Assert.Contains("await src.CopyToAsync(dst, ct)", drivers);
    }

    [Fact]
    public void Maker_EnumeracaoForaDaUiETravasCruzadas()
    {
        // ConnectedDevices (SetupAPI) e IdeVersion/RunningPortHolders
        // rodavam na UI a cada abertura da aba/plug; holders/cache
        // podiam rodar no meio da instalação da IDE via winget.
        string raiz = GuardasContencaoTests.RaizPublica();
        string maker = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        Assert.DoesNotContain("_makerDevices = MakerDrivers.ConnectedDevices();", maker);
        Assert.Contains("await Task.Run(MakerDrivers.ConnectedDevices)", maker);
        Assert.Contains("if (_makerIdeBusy || _makerBusy) return;", maker);
        Assert.Contains("if (_makerBusy || _makerIdeBusy) return;", maker);
        Assert.Contains("SetEnabledKeepingFocus(BtnMakerHolders, !busy);", maker);
        Assert.Contains("SetEnabledKeepingFocus(BtnMakerCache, !busy);", maker);
    }

    [Fact]
    public void Integ_ConectarNaoReconectaAposFechar()
    {
        // Fechar a janela durante OpenRGB/Razer/Corsair: a continuação
        // da conexão reabria socket/sessão depois do ShutdownInteg.
        string raiz = GuardasContencaoTests.RaizPublica();
        string integ = File.ReadAllText(Path.Combine(raiz, "MainWindow.Integ.cs"));
        Assert.Contains("if (_lightShutdown) { _orgb.Shutdown(); return; }", integ);
        Assert.Contains("if (_lightShutdown) { _razer.Shutdown(); return; }", integ);
        Assert.Contains("if (_lightShutdown) { _corsair.Shutdown(); return; }", integ);
    }

    [Fact]
    public void OpenRgb_AbrirTemTravaContraDuploClique()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string integ = File.ReadAllText(Path.Combine(raiz, "MainWindow.Integ.cs"));
        Assert.Contains("if (_orgbOpening) return;", integ);
        Assert.Contains("finally { _orgbOpening = false; }", integ);
    }

    [Fact]
    public void AjusteDeEnergia_NaoCongelaAJanela()
    {
        // powercfg síncrono na thread da UI congelava a janela por até
        // ~15 s ao aplicar/restaurar/ler o plano de energia.
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("private async void Tweak_Click", janela);
        Assert.Contains("t.Write(turnOn, _settings);", janela);
        Assert.Contains("private async Task InitOptimizeAsync()", janela);
        Assert.Contains("await Task.Run(() => WindowsTweaks.RestoreAll(", janela);
        Assert.True(Regex.IsMatch(janela,
            @"await Task\.Run\(\(\) =>\s*\{\s*t\.Write\(turnOn, _settings\);"),
            "aplicar ajuste precisa rodar fora da thread da janela");
    }

    [Fact]
    public void FocoDeTeclado_BotaoTemSinalAlemDaCorDaBorda()
    {
        // O OutlineButton ja nasce com BorderBrush = Fg: um trigger de
        // foco que so troca a cor da borda nao muda nada na tela e quem
        // navega por Tab se perde. O template do PrimaryButton precisa
        // mudar tambem a espessura no foco de teclado.
        string raiz = GuardasContencaoTests.RaizPublica();
        string tema = File.ReadAllText(Path.Combine(raiz, "Theme.xaml"));
        int inicio = tema.IndexOf("x:Key=\"PrimaryButton\"", StringComparison.Ordinal);
        int fim = tema.IndexOf("x:Key=\"OutlineButton\"", StringComparison.Ordinal);
        Assert.True(inicio >= 0 && fim > inicio);
        string estilo = tema[inicio..fim];
        Assert.Contains("IsKeyboardFocused", estilo);
        Assert.Contains("Property=\"BorderThickness\" Value=\"2\"", estilo);
    }

    [Fact]
    public void PaginaGpu_SemGpuTemEstadoExplicado()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("x:Name=\"GpuEmpty\"", xaml);
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("GpuEmpty.Visibility = Visibility.Visible", janela);
    }

    [Fact]
    public void Historico_SecoesSemEstadoVazioExplicado()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("x:Name=\"RecommendationEmpty\"", xaml);
        Assert.Contains("x:Name=\"ComparisonEmpty\"", xaml);
        string hist = File.ReadAllText(Path.Combine(raiz, "MainWindow.History.cs"));
        Assert.Contains("RecommendationEmpty.Visibility", hist);
        Assert.Contains("ComparisonEmpty.Visibility", hist);
    }

    [Fact]
    public void HistoricosDeBenchmark_TodosExplicamOVazio()
    {
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        foreach (string nome in new[] { "GbHistoryEmpty", "RtHistoryEmpty", "SimHistoryEmpty", "MemHistoryEmpty", "DiskHistoryEmpty" })
        {
            Assert.Contains($"x:Name=\"{nome}\"", xaml);
            Assert.Contains($"{nome}.Visibility", janela);
        }
    }

    [Fact]
    public void Drivers_InventarioVazioExplicaOCartao()
    {
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.Contains("x:Name=\"DrvListEmpty\"", xaml);
        string driver = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Driver.cs"));
        Assert.Contains("DrvListEmpty.Visibility = inv.Count == 0", driver);
    }

    [Fact]
    public void Usb_InstanceIdNaoApareceNaTela()
    {
        // O identificador cru do Windows (USB\VID_…&PID_…\…) e chave
        // interna de selecao/foco; na tela ele era texto tecnico sem
        // rotulo e sem utilidade para liberar numero COM.
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.DoesNotContain("{Binding InstanceId}", xaml);
    }

    [Fact]
    public void Usb_VarreduraMostraProcurandoAntesDaLeitura()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int metodo = janela.IndexOf("private async Task ScanUsbAsync", StringComparison.Ordinal);
        int texto = janela.IndexOf("UsbSummary.Text = \"Procurando dispositivos USB e portas COM…\"",
            metodo, StringComparison.Ordinal);
        int leitura = janela.IndexOf("await Task.Run(UsbCleaner.List)", metodo, StringComparison.Ordinal);
        Assert.True(metodo >= 0 && texto > metodo && leitura > texto,
            "a varredura USB precisa mostrar 'Procurando…' antes de listar os dispositivos");
    }

    [Fact]
    public void Otimiza_LeituraInicialMostraCarregandoAntesDaLeitura()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        int texto = janela.IndexOf("OptResult.Text = \"Lendo os ajustes…\"", StringComparison.Ordinal);
        int leitura = janela.IndexOf("await Task.Run(() => _tweaks", StringComparison.Ordinal);
        Assert.True(texto >= 0 && leitura > texto,
            "a leitura inicial precisa mostrar 'Lendo os ajustes…' antes de ler");
    }

    [Fact]
    public void PararVisivel_DriverEMaker()
    {
        // Tokens plugados sem botão eram invisíveis: PARAR aparece só
        // durante a tarefa e cancela o CTS da aba.
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("x:Name=\"BtnDrvStop\"", xaml);
        Assert.Contains("x:Name=\"BtnMakerStop\"", xaml);
        string driver = File.ReadAllText(Path.Combine(raiz, "MainWindow.Driver.cs"));
        Assert.Contains("if (busy) BtnDrvStop.Visibility = Visibility.Visible;", driver);
        Assert.Contains("HideKeepingFocus(BtnDrvStop, BtnDrvScan)", driver);
        Assert.Contains("_drvCts.Cancel()", driver);
        string maker = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        Assert.Contains("if (busy) BtnMakerStop.Visibility = Visibility.Visible;", maker);
        Assert.Contains("HideKeepingFocus(BtnMakerStop, BtnMakerScan)", maker);
        Assert.Contains("_makerCts.Cancel()", maker);
    }

    [Fact]
    public void ProcessosFilhos_SemShellOrfaoNemElevacaoHerdadaSilenciosa()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        // cmd /k deixava shell sem dono nem prazo (elevado, se o app
        // estivesse elevado); /c com pause de leitura fecha depois.
        Assert.DoesNotContain("\"/k ", janela);
        Assert.Contains("Privilege.IsElevated", janela);
        string installer = File.ReadAllText(Path.Combine(raiz, "AppInstaller.cs"));
        Assert.Contains("if (Privilege.IsElevated)", installer);
        string launcher = File.ReadAllText(Path.Combine(raiz, "MainWindow.Launcher.cs"));
        Assert.Contains("Privilege.IsElevated", launcher);
        string integ = File.ReadAllText(Path.Combine(raiz, "MainWindow.Integ.cs"));
        Assert.Contains("confirmElevated", integ);
        // Fechar a Steam também avisa elevação herdada (steam.exe
        // -shutdown a partir de instância elevada).
        Assert.Contains("steam.exe herdar esse privilégio", launcher);
        // Auxiliar .bat/.cmd: matar só o pai deixava o filho órfão.
        string game = File.ReadAllText(Path.Combine(raiz, "GameLauncher.cs"));
        Assert.Contains("proc.Kill(entireProcessTree: true)", game);
        Assert.Contains("finally { proc.Dispose(); }", game);
    }

    [Fact]
    public void AppsInstall_EstadoRestauradoNoFinally()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string apps = File.ReadAllText(Path.Combine(raiz, "MainWindow.Apps.cs"));
        int finallyAt = apps.IndexOf("finally", StringComparison.Ordinal);
        int busyOff = apps.IndexOf("_appsBusy = false;", StringComparison.Ordinal);
        Assert.True(finallyAt >= 0 && busyOff > finallyAt,
            "_appsBusy precisa ser restaurado no finally");
    }

    [Fact]
    public void BenchRt_ReservaEstadoAntesDeVerificarSuporte()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string rt = File.ReadAllText(Path.Combine(raiz, "MainWindow.Rt.cs"));
        int reserva = rt.IndexOf("SetGameBenchRunning(BtnRtBench, true)", StringComparison.Ordinal);
        int verifica = rt.IndexOf("GpuRtBench.CheckSupport", StringComparison.Ordinal);
        Assert.True(reserva >= 0 && verifica > reserva,
            "reserva do bench RT precisa vir antes do await de verificação");
    }

    [Fact]
    public void HandlesRegistroEProcesso_SempreDescartados()
    {
        // Chave-base do registro encadeada (OpenBaseKey(...).OpenSubKey)
        // vazava o handle da base a cada leitura; o mesmo valia para
        // OpenSubKey(...)?.GetValue e GetCurrentProcess().Propriedade.
        // O padrão certo é o do SensorMonitor: using na base e na subchave.
        foreach (string file in Fontes())
        {
            string fonte = File.ReadAllText(file);
            Assert.DoesNotContain("OpenBaseKey(", fonte.Replace(
                "using var baseKey = RegistryKey.OpenBaseKey(", "")
                .Replace("using var hklm = Microsoft.Win32.RegistryKey.OpenBaseKey(", ""));
            Assert.DoesNotContain("GetCurrentProcess().", fonte);
            Assert.DoesNotContain(")?.GetValue(", fonte);
        }
    }

    [Fact]
    public void ProcessStart_SempreDescartadoOuAcompanhado()
    {
        // Process.Start devolve um Process com handle do sistema: sem
        // Dispose, o handle só fecha quando o coletor passar. Quem só
        // dispara e esquece descarta na hora (não mata o processo
        // aberto); quem acompanha guarda numa variável e descarta no fim.
        foreach (string file in Fontes())
        {
            string fonte = string.Join("\n", File.ReadLines(file)
                .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            int pos = 0;
            while ((pos = fonte.IndexOf("Process.Start(", pos, StringComparison.Ordinal)) >= 0)
            {
                int inicioLinha = fonte.LastIndexOf('\n', pos) + 1;
                string antes = fonte[inicioLinha..pos].TrimEnd();
                int fim = fonte.IndexOf(';', pos);
                string trecho = fim > pos ? fonte[pos..fim] : fonte[pos..];
                Assert.True(antes.EndsWith('=')
                            || trecho.Contains("?.Dispose()", StringComparison.Ordinal),
                    $"{Path.GetFileName(file)}: Process.Start sem Dispose nem dono: {trecho.Trim()[..Math.Min(80, trecho.Trim().Length)]}");
                pos += "Process.Start(".Length;
            }
        }
    }

    [Fact]
    public void Wmi_SoPeloAjudanteQueDescartaColecaoEObjetos()
    {
        // ManagementObjectSearcher.Get() devolve coleção e objetos COM que
        // precisam de Dispose; direto no foreach, vazavam a cada consulta.
        // Só o WmiQuery pode chamar Get(), descartando coleção e objetos
        // inclusive em break/return.
        foreach (string file in Fontes())
        {
            if (Path.GetFileName(file) == "WmiQuery.cs") continue;
            Assert.DoesNotContain(".Get()", File.ReadAllText(file));
        }
        string ajudante = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "WmiQuery.cs"));
        Assert.Contains("using ManagementObjectCollection", ajudante);
        Assert.Contains("WmiEnumeration.WithDisposal", ajudante);
        string enumeracao = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "WmiEnumeration.cs"));
        Assert.Contains("if (temAtual) disposeItem(atual!);", enumeracao);
    }

    [Fact]
    public void MainModule_SempreDescartado()
    {
        // Process.MainModule devolve um ProcessModule descartável: sem
        // Dispose, o handle do módulo só fecha quando o coletor passar.
        // Na busca do processo do jogo isso rodava sobre todos os
        // processos do sistema a cada tentativa.
        foreach (string file in Fontes())
        {
            foreach (string line in File.ReadLines(file))
            {
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                if (!line.Contains(".MainModule", StringComparison.Ordinal)) continue;
                Assert.True(line.Contains("using ProcessModule?", StringComparison.Ordinal),
                    $"{Path.GetFileName(file)}: MainModule sem Dispose: {line.Trim()}");
            }
        }
    }

    [Fact]
    public void TcpClient_FalhaDeConexaoDescartaSocket()
    {
        // Na conexão com o OpenRGB, _tcp só é atribuído depois de
        // conectar: recusa (servidor desligado) caía no catch externo,
        // cujo Shutdown descarta _tcp (ainda nulo) e não o socket
        // local — handle vazando a cada tentativa até o coletor passar.
        foreach (string file in Fontes())
        {
            string texto = File.ReadAllText(file);
            if (!texto.Contains("new TcpClient", StringComparison.Ordinal)) continue;
            Assert.Contains("catch { tcp.Dispose(); throw; }", texto);
        }
    }

    [Fact]
    public void EventRecord_SempreDescartadoSemLeituraExtra()
    {
        // ReadEvent devolve EventRecord descartável. No laço for, o
        // incremento lia um registro a mais ao bater o teto da leitura
        // e ele nunca era descartado; o padrão é while com using.
        foreach (string file in Fontes())
        {
            string texto = File.ReadAllText(file);
            if (!texto.Contains("ReadEvent()", StringComparison.Ordinal)) continue;
            Assert.DoesNotContain("for (EventRecord", texto);
            Assert.Contains("using (rec)", texto);
        }
    }

    [Fact]
    public void FenceRt_EsperaComPrazoECancelamento()
    {
        // WaitOne() sem teto no fence do RT prendia a thread para
        // sempre se a GPU não sinalizasse (removida/TDR): nem o
        // cancelar era observado e a janela ficava presa em
        // CANCELAR. A espera é em fatias, com prazo e _stop; a
        // drenagem do finally tem prazo curto próprio.
        foreach (string file in Fontes())
        {
            foreach (string line in File.ReadLines(file))
            {
                if (line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                Assert.DoesNotContain(".WaitOne()", line);
            }
            string texto = File.ReadAllText(file);
            if (!texto.Contains("SetEventOnCompletion", StringComparison.Ordinal)) continue;
            Assert.Contains("WaitOne(100)", texto);
            Assert.Contains("timeoutMs: 2_000, honorStop: false", texto);
        }
    }

    [Fact]
    public void JournalEMarcador_LeituraComTeto()
    {
        // Journal e marcador moram em pasta gravável pelo usuário e
        // eram lidos com File.ReadAllText sem teto: o marcador é
        // relido a cada 500 ms por até 90 s no laço de confirmação e
        // o journal em toda abertura, inclusive elevada. Arquivo
        // gigante/adulterado alocava sem limite antes da validação.
        string swap = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "AppUpdateSwap.cs"));
        Assert.DoesNotContain("File.ReadAllText", swap);
        Assert.Contains("ReadTextCapped(MarkerPath, 4_096)", swap);
        Assert.Contains("ReadTextCapped(JournalPath, 64_000)", swap);
    }

    [Fact]
    public void Cabecalho_LeituraCompletaGarantida()
    {
        // Stream.Read pode devolver menos bytes que o pedido mesmo
        // sem fim de arquivo: cabeçalho lido pela metade rejeitava
        // DLL do SDK e executável de atualização válidos (falha
        // fechada, mas errada). Leitura de cabeçalho usa ReadAtLeast
        // e confere o total; os laços que já repetiam (OpenRGB,
        // varredura de disco) não usam Read direto em header/pe.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string nome in new[]
                 { "CorsairSdk.cs", "CorsairSdkInstaller.cs", "AppUpdateService.cs" })
        {
            string texto = File.ReadAllText(Path.Combine(raiz, nome));
            Assert.DoesNotContain(".Read(header)", texto);
            Assert.DoesNotContain(".Read(pe)", texto);
            Assert.Contains("ReadAtLeast(header, header.Length)", texto);
        }
        string update = File.ReadAllText(Path.Combine(raiz, "AppUpdateService.cs"));
        Assert.Contains("ReadAtLeast(pe, pe.Length)", update);
    }
    [Fact]
    public void BuscaExeJogo_VarreduraComTetoSemJuncao()
    {
        // A busca do .exe principal enumerava a pasta do jogo em
        // profundidade 4 sem teto e seguindo junção/link, e só
        // materializava a lista inteira antes de escolher: árvore
        // enorme ou junção para a pasta-mãe prendia o lançamento.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GameLauncher.cs"));
        Assert.Contains("MaxExeScan = 10_000", texto);
        Assert.Contains("FileAttributes.ReparsePoint", texto);
        Assert.Contains("++scanned > maxScan", texto);
    }
    [Fact]
    public void BackupsMaker_VarreduraComTetoSemJuncao()
    {
        // RestoreCandidates enumerava a pasta de backups em
        // AllDirectories sem teto e seguindo junção/link, e
        // HasExportedInf idem: árvore plantada enorme ou junção
        // para a pasta-mãe prendia a página Maker/restauração.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MakerDrivers.cs"));
        Assert.Contains("MaxInfScan = 10_000", texto);
        Assert.Contains("RecursiveNoLink(3)", texto);
        // HasExportedInf também tem teto de profundidade: export do
        // pnputil põe o .inf na raiz ou um nível abaixo; varrer
        // fundo sem limite prendia a conferência em árvore plantada.
        Assert.DoesNotContain("RecursiveNoLink(int.MaxValue)", texto);
        Assert.Contains("FileAttributes.ReparsePoint", texto);
        Assert.DoesNotContain(
            "BackupFolder, \"*.inf\", SearchOption.AllDirectories", texto);
    }
    [Fact]
    public void StagingArduino_MedicaoSemJuncaoComTeto()
    {
        // A medição da staging somava AllDirectories seguindo junção
        // interna, sem teto, e a exclusão recursiva não sabia do link:
        // bytes de fora contados como liberados e limpeza podendo
        // atravessar o link. Agora mede sem seguir, com teto, e recusa
        // apagar com link interno ou árvore não conferida inteira.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MakerDrivers.cs"));
        Assert.Contains("MaxStagingScan = 100_000", texto);
        Assert.Contains("MeasureStagingTree(staging, MaxStagingScan)", texto);
        Assert.DoesNotContain(
            "EnumerateFiles(\"*\", SearchOption.AllDirectories)", texto);
    }
    [Fact]
    public void BibliotecaJogos_ManifestosComTeto()
    {
        // A varredura de jogos lia todos os manifestos Steam/Epic e
        // abria todas as subchaves GOG/Ubisoft sem teto de quantidade:
        // pastas graváveis pelo usuário com dezenas de milhares de
        // manifestos plantados prenderiam a página lendo um a um.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GameLibrary.cs"));
        Assert.Contains("MaxManifestScan = 10_000", texto);
        Assert.Contains("ManifestsCapped(Directory.EnumerateFiles(apps", texto);
        Assert.Contains("ManifestsCapped(Directory.EnumerateFiles(dir", texto);
        Assert.Contains("RegistrySubKeysCapped(root,", texto);
    }

    [Fact]
    public void SdkCorsair_ZipComTetoDeEntradas()
    {
        // O zip do SDK tinha teto de download e de DLL, mas não de
        // número de entradas: milhões de entradas no diretório central
        // prenderiam a extração materializando todas.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "CorsairSdkInstaller.cs"));
        Assert.Contains("MaxZipEntries = 10_000", texto);
        Assert.Contains("zip.Entries.Count > MaxZipEntries", texto);
    }

    [Fact]
    public void Inicializacao_FontesComTeto()
    {
        // Pasta Inicializar (gravável pelo usuário) e chaves Run eram
        // lidas sem teto: milhares de atalhos/valores plantados
        // prenderiam a página resolvendo um a um.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "StartupManager.cs"));
        Assert.Contains("MaxStartupScan = 1_000", texto);
        Assert.Contains("RegistryValuesCapped(key,", texto);
        Assert.Contains("SourceCapped(Directory.EnumerateFiles(folder)", texto);
    }

    [Fact]
    public void AppsInstalados_SubchavesComTeto()
    {
        // InstalledNames abria todas as subchaves Uninstall das três
        // fontes (HKCU gravável sem administrador): dezenas de
        // milhares de entradas plantadas prenderiam a página de apps.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "AppInstaller.cs"));
        Assert.Contains("MaxInstalledScan = 5_000", texto);
        Assert.Contains("SubKeyNamesCapped(root,", texto);
    }

    [Fact]
    public void BuscaDdu_PastasComTetoSemAutoselecionarTruncado()
    {
        // A detecção assistida do DDU varria todas as subpastas de
        // Downloads/Desktop/Documentos/perfil sem teto: dezenas de
        // milhares de pastas plantadas prenderiam o clique, e um
        // único achado com varredura incompleta autoselecionaria
        // podendo haver outro DDU além do teto.
        string guia = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "DduGuide.cs"));
        Assert.Contains("MaxFolderScan = 2_000", guia);
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Driver.cs"));
        Assert.Contains("DduGuide.TakeCapped(", janela);
        Assert.Contains("distinct.Count == 1 && !truncatedAny", janela);
    }

    [Fact]
    public void IdeArduino_SubchavesUninstallComTeto()
    {
        // IdeVersion abria todas as subchaves Uninstall das três
        // fontes (HKCU gravável sem administrador) sem teto, mesmo
        // padrão corrigido em InstalledNames na Qualidade 82.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MakerDrivers.cs"));
        Assert.Contains("MaxIdeScan = 5_000", texto);
        Assert.Contains("AppInstaller.SubKeyNamesCapped(root,", texto);
    }

    [Fact]
    public void BuscaOpenRgb_PastasComTeto()
    {
        // FindOpenRgb materializava todas as pastas OpenRGB* de
        // Downloads/Desktop e todas as subpastas de cada uma, sem
        // teto: pastas plantadas prenderiam o clique.
        string apresentacao = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "IntegPresentation.cs"));
        Assert.Contains("MaxOpenRgbScan = 100", apresentacao);
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Integ.cs"));
        Assert.Contains("Directory.EnumerateDirectories(baseDir, \"OpenRGB*\")", janela);
        Assert.Contains("IntegPresentation.MaxOpenRgbScan", janela);
        Assert.DoesNotContain("Directory.GetDirectories(baseDir", janela);
        Assert.DoesNotContain("Directory.GetDirectories(sub)", janela);
    }

    [Fact]
    public void SteamUserdata_ContasComTeto()
    {
        // LocalConfig materializava todas as subpastas da userdata
        // da Steam (gravável pelo usuário) e fazia stat em cada uma,
        // sem teto: pastas plantadas prenderiam a página de jogos.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GameLibrary.cs"));
        Assert.Contains("MaxUserdataScan = 1_000", texto);
        Assert.Contains("Directory.EnumerateDirectories(ud)", texto);
        Assert.DoesNotContain("Directory.GetDirectories(ud)", texto);
    }

    [Fact]
    public void CacheIdeArduino_IndicesComTeto()
    {
        // ClearIdeCache materializava todos os *_index*.json* da
        // pasta Arduino15 (gravável pelo usuário) sem teto antes de
        // apagar: arquivos plantados prenderiam a limpeza.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MakerDrivers.cs"));
        Assert.Contains("MaxIdeIndexScan = 1_000", texto);
        Assert.Contains(
            "Directory.EnumerateFiles(Arduino15, \"*_index*.json*\")", texto);
        Assert.DoesNotContain(
            "Directory.GetFiles(Arduino15", texto);
    }

    [Fact]
    public void CopiasCorrompidas_LimpezaComTeto()
    {
        // PruneCorruptedCopies materializava e ordenava todas as
        // cópias .corrompido-* da pasta do programa (gravável pelo
        // usuário) sem teto: arquivos plantados prenderiam a
        // abertura. Truncando, não apaga nenhuma (sem enxergar
        // todas não dá para saber as mais recentes).
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "HistoryStore.cs"));
        Assert.Contains("MaxCorruptedScan = 1_000", texto);
        Assert.Contains(
            "Directory.EnumerateFiles(folder, prefix", texto);
        Assert.DoesNotContain(
            "Directory.GetFiles(folder, prefix", texto);
    }

    [Fact]
    public void Minidumps_AuditoriaComTeto()
    {
        // Minidumps materializava todos os .dmp da pasta do sistema
        // sem teto; truncando, contagem/idade viram desconhecidas.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "CrashEvidenceAudit.cs"));
        Assert.Contains("MaxMinidumpScan = 1_000", texto);
        Assert.Contains(
            "Directory.EnumerateFiles(folder, \"*.dmp\")", texto);
        Assert.DoesNotContain("EnumerateFiles(\"*.dmp\").ToList()", texto);
    }

    [Fact]
    public void Sentinela_RotacaoComTeto()
    {
        // RotateSentinelCsv enumerava a pasta do programa inteira
        // sem teto para FilesToPrune; truncando, não apaga nenhum.
        string regras = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "SentinelRules.cs"));
        Assert.Contains("MaxFolderScan = 5_000", regras);
        Assert.Contains("FilesToPruneCapped(", regras);
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.History.cs"));
        Assert.Contains("SentinelRules.FilesToPruneCapped(", janela);
        Assert.DoesNotContain("SentinelRules.FilesToPrune(\n", janela);
    }
    [Fact]
    public void SobrasAtualizacao_LimpezaComTeto()
    {
        // CleanFailedLeftovers materializava todas as ".falhou-*"
        // da pasta do executável com GetFiles sem teto na abertura.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "AppUpdateSwap.cs"));
        Assert.Contains("MaxLeftoverScan = 1_000", texto);
        Assert.Contains(
            "Directory.EnumerateFiles(dir, pattern)", texto);
        Assert.DoesNotContain("Directory.GetFiles(dir, pattern)", texto);
    }

    [Fact]
    public void BackupDrivers_ContagemExportadaComTeto()
    {
        // BackupAsync contava as pastas exportadas com GetDirectories
        // sem teto (pasta em Documentos, gravável).
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "DriverManager.cs"));
        Assert.Contains("MaxExportedScan = 5_000", texto);
        Assert.Contains("Directory.EnumerateDirectories(dir)", texto);
        Assert.DoesNotContain("Directory.GetDirectories(dir)", texto);
    }

    [Fact]
    public void RegistroGpu_ValoresComTeto()
    {
        // DriverRegistry varria todos os GetValueNames da chave de
        // classe sem teto.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GpuInfoCollector.cs"));
        Assert.Contains("MaxDriverValueScan = 1_000", texto);
        Assert.Contains("ValueNamesCapped(", texto);
        Assert.Contains("key, MaxDriverValueScan", texto);
        Assert.DoesNotContain("foreach (var n in key.GetValueNames())", texto);
    }

    [Fact]
    public void PortasCom_SerialCommComTeto()
    {
        // PortsInUse varria todos os GetValueNames do SERIALCOMM
        // sem teto.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "UsbCleaner.cs"));
        Assert.Contains("MaxSerialCommScan = 1_000", texto);
        Assert.Contains("k, MaxSerialCommScan", texto);
        Assert.DoesNotContain("foreach (var n in k.GetValueNames())", texto);
    }

    [Fact]
    public void Iluminacao_AquisicaoParcialDevolveDispositivos()
    {
        // BtnLightRun_Click sem try: exceção no meio do laço de
        // aquisição vazava para o handler global e deixava
        // dispositivo já adquirido sem timer nem liberação.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Integ.cs"));
        Assert.Contains("var acquired = new List<LightDeviceVm>();", texto);
        Assert.Contains("Falha ao assumir o controle da iluminação.", texto);
        Assert.Contains("v.Device.Backend.Release(v.Device);", texto);
    }

    [Fact]
    public void Usb_VarreduraForaDaUiComGeracao()
    {
        // ScanUsb enumerava USB/COM na UI, travando a janela ao
        // abrir a página e a cada troca de filtro.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("await Task.Run(UsbCleaner.List)", texto);
        Assert.Contains("await Task.Run(UsbCleaner.ComStatus)", texto);
        Assert.Contains("_usbScanGen", texto);
        Assert.DoesNotContain("_usb = UsbCleaner.List();", texto);
        // Foto inicial, diff e volumes também têm geração: leitura
        // velha não regride presença/unidades nem duplica aviso.
        Assert.Contains("_usbPresentGen", texto);
        Assert.Contains("gen != _volumesGen", texto);
    }

    [Fact]
    public void Jogos_VarreduraComGeracaoEProcessoComTrava()
    {
        // Varredura velha de jogos sobrescrevia a nova (jogo manual
        // sumia); CappedText era lido sem trava após o teto do dreno.
        string launcher = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Launcher.cs"));
        Assert.Contains("gen != _scanGamesGen", launcher);
        string processo = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "ExternalProcess.cs"));
        Assert.Contains("lock (_gate)", processo);
        string discos = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Disks.cs"));
        Assert.Contains("if (_closed) return null;", discos);
    }

    [Fact]
    public void Maker_DetentoresECacheForaDaUi()
    {
        // Fechar detentor de porta (espera o processo) e limpar o
        // cache da Arduino IDE rodavam na UI, travando a janela.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Maker.cs"));
        Assert.Contains("await Task.Run(MakerDrivers.RunningPortHolders)", texto);
        Assert.Contains("await Task.Run(MakerDrivers.ClearIdeCache)", texto);
        Assert.Contains("_makerIdeBusy", texto);
        Assert.DoesNotContain("MakerIdeResult.Text = MakerDrivers.ClearIdeCache();", texto);
    }

    [Fact]
    public void Perfil_DigitarNaoSalvaACadaTecla()
    {
        // LExtra_Changed salvava settings.json com fsync a cada
        // tecla. Agora debounce de 600 ms com flush ao trocar de
        // jogo e ao fechar.
        string launcher = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Launcher.cs"));
        Assert.Contains("SaveProfileFromControls(debounce: true)", launcher);
        Assert.Contains("FlushProfileSave", launcher);
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("salvar perfil pendente", janela);
    }

    [Fact]
    public void Temporarios_ExclusaoNaoSegueLinkInterno()
    {
        // Directory.Delete(recursive) atravessava junção interna e
        // apagava o alvo; temporários próprios usam DeleteTreeNoLinks.
        string raiz = GuardasContencaoTests.RaizPublica();
        string bench = File.ReadAllText(Path.Combine(raiz, "BenchTemp.cs"));
        Assert.Contains("DeleteTreeNoLinks", bench);
        Assert.DoesNotContain("Directory.Delete(dir, recursive: true)", bench);
        string corsair = File.ReadAllText(Path.Combine(raiz, "CorsairSdkInstaller.cs"));
        Assert.Contains("BenchTemp.DeleteTreeNoLinks(tmpDir)", corsair);
        string maker = File.ReadAllText(Path.Combine(raiz, "MakerDrivers.cs"));
        Assert.Contains("BenchTemp.DeleteTreeNoLinks(root)", maker);
        Assert.DoesNotContain("Directory.Delete(dir, true)", maker);
    }

    [Fact]
    public void Corsair_DllSeguradaEntreVerificarECarregar()
    {
        // Verificar a assinatura e depois carregar pelo caminho
        // deixava janela para trocar o arquivo entre os dois passos.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "CorsairSdk.cs"));
        Assert.Contains("FileShare.Read", texto);
        Assert.Contains("_dllStream = stream;", texto);
        Assert.Contains("IsReparsePoint(p)", texto);
        Assert.DoesNotContain("VerifyDllCandidate(p)", texto);
    }

    [Fact]
    public void PastaDeDados_LinkRecusadoAntesDeGravar()
    {
        // %AppData%\ResetExplode como junção fazia configurações,
        // histórico, diário, CSV, cache e DLL gravarem no alvo.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in new[]
        {
            "AppSettings.cs", "CorsairSdkInstaller.cs",
            "HowManyFpsClient.cs", "MainWindow.History.cs",
        })
        {
            string texto = File.ReadAllText(Path.Combine(raiz, arquivo));
            Assert.DoesNotContain("Directory.CreateDirectory(AppSettings.Folder)", texto);
        }
        string settings = File.ReadAllText(Path.Combine(raiz, "AppSettings.cs"));
        Assert.Contains("EnsureFolder", settings);
        string log = File.ReadAllText(Path.Combine(raiz, "AppLog.cs"));
        Assert.Contains("FolderIsLink()", log);
        string historico = File.ReadAllText(Path.Combine(raiz, "HistoryStore.cs"));
        Assert.Contains("AppSettings.IsLink(folder)", historico);
    }

    [Fact]
    public void Backups_SubpastaLinkRecusada()
    {
        // Startup/DriversSeriais como junção: remover moveria o
        // atalho/exportaria o driver para o alvo, e restaurar
        // traria arquivo do alvo (no Maker, .inf para o driver
        // store elevado).
        string raiz = GuardasContencaoTests.RaizPublica();
        string startup = File.ReadAllText(Path.Combine(raiz, "StartupManager.cs"));
        Assert.Contains("EnsureSubfolder(\"Startup\")", startup);
        Assert.Contains("AppSettings.IsLink(backupFolder)", startup);
        Assert.DoesNotContain("Directory.CreateDirectory(BackupFolder)", startup);
        string maker = File.ReadAllText(Path.Combine(raiz, "MakerDrivers.cs"));
        Assert.Contains("EnsureSubfolder(\"DriversSeriais\"", maker);
        Assert.Contains("AppSettings.IsLink(backupFolder)", maker);
    }

    [Fact]
    public void Atualizacao_SubpastaLinkRecusada()
    {
        // atualizacao/ajudante/dados-<versão> como junção: staging,
        // executável ajudante, journal e backup de configurações
        // gravariam no alvo, e a reversão traria arquivo de lá.
        string raiz = GuardasContencaoTests.RaizPublica();
        string servico = File.ReadAllText(Path.Combine(raiz, "AppUpdateService.cs"));
        Assert.Contains("EnsureSubfolder(", servico);
        Assert.DoesNotContain("Directory.CreateDirectory(stagingDir)", servico);
        string troca = File.ReadAllText(Path.Combine(raiz, "AppUpdateSwap.cs"));
        Assert.Contains("EnsureSubfolder(\"atualizacao\", \"ajudante\")", troca);
        Assert.Contains("AppSettings.IsLink(UpdateFolder)", troca);
        Assert.DoesNotContain("Directory.CreateDirectory(UpdateFolder)", troca);
        Assert.DoesNotContain("Directory.CreateDirectory(HelperFolder)", troca);
        Assert.DoesNotContain("Directory.CreateDirectory(dataBackup)", troca);
    }

    [Fact]
    public void ArquivosDeDados_LinkRecusadoAntesDeGravar()
    {
        // settings/history/cache como link: Replace/cópia gravariam
        // no alvo; log como link: append idem (log só não grava).
        string raiz = GuardasContencaoTests.RaizPublica();
        Assert.Contains("EnsureNotLinkFile(FilePath)",
            File.ReadAllText(Path.Combine(raiz, "AppSettings.cs")));
        Assert.Contains("EnsureNotLinkFile(_filePath)",
            File.ReadAllText(Path.Combine(raiz, "HistoryStore.cs")));
        Assert.Contains("EnsureNotLinkFile(CachePath)",
            File.ReadAllText(Path.Combine(raiz, "HowManyFpsClient.cs")));
        Assert.Contains("AppSettings.IsLink(FilePath)",
            File.ReadAllText(Path.Combine(raiz, "AppLog.cs")));
    }

    [Fact]
    public void DiarioECsvSentinela_LinkRecusado()
    {
        // Diário como link: append de amostra/marcador gravaria no
        // alvo; CSV rotacionado idem. Diário degrada para memória
        // com aviso na tela; CSV avisa no log e a sentinela rearma.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.History.cs"));
        Assert.Contains("EnsureNotLinkFile(JournalPath)", texto);
        Assert.Contains("EnsureNotLinkFile(csvPath)", texto);
        Assert.Contains("!AppSettings.IsLink(JournalPath)", texto);
    }

    [Fact]
    public void DllEBackupAtualizacao_LinkRecusado()
    {
        // DLL Corsair destino como link: cópia gravaria no alvo.
        // Backup de dados da atualização idem, e a reversão não
        // grava por cima de settings/history link.
        string raiz = GuardasContencaoTests.RaizPublica();
        Assert.Contains("EnsureNotLinkFile(TargetPath)",
            File.ReadAllText(Path.Combine(raiz, "CorsairSdkInstaller.cs")));
        string troca = File.ReadAllText(Path.Combine(raiz, "AppUpdateSwap.cs"));
        Assert.Contains("EnsureNotLinkFile(destination)", troca);
        Assert.Contains("AppSettings.IsLink(destination)", troca);
    }

    [Fact]
    public void ResumoHistorico_SemSobrescrever()
    {
        // Caminho do resumo vem da linha de comando: por cima de
        // arquivo existente, truncaria arquivo alheio.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "App.xaml.cs"));
        Assert.Contains("FileMode.CreateNew", texto);
        Assert.Contains("EnsureNotLinkFile(reportPath)", texto);
        Assert.DoesNotContain("File.WriteAllText(reportPath", texto);
    }

    [Fact]
    public void Toast_AposFecharNaoCriaJanela()
    {
        // Toast criado depois do fechamento (continuação USB/alerta)
        // ficava oculto, mantinha o processo vivo no
        // OnLastWindowClose e o mutex bloqueava reabrir.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("_closed = true;", texto);
        Assert.Contains("if (_closed) return;", texto);
    }

    [Fact]
    public void Wmi_ConsultaComTimeout()
    {
        // Sem timeout, provedor WMI travado prendia a página em
        // "lendo..." até reiniciar o app.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "WmiQuery.cs"));
        Assert.Contains("searcher.Options.Timeout", texto);
    }

    [Fact]
    public void ExclusaoRecursiva_SoSemSeguirLink()
    {
        // Directory.Delete(recursive: true) atravessa junction
        // interna e apaga o alvo; o único caminho é o helper.
        foreach (string file in Fontes())
        {
            if (Path.GetFileName(file) == "BenchTemp.cs") continue;
            Assert.DoesNotContain("Delete(staging, true)",
                File.ReadAllText(file));
        }
        string maker = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MakerDrivers.cs"));
        Assert.Contains("BenchTemp.DeleteTreeNoLinks(staging", maker);
    }

    [Fact]
    public void Exportacoes_EscritaAtomica()
    {
        // Exportar por cima truncava o arquivo bom antes de concluir;
        // falha no meio deixava parcial com aparência de resultado.
        foreach (string nome in new[]
            { "MainWindow.History.cs", "MainWindow.Disks.cs",
              "MainWindow.Oc.cs", "MainWindow.xaml.cs" })
        {
            string texto = File.ReadAllText(Path.Combine(
                GuardasContencaoTests.RaizPublica(), nome));
            Assert.DoesNotContain("WriteAllText(dlg.FileName", texto);
            Assert.DoesNotContain("WriteAllTextAsync", texto);
            Assert.Contains("AtomicFile.WriteText", texto);
        }
    }

    [Fact]
    public void Iluminacao_AssumirEDevolverForaDaUi()
    {
        // Acquire/Release chamavam SDK nativo e socket na janela:
        // iCUE ou OpenRGB travado congelava a interface no clique.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Integ.cs"));
        Assert.Contains("await Task.Run(() => AcquireLighting(sel, exclusive))", texto);
        Assert.Contains("await Task.Run(() => ReleaseLighting(selected))", texto);
        Assert.Contains("_lightRunBusy", texto);
        Assert.Contains("_lightShutdown", texto);
        Assert.DoesNotContain("private void BtnLightRun_Click", texto);
    }

    [Fact]
    public void Jogo_RestauracaoPendenteComDiario()
    {
        // Fechar o app com o jogo aberto matava o processo antes da
        // restauração assíncrona: plano/auxiliares ficavam para trás.
        // Diário gravado antes de ativar, limpo só após restaurar e
        // recuperação disparada na abertura.
        string launcher = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GameLauncher.cs"));
        int diario = launcher.IndexOf("SaveJournal();", StringComparison.Ordinal);
        int ativar = launcher.IndexOf(
            "$\"/setactive {HighPerformance}\"", StringComparison.Ordinal);
        Assert.True(diario >= 0 && ativar > diario,
            "diário precisa ser gravado antes de ativar o plano");
        Assert.Contains("journalSaved && planRestored", launcher);
        Assert.Contains("RecoverPendingRestoreAsync", launcher);
        string app = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "App.xaml.cs"));
        Assert.Contains("GameLauncher.StartRecovery()", app);
    }

    [Fact]
    public void OverlayEBenchRt_NaoRessuscitamAposFechar()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        int overlay = janela.IndexOf("private void ChkOverlay_Changed",
            StringComparison.Ordinal);
        Assert.True(overlay >= 0);
        Assert.Contains("if (_closed) return;",
            janela[overlay..(overlay + 400)]);
        Assert.Contains("if (overlayWasOn && !_closed)", janela);
        string rt = File.ReadAllText(Path.Combine(raiz, "MainWindow.Rt.cs"));
        Assert.Contains("if (overlayWasOn && !_closed)", rt);
        int suporte = rt.IndexOf("CheckSupport", StringComparison.Ordinal);
        int guarda = rt.IndexOf("if (_closed) { SetGameBenchRunning(BtnRtBench, false); return; }",
            StringComparison.Ordinal);
        int cena = rt.IndexOf("new GpuRtBench", StringComparison.Ordinal);
        Assert.True(suporte >= 0 && guarda > suporte && cena > guarda,
            "guarda de fechamento precisa ficar entre a verificação e a cena");
    }

    [Fact]
    public void Iluminacao_NaoReconectaAposFecharNemPorCimaDoControle()
    {
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Integ.cs"));
        Assert.Contains("if (_lightBusy || _lightShutdown) return;", texto);
        // Toda reconexão (Conectar, OpenRGB, SDK) para o controle antes:
        // reconectar por cima resetava sessão/modo com a tela dizendo
        // que o controle seguia ativo.
        int paradas = texto.Split(
            "if (_lightRunning) await StopLightingAsync(anunciar: false);")
            .Length - 1;
        Assert.True(paradas >= 3, $"esperava 3 paradas antes de reconectar, achei {paradas}");
    }

    [Fact]
    public void Otimiza_LeituraInicialNaoSobrescreveAjusteAplicado()
    {
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("_optLoading = true;", texto);
        Assert.Contains("finally { _optLoading = false;", texto); // prefixo: o finally tambem limpa o "Lendo os ajustes…"
        int clique = texto.IndexOf("private async void Tweak_Click",
            StringComparison.Ordinal);
        Assert.True(clique >= 0);
        Assert.Contains("if (_optLoading)",
            texto[clique..(clique + 600)]);
        int restaurar = texto.IndexOf("BtnRestoreTweaks_Click",
            StringComparison.Ordinal);
        Assert.Contains("if (_optLoading)",
            texto[restaurar..(restaurar + 400)]);
    }

    [Fact]
    public void BackupDriversENaoSegueJuncaoEmDocumentos()
    {
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "DriverManager.cs"));
        Assert.Contains("AppSettings.EnsureSubfolderIn(", texto);
        Assert.Contains("\"ResetExplode-Drivers\"", texto);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(31, false)]
    [InlineData(32, true)]
    [InlineData(512, true)]
    [InlineData(513, false)]
    public void ComDbBackup_FaixaValida(int tamanho, bool esperado) =>
        Assert.Equal(esperado,
            UsbCleaner.IsValidComDbBackup(new byte[tamanho]));

    [Fact]
    public void ComDbBackup_NuloInvalido() =>
        Assert.False(UsbCleaner.IsValidComDbBackup(null));

    [Fact]
    public void Gog_ExeContidoNaPastaDoJogo()
    {
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GameLibrary.cs"));
        int gog = texto.IndexOf("private static IEnumerable<LibGame> Gog()",
            StringComparison.Ordinal);
        Assert.True(gog >= 0);
        string trecho = texto[gog..(gog + 1200)];
        Assert.Contains("IsUnderDirectory(path, exe)", trecho);
        Assert.Contains("\".exe\"", trecho);
    }

    [Fact]
    public void PausaDeSensores_ContadorNaoBool()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.GetFiles(raiz, "MainWindow*.cs"))
        {
            string texto = File.ReadAllText(arquivo);
            Assert.DoesNotContain("_gpuBenchActive = true", texto);
            Assert.DoesNotContain("_gpuBenchActive = false", texto);
        }
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("_gpuBenchActiveCount", janela);
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("if (gpuScenePaused) EndSensorPause();", oc);
    }

    [Fact]
    public void BackupSerial_ManifestoDeIntegridade()
    {
        // Restaurar aceitava nome/estrutura sem conferir conteúdo:
        // manifesto gravado no backup, conferido ao listar e de novo
        // na hora de instalar.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MakerDrivers.cs"));
        Assert.Contains("WriteBackupManifest(dir)", texto);
        Assert.Contains("VerifyBackupManifest(folder)", texto);
        Assert.Contains(
            "VerifyBackupManifest(BackupFolderOf(BackupFolder, path))", texto);
    }

    [Fact]
    public void CorteDeTextoLivre_SemPartirEmoji()
    {
        // Cortes por teto fixo partiam par de surrogates (emoji em
        // caminho/título/id) e geravam Unicode inválido na tela, no
        // log e no relatório. Todo corte de texto livre passa pelo
        // TextCut.Prefix.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in new[]
                 {
                     "AppLog.cs", "HeadlessReport.cs",
                     "LauncherPresentation.cs", "ReportBuilder.cs",
                 })
        {
            string texto = File.ReadAllText(Path.Combine(raiz, arquivo));
            Assert.Contains("TextCut.Prefix(", texto);
        }
        string log = File.ReadAllText(Path.Combine(raiz, "AppLog.cs"));
        Assert.DoesNotContain("text[..16384]", log);
        Assert.DoesNotContain("rest[..120]", log);
    }

    [Fact]
    public void VariacaoExibida_SemSinalEmZeroArredondado()
    {
        // Variação de -0,04% com uma casa virava "-0,0%" no histórico,
        // na comparação entre PCs e no relatório, e "+0 °C" no gráfico:
        // sinal sugerindo movimento onde a exibição diz zero. Toda
        // variação exibida passa pelo FiniteText.SignedDelta.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in new[]
                 {
                     "HistoryPresentation.cs", "ReportComparison.cs",
                     "ReportBuilder.cs", "DashChartMath.cs",
                 })
        {
            string texto = File.ReadAllText(Path.Combine(raiz, arquivo));
            Assert.Contains("FiniteText.SignedDelta(", texto);
            Assert.DoesNotContain("+0.0;-0.0;0.0", texto);
        }
    }

    [Fact]
    public void EvidenciaUsbC_SemDispositivoFantasma()
    {
        // A consulta de plataforma (UCSI/Thunderbolt/Type-C) não
        // filtrava o código 45: dock fantasma virava evidência de
        // USB-C. A coleta de aparelhos já filtrava; a de plataforma
        // precisa do mesmo filtro e de teto.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "NotebookCollector.cs"));
        int plataforma = texto.IndexOf("var platform", StringComparison.Ordinal);
        Assert.True(plataforma >= 0);
        string trecho = texto[plataforma..];
        Assert.Contains("ConfigManagerErrorCode", trecho);
        Assert.Contains("== 45", trecho);
        Assert.Contains("AddCapped(platform", trecho);
        Assert.Contains("MaxUsbDevices", trecho);
    }

    [Fact]
    public void WatchdogDoStress_ArmadoAntesDasCargas()
    {
        // Watchdog armado depois das cargas: falha na partida deixava
        // CPU/GPU sob carga sem quem sinalizasse a parada se o tick
        // travasse. A ordem no fonte é a garantia.
        string texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int arm = texto.IndexOf("_stressWatchdog.Arm(", StringComparison.Ordinal);
        int cpu = texto.IndexOf("_stress.Start(", StringComparison.Ordinal);
        int gpu = texto.IndexOf("_burn.Start(", StringComparison.Ordinal);
        Assert.True(arm >= 0 && cpu > arm && gpu > arm,
            "watchdog precisa armar antes de _stress.Start/_burn.Start");
    }

    [Fact]
    public void Gargalo_MarcadorNaoNasceEmEquilibradoInventado()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("private double _balanceRatio;", janela);
        Assert.DoesNotContain("private double _balanceRatio = 1;", janela);
    }


    [Fact]
    public void Otimiza_ProgramasMostramLendoAntesDaLeitura()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int metodo = janela.IndexOf("private async Task RefreshAppsAsync", StringComparison.Ordinal);
        int texto = janela.IndexOf("OptimizePresentation.AppsStatus(loading: true", metodo, StringComparison.Ordinal);
        int leitura = janela.IndexOf("await Task.Run(Optimizer.ListApps)", metodo, StringComparison.Ordinal);
        Assert.True(metodo >= 0 && texto > metodo && leitura > texto,
            "a lista de programas precisa mostrar 'Lendo…' antes de enumerar os processos");
    }


    [Fact]
    public void Painel_ClockDaGpuUsaSeletorComReserva()
    {
        // C-2: o painel lia o clock so pela NVML; em AMD/Intel o
        // valor nunca chegava, embora o overlay ja tivesse o
        // seletor com reserva no sensor.
        string dash = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Dash.cs"));
        Assert.Contains("MainGpuClock(Nvml.ClockGraphics, \"GPU Core\")", dash);
        Assert.DoesNotContain("Nvml.Clock(_gpus[0].NvmlHandle", dash);
    }

    [Fact]
    public void PaginaDeEstresse_TemNomeEmPortuguesEmTodaAInterface()
    {
        // Menu, nome falado pelo leitor de tela e título da página usam
        // o mesmo nome do restante da página ("Teste de estresse");
        // "Stress test" em inglês não volta a vazar nesses lugares.
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.DoesNotContain("Stress test", xaml);
        Assert.Contains("AutomationProperties.Name=\"Teste de estresse\"", xaml);
        Assert.Contains("<TextBlock Text=\"Teste de estresse\" Style=\"{StaticResource H1}\"/>", xaml);
    }

    [Fact]
    public void Painel_SaudeMostraVerificandoEFalhaExplicada()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        string dash = File.ReadAllText(Path.Combine(raiz, "MainWindow.Dash.cs"));
        Assert.Contains("DashHealthStatus", xaml);
        Assert.Contains("Verificando a saúde do PC…", xaml);
        Assert.Contains("Não foi possível verificar a saúde agora.", dash);
        int atribui = dash.IndexOf("DashHealth.ItemsSource = _health;", StringComparison.Ordinal);
        int limpa = dash.IndexOf("DashHealthStatus.Text = \"\"", atribui, StringComparison.Ordinal);
        Assert.True(atribui >= 0 && limpa > atribui,
            "o 'Verificando…' sai quando a lista de saúde é atribuída");
    }


    [Fact]
    public void Unidades_MostramLendoAntesDaLeituraEExplicamFalha()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int metodo = janela.IndexOf("private async Task RefreshDrivesAsync", StringComparison.Ordinal);
        int texto = janela.IndexOf("DrivesSummary.Text = \"Lendo as unidades…\"", metodo, StringComparison.Ordinal);
        int leitura = janela.IndexOf("await Task.Run(DriveMap.Read)", metodo, StringComparison.Ordinal);
        Assert.True(metodo >= 0 && texto > metodo && leitura > texto,
            "as unidades precisam mostrar 'Lendo…' antes da leitura");
        Assert.Contains("Não foi possível ler as unidades agora.", janela);
    }


    [Fact]
    public void Oc_EstadoNasceDetectandoAteInitOc()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("x:Name=\"OcGpuState\" Text=\"Detectando a placa de vídeo…\"", xaml);
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("OcPower.Minimum", oc);
        Assert.Contains("OcPower.Maximum", oc);
    }


    [Fact]
    public void Historico_StatusDaSessaoNaoAfirmaAusenciaAntesDaLeitura()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("x:Name=\"SessionStatus\"", xaml);
        Assert.Contains("Conferindo o estado da sessão", xaml);
        string hist = File.ReadAllText(Path.Combine(raiz, "MainWindow.History.cs"));
        Assert.Contains("UpdateSessionButtons();", hist);
        Assert.Contains("Sessão parada:", hist);
    }

    [Fact]
    public void Otimiza_ReleAjustesACadaAbertura()
    {
        // C-16: a leitura dos ajustes morava dentro de if (!_optInit)
        // em InitOptimizeAsync — mudança externa com o programa
        // aberto deixava o interruptor mentindo e um clique podia
        // gravar backup do valor errado. A leitura mora em
        // RefreshTweakStatesAsync, chamada a cada abertura.
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int inicio = janela.IndexOf("private async Task InitOptimizeAsync()", StringComparison.Ordinal);
        int meio = janela.IndexOf("private async Task RefreshTweakStatesAsync()", StringComparison.Ordinal);
        Assert.True(inicio >= 0 && meio > inicio);
        string init = janela[inicio..meio];
        Assert.Contains("await RefreshTweakStatesAsync();", init);
        Assert.DoesNotContain("ReadState()", init);
        Assert.Contains("private async Task RefreshTweakStatesAsync()", janela);
    }

    [Fact]
    public void Gargalo_SoAmostraComPaginaVisivelOuSessao()
    {
        // Desempenho (onda de 24 agentes, P-01): UpdateBottleneck
        // chamava GetForegroundStats + BottleneckAnalyzer.Sample a
        // cada segundo mesmo com a pagina oculta e sem sessao; o
        // resultado so era usado com pagina visivel ou sessao ativa.
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int inicio = janela.IndexOf("private void UpdateBottleneck()", StringComparison.Ordinal);
        int frames = janela.IndexOf("_frames.GetForegroundStats()", inicio, StringComparison.Ordinal);
        Assert.True(inicio >= 0 && frames > inicio);
        string metodo = janela[inicio..frames];
        Assert.Contains("if (!PageGames.IsVisible && _bnSession == null) return;", metodo);
    }

    [Fact]
    public void Dash_AusenciasDeGpuEDiscoSaoExplicadas()
    {
        // Item 8 da fila / C-5 parcial: GPU ausente sumia da tabela
        // da Visao geral e o nome virava "—" sem explicacao; disco
        // sem unidade C: sumia da tabela e dos aneis sem nota.
        string dash = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Dash.cs"));
        Assert.Contains("Não identificada neste computador", dash);
        Assert.Contains("Unidade C: não encontrada", dash);
        Assert.Contains(": \"Não identificada\";", dash);
    }
}



