using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Identidade do adaptador de rede físico a partir do
/// Win32_NetworkAdapter (e do driver assinado correspondente):
/// nome, fabricante, tipo, velocidade do link, estado da conexão
/// e versão do driver. Funções puras: a coleta WMI fica no
/// SystemInfoCollector. Nome e fabricante passam pela régua de
/// placeholder do projeto (NotebookProfile.Clean/DisplayMaker):
/// placeholder vira ausência honesta, nunca nome inventado.
/// Só adaptador físico entra: adaptador virtual/de VPN não é a
/// conexão da pessoa e não ganha ficha aqui. O endereço MAC não
/// é coletado nem exibido (identificador da máquina; relatório é
/// anonimizado). Padrão Wi-Fi (n/ac/ax) e sinal não são expostos
/// por essa consulta do Windows, então não são afirmados.
/// </summary>
public static class NetAdapterInfo
{
    /// <summary>Texto da seção quando nenhum adaptador físico
    /// legível foi coletado: ausência honesta, nunca "Erro ao ler"
    /// na tela/relatório.</summary>
    internal const string AbsenceText = "Não identificado";

    /// <summary>A seção mostra a ausência quando nada foi coletado.</summary>
    internal static bool ShouldShowAbsence(int collected) => collected <= 0;

    /// <summary>Só adaptador físico entra na ficha: o campo
    /// PhysicalAdapter do WMI precisa ser verdadeiro; ausente ou
    /// falso é virtual/sem prova física e fica fora.</summary>
    internal static bool ShouldInclude(object? physicalAdapter)
        => physicalAdapter is true;

    /// <summary>Nome de exibição do adaptador: o nome limpo do
    /// Windows; sem nome útil, o fabricante limpo; sem nenhum dos
    /// dois, null (o adaptador não ganha linha com nome falso).</summary>
    internal static string? DisplayName(string? name, string? manufacturer)
    {
        if (NotebookProfile.Clean(name) is { } clean) return clean;
        return NotebookProfile.DisplayMaker(manufacturer);
    }

    /// <summary>Fabricante para a linha de detalhe: marca comercial
    /// (DisplayMaker). Quando o nome de exibição já começa com a
    /// marca, a linha é redundante e some (null).</summary>
    internal static string? MakerLine(string? displayName, string? manufacturer)
    {
        string? maker = NotebookProfile.DisplayMaker(manufacturer);
        if (maker is null) return null;
        if (displayName is not null &&
            displayName.StartsWith(maker, StringComparison.OrdinalIgnoreCase))
            return null;
        return maker;
    }

    /// <summary>Tipo do adaptador pelo AdapterTypeId documentado
    /// do Win32_NetworkAdapter: 0 é Ethernet 802.3 e 9 é Wireless.
    /// Qualquer outro código é ausência (null), nunca rótulo
    /// chutado para VPN, Bluetooth ou barramento interno.</summary>
    internal static string? KindText(int adapterTypeId) => adapterTypeId switch
    {
        0 => "Ethernet (cabo)",
        9 => "Wi-Fi",
        _ => null,
    };

    /// <summary>Velocidade do link que o Windows relata (Speed, em
    /// bits por segundo): zero/ausente é sem leitura (null), nunca
    /// "0 Mbps". Acima de 1 Gbit/s sai em Gbps; abaixo, em Mbps
    /// (ou Kbps no link muito lento), sem casa decimal inútil.</summary>
    internal static string? SpeedText(ulong bitsPerSecond)
    {
        if (bitsPerSecond == 0) return null;
        if (bitsPerSecond >= 1_000_000_000)
        {
            double gbps = bitsPerSecond / 1_000_000_000.0;
            return gbps.ToString("0.##", CultureInfo.InvariantCulture) + " Gbps";
        }
        if (bitsPerSecond >= 1_000_000)
        {
            double mbps = bitsPerSecond / 1_000_000.0;
            return mbps.ToString("0.##", CultureInfo.InvariantCulture) + " Mbps";
        }
        double kbps = bitsPerSecond / 1_000.0;
        return kbps.ToString("0.##", CultureInfo.InvariantCulture) + " Kbps";
    }

    /// <summary>Estado da conexão pelo NetConnectionStatus
    /// documentado: 2 é Connected e 0/7 são desconectado/mídia
    /// desconectada. Estado transitório ou fora do mapa é
    /// ausência (null), nunca estado inventado.</summary>
    internal static string? ConnectionText(int netConnectionStatus) => netConnectionStatus switch
    {
        2 => "Conectado",
        0 => "Desconectado",
        7 => "Desconectado",
        _ => null,
    };

    /// <summary>Versão do driver (Win32_PnPSignedDriver.DriverVersion):
    /// só passa sequência numérica com pontos (ex.: "12.19.1.37").
    /// A régua geral de texto não serve aqui, porque versão pura é
    /// rejeitada como placeholder de modelo; texto livre, vazio ou
    /// versão zerada é ausência (null).</summary>
    internal static string? DriverVersionText(string? version)
    {
        string t = (version ?? "").Trim();
        if (t.Length == 0) return null;
        string[] parts = t.Split('.');
        if (parts.Length < 2) return null;
        bool anyNonZero = false;
        foreach (string part in parts)
        {
            if (part.Length == 0) return null;
            foreach (char c in part)
                if (!char.IsDigit(c)) return null;
            if (part.TrimStart('0').Length > 0) anyNonZero = true;
        }
        return anyNonZero ? t : null;
    }

    /// <summary>Chave de deduplicação: o PNPDeviceID distingue o
    /// adaptador Wi-Fi do Ethernet — os dois coexistem ligados ao
    /// mesmo tempo e nenhum some. Sem PNP, o nome limpo em
    /// minúsculas. Sem nenhum dos dois, null: sem chave não há
    /// como saber se é repetição, e o item entra.</summary>
    internal static string? DedupeKey(string? pnpDeviceId, string? name)
    {
        if (NotebookProfile.Clean(pnpDeviceId) is { } pnp)
            return "pnp:" + pnp.ToUpperInvariant();
        if (NotebookProfile.Clean(name) is { } clean)
            return "nome:" + clean.ToUpperInvariant();
        return null;
    }
}
