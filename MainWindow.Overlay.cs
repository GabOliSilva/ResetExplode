using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Overlay: o que mostrar (escolhido na aba Overlay) e a montagem das linhas de sensores.</summary>
public partial class MainWindow
{
    private HashSet<string>? _ovShow;
    private HashSet<string> OvShow => _ovShow ??=
        DashOverlayRules.InitialSelection(_settings.OverlayItems, OverlayMetrics.Defaults);

    /// <summary>Atualiza o resumo "N de 26 ligados" da grade (S1/P30).</summary>
    private void RefreshOverlaySummary() =>
        OvSummary.Text = OverlayLines.SelectionSummary(OvShow);

    /// <summary>Cria as caixas de seleção da aba Overlay, agrupadas por componente.</summary>
    private void BuildOverlayPicker()
    {
        OvItemsPanel.Children.Clear();
        bool primeiroGrupo = true;
        foreach (var group in OverlayMetrics.All.GroupBy(m => m.Group))
        {
            // Hairline entre grupos (S1/P27): a grade inteira segue num
            // cartão só, mas cada grupo respira separado do anterior.
            if (!primeiroGrupo)
            {
                OvItemsPanel.Children.Add(new Border
                {
                    Height = 1, Margin = new Thickness(0, 16, 0, 0),
                    Background = (Brush)FindResource("Line"),
                });
            }
            primeiroGrupo = false;
            OvItemsPanel.Children.Add(new TextBlock
            {
                Text = group.Key.ToUpperInvariant(), Style = (Style)FindResource("Label"), Margin = new Thickness(0, 12, 0, 6),
            });
            var wrap = new WrapPanel();
            foreach (var m in group)
            {
                var cb = new CheckBox { Content = m.Label, Tag = m.Key, IsChecked = OvShow.Contains(m.Key), Margin = new Thickness(0, 0, 18, 6) };
                AutomationProperties.SetName(cb, OverlayMetrics.AccessibleName(m));
                cb.Click += (_, _) =>
                {
                    if (cb.IsChecked == true) OvShow.Add(m.Key); else OvShow.Remove(m.Key);
                    SaveOverlayItems();
                };
                wrap.Children.Add(cb);
            }
            OvItemsPanel.Children.Add(wrap);
        }
        RefreshOverlaySummary();
    }

    private void SaveOverlayItems()
    {
        _settings.OverlayItems = OverlayLines.OrderedSelection(OvShow);
        _settings.SaveQueued();
        UpdateOverlay();
        RefreshOverlaySummary();
    }

    private void OvPreset_Click(object sender, RoutedEventArgs e)
    {
        string preset = (string)((FrameworkElement)sender).Tag;
        var keys = OverlayLines.Preset(preset);
        _ovShow = keys;
        SaveOverlayItems();
        BuildOverlayPicker();
        AnnounceTerminal($"Predefinição do overlay aplicada: {OverlayLines.PresetLabel(preset)} ({PluralText.Count(keys.Count, "item", "itens")}).");
    }

    // ------------------------------------------------------------------ leitura dos sensores

    private float? GpuRowValue(SensorType type, string name, bool startsWith = false)
    {
        if (_gpus.Count == 0) return null;
        long now = Stopwatch.GetTimestamp();
        return DashOverlayRules.PickFreshGpuSensor(
            _monitor.Rows.Select(r => (r.Hardware, r.Type.ToString(), r.Name, r.RawValue, r.IsFresh(now))),
            _gpus[0].Name, type.ToString(), name, startsWith);
    }

    private uint? MainGpuClock(int nvmlType, string lhmName)
    {
        uint? nvml = _gpus.Count > 0 && _gpus[0].NvmlHandle != IntPtr.Zero
            ? Nvml.Clock(_gpus[0].NvmlHandle, nvmlType) : null;
        return DashOverlayRules.ClockFallback(nvml, GpuRowValue(SensorType.Clock, lhmName));
    }

    /// <summary>VRAM usada e total em GB: NVML quando disponível, senão LibreHardwareMonitor (MB).</summary>
    private (double Used, double Total)? MainGpuVram()
    {
        if (_gpus.Count == 0) return null;
        if (_gpus[0].NvmlHandle != IntPtr.Zero && Nvml.MemoryInfo(_gpus[0].NvmlHandle) is Nvml.Memory m
            && DashOverlayRules.VramFromNvml(m.Used, m.Total) is { } nvmlVram)
            return nvmlVram;
        return DashOverlayRules.VramFromLhm(
            GpuRowValue(SensorType.SmallData, "GPU Memory Used"),
            GpuRowValue(SensorType.SmallData, "GPU Memory Total"));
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
            GpuRowValue(type, name, startsWith);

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
            RamUsedGb: DashOverlayRules.RamUsedGb(total, availB),
            RamPct: s.RamPct);
        return OverlayLines.Build(show, snapshot);
    }
}

