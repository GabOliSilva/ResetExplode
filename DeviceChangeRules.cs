namespace ResetExplode;

/// <summary>O que fazer com um WM_DEVICECHANGE.</summary>
internal enum DeviceChangeAction
{
    Ignore,
    VolumeArrived,
    VolumeRemoved,
    DevicesChanged,
}

/// <summary>
/// Classificação pura do WM_DEVICECHANGE. A janela mantém o Marshal:
/// só lê o tipo do dispositivo quando é chegada/remoção com ponteiro,
/// passando nulo nos demais casos.
/// </summary>
internal static class DeviceChangeRules
{
    internal const int DbtDevnodesChanged = 0x0007;
    internal const int DbtDeviceArrival = 0x8000;
    internal const int DbtDeviceRemoveComplete = 0x8004;
    internal const int DbtDevtypVolume = 2;

    /// <summary>
    /// Volume que chegou/saiu vira aviso de unidade; mudança de nós vira
    /// comparação com debounce; o resto (inclusive chegada de dispositivo
    /// que não é volume) é ignorado.
    /// </summary>
    internal static DeviceChangeAction Classify(int ev, bool hasLParam, int? deviceType)
    {
        if ((ev == DbtDeviceArrival || ev == DbtDeviceRemoveComplete)
            && hasLParam && deviceType == DbtDevtypVolume)
            return ev == DbtDeviceArrival
                ? DeviceChangeAction.VolumeArrived
                : DeviceChangeAction.VolumeRemoved;
        return ev == DbtDevnodesChanged
            ? DeviceChangeAction.DevicesChanged
            : DeviceChangeAction.Ignore;
    }

    /// <summary>Só vale ler o tipo do dispositivo neste evento?</summary>
    internal static bool ShouldReadDeviceType(int ev, bool hasLParam) =>
        (ev == DbtDeviceArrival || ev == DbtDeviceRemoveComplete) && hasLParam;
}
