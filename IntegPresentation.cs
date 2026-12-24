using System.Globalization;
using System.IO;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Registro de diagnóstico puro da aba de integração: últimas 80 linhas
/// com horário. A janela só exibe e rola para o fim.
/// </summary>
internal sealed class DiagLog
{
    internal const int MaxLines = 80;
    private readonly Queue<string> _lines = new();

    internal string Add(DateTime when, string line, CultureInfo culture)
    {
        // Painel copiável que a pessoa cola em pedido de ajuda: mesma
        // régua de log/relatório, sem caminho com nome de usuário.
        line = AppLog.RedactSensitive(AppLog.RedactLocalPaths(line ?? ""));
        _lines.Enqueue($"{when.ToString("HH:mm:ss", culture)}  {line}");
        while (_lines.Count > MaxLines) _lines.Dequeue();
        return string.Join("\n", _lines);
    }

    internal int Count => _lines.Count;

    /// <summary>Esvazia o registro (defeito 4 do rodízio): tentativa
    /// nova de conexão começa com o painel limpo, para a falha da
    /// tentativa anterior não conviver com o "Conectando…" da
    /// corrente como se já tivesse concluído.</summary>
    internal void Clear() => _lines.Clear();
}

/// <summary>Tom da pílula de estado de uma integração (S8).</summary>
internal enum IntegStatusKind { Neutral, Ok, Warn, Error }

/// <summary>
/// Apresentação pura da aba RESET INTEGRAÇÃO: cores rápidas, status das
/// pontes (Corsair/OpenRGB/Razer), controle e sliders. Sem UI e sem rede.
/// </summary>
internal static class IntegPresentation
{
    /// <summary>Cores rápidas (nome + RGB).</summary>
    internal static readonly (string Name, byte R, byte G, byte B)[] Swatches =
    {
        ("Branco", 255, 255, 255), ("Vermelho", 255, 0, 0), ("Laranja", 255, 110, 0),
        ("Amarelo", 255, 210, 0), ("Verde", 0, 255, 60), ("Ciano", 0, 220, 255),
        ("Azul", 0, 80, 255), ("Roxo", 150, 0, 255), ("Rosa", 255, 0, 160),
    };

    /// <summary>Nome falado da cor atual: nome da amostra quando o RGB
    /// bate exatamente, senão os valores. A prévia é só cor visual.</summary>
    internal static string CurrentColorName(byte r, byte g, byte b)
    {
        foreach (var (name, sr, sg, sb) in Swatches)
            if (sr == r && sg == g && sb == b)
                return $"Cor atual: {name}, RGB {r}, {g}, {b}";
        return $"Cor atual: RGB {r}, {g}, {b}";
    }

    /// <summary>Dica da lista de dispositivos de iluminação.</summary>
    internal static string DevicesHint(int count, int totalLeds) => count == 0
        ? "Nenhum dispositivo encontrado ainda. Conecte pelo menos uma integração acima."
        : $"{PluralText.Count(count, "dispositivo", "dispositivos")}, {totalLeds} LEDs no total. Desmarque o que não quer controlar.";

    internal const string CorsairDllMissingText =
        "O SDK da Corsair (iCUESDK.x64_2019.dll) ainda não está instalado. Clique em Baixar o SDK da Corsair: " +
        "o programa baixa só essa DLL do repositório oficial da Corsair e a instala para você.";

    /// <summary>Falha ao conectar no iCUE com a orientação.</summary>
    internal static string CorsairConnectFailedText(string detail) =>
        $"Não consegui conectar ao iCUE ({detail}). " +
        "Abra o iCUE, vá em Configurações e ative o SDK (Enable SDK). Se o iCUE estiver em outra conta do Windows ou com permissão maior que a do ResetExplode, a conexão também falha.";

    /// <summary>Status conectado ao iCUE.</summary>
    internal static string CorsairConnectedText(int count, int totalLeds) => count == 0
        ? "Conectado ao iCUE, mas nenhum dispositivo foi listado. Confira se o iCUE LINK System Hub aparece no iCUE."
        : $"Conectado ao iCUE · {PluralText.Count(count, "dispositivo", "dispositivos")}, {totalLeds} LEDs.";

    /// <summary>Desconexão do iCUE durante o controle.</summary>
    internal static string CorsairDisconnectedText(string state) =>
        $"O iCUE desconectou ({state}). Clique em Conectar tudo.";

    /// <summary>Estado da sessão Corsair que conta como conectado.</summary>
    internal static bool CorsairIsConnected(int state) => state == 6;

    /// <summary>Estados terminais da conexão Corsair (conectado ou falha).</summary>
    internal static bool CorsairIsTerminal(int state) => state is 6 or 3 or 4;

    /// <summary>Linha de diagnóstico de um dispositivo Corsair.</summary>
    internal static string CorsairDeviceDiag(
        string typeName, string model, string id, int infoLedCount, int ledCount,
        int channelCount, int? firstLedId, double? firstLedX, string ledReadInfo,
        CultureInfo culture)
    {
        // Sem id do aparelho: modelo + contagem de LEDs já identificam
        // para diagnóstico, e o painel é copiável.
        string first = ledCount > 0 && firstLedId is int ledId
            ? $"LED[0]=#{ledId} x={(firstLedX ?? 0).ToString("0.00", culture)}"
            : "sem LEDs lidos";
        first += " · " + ledReadInfo;
        return $"  {typeName} \"{model}\" leds(ficha)={infoLedCount} " +
               $"leds(posições)={ledCount} canais={channelCount} {first}";
    }

    /// <summary>Status do OpenRGB (com orientação quando nada foi encontrado).</summary>
    internal static string OpenRgbStatusText(string status, bool found) => found
        ? "OpenRGB: " + status
        : "OpenRGB: " + status + " Ele cobre MSI Mystic Light, Gigabyte RGB Fusion, ASUS Aura e outras marcas: abra o OpenRGB e ligue o servidor " +
          "(aba SDK Server → Start Server), ou use o botão ao lado. Feche antes o MSI Center, o Armoury Crate e o RGB Fusion, que disputam os mesmos controladores.";

    /// <summary>Rótulo do botão do OpenRGB conforme ele exista no PC.</summary>
    internal static string OpenRgbButtonText(bool found) =>
        found ? "Abrir o OpenRGB" : "Baixar o OpenRGB";

    /// <summary>Confirmação para baixar o SDK da Corsair.</summary>
    internal static string SdkInstallPrompt(string targetPath) =>
        "O RESET EXPLODE vai baixar o SDK oficial da Corsair (github.com/CorsairOfficial/cue-sdk), extrair somente o arquivo " +
        $"iCUESDK.x64_2019.dll para a pasta\n{targetPath}\ne conferir a assinatura digital dele.\n\nContinuar?";

    internal const string NoSelectionText =
        "Conecte e marque pelo menos um dispositivo com LEDs.";
    internal const string ReleasedText =
        "Controle devolvido: o iCUE, o OpenRGB e o Synapse reassumem as luzes.";

    /// <summary>Dica ao ativar o controle (com avisos, se houver).</summary>
    internal static string RunHint(int count, IReadOnlyList<string> problems) =>
        problems.Count == 0
            ? $"Controlando {PluralText.Count(count, "dispositivo", "dispositivos")}."
            : "Controle ativo, mas com avisos: " + string.Join("; ", problems);

    /// <summary>Problema de um dispositivo ao pedir controle/enviar cores.</summary>
    internal static string ProblemText(string name, string errorText) =>
        $"{name}: {errorText}";

    /// <summary>Cor a partir dos sliders RGB.</summary>
    internal static (byte R, byte G, byte B) RgbFromSliders(double r, double g, double b) =>
        ((byte)r, (byte)g, (byte)b);

    /// <summary>Valor numérico de um canal RGB como se lê ao lado do
    /// slider (S8, item 29 da ficha): a mesma conversão de
    /// RgbFromSliders, formatada na cultura dada.</summary>
    internal static string ChannelText(double value, CultureInfo culture) =>
        ((byte)value).ToString("0", culture);

    /// <summary>Tom da pílula de estado de uma integração (S8, itens
    /// 14/37 da ficha): erro vence, o aviso específico de "conectado
    /// sem dispositivo" vem antes do OK genérico e o restante é
    /// neutro. A janela só pinta; quem classifica é esta função.</summary>
    internal static IntegStatusKind StatusKindFor(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return IntegStatusKind.Neutral;
        bool Has(string trecho) =>
            status.Contains(trecho, StringComparison.OrdinalIgnoreCase);
        // Erro: as formas REAIS dos produtores — as funções puras da
        // Corsair ("Falhou: ", "Não consegui", "Não foi possível",
        // "desconectou") e os retornos literais de LightBackends.cs
        // ("falha na conversa…", "não respondeu", "não está com o
        // servidor SDK ligado", "não abriu a sessão", "demorou para
        // responder"). Rodada 1 do Fiscal 1001 provou que cobrir só
        // "falhou" deixava OpenRGB/Razer em neutro: eles emitem
        // "falha", nunca "falhou".
        // O caminho prob de CorsairSdk.ReadDevices (rodada 2 do
        // Fiscal 1001, defeito D2): o prefixo "CorsairGetDevices:" só
        // existe em erro, "SDK não carregado." é falha seca e
        // "não conectado" NÃO pode cair no ramo Ok pela substring
        // "Conectado" — a negação é testada aqui, antes do Ok.
        if (Has("falh") || Has("Não consegui") || Has("Não foi possível")
            || Has("desconectou") || Has("não respondeu")
            || Has("não está com o servidor") || Has("não abriu a sessão")
            || Has("demorou para responder") || Has("não conectado")
            || Has("não carregado") || Has("CorsairGetDevices:"))
            return IntegStatusKind.Error;
        if (Has("nenhum dispositivo foi listado"))
            return IntegStatusKind.Warn;
        if (Has("Conectado")) return IntegStatusKind.Ok;
        if (Has("Conectando") || Has("abrindo") || Has("cancelad")
            || Has("ainda não está instalado") || Has("Aguardando")
            || Has("antigo") || Has("não encontrado"))
            return IntegStatusKind.Warn;
        return IntegStatusKind.Neutral;
    }

    /// <summary>Prazo do vigia de conexão da janela (defeito 4 do
    /// rodízio): fica acima do pior caso legítimo de qualquer backend
    /// (OpenRGB: 2 s de connect + ConnectDeadlineSeconds de conversa;
    /// Razer: ~6 s de HTTP com prazo; iCUE: ~6 s de espera + leitura
    /// de dispositivos). Selo em "Conectando…" além dele é tentativa
    /// morta: o vigia conclui com falha, nunca eterno.</summary>
    internal const int ConnectWatchdogSeconds = 20;

    /// <summary>O selo está em estado de conectando? Só os três
    /// textos reais dos produtores contam ("Conectando ao iCUE…",
    /// "Conectando ao OpenRGB…", "Conectando ao Razer Synapse…");
    /// texto concluído — inclusive o do próprio vigia — não contém o
    /// trecho e nunca dispara o vigia de novo.</summary>
    internal static bool IsConnectingText(string? status) =>
        !string.IsNullOrWhiteSpace(status)
        && status.Contains("Conectando", StringComparison.OrdinalIgnoreCase);

    /// <summary>Conclusão do vigia: motivo curto, classificado como
    /// erro pela régua de StatusKindFor ("não respondeu").</summary>
    internal static string ConnectWatchdogText(string backend) =>
        $"{backend}: não respondeu ao conectar. Tente conectar de novo.";

    /// <summary>Decisão pura do vigia: só conclui se for a tentativa
    /// corrente (vigia de tentativa antiga não toca no selo da nova)
    /// e o selo ainda disser conectando (a conclusão real da
    /// tentativa, quando chega, sempre vence).</summary>
    internal static bool WatchdogShouldConclude(
        string? currentStatus, int attempt, int latestAttempt) =>
        attempt == latestAttempt && IsConnectingText(currentStatus);

    /// <summary>Texto do brilho.</summary>
    internal static string BrightnessText(double value, CultureInfo culture) =>
        $"{value.ToString("0", culture)}%";

    /// <summary>Texto da velocidade.</summary>
    internal static string SpeedText(double value, CultureInfo culture) =>
        value.ToString("0", culture);

    /// <summary>Valor bruto que dirige o efeito ao vivo (antes de suavizar).</summary>
    internal static float? RawLiveValue(
        string effect, float? cpuTemp, float? gpuTemp, float? cpuLoad) => effect switch
    {
        "cpu" => cpuTemp,
        "gpu" => gpuTemp,
        "load" => cpuLoad,
        _ => null,
    };

    /// <summary>Pula o dispositivo no tick (desmarcado, sem LEDs ou Corsair fora).</summary>
    internal static bool ShouldSkipDevice(
        bool selected, int ledCount, bool isCorsair, bool corsairConnected) =>
        !selected || ledCount == 0 || (isCorsair && !corsairConnected);

    /// <summary>Reporta o erro do dispositivo só quando ele muda.</summary>
    internal static bool ShouldReportError(int? previous, int error) =>
        previous == null || previous.Value != error;

    /// <summary>
    /// Pastas candidatas do OpenRGB, na ordem de busca: instalações
    /// padrão e depois as pastas OpenRGB* de Downloads e da Área de
    /// Trabalho (com as subpastas de cada uma). A janela enumera o disco
    /// e entrega as subpastas encontradas; duplicatas são preservadas.
    /// </summary>
    /// <summary>Teto de pastas OpenRGB* examinadas por pasta comum
    /// (Downloads/Desktop, graváveis pelo usuário) e de subpastas de
    /// cada candidata; o normal é uma ou poucas.</summary>
    internal const int MaxOpenRgbScan = 100;

    internal static List<string> OpenRgbCandidateDirs(
        string programFiles, string programFilesX86, string localAppData,
        IReadOnlyList<(string Dir, IReadOnlyList<string> SubDirs)> downloads,
        IReadOnlyList<(string Dir, IReadOnlyList<string> SubDirs)> desktop)
    {
        var dirs = new List<string>
        {
            Path.Combine(programFiles, "OpenRGB"),
            Path.Combine(programFilesX86, "OpenRGB"),
            Path.Combine(localAppData, "Programs", "OpenRGB"),
        };
        foreach (var group in new[] { downloads, desktop })
            foreach (var (dir, subDirs) in group)
            {
                dirs.Add(dir);
                dirs.AddRange(subDirs);
            }
        return dirs;
    }

    /// <summary>
    /// O executável está numa pasta de instalação padrão (Program
    /// Files)? Fora dela — Downloads, Área de Trabalho e também
    /// Programs do usuário, gravável sem administrador e onde uma
    /// junção pode apontar para qualquer lugar — abrir exige
    /// confirmação mostrando o caminho completo, porque qualquer
    /// arquivo plantado pode se chamar OpenRGB.exe.
    /// </summary>
    internal static bool IsStandardOpenRgbPath(
        string exePath, string programFiles, string programFilesX86)
    {
        string full = Path.GetFullPath(exePath);
        foreach (string root in new[]
                 {
                     Path.Combine(programFiles, "OpenRGB"),
                     Path.Combine(programFilesX86, "OpenRGB"),
                 })
        {
            string prefix = Path.GetFullPath(root).TrimEnd(
                Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>Confirmação antes de abrir OpenRGB fora de pasta padrão.</summary>
    internal static string OpenRgbConfirmPrompt(string exePath) =>
        "Encontrei um OpenRGB.exe fora das pastas padrão de instalação:\n\n" + exePath +
        "\n\nSó abra se você mesmo baixou o OpenRGB de openrgb.org e " +
        "descompactou nessa pasta. Abrir esse arquivo?";

    /// <summary>
    /// Temperatura da GPU para o efeito ao vivo: linhas de GPU com valor
    /// positivo, preferindo o nome com "Core".
    /// </summary>
    internal static float? PickGpuTemperature(IEnumerable<SensorRow> rows)
    {
        var temps = rows.Where(x =>
            (x.HardwareType is HardwareType.GpuNvidia or HardwareType.GpuAmd
                or HardwareType.GpuIntel)
            && x.Type == SensorType.Temperature && x.RawValue is > 0).ToList();
        return (temps.FirstOrDefault(x => x.Name.Contains("Core", StringComparison.Ordinal))
                ?? temps.FirstOrDefault())?.RawValue;
    }

    /// <summary>
    /// Seleção após reconstruir a lista: quem estava desmarcado continua
    /// desmarcado; dispositivo novo (ou que estava marcado) nasce marcado.
    /// </summary>
    internal static bool[] SelectedAfterRebuild(
        IEnumerable<(string Key, bool Selected)> previous,
        IReadOnlyList<string> newKeys)
    {
        var keep = previous.Where(v => !v.Selected).Select(v => v.Key).ToHashSet();
        return newKeys.Select(key => !keep.Contains(key)).ToArray();
    }
}
