using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura da casca da janela: título de navegação, aviso de
/// sensor da CPU, status, unidades e toasts de volume e status do overlay.
/// Sem UI: a janela coleta e atribui.
/// </summary>
internal static class ShellPresentation
{
    /// <summary>
    /// Nome do grupo a partir do painel de itens ("MakerItems" → "Maker");
    /// null quando o nome não segue o padrão (sem quebrar em nomes curtos).
    /// </summary>
    internal static string? GroupName(string? itemsName) =>
        itemsName != null && itemsName.Length > 5 && itemsName.EndsWith("Items", StringComparison.Ordinal)
            ? itemsName[..^5]
            : null;

    /// <summary>Título da barra: "CATEGORIA · página" ou só a página.</summary>
    internal static string TitleText(string? groupContent, string? pageName) =>
        !string.IsNullOrEmpty(groupContent) ? $"{groupContent} · {pageName}" : pageName ?? "";

    /// <summary>Aviso curto do sensor da CPU no menu (vazio sem problema).</summary>
    internal static string CpuSensorWarning(SensorMonitor.CpuSensorProblem problem) =>
        problem switch
        {
            SensorMonitor.CpuSensorProblem.NotElevated => "Sem permissão de administrador.",
            SensorMonitor.CpuSensorProblem.PawnIOMissing => "Falta o driver PawnIO.",
            SensorMonitor.CpuSensorProblem.ReadFailed => "O driver não respondeu.",
            _ => "",
        };

    /// <summary>Status de sensores atualizados.</summary>
    internal static string SensorsStatus(int count, DateTime when, CultureInfo culture) =>
        $"{PluralText.Count(count, "sensor", "sensores")} · atualizado {when.ToString("HH:mm:ss", culture)}";

    /// <summary>Resumo das unidades (tamanhos já formatados).</summary>
    internal static string DrivesSummary(int count, string freeFormatted, string totalFormatted) =>
        $"{PluralText.Count(count, "unidade", "unidades")} · {freeFormatted} livres de {totalFormatted}";

    /// <summary>Toast de unidade conectada.</summary>
    internal static (string Title, string Text) VolumeArrived(
        bool removable, string title, string freeFormatted, string totalFormatted, string? disk) =>
        (removable ? "Pendrive conectado" : "Unidade conectada",
         $"{title} · {freeFormatted} livres de {totalFormatted}" +
         (!string.IsNullOrEmpty(disk) ? $"\n{disk}" : ""));

    /// <summary>Toast de unidade removida.</summary>
    internal static (string Title, string Text) VolumeRemoved(string? oldTitle, string letter) =>
        ("Unidade removida",
         oldTitle != null ? $"{oldTitle} pode ser desconectada." : $"{letter} removida.");

    /// <summary>Primeira linha de um texto (para o evento do painel).</summary>
    internal static string FirstLine(string? text) =>
        (text ?? "").Split('\n')[0];

    /// <summary>Tipo do status da detecção de FPS, para a pílula da
    /// página Overlay (frente S1): erro, ativa com leitura ou espera.
    /// A classificação segue exatamente as condições do texto de
    /// <see cref="OverlayStatus"/> — apresentação, não comportamento.</summary>
    internal enum OverlayStatusKind { Error, Active, Waiting }

    /// <summary>Classifica o status da detecção nas mesmas condições
    /// em que o texto é montado: erro tem precedência; ativa exige
    /// processo com FPS e frametime finitos e positivos.</summary>
    internal static OverlayStatusKind OverlayStatusKindFor(
        string? error, string? processName, double? fps, double? frameTimeMs) =>
        error != null
            ? OverlayStatusKind.Error
            : processName != null && fps is double f && double.IsFinite(f) && f > 0 &&
              frameTimeMs is double ft && double.IsFinite(ft) && ft > 0
                ? OverlayStatusKind.Active
                : OverlayStatusKind.Waiting;

    /// <summary>Status da detecção de FPS do overlay.</summary>
    internal static string OverlayStatus(
        string? error, string? processName, double? fps, double? frameTimeMs,
        double? low1, CultureInfo culture)
    {
        var kind = OverlayStatusKindFor(error, processName, fps, frameTimeMs);
        if (kind == OverlayStatusKind.Error) return $"Detecção de FPS indisponível: {error}";
        if (kind == OverlayStatusKind.Active)
            return $"Ativa · {processName}: {fps!.Value.ToString("0", culture)} FPS " +
                   $"({frameTimeMs!.Value.ToString("0.0", culture)} ms) · 1% low " +
                   (low1 is double l && double.IsFinite(l) && l > 0
                       ? l.ToString("0", culture) : "sem leitura");
        return "Ativa · aguardando um jogo em primeiro plano";
    }

    /// <summary>Tipo da oferta do serviço de sensores, para o fluxo
    /// do CORRIGIR (fatia 3C-F3): nenhuma, instalar o PawnIO
    /// primeiro, instalar o serviço ou reparar o serviço. É a
    /// OFERTA certa por estado verificado — nunca uma promessa
    /// montada pelo clique.</summary>
    internal enum SensorServiceOfferKind { None, InstallPawnIo, InstallService, RepairService }

    /// <summary>A oferta do serviço de sensores a partir do estado
    /// VERIFICADO (estado do serviço no SCM + PawnIO presente?):
    /// NotInstalled ⇒ instalar; Stopped ⇒ reparar; Running ⇒
    /// nenhuma oferta (a CPU já vem pelo serviço). Sem o PawnIO, a
    /// oferta principal é o PawnIO em qualquer estado sem serviço
    /// lendo: é a peça que destrava primeiro (fase A do desenho em
    /// duas fases, pela instância comum) e o serviço vem depois.</summary>
    internal static SensorServiceOfferKind SensorServiceOfferKindFor(
        SensorServiceStatus status, bool pawnIoInstalled)
    {
        if (status == SensorServiceStatus.Running)
            return SensorServiceOfferKind.None;
        if (!pawnIoInstalled)
            return SensorServiceOfferKind.InstallPawnIo;
        return status == SensorServiceStatus.NotInstalled
            ? SensorServiceOfferKind.InstallService
            : SensorServiceOfferKind.RepairService;
    }

    /// <summary>O título e o texto de uma oferta do serviço de
    /// sensores. Instalar explica O QUE instala (a cópia em
    /// Arquivos de Programas), COMO roda (serviço do Windows, como
    /// SYSTEM) e COMO sai (remoção em Ajustes) — o texto claro do
    /// desenho, antes de qualquer clique. O PawnIO se anuncia como
    /// primeiro passo, com o serviço depois, e nunca fala em
    /// "instalado": sem as duas peças, nada de conclusão.</summary>
    internal static (string Title, string Text) SensorServiceOfferText(
        SensorServiceOfferKind kind) => kind switch
        {
            SensorServiceOfferKind.InstallService =>
                ("Instalar o serviço de sensores",
                 "O RESET EXPLODE copia o próprio programa para Arquivos de Programas e registra essa cópia " +
                 "como um serviço do Windows, que roda sempre com o Windows, como SYSTEM. O serviço só lê os " +
                 "sensores e repassa as leituras ao programa: não recebe comandos e não acessa seus arquivos. " +
                 "Com ele, a temperatura e o consumo da CPU aparecem sem abrir como administrador. " +
                 "Dá para remover quando quiser, em Ajustes."),
            SensorServiceOfferKind.RepairService =>
                ("Reparar o serviço de sensores",
                 "O serviço de sensores está registrado no Windows, mas parado, então a CPU não está chegando " +
                 "por ele. O reparo atualiza a cópia do programa em Arquivos de Programas e inicia o serviço " +
                 "de novo — sem recriar o registro e sem apagar nada."),
            SensorServiceOfferKind.InstallPawnIo =>
                ("Instalar o PawnIO primeiro",
                 "Falta o driver PawnIO, que lê a temperatura e o consumo da CPU — ele vem primeiro. " +
                 "Instale o PawnIO pelo winget e depois volte aqui: com o driver no lugar, " +
                 "o próximo passo é o serviço de sensores."),
            _ => ("", ""),
        };

    /// <summary>O nome de TELA de cada passo do plano de
    /// instalação/remoção: é este nome que o texto de falha usa,
    /// nunca o nome técnico do enum.</summary>
    internal static string SensorServiceStepText(SensorServiceInstallStep step) => step switch
    {
        SensorServiceInstallStep.InstallPawnIo => "Instalar o driver PawnIO",
        SensorServiceInstallStep.CopyServiceBinary => "Copiar o programa para Arquivos de Programas",
        SensorServiceInstallStep.CreateService => "Registrar o serviço no Windows",
        SensorServiceInstallStep.StartService => "Iniciar o serviço",
        SensorServiceInstallStep.StopService => "Parar o serviço",
        SensorServiceInstallStep.DeleteService => "Apagar o registro do serviço",
        SensorServiceInstallStep.RemoveServiceFolder => "Remover a pasta do serviço",
        _ => "Passo do plano",
    };

    /// <summary>O texto DEPOIS de uma tentativa de instalação/
    /// reparo, função pura do estado RE-verificado (estado do
    /// serviço, lote fresco pelo pipe?) e do relatório REAL do
    /// executor. Sucesso ("instalado" + a CPU lendo sem abrir como
    /// administrador) SÓ existe com relatório limpo E Running E
    /// lote fresco — qualquer outra combinação é pendência honesta
    /// por estado, nenhuma contendo "instalado". Falha nomeia a
    /// etapa pelo nome de tela e traz o motivo dela; recusa traz o
    /// motivo da recusa, como ele veio.</summary>
    internal static string SensorServiceInstallResultText(
        SensorServiceStatus status, bool loteFrescoDoServico, SensorServiceInstallReport report)
    {
        if (report.RefusalReason is { } refusal)
            return $"A instalação não continuou: {refusal}";
        if (report.FailedStep is { } failedStep)
        {
            string? reason = null;
            foreach (SensorServiceStepOutcome outcome in report.Steps)
                if (outcome.Step == failedStep) reason = outcome.FailureReason;
            return $"A etapa \"{SensorServiceStepText(failedStep)}\" falhou"
                + (reason is null ? "." : $": {reason}");
        }
        return status switch
        {
            SensorServiceStatus.Running when loteFrescoDoServico =>
                "Serviço de sensores instalado e respondendo: a temperatura e o consumo da CPU agora " +
                "chegam pelo serviço, sem abrir como administrador.",
            SensorServiceStatus.Running =>
                "O serviço está rodando, mas o canal de leituras dele ainda não respondeu. " +
                "Feche e abra o RESET EXPLODE; se continuar assim, repita o CORRIGIR para reparar.",
            SensorServiceStatus.Stopped =>
                "O serviço de sensores está parado, então a CPU ainda não está chegando por ele. " +
                "Repita o CORRIGIR para reparar e iniciar o serviço.",
            _ =>
                "O serviço de sensores não está registrado neste PC. " +
                "Repita o CORRIGIR para instalar o serviço.",
        };
    }

    /// <summary>A remoção do serviço só é ofertada em Ajustes
    /// quando o serviço EXISTE (parado ou rodando); sem serviço,
    /// nenhuma oferta de remoção.</summary>
    internal static bool SensorServiceRemovalOffered(SensorServiceStatus status) =>
        status != SensorServiceStatus.NotInstalled;

    /// <summary>Texto lateral de temperatura/carga da GPU (— sem leitura).</summary>
    internal static (string Temp, string Load) SideGpu(
        float? temperature, float? load, CultureInfo culture) =>
        (temperature is float t && float.IsFinite(t) ? $"{t.ToString("0.#", culture)} °C" : "—",
         load is float l && float.IsFinite(l) ? $"{Math.Clamp(l, 0f, 100f).ToString("0", culture)}%" : "—");
}
