namespace ResetExplode;

/// <summary>Silhueta do "My home" interativo da Visão geral.</summary>
internal enum MyHomeShape
{
    Notebook,
    Gabinete,
    Generico,
}

/// <summary>
/// Núcleo puro do "My home" (F03-6/I-1): decide a silhueta a partir do
/// tipo detectado da máquina e monta as peças clicáveis a partir do que
/// foi coletado de verdade. Sem UI e sem chute: tipo desconhecido vira
/// silhueta genérica, peça sem leitura continua na lista dizendo que
/// não foi identificada (nunca some em silêncio, régua F03-3) e nenhuma
/// porta ou quantidade física é inventada — o Windows não expõe isso
/// (trava de desenho da auditoria). As peças reusam os destinos que o
/// DashGo_Click já conhece (sensores, GPU, sistema e discos).
/// </summary>
internal static class MyHomePresentation
{
    /// <summary>Peça clicável do My home: título, valor coletado e página de detalhe.</summary>
    internal sealed record Part(string Key, string Title, string Value, string Target);

    internal static MyHomeShape ShapeFor(NotebookKind kind) => kind switch
    {
        NotebookKind.Notebook => MyHomeShape.Notebook,
        NotebookKind.Desktop => MyHomeShape.Gabinete,
        _ => MyHomeShape.Generico,
    };

    internal static string TitleFor(MyHomeShape shape) => shape switch
    {
        MyHomeShape.Notebook => "Meu notebook",
        MyHomeShape.Gabinete => "Meu gabinete",
        _ => "Meu computador",
    };

    /// <summary>
    /// Peças na ordem fixa processador, placa de vídeo, memória e disco
    /// C:. Valor vazio ou só espaços vira o texto de ausência da peça;
    /// valor presente é aparado e mantido como coletado.
    /// </summary>
    internal static IReadOnlyList<Part> BuildParts(
        string? cpu, string? gpu, string? ram, string? disk)
    {
        static string Value(string? value, string absent) =>
            string.IsNullOrWhiteSpace(value) ? absent : value.Trim();

        return new[]
        {
            new Part("cpu", "Processador",
                Value(cpu, "Não identificado"), "PageSensors"),
            new Part("gpu", "Placa de vídeo",
                Value(gpu, "Não identificada neste computador"), "PageComponents"),
            new Part("ram", "Memória RAM",
                Value(ram, "Sem leitura"), "PageSystem"),
            new Part("disco", "Disco C:",
                Value(disk, "Unidade C: não encontrada"), "PageComponents"),
        };
    }
}
