using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// O relatório costuma ser enviado a terceiros (suporte, fórum): estes testes
/// travam o filtro de privacidade e o escape das exportações HTML/CSV/JSON.
/// </summary>
public sealed class ReportBuilderTests
{
    [Theory]
    [InlineData("Número de série")]
    [InlineData("Serial Number")]
    [InlineData("UUID do sistema")]
    [InlineData("GUID")]
    [InlineData("Endereço MAC")]
    [InlineData("Endereço físico")]
    [InlineData("IP local")]
    [InlineData("Hostname")]
    [InlineData("Nome do computador")]
    public void ToNode_CabecalhoSensivel_EhOmitido(string header)
    {
        var node = new InfoNode { Header = header, Value = "segredo" };
        Assert.Null(ReportBuilder.ToNode(node));
    }

    [Theory]
    [InlineData(@"C:\Users\gabriel\Documentos")]
    [InlineData(@"\\\\PC-DA-SALA\\compartilhado")]
    [InlineData("fe80::1a2b:3c4d:5e6f:7788")]
    [InlineData("2001:db8:85a3:8d3:1319:8a2e:370:7348")]
    [InlineData("::1")]
    [InlineData("AABBCCDDEE12")]
    [InlineData("aabb.ccdd.eeff")]
    [InlineData("serial ABC123XYZ")]
    [InlineData("hostname PC-DA-SALA")]
    [InlineData("contato@exemplo.com")]
    public void HasSensitiveValue_CaminhoLocalEIpv6SaoSensiveis(string valor) =>
        Assert.True(ReportBuilder.HasSensitiveValue(valor));

    [Theory]
    [InlineData("RTX 4060")]
    [InlineData("1920x1080")]
    [InlineData("12:34:56")]
    [InlineData("65 °C")]
    [InlineData("123456789012")]
    public void HasSensitiveValue_ValorComumNaoEhSensivel(string valor) =>
        Assert.False(ReportBuilder.HasSensitiveValue(valor));

    [Fact]
    public void Sanitize_CaminhoEIpv6OmitidosEmTodasAsSecoes()
    {
        var data = new ReportData
        {
            System = new() { new ReportNode("Pasta", @"C:\Users\gabriel\AppData", null) },
            Network = new()
            {
                new ReportDisk("Ethernet", "fe80::1a2b:3c4d", "ok", "",
                    new() { new("Endereço", "2001:db8::1") }),
            },
            Benchmarks = new()
            {
                new ReportBench(new DateTime(2026, 12, 14), "disco", @"salvo em \\NAS\backup"),
            },
        };
        ReportData limpo = ReportBuilder.Sanitize(data);
        Assert.Equal("[omitido por privacidade]", limpo.System[0].Value);
        Assert.Equal("[omitido por privacidade]", limpo.Network[0].Details);
        Assert.Equal("[omitido por privacidade]", limpo.Network[0].Metrics[0].Value);
        Assert.Equal("[omitido por privacidade]", limpo.Benchmarks[0].Summary);
    }

    [Fact]
    public void Sanitize_RedeSoTipoELinkSemNomeDoAdaptador()
    {
        // C-36: o nome do adaptador é renomeável e pode identificar
        // a pessoa/casa; o relatório fica só com tipo e link.
        var data = new ReportData
        {
            Network = new()
            {
                new ReportDisk("Diagnóstico de rede", "", "ok", "",
                    new()
                    {
                        new("Adaptador",
                            "Rede da Casa do Gabriel · Wi-Fi · link 866 Mbps"),
                        new("Download", "100 Mbps"),
                    }),
            },
        };
        ReportData limpo = ReportBuilder.Sanitize(data);
        Assert.Equal("Wi-Fi · link 866 Mbps",
            limpo.Network[0].Metrics[0].Value);
        Assert.Equal("100 Mbps", limpo.Network[0].Metrics[1].Value);
        Assert.DoesNotContain("Gabriel",
            limpo.Network[0].Metrics[0].Value);
    }

    [Fact]
    public void Sanitize_Perifericos_ImpressoraRenomeada_SoTipoFabricanteEstadoEDriver()
    {
        // Restante do I-13, no espírito do C-36: o nome da fila da
        // impressora é texto livre renomeável e nunca sai no
        // relatório; tipo, fabricante, estado e driver sobrevivem.
        var data = new ReportData
        {
            System = new()
            {
                new ReportNode("Periféricos", null, new()
                {
                    new ReportNode("Impressora do Gabriel — Sala", null, new()
                    {
                        new ReportNode("Tipo", "Impressora", null),
                        new ReportNode("Fabricante", "HP", null),
                        new ReportNode("Estado", "Funcionando", null),
                        new ReportNode("Driver", "32.0.15.6094", null),
                    }),
                }),
            },
        };
        ReportData limpo = ReportBuilder.Sanitize(data);
        ReportNode item = limpo.System[0].Children![0];
        Assert.Equal("Impressora", item.Name);
        Assert.Equal("HP", item.Children![1].Value);
        Assert.Equal("Funcionando", item.Children![2].Value);
        Assert.Equal("32.0.15.6094", item.Children![3].Value);
        Assert.DoesNotContain("Gabriel", item.Name);
        Assert.DoesNotContain("Sala", item.Name);
    }

    [Fact]
    public void Sanitize_Perifericos_ImpressoraComIpNoNome_NaoSai()
    {
        var data = new ReportData
        {
            System = new()
            {
                new ReportNode("Periféricos", null, new()
                {
                    new ReportNode(@"HP LaserJet (192.168.0.20) em \\PC-DA-CASA", null, new()
                    {
                        new ReportNode("Tipo", "Impressora", null),
                    }),
                }),
            },
        };
        ReportData limpo = ReportBuilder.Sanitize(data);
        Assert.Equal("Impressora", limpo.System[0].Children![0].Name);
    }

    [Fact]
    public void Sanitize_Perifericos_BluetoothViraTipoGenerico_SemNomeDoAparelho()
    {
        var data = new ReportData
        {
            System = new()
            {
                new ReportNode("Periféricos", null, new()
                {
                    new ReportNode("Mouse do Gabriel", null, new()
                    {
                        new ReportNode("Tipo", "Mouse", null),
                        new ReportNode("Conexão", "Bluetooth", null),
                    }),
                }),
            },
        };
        ReportData limpo = ReportBuilder.Sanitize(data);
        ReportNode item = limpo.System[0].Children![0];
        Assert.Equal("Mouse Bluetooth", item.Name);
        Assert.DoesNotContain("Gabriel", item.Name);
    }

    [Fact]
    public void Sanitize_Perifericos_ModeloComFioPermanece()
    {
        // Trava contra higienização excessiva: nome-modelo de
        // periférico USB/PS2/I2C é modelo de produto, como
        // webcam/monitor/áudio, e continua no relatório.
        var data = new ReportData
        {
            System = new()
            {
                new ReportNode("Periféricos", null, new()
                {
                    new ReportNode("Logitech G502 HERO", null, new()
                    {
                        new ReportNode("Tipo", "Mouse", null),
                    }),
                    new ReportNode("ELAN Input Device", null, new()
                    {
                        new ReportNode("Tipo", "Touchpad", null),
                    }),
                }),
            },
        };
        ReportData limpo = ReportBuilder.Sanitize(data);
        Assert.Equal("Logitech G502 HERO", limpo.System[0].Children![0].Name);
        Assert.Equal("ELAN Input Device", limpo.System[0].Children![1].Name);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("Wi-Fi · link 866 Mbps", "link 866 Mbps")]
    [InlineData("Ethernet", "Ethernet")]
    public void NetworkAdapterSummary_Casos(string? valor, string esperado) =>
        Assert.Equal(esperado, ReportBuilder.NetworkAdapterSummary(valor));

    [Fact]
    public void ToNode_FiltraFilhosSensiveisEMantemOsDemais()
    {
        var root = new InfoNode { Header = "Placa-mãe" };
        root.Add("Fabricante", "ASUS");
        root.Add("Número de série", "ABC123");
        var rede = root.Add("Rede");
        rede.Add("Endereço MAC", "AA:BB:CC:DD:EE:FF");
        rede.Add("Velocidade", "1 Gbps");

        var report = ReportBuilder.ToNode(root);
        Assert.NotNull(report);
        Assert.Equal(new[] { "Fabricante", "Rede" }, report!.Children!.Select(c => c.Name).ToArray());
        Assert.Equal("ASUS", report.Children![0].Value);
        Assert.Equal(new[] { "Velocidade" }, report.Children![1].Children!.Select(c => c.Name).ToArray());
    }

    [Fact]
    public void ToNode_ValorVazioViraNullESemFilhosNaoCriaLista()
    {
        var report = ReportBuilder.ToNode(new InfoNode { Header = "CPU", Value = "" });
        Assert.NotNull(report);
        Assert.Null(report!.Value);
        Assert.Null(report.Children);
    }

    [Fact]
    public void Csv_EscapaAspasEVirgulas()
    {
        var data = new ReportData
        {
            Date = new DateTime(2026, 12, 13, 4, 0, 0),
            Sensors = new() { new ReportSensor("GPU \"X\"", "Temperatura", "Core, hotspot", "65 °C", "40 °C", "80 °C") },
            Benchmarks = new() { new ReportBench(new DateTime(2026, 12, 12, 20, 0, 0), "gpu", "120 FPS") },
        };
        string csv = ReportBuilder.Csv(data);
        Assert.Contains("tipo,grupo,item,valor,minimo,maximo,data", csv);
        Assert.Contains("\"GPU \"\"X\"\"\"", csv);
        Assert.Contains("\"Temperatura · Core, hotspot\"", csv);
        Assert.Contains("\"benchmark\",\"gpu\",\"120 FPS\"", csv);
    }

    [Fact]
    public void Json_TrazEstruturaEsperadaSemNomeDaMaquina()
    {
        var data = new ReportData
        {
            AppVersion = "0.17.0",
            Disks = new()
            {
                new ReportDisk("SSD 1 TB", "NVMe", "SAUDÁVEL", "sem erros",
                    new List<KeyValuePair<string, string>> { new("vida útil", "98%") }),
            },
        };
        string json = ReportBuilder.Json(data);
        Assert.Contains("\"computador\": \"Computador\"", json);
        Assert.Contains("\"versao_do_programa\": \"0.17.0\"", json);
        Assert.Contains("\"saude\": \"SAUDÁVEL\"", json);
        Assert.Contains("\"vida útil\": \"98%\"", json);
        Assert.DoesNotContain(Environment.MachineName, json);
    }

    [Fact]
    public void Html_EscapaTextoDoHardware()
    {
        var data = new ReportData
        {
            Sensors = new() { new ReportSensor("<script>alert(1)</script>", "Temperatura", "Core & cia", "65 °C", "", "") },
        };
        string html = ReportBuilder.Html(data);
        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("Core &amp; cia", html);
        Assert.Contains("Números de série foram omitidos", html);
    }

    [Theory]
    [InlineData("SAUDÁVEL", "badge ok")]
    [InlineData("SEM DADOS", "badge na")]
    [InlineData("CRÍTICO", "badge bad")]
    public void Html_SeloDoDiscoSegueOVerdito(string verdict, string badge)
    {
        var data = new ReportData
        {
            Disks = new() { new ReportDisk("SSD", "", verdict, "motivo", new List<KeyValuePair<string, string>>()) },
        };
        Assert.Contains(badge, ReportBuilder.Html(data));
    }

    [Fact]
    public void Render_DespachaPorFormato()
    {
        var data = new ReportData { AppVersion = "0.17.0" };
        Assert.StartsWith("tipo,grupo", ReportBuilder.Render("csv", data));
        Assert.Contains("versao_do_programa", ReportBuilder.Render("json", data));
        Assert.Contains("<html", ReportBuilder.Render("html", data));
        Assert.Contains("<html", ReportBuilder.Render("desconhecido", data));
        Assert.Contains("<html", ReportBuilder.Render(null, data));
    }

    [Fact]
    public void TodosOsFormatos_OmitemIpLocalEMacDeQualquerSecao()
    {
        var data = new ReportData
        {
            Network = new()
            {
                new ReportDisk("Rede", "192.168.0.10", "ESTÁVEL", "gateway 192.168.0.1",
                    new List<KeyValuePair<string, string>>
                    {
                        new("IP / Gateway / DNS", "192.168.0.10 / 192.168.0.1 / 8.8.8.8"),
                        new("ping", "3 ms"),
                    }),
            },
            Disks = new()
            {
                new ReportDisk("SSD AA:BB:CC:DD:EE:FF", "", "SAUDÁVEL", "",
                    new List<KeyValuePair<string, string>> { new("serial", "ABC123") }),
            },
            Sensors = new() { new ReportSensor("Placa 10.0.0.5", "Rede", "link", "1 Gbps", "", "") },
            Benchmarks = new() { new ReportBench(new DateTime(2026, 12, 13), "rede", "host 172.16.0.9") },
        };
        foreach (string saida in new[] { ReportBuilder.Html(data), ReportBuilder.Json(data), ReportBuilder.Csv(data) })
        {
            Assert.DoesNotContain("192.168.0.10", saida);
            Assert.DoesNotContain("192.168.0.1", saida);
            Assert.DoesNotContain("AA:BB:CC:DD:EE:FF", saida);
            Assert.DoesNotContain("ABC123", saida);
            Assert.DoesNotContain("10.0.0.5", saida);
            Assert.DoesNotContain("172.16.0.9", saida);
        }
        Assert.Contains("3 ms", ReportBuilder.Json(data));
    }

    [Fact]
    public void Json_MetricaRepetidaNaoDerrubaETrazEsquema()
    {
        var data = new ReportData
        {
            Disks = new()
            {
                new ReportDisk("SSD", "", "SAUDÁVEL", "",
                    new List<KeyValuePair<string, string>> { new("temp", "40 °C"), new("temp", "42 °C") }),
            },
        };
        string json = ReportBuilder.Json(data);
        Assert.Contains("\"esquema\": 1", json);
        Assert.Contains("40 °C · 42 °C", json);
    }

    [Fact]
    public void Csv_NeutralizaFormulaMasPreservaNumeroNegativo()
    {
        var data = new ReportData
        {
            Sensors = new()
            {
                new ReportSensor("=cmd|' /C calc'!A0", "Temperatura", "Core", "-5 °C", "", ""),
                new ReportSensor("@SUM(A1:A9)", "Temperatura", "Core", "+3 °C", "", ""),
            },
        };
        string csv = ReportBuilder.Csv(data);
        Assert.Contains("\"'=cmd", csv);
        Assert.Contains("\"'@SUM", csv);
        Assert.Contains("\"-5 °C\"", csv);
    }

    [Fact]
    public void Comparacoes_EntramNosTresFormatosSemMudarEsquema()
    {
        var when = new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        var data = new ReportData
        {
            Comparisons = new()
            {
                new MetricComparison("rede:pingInternetMs", "Diagnóstico de rede",
                    20, 40, 40, 2, when, LowerIsBetter: true,
                    PreviousTimestampUtc: when.AddDays(-6)),
            },
        };
        Assert.Contains("Antes / depois", ReportBuilder.Html(data));
        Assert.Contains("menor é melhor", ReportBuilder.Html(data));
        string json = ReportBuilder.Json(data);
        Assert.Contains("\"esquema\": 1", json);
        Assert.Contains("\"comparacoes\"", json);
        Assert.Contains("\"menor_e_melhor\": true", json);
        Assert.Contains("\"comparacao\"", ReportBuilder.Csv(data));
    }

    [Fact]
    public void GraficoAntesDepois_SvgAcessivelSemScript()
    {
        var cmp = new[]
        {
            new MetricComparison("cpu:multi", "CPU <multi>", 120, 100, 100, 3,
                DateTimeOffset.UnixEpoch),
            new MetricComparison("neg", "Negativa", -5, 1, 1, 1,
                DateTimeOffset.UnixEpoch),
            new MetricComparison("zero", "Zero", 0, 0, 0, 1,
                DateTimeOffset.UnixEpoch),
        };
        string svg = ReportBuilder.ComparisonChartSvg(cmp);
        Assert.Contains("<svg", svg);
        Assert.Contains("role=\"img\"", svg);
        Assert.Contains("CPU &lt;multi&gt;", svg);
        Assert.DoesNotContain("Negativa", svg);
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
        // Largura SVG sempre com ponto decimal, nunca vírgula de cultura.
        Assert.DoesNotContain("width=\"316,", svg);
        Assert.Equal("", ReportBuilder.ComparisonChartSvg(
            Array.Empty<MetricComparison>()));
        string html = ReportBuilder.Html(new ReportData { Comparisons = cmp.ToList() });
        Assert.Contains("class=\"chart\"", html);
    }

    [Fact]
    public void ComparacaoExtremaElogoInvalido_NaoQuebramExportacao()
    {
        var when = new DateTimeOffset(2026, 12, 14, 4, 0, 0, TimeSpan.Zero);
        var data = new ReportData
        {
            LogoBase64 = "\"><script>alert(1)</script>",
            Comparisons = new()
            {
                // Delta transbordaria para Infinity sem o teto finito.
                new MetricComparison("extrema", "Extrema", 1e308, 1e-308,
                    1e-308, 2, when),
                new MetricComparison("nan", "NaN", 10, double.NaN, 10, 2, when),
            },
        };
        string json = ReportBuilder.Json(data); // não lança
        Assert.Contains("\"chave\": \"extrema\"", json);
        Assert.DoesNotContain("\"chave\": \"nan\"", json);
        Assert.DoesNotContain("Infinity", ReportBuilder.Csv(data));
        string html = ReportBuilder.Html(data);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("data:image/png", html);
        // Logo base64 válido continua entrando.
        string comLogo = ReportBuilder.Html(new ReportData
        {
            LogoBase64 = "aGVsbG8=",
        });
        Assert.Contains("data:image/png;base64,aGVsbG8=", comLogo);
    }

    [Fact]
    public void HasSensitiveValue_TextoGiganteNaoTravaEFalhaFechado()
    {
        // "a-a-a-..." tem fronteira de palavra a cada letra e a classe
        // do e-mail inclui o hífen: sem timeout, cada início varria o
        // resto do texto (quadrático) e travava a abertura/importação.
        string gigante = string.Concat(Enumerable.Repeat("a-", 100_000));
        Assert.True(ReportBuilder.HasSensitiveValue(gigante));
        Assert.True(ReportBuilder.HasSensitiveValue("contato: pessoa@exemplo.com"));
        Assert.False(ReportBuilder.HasSensitiveValue("temperatura da cpu"));
    }
}



