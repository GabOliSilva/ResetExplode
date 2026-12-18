namespace ResetExplode;

/// <summary>
/// Identidade da câmera e do rádio Bluetooth a partir do
/// Win32_PnPEntity filtrado por classe: nome, fabricante e estado
/// que o Windows relata. Funções puras: a coleta WMI fica no
/// SystemInfoCollector. Nome e fabricante passam pela régua de
/// placeholder do projeto (NotebookProfile.Clean/DisplayMaker):
/// placeholder vira ausência honesta, nunca nome inventado.
///
/// Câmera: classe PnP "Camera" (Windows 10 1709+) identifica a
/// câmera pelo próprio nome da classe. A classe legada "Image"
/// mistura câmera com scanner e multifuncional, então nela a
/// regra inverte: só entra nome que afirma câmera (lista fechada
/// de indícios no nome); o resto fica fora — ausência honesta,
/// nunca scanner rotulado de câmera.
///
/// Bluetooth: só o rádio físico — barramento USB/PCI e, quando o
/// Windows expõe o serviço, serviço da lista fechada de rádio
/// (BTHUSB/BthHci); serviço fora da lista fica fora, mesmo com
/// nome inocente. Enumeradores e serviços virtuais caem por essa
/// régua, e dispositivos PAREADOS têm DeviceID virtual
/// (BTH/BTHLE) e ficam fora por construção: são periféricos da
/// pessoa, não o adaptador da máquina, e o nome de um aparelho
/// pareado (ex.: o celular) não pertence à ficha do PC nem ao
/// relatório. Limitação assumida: rádio em barramento incomum
/// (UART/ACPI/SDIO, raro fora de tablet) não entra e a seção
/// mostra ausência — preferível a abrir a porteira para virtual.
///
/// Versão da especificação Bluetooth NÃO é exposta pelo
/// Win32_PnPEntity: sem fonte confiável, a linha simplesmente
/// não existe — nunca é estimada pelo nome nem pela versão do
/// driver (que é exibida com o rótulo certo, "Driver").
/// </summary>
public static class CameraBluetoothInfo
{
    /// <summary>Texto da seção quando nenhuma câmera e nenhum
    /// rádio Bluetooth legíveis foram coletados: ausência honesta,
    /// nunca "Erro ao ler" na tela/relatório. Desktop sem câmera
    /// e sem Bluetooth cai exatamente aqui.</summary>
    internal const string AbsenceText = "Não identificado";

    /// <summary>A seção mostra a ausência quando nada foi coletado.</summary>
    internal static bool ShouldShowAbsence(int collected) => collected <= 0;

    /// <summary>Classe PnP é de câmera quando é a classe moderna
    /// "Camera" ou a legada "Image" (que exige prova no nome —
    /// ver IsCameraName).</summary>
    internal static bool IsCameraClass(string? pnpClass)
        => NotebookProfile.Clean(pnpClass) is { } c
           && (c.Equals("Camera", StringComparison.OrdinalIgnoreCase)
               || c.Equals("Image", StringComparison.OrdinalIgnoreCase));

    /// <summary>Na classe "Camera", o nome limpo basta. Na legada
    /// "Image", só entra nome que AFIRMA câmera (webcam, camera,
    /// UVC, USB video, " cam "): scanner (ScanSnap, imageFORMULA,
    /// OfficeJet) e nome sem indício ficam fora. Sem nome não há
    /// como distinguir, e o item fica fora (ausência honesta).</summary>
    internal static bool IsCameraName(string? pnpClass, string? name)
    {
        if (NotebookProfile.Clean(name) is not { } clean) return false;
        if (NotebookProfile.Clean(pnpClass) is { } c
            && c.Equals("Camera", StringComparison.OrdinalIgnoreCase))
            return true;
        string lower = " " + clean.ToLowerInvariant() + " ";
        foreach (string hint in new[] { "webcam", "camera", "uvc", "usb video", " cam " })
            if (lower.Contains(hint, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>Classe PnP é de Bluetooth quando é exatamente a
    /// classe "Bluetooth".</summary>
    internal static bool IsBluetoothClass(string? pnpClass)
        => NotebookProfile.Clean(pnpClass) is { } c
           && c.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase);

    /// <summary>Só o rádio físico entra: DeviceID em barramento
    /// físico (USB/PCI), nome presente e, quando o Windows expõe
    /// o serviço do dispositivo, serviço na lista FECHADA de
    /// rádio (BTHUSB/BthHci) — serviço virtual ou desconhecido
    /// fica fora mesmo com nome inocente. Nomes de enumerador e
    /// de serviço conhecido também barram (defesa em duas
    /// camadas). Sem nome ou sem DeviceID físico, fica fora.</summary>
    internal static bool IsBluetoothRadio(string? deviceId, string? name, string? service)
    {
        if (NotebookProfile.Clean(deviceId) is not { } id) return false;
        string upper = id.ToUpperInvariant();
        if (!upper.StartsWith("USB\\", StringComparison.Ordinal)
            && !upper.StartsWith("PCI\\", StringComparison.Ordinal))
            return false;
        if (NotebookProfile.Clean(name) is not { } clean) return false;
        string lower = clean.ToLowerInvariant();
        foreach (string blocked in new[]
                 {
                     "enumerator", "rfcomm", "personal area network",
                     "generic attribute", "device information service",
                     "bluetooth le device", "bluetooth low energy",
                 })
            if (lower.Contains(blocked, StringComparison.Ordinal)) return false;
        if (NotebookProfile.Clean(service) is { } svc
            && !svc.Equals("BTHUSB", StringComparison.OrdinalIgnoreCase)
            && !svc.Equals("BthHci", StringComparison.OrdinalIgnoreCase))
            return false;
        return true;
    }

    /// <summary>Nome de exibição: o nome limpo do Windows. No
    /// fluxo do coletor o nome já é exigido antes (IsCameraName/
    /// IsBluetoothRadio), então a queda para o fabricante é rede
    /// de segurança para chamada direta, não o caminho normal:
    /// sem nome útil, o fabricante limpo; sem nenhum dos dois,
    /// null (nada ganha linha com nome falso).</summary>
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

    /// <summary>Estado pelo ConfigManagerErrorCode do Win32_PnPEntity:
    /// 0 é "Funcionando"; 22 é o código documentado de dispositivo
    /// desativado pelo Windows; qualquer outro código diferente de
    /// zero é problema dito com o código que o Windows relatou —
    /// sem tradução inventada código a código. Código ausente
    /// (negativo na coleta = propriedade não lida) é ausência.</summary>
    internal static string? StatusText(int configManagerErrorCode)
    {
        if (configManagerErrorCode < 0) return null;
        return configManagerErrorCode switch
        {
            0 => "Funcionando",
            22 => "Desativado no Windows",
            _ => $"Com problema (código {configManagerErrorCode} relatado pelo Windows)",
        };
    }

    /// <summary>Versão do driver como o Windows a expõe: dotted
    /// numérica com pelo menos uma parte diferente de zero, como
    /// na régua da frente de rede (NetAdapterInfo). A régua geral
    /// de texto (NotebookProfile.Clean) NÃO serve aqui: ela
    /// rejeita versão pura como placeholder de modelo, e versão
    /// é exatamente o que esta linha mostra. Vazio, texto livre,
    /// versão zerada ou longa demais vira ausência — a linha
    /// "Driver" só existe com versão de verdade. NÃO é a versão
    /// da especificação Bluetooth.</summary>
    internal static string? DriverVersionText(string? version)
    {
        string t = (version ?? "").Trim();
        if (t.Length == 0 || t.Length > 40) return null;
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

    /// <summary>Chave de deduplicação: o DeviceID PnP distingue a
    /// webcam interna da câmera USB — as duas coexistem e nenhuma
    /// some; linha repetida do mesmo DeviceID (o WMI às vezes
    /// devolve a mesma entidade duas vezes) entra uma só. Sem
    /// DeviceID, o nome limpo em maiúsculas. Sem nenhum dos dois,
    /// null: sem chave não há como saber se é repetição, e o
    /// item entra.</summary>
    internal static string? DedupeKey(string? deviceId, string? name)
    {
        if (NotebookProfile.Clean(deviceId) is { } pnp)
            return "pnp:" + pnp.ToUpperInvariant();
        if (NotebookProfile.Clean(name) is { } clean)
            return "nome:" + clean.ToUpperInvariant();
        return null;
    }
}
