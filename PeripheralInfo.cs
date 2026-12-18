namespace ResetExplode;

/// <summary>
/// Identidade dos periféricos de entrada e da impressora a partir
/// do Win32_PnPEntity filtrado por classe (Keyboard/Mouse/HIDClass/
/// Printer): nome, fabricante e estado que o Windows relata.
/// Funções puras: a coleta WMI fica no SystemInfoCollector. É o
/// restante do I-13, reaproveitando as réguas genéricas do I-12
/// (CameraBluetoothInfo: nome/fabricante pela régua de
/// placeholder, estado pelo ConfigManagerErrorCode, versão do
/// driver dotted numérica e dedupe pelo DeviceID).
///
/// Teclado e mouse: a classe PnP basta, com exclusões fechadas de
/// virtuais de VM, acesso remoto e streaming (nome, barramento de
/// software e serviço fora da lista fechada de cada tipo — defesa
/// em duas camadas, como o rádio Bluetooth). DIFERENÇA deliberada
/// para o I-12: lá o pareado ficava fora porque a ficha era do
/// rádio; aqui a ficha é do periférico, então mouse/teclado
/// Bluetooth ou de dongle ENTRA — a régua "só USB/PCI" do rádio
/// não se aplica, ou todo periférico sem fio sumiria.
///
/// Touchpad NÃO tem classe PnP própria: só entra com prova
/// fechada no nome (regra invertida, igual à classe legada Image
/// da câmera), procurando em Mouse e HIDClass, com precedência
/// sobre mouse. Precision Touchpad que só se chama "I2C HID
/// Device" não afirma touchpad e fica fora — ausência honesta,
/// nunca touchpad inventado porque "é notebook".
///
/// Impressora: só a classe Printer. A classe PrintQueue fica fora
/// por inteiro (toda impressora física gera uma fila gêmea —
/// duplicaria as reais — e é a classe das virtuais puras), e as
/// impressoras virtuais de software (Print to PDF, XPS, OneNote,
/// Fax, geradores de PDF) ficam fora por nome fechado e por
/// barramento de software: geram arquivo, não são hardware.
///
/// Código 45 do ConfigManagerErrorCode é "não conectado no
/// momento": o PnP lista periférico USB já removido. Ele fica
/// FORA da ficha (decisão registrada na auditoria de classes do
/// I-13): não está ligado à máquina agora, e mostrá-lo como
/// "Com problema" seria falso.
///
/// Nome genérico de composto HID ("HID Keyboard Device",
/// "HID-compliant mouse") não é modelo: quando há irmão nomeado
/// no mesmo dispositivo pai, o genérico é fantasma do composto e
/// não ganha linha (ver ParentKey/IsGenericName); sem irmão
/// nomeado, ele entra uma vez por pai com o nome genérico mesmo —
/// é um periférico real, só sem modelo.
/// </summary>
public static class PeripheralInfo
{
    /// <summary>Texto da seção quando nenhum periférico legível
    /// foi coletado: ausência honesta, nunca "Erro ao ler".</summary>
    internal const string AbsenceText = "Não identificado";

    /// <summary>A seção mostra a ausência quando nada foi coletado.</summary>
    internal static bool ShouldShowAbsence(int collected) => collected <= 0;

    internal static bool IsKeyboardClass(string? pnpClass)
        => NotebookProfile.Clean(pnpClass) is { } c
           && c.Equals("Keyboard", StringComparison.OrdinalIgnoreCase);

    internal static bool IsMouseClass(string? pnpClass)
        => NotebookProfile.Clean(pnpClass) is { } c
           && c.Equals("Mouse", StringComparison.OrdinalIgnoreCase);

    internal static bool IsHidClass(string? pnpClass)
        => NotebookProfile.Clean(pnpClass) is { } c
           && c.Equals("HIDClass", StringComparison.OrdinalIgnoreCase);

    /// <summary>Só a classe Printer: PrintQueue é fila, não
    /// dispositivo, e fica fora por inteiro.</summary>
    internal static bool IsPrinterClass(string? pnpClass)
        => NotebookProfile.Clean(pnpClass) is { } c
           && c.Equals("Printer", StringComparison.OrdinalIgnoreCase);

    /// <summary>Prova fechada de touchpad no nome: o termo ou o
    /// fabricante conhecido de touchpad. Sem prova, não é touchpad
    /// — "I2C HID Device" e nome genérico ficam fora.</summary>
    internal static bool IsTouchpadName(string? name)
    {
        if (NotebookProfile.Clean(name) is not { } clean) return false;
        string lower = clean.ToLowerInvariant();
        foreach (string hint in new[]
                 {
                     "touchpad", "touch pad", "trackpad", "glidepad",
                     "clickpad", "synaptics", "elan", "alps",
                 })
            if (lower.Contains(hint, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>Virtual de VM, acesso remoto ou streaming, por
    /// nome fechado ou barramento de software (ROOT/SWD/VMBUS/
    /// VIRTUAL). Barramento HID de periférico sem fio
    /// (HID\BTHENUM) NÃO é barramento de software aqui.</summary>
    internal static bool IsVirtualPeripheral(string? deviceId, string? name)
    {
        if (NotebookProfile.Clean(deviceId) is { } id)
        {
            string upper = id.ToUpperInvariant();
            foreach (string bus in new[] { "ROOT\\", "SWD\\", "VMBUS\\", "VIRTUAL\\" })
                if (upper.StartsWith(bus, StringComparison.Ordinal)) return true;
        }
        if (NotebookProfile.Clean(name) is not { } clean) return false;
        string lower = clean.ToLowerInvariant();
        foreach (string blocked in new[]
                 {
                     "virtual", "hyper-v", "vmware", "virtualbox",
                     "parallels", "qemu", "teamviewer", "anydesk",
                     "parsec", "splashtop", "logmein", "remote desktop",
                     "terminal server", "sunshine", "moonlight",
                     "steam streaming",
                 })
            if (lower.Contains(blocked, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>Impressora virtual de software, por nome fechado:
    /// gera arquivo (PDF/XPS/OneNote/fax), não é hardware.</summary>
    internal static bool IsVirtualPrinter(string? name)
    {
        if (NotebookProfile.Clean(name) is not { } clean) return false;
        string lower = clean.ToLowerInvariant();
        foreach (string blocked in new[]
                 {
                     "print to pdf", "xps document writer", "onenote",
                     "fax", "adobe pdf", "foxit pdf", "pdf24",
                     "cutepdf", "bullzip", "pdfcreator",
                 })
            if (lower.Contains(blocked, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>Serviço fora da lista fechada do tipo barra o
    /// item, mesmo com nome inocente (defesa em duas camadas, como
    /// o rádio Bluetooth). Serviço ausente não barra: é o Windows
    /// que às vezes não o expõe. Touchpad e impressora não têm
    /// lista — a prova deles é outra (nome/bus).</summary>
    internal static bool IsAllowedService(string? kind, string? service)
    {
        if (NotebookProfile.Clean(service) is not { } svc) return true;
        string[]? allowed = kind switch
        {
            "Teclado" => new[] { "kbdhid", "i8042prt", "kbdclass" },
            "Mouse" => new[] { "mouhid", "i8042prt", "mouclass" },
            _ => null,
        };
        if (allowed is null) return true;
        foreach (string ok in allowed)
            if (svc.Equals(ok, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>Tipo do periférico ("Teclado", "Mouse",
    /// "Touchpad", "Impressora") ou null quando o item não é um
    /// periférico que entra na ficha. Precedência: touchpad
    /// (prova no nome, em Mouse/HIDClass) antes de mouse.</summary>
    internal static string? KindText(string? pnpClass, string? deviceId,
        string? name, string? service)
    {
        if (NotebookProfile.Clean(name) is null) return null;
        bool touchpadSource = IsMouseClass(pnpClass) || IsHidClass(pnpClass);
        if (touchpadSource && IsTouchpadName(name)
            && !IsVirtualPeripheral(deviceId, name))
            return "Touchpad";
        if (IsKeyboardClass(pnpClass))
        {
            if (IsVirtualPeripheral(deviceId, name)) return null;
            return IsAllowedService("Teclado", service) ? "Teclado" : null;
        }
        if (IsMouseClass(pnpClass))
        {
            if (IsVirtualPeripheral(deviceId, name)) return null;
            return IsAllowedService("Mouse", service) ? "Mouse" : null;
        }
        if (IsPrinterClass(pnpClass))
        {
            if (IsVirtualPrinter(name)) return null;
            if (IsVirtualPeripheral(deviceId, name)) return null;
            return "Impressora";
        }
        return null;
    }

    /// <summary>Periférico ligado por Bluetooth (DeviceID de
    /// barramento BTH/BTHENUM/BTHLE). Na TELA ele entra com o nome
    /// do modelo, como qualquer periférico; é o RELATÓRIO que o
    /// trata diferente (ReportBuilder): nome de aparelho Bluetooth
    /// pode ser nome dado pela pessoa, então no relatório o item
    /// vira só o tipo genérico ("Mouse Bluetooth") — a linha
    /// "Conexão: Bluetooth" que o coletor adiciona é a marca que a
    /// higienização usa, no espírito do C-36 da rede.</summary>
    internal static bool IsBluetoothBus(string? deviceId)
    {
        if (NotebookProfile.Clean(deviceId) is not { } id) return false;
        string upper = id.ToUpperInvariant();
        return upper.StartsWith("BTH\\", StringComparison.Ordinal)
            || upper.StartsWith("BTHLE\\", StringComparison.Ordinal)
            || upper.StartsWith("HID\\BTH", StringComparison.Ordinal)
            || upper.Contains("\\BTHENUM\\", StringComparison.Ordinal);
    }

    /// <summary>Código 45: dispositivo não conectado no momento —
    /// fica fora da ficha (não está ligado à máquina agora).</summary>
    internal static bool IsDisconnected(int configManagerErrorCode)
        => configManagerErrorCode == 45;

    /// <summary>Nome genérico puro de composto HID, sem modelo:
    /// candidato a fantasma quando há irmão nomeado no mesmo pai.</summary>
    internal static bool IsGenericName(string? name)
    {
        if (NotebookProfile.Clean(name) is not { } clean) return false;
        string lower = clean.ToLowerInvariant();
        foreach (string generic in new[]
                 {
                     "hid keyboard device", "hid-compliant mouse",
                     "hid compliant mouse", "dispositivo de teclado hid",
                     "mouse compatível com hid", "mouse compativel com hid",
                 })
            if (lower.Equals(generic, StringComparison.Ordinal)) return true;
        return false;
    }

    /// <summary>Chave do dispositivo pai: o DeviceID sem o
    /// último trecho do segmento de instância (depois do último
    /// '&', ou depois da última barra quando não há '&') — os
    /// filhos de um composto USB só diferem nesse trecho final,
    /// então irmãos dividem a chave e aparelhos iguais em portas
    /// diferentes não. Sem DeviceID ou sem separador, null.</summary>
    internal static string? ParentKey(string? deviceId)
    {
        if (NotebookProfile.Clean(deviceId) is not { } id) return null;
        int barra = id.LastIndexOf('\\');
        int eComercial = id.LastIndexOf('&');
        int cut = eComercial > barra ? eComercial : barra;
        return cut > 0 ? "pai:" + id[..cut].ToUpperInvariant() : null;
    }

    // Régras genéricas herdadas do I-12, sem duplicar a régua:
    internal static string? DisplayName(string? name, string? manufacturer)
        => CameraBluetoothInfo.DisplayName(name, manufacturer);

    internal static string? MakerLine(string? displayName, string? manufacturer)
        => CameraBluetoothInfo.MakerLine(displayName, manufacturer);

    internal static string? StatusText(int configManagerErrorCode)
        => CameraBluetoothInfo.StatusText(configManagerErrorCode);

    internal static string? DriverVersionText(string? version)
        => CameraBluetoothInfo.DriverVersionText(version);

    internal static string? DedupeKey(string? deviceId, string? name)
        => CameraBluetoothInfo.DedupeKey(deviceId, name);
}
