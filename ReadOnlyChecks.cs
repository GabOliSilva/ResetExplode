using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Checagens só leitura da Otimização (item 3 da fila de
/// Otimização/Upgrade aprovada por Gabriel em 2026-12-19):
/// monitor abaixo da taxa máxima que ele declara, RAM em canal
/// único, RAM rodando abaixo do perfil (XMP/EXPO) e disco do
/// sistema quase cheio. Lógica pura: recebe os números já lidos
/// (coleta WMI/DriveInfo fica no SystemInfoCollector) e devolve
/// o veredito de cada checagem. Nada aqui muda configuração,
/// mexe em BIOS ou apaga arquivo: só aponta, com o número lido
/// na frase. Leitura ausente ou implausível vira SemLeitura —
/// nunca afirmação sem prova (mesma régua do restante do app).
/// </summary>
internal static class ReadOnlyChecks
{
    internal enum State { Ok, Attention, Unknown }

    internal readonly record struct Check(string Id, State State, string Text);

    /// <summary>Dados crus das checagens, como lidos da máquina.
    /// Campo nulo/zero = aquela leitura não foi possível.</summary>
    internal readonly record struct Data(
        int? MonitorCurrentHz, int? MonitorMaxHz,
        int RamModules, int? RamDistinctChannels,
        int RamConfigured, int RamTarget,
        long? DiskFreeBytes, long? DiskTotalBytes);

    /// <summary>Fatos de RAM do Assistente de upgrade, derivados
    /// dos mesmos dados crus das checagens, com a mesma régua de
    /// RamChannels/RamProfile: SemLeitura (Unknown) vira null —
    /// sem leitura, o assistente não afirma nada sobre a RAM;
    /// Atenção vira true; Ok vira false (lido e sem problema).
    /// Derivação pura: nenhuma coleta acontece aqui.</summary>
    internal static (bool? SingleChannel, bool? BelowProfile) RamUpgradeFacts(Data d)
    {
        bool? FromState(State state) => state switch
        {
            State.Attention => true,
            State.Ok => false,
            _ => null,
        };
        return (FromState(RamChannels(d.RamModules, d.RamDistinctChannels).State),
                FromState(RamProfile(d.RamConfigured, d.RamTarget).State));
    }

    /// <summary>Ordem de exibição do mockup aprovado da Otimização
    /// (Frente P, ficha D4 #28): Disco → Memória no perfil → Monitor
    /// → Canais. Só a ordem de apresentação muda; cada checagem
    /// segue com a mesma régua e o mesmo veredito.</summary>
    internal static IReadOnlyList<Check> Evaluate(Data d)
    {
        return new[]
        {
            SystemDisk(d.DiskFreeBytes, d.DiskTotalBytes),
            RamProfile(d.RamConfigured, d.RamTarget),
            Monitor(d.MonitorCurrentHz, d.MonitorMaxHz),
            RamChannels(d.RamModules, d.RamDistinctChannels),
        };
    }

    /// <summary>Monitor rodando abaixo da maior taxa que o
    /// próprio monitor declara aceitar (EDID). Taxa atual maior
    /// que a declarada é leitura implausível (overclock de painel
    /// ou EDID incompleto): SemLeitura, sem acusar nem aprovar.</summary>
    internal static Check Monitor(int? currentHz, int? maxHz)
    {
        if (currentHz is not { } cur || maxHz is not { } max ||
            cur is < 24 or > 1000 || max is < 24 or > 1000 || cur > max)
            return new Check("monitor", State.Unknown,
                "Taxa do monitor: não deu para comparar a taxa atual com a máxima do monitor.");
        return cur < max
            ? new Check("monitor", State.Attention,
                $"Taxa do monitor: está em {cur} Hz, mas ele aceita até {max} Hz. " +
                "Confira em Configurações do Windows > Sistema > Tela > Tela avançada.")
            : new Check("monitor", State.Ok,
                $"Taxa do monitor: rodando na taxa máxima dele ({cur} Hz).");
    }

    /// <summary>RAM em canal único: 1 módulo só, ou módulos
    /// todos no mesmo canal. Sem como identificar os canais,
    /// SemLeitura — nunca chuta dual/single.</summary>
    internal static Check RamChannels(int modules, int? distinctChannels)
    {
        if (modules <= 0)
            return new Check("ram-canais", State.Unknown,
                "Canais da memória: não deu para ler os módulos instalados.");
        if (modules == 1)
            return new Check("ram-canais", State.Attention,
                "Canais da memória: 1 módulo só (canal único). Um segundo módulo igual " +
                "liga o dual channel e a memória fica bem mais rápida.");
        if (distinctChannels is not { } distinct)
            return new Check("ram-canais", State.Unknown,
                "Canais da memória: não deu para identificar os canais pelos nomes dos slots. Veja o manual da placa.");
        return distinct >= 2
            ? new Check("ram-canais", State.Ok,
                $"Canais da memória: {modules} módulos em {distinct} canais (dual channel ou mais).")
            : new Check("ram-canais", State.Attention,
                "Canais da memória: os módulos estão no mesmo canal (canal único). " +
                "Nos slots recomendados pelo manual da placa, eles ligam o dual channel.");
    }

    /// <summary>RAM abaixo do perfil: velocidade em uso menor
    /// que 95% da velocidade do perfil (part number ou nominal,
    /// mesma régua do ProfileEstimate do coletor). Sem alvo
    /// conhecido, SemLeitura: apontar BIOS sem prova seria chute.
    /// A frase só aponta — ativar XMP/EXPO é decisão na BIOS,
    /// o app não mexe nisso.</summary>
    internal static Check RamProfile(int configured, int target)
    {
        if (configured <= 0)
            return new Check("ram-perfil", State.Unknown,
                "Memória no perfil dela: não deu para ler a velocidade em uso.");
        if (target <= 0)
            return new Check("ram-perfil", State.Unknown,
                "Memória no perfil dela: sem como estimar o perfil (o módulo não declara a velocidade). Confira na BIOS.");
        return configured < target * 0.95
            ? new Check("ram-perfil", State.Attention,
                $"Memória no perfil dela: rodando a {configured} MT/s, abaixo dos {target} MT/s do perfil. " +
                "Provavelmente o XMP/EXPO está desligado na BIOS — ativar é por lá, o app não mexe em BIOS.")
            : new Check("ram-perfil", State.Ok,
                $"Memória no perfil dela: rodando a {configured} MT/s, no perfil dela.");
    }

    /// <summary>Disco do sistema quase cheio: abaixo de 15% de
    /// espaço livre é atenção; abaixo de 5%, atenção urgente
    /// (Windows e jogos começam a falhar por falta de espaço).
    /// A checagem só avisa — não apaga nada.</summary>
    internal static Check SystemDisk(long? freeBytes, long? totalBytes)
    {
        if (freeBytes is not { } free || totalBytes is not { } total ||
            total <= 0 || free < 0 || free > total)
            return new Check("disco-sistema", State.Unknown,
                "Disco do sistema: não deu para ler o espaço livre.");
        double frac = (double)free / total;
        string pct = frac.ToString("P0", CultureInfo.CurrentCulture);
        string gb = (free / 1073741824.0).ToString("0.0", CultureInfo.CurrentCulture);
        if (frac < 0.05)
            return new Check("disco-sistema", State.Attention,
                $"Disco do sistema: quase cheio — só {pct} livre ({gb} GB). " +
                "O Windows pode falhar ao atualizar e jogos ao instalar. Libere espaço pela Limpeza de Disco do Windows.");
        if (frac < 0.15)
            return new Check("disco-sistema", State.Attention,
                $"Disco do sistema: apertado — {pct} livre ({gb} GB). Vale liberar espaço antes que aperte de vez.");
        return new Check("disco-sistema", State.Ok,
            $"Disco do sistema: {pct} livre ({gb} GB).");
    }

    /// <summary>Linha da lista agrupada de checagens: título (o tema
    /// antes dos dois-pontos do texto da checagem), detalhe (o resto da
    /// frase, sem perder uma palavra) e a palavra do estado para a
    /// pílula (OK / Atenção / Sem leitura — legível sem cor).</summary>
    internal sealed record CheckRow(string Title, string Detail, string StateText);

    internal static IReadOnlyList<CheckRow> CheckRows(IReadOnlyList<Check>? checks) =>
        (checks ?? Array.Empty<Check>()).Select(c =>
        {
            int sep = c.Text.IndexOf(": ", StringComparison.Ordinal);
            string title = sep > 0 ? c.Text[..sep] : c.Text;
            string detail = sep > 0 ? c.Text[(sep + 2)..] : "";
            string state = c.State switch
            {
                State.Ok => "OK",
                State.Attention => "Atenção",
                _ => "Sem leitura",
            };
            return new CheckRow(title, detail, state);
        }).ToList();

    /// <summary>Bloco de texto das checagens para a tela, uma por
    /// linha, com a palavra do estado na frente (legível também
    /// para leitor de tela, sem depender de cor nem de símbolo).</summary>
    internal static string ChecksText(IReadOnlyList<Check>? checks)
    {
        if (checks is null || checks.Count == 0)
            return "Não deu para fazer as checagens agora.";
        return string.Join("\n", checks.Select(c => c.State switch
        {
            State.Ok => "OK — " + c.Text,
            State.Attention => "ATENÇÃO — " + c.Text,
            _ => "SEM LEITURA — " + c.Text,
        }));
    }
}
