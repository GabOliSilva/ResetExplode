using System.Windows;
using System.Windows.Controls;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Overlay: o que mostrar (escolhido na aba Overlay) e a montagem das linhas de sensores.</summary>
public partial class MainWindow
{
    private HashSet<string>? _ovShow;
    private HashSet<string> OvShow => _ovShow ??= _settings.OverlayItems is { } l ? l.ToHashSet() : OverlayMetrics.Defaults();

    /// <summary>Cria as caixas de seleção da aba Overlay, agrupadas por componente.</summary>
    private void BuildOverlayPicker()
    {
        OvItemsPanel.Children.Clear();
        foreach (var group in OverlayMetrics.All.GroupBy(m => m.Group))
        {
            OvItemsPanel.Children.Add(new TextBlock
            {
                Text = group.Key.ToUpperInvariant(), Style = (Style)FindResource("Label"), Margin = new Thickness(0, 10, 0, 4),
            });
            var wrap = new WrapPanel();
            foreach (var m in group)
            {
                var cb = new CheckBox { Content = m.Label, Tag = m.Key, IsChecked = OvShow.Contains(m.Key), Margin = new Thickness(0, 0, 18, 6) };
                cb.Click += (_, _) =>
                {
                    if (cb.IsChecked == true) OvShow.Add(m.Key); else OvShow.Remove(m.Key);
                    SaveOverlayItems();
                };
                wrap.Children.Add(cb);
            }
            OvItemsPanel.Children.Add(wrap);
        }
    }

    private void SaveOverlayItems()
    {
        _settings.OverlayItems = OverlayLines.OrderedSelection(OvShow);
        _settings.Save();
        UpdateOverlay();
    }

    private void OvPreset_Click(object sender, RoutedEventArgs e)
    {
        var keys = OverlayLines.Preset((string)((FrameworkElement)sender).Tag);
        _ovShow = keys;
        SaveOverlayItems();
        BuildOverlayPicker();
    }

    // ------------------------------------------------------------------ leitura dos sensores

    private SensorRow? GpuRow(SensorType type, string name, bool startsWith = false) =>
        _gpus.Count == 0 ? null : _monitor.Rows.FirstOrDefault(r => r.Hardware == _gpus[0].Name && r.Type == type &&
                                                                   (startsWith ? r.Name.StartsWith(name) : r.Name == name) && r.RawValue != null);

    private uint? MainGpuClock(int nvmlType, string lhmName)
    {
        if (_gpus.Count > 0 && _gpus[0].NvmlHandle != IntPtr.Zero && Nvml.Clock(_gpus[0].NvmlHandle, nvmlType) is uint c) return c;
        return GpuRow(SensorType.Clock, lhmName)?.RawValue is float v && v > 0 ? (uint)v : null;
    }

    /// <summary>VRAM usada e total em GB: NVML quando disponível, senão LibreHardwareMonitor (MB).</summary>
    private (double Used, double Total)? MainGpuVram()
    {
        if (_gpus.Count == 0) return null;
        if (_gpus[0].NvmlHandle != IntPtr.Zero && Nvml.MemoryInfo(_gpus[0].NvmlHandle) is Nvml.Memory m && m.Total > 0)
            return (m.Used / 1073741824.0, m.Total / 1073741824.0);
        if (GpuRow(SensorType.SmallData, "GPU Memory Used")?.RawValue is float u && GpuRow(SensorType.SmallData, "GPU Memory Total")?.RawValue is float t && t > 0)
            return (u / 1024.0, t / 1024.0);
        return null;
    }

    private (float? Avg, float? Max) CpuClocks() => CpuClockStats();

    /// <summary>Coleta as leituras escolhidas e delega a montagem das linhas ao módulo puro.</summary>
    private List<OverlayLine> BuildOverlayLines(FrameStats? f)
    {
        var show = OvShow;
        var s = BottleneckAnalyzer.Sample(_monitor, _gpus.FirstOrDefault(), f);
        var vr = MainGpuVram();
        var (avg, max) = CpuClocks();
        var (total, availB) = Optimizer.MemoryStatus();
        float? Row(SensorType type, string name, bool startsWith = false) =>
            GpuRow(type, name, startsWith)?.RawValue;

        var snapshot = new OverlaySnapshot(
            GpuLoad: s.GpuLoad, GpuTemp: s.GpuTemp,
            GpuHotspot: show.Contains("gpu_hotspot") ? Row(SensorType.Temperature, "GPU Hot Spot") : null,
            GpuClockMhz: show.Contains("gpu_clock") ? MainGpuClock(Nvml.ClockGraphics, "GPU Core") : null,
            GpuMemClockMhz: show.Contains("gpu_memclock") ? MainGpuClock(Nvml.ClockMem, "GPU Memory") : null,
            GpuPowerW: show.Contains("gpu_power") ? MainGpuPower() : null,
            GpuVoltage: show.Contains("gpu_volt") ? Row(SensorType.Voltage, "GPU Core") : null,
            GpuFanRpm: show.Contains("gpu_fan") ? Row(SensorType.Fan, "GPU Fan", true) : null,
            GpuFanPct: show.Contains("gpu_fan") ? Row(SensorType.Control, "GPU Fan", true) : null,
            GpuPerfCap: show.Contains("gpu_perfcap") ? MainGpuPerfCap() : null,
            VramUsedGb: vr?.Used, VramPct: s.VramPct,
            VramTemp: show.Contains("vram_temp") ? Row(SensorType.Temperature, "GPU Memory") : null,
            CpuTotal: s.CpuTotal, CpuMaxCore: s.CpuMaxCore, CpuTemp: s.CpuTemp,
            CpuClockAvgMhz: avg, CpuClockMaxMhz: max, CpuPowerW: _monitor.CpuPower,
            RamUsedGb: total > 0 ? (total - availB) / 1073741824.0 : null,
            RamPct: s.RamPct);
        return OverlayLines.Build(show, snapshot);
    }
}
