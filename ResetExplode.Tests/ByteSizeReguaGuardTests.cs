using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-STRINGS-REGUA-TAMANHO (E3-06/I2 da Etapa 3): o ByteSize tem duas
/// reguas com os mesmos rotulos KB/MB/GB/TB — binaria (1024: espaco
/// livre/usado, memoria, download) e decimal (1000: capacidade nominal
/// do disco). As duas estao certas nos seus contextos (padrao do
/// Windows); o defeito seria MISTURAR as duas na mesma frase composta,
/// comparando lados de reguas diferentes como se fossem a mesma —
/// diferenca invisivel de ~7% em GB. A regra escrita vive no comentario
/// do ByteSize; esta guarda trava as duas metades dela:
/// (1) nenhum trecho de codigo (declaracao ate o ';') formata com as
/// duas reguas ao mesmo tempo, nem pelos atalhos nomeados (DriveCard.Fmt
/// e binario; DiskHealth.FmtSize e SystemInfoCollector.DiskCapacity sao
/// decimais);
/// (2) o inventario abaixo nomeia TODOS os pontos de composicao reais
/// com a regua e o veredito de cada um — ponto novo (arquivo novo
/// usando ByteSize, ou arquivo ganhando a outra regua) reprova ate ser
/// inventariado com veredito.
/// Inventario medido na main 64a796c (frente 5 da Etapa 3):
/// - SensorRow.cs [binaria]: dados de sensor (Data/SmallData/Throughput)
///   — regua unica, valores de fluxo; veredito: certo.
/// - DriverPresentation.cs [binaria]: tamanho do pacote do driver entre
///   parenteses — regua unica; veredito: certo.
/// - DriveMap.cs [binaria]: DriveCard.Fmt, a frase "usados · livres de
///   total" formata os tres lados com a mesma regua; veredito: certo.
/// - AppUpdateService.cs [binaria]: progresso do download ("X de Y") —
///   os dois lados binarios; veredito: certo.
/// - AppUpdate.cs [binaria]: tamanho do executavel baixado — regua
///   unica; veredito: certo.
/// - SystemInfoCollector.cs [decimal]: DiskCapacity, a "Capacidade" do
///   disco fisico — regua unica, campo nomeado; veredito: certo.
/// - DiskHealth.cs [decimal]: FmtSize, a linha de metadados da Saude do
///   disco — regua unica; veredito: certo.
/// Nenhum ponto mistura; nenhum ponto precisou mudar de regua.
/// </summary>
public sealed class ByteSizeReguaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly string[] TokensBinaria =
        { "ByteSize.Binary", "DriveCard.Fmt(", "DriveMap.Fmt(" };

    private static readonly string[] TokensDecimal =
        { "ByteSize.Decimal", "FmtSize(", "DiskCapacity(" };

    private static readonly Dictionary<string, string> Inventario = new()
    {
        ["SensorRow.cs"] = "Binary",
        ["DriverPresentation.cs"] = "Binary",
        ["DriveMap.cs"] = "Binary",
        ["AppUpdateService.cs"] = "Binary",
        ["AppUpdate.cs"] = "Binary",
        ["SystemInfoCollector.cs"] = "Decimal",
        ["DiskHealth.cs"] = "Decimal",
    };

    private static IEnumerable<string> ArquivosDoApp() =>
        Directory.EnumerateFiles(Raiz, "*.cs");

    [Fact]
    public void NenhumTrecho_MisturaAsDuasReguas()
    {
        var ofensas = new List<string>();
        foreach (string arquivo in ArquivosDoApp())
        {
            string nome = Path.GetFileName(arquivo);
            string texto = File.ReadAllText(arquivo);
            foreach (string trecho in texto.Split(';'))
            {
                bool bin = TokensBinaria.Any(t =>
                    trecho.Contains(t, StringComparison.Ordinal));
                bool dec = TokensDecimal.Any(t =>
                    trecho.Contains(t, StringComparison.Ordinal));
                if (bin && dec)
                    ofensas.Add(nome + ": " + trecho.Trim()
                        .Replace("\n", " ", StringComparison.Ordinal)[..Math.Min(80, trecho.Trim().Length)]);
            }
        }
        Assert.True(ofensas.Count == 0,
            "frase composta misturando regua binaria e decimal: "
            + string.Join(" | ", ofensas));
    }

    [Fact]
    public void Inventario_NomeiaTodosOsPontosDeComposicao()
    {
        var real = new Dictionary<string, SortedSet<string>>();
        foreach (string arquivo in ArquivosDoApp())
        {
            string nome = Path.GetFileName(arquivo);
            if (nome == "ByteSize.cs") continue; // a definicao, nao um ponto
            string texto = File.ReadAllText(arquivo);
            var reguas = new SortedSet<string>();
            if (texto.Contains("ByteSize.Binary", StringComparison.Ordinal))
                reguas.Add("Binary");
            if (texto.Contains("ByteSize.Decimal", StringComparison.Ordinal))
                reguas.Add("Decimal");
            if (reguas.Count > 0) real[nome] = reguas;
        }
        var esperado = Inventario.ToDictionary(
            kv => kv.Key, kv => new SortedSet<string> { kv.Value });
        string Juntar(Dictionary<string, SortedSet<string>> d) =>
            string.Join(" | ", d.OrderBy(kv => kv.Key)
                .Select(kv => kv.Key + "=" + string.Join("+", kv.Value)));
        Assert.True(Juntar(real) == Juntar(esperado),
            "inventario divergente. real: " + Juntar(real)
            + " || esperado: " + Juntar(esperado));
    }
}
