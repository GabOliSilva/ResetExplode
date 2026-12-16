using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ResetExplode;

/// <summary>
/// Linha de componente da Visão geral, atualizada no lugar a cada
/// segundo. Recriar a lista (ItemsSource novo) destruía o botão
/// "abrir detalhes" focado pelo teclado a cada tick; com notificação
/// de mudança, só os textos mudam e o foco fica onde está.
/// </summary>
public sealed class DashComponent : INotifyPropertyChanged
{
    private string _icon, _name, _model, _temp, _load, _clock, _power;

    public DashComponent(string icon, string name, string model, string temp,
        string load, string clock, string power, string target)
    {
        _icon = icon; _name = name; _model = model; _temp = temp;
        _load = load; _clock = clock; _power = power; Target = target;
    }

    public string Icon { get => _icon; private set => Set(ref _icon, value); }
    public string Name { get => _name; private set => Set(ref _name, value); }
    public string Model { get => _model; private set => Set(ref _model, value); }
    public string Temp { get => _temp; private set => Set(ref _temp, value); }
    public string Load { get => _load; private set => Set(ref _load, value); }
    public string Clock { get => _clock; private set => Set(ref _clock, value); }
    public string Power { get => _power; private set => Set(ref _power, value); }
    public string Target { get; }

    /// <summary>Copia os valores novos para a linha já exibida.</summary>
    public void UpdateFrom(DashComponent other)
    {
        Icon = other.Icon; Name = other.Name; Model = other.Model;
        Temp = other.Temp; Load = other.Load; Clock = other.Clock;
        Power = other.Power;
    }

    /// <summary>Mesma estrutura (quantidade, ordem e destino): dá
    /// para atualizar no lugar. Estrutura diferente (GPU/disco
    /// apareceu ou sumiu) reconstrói a lista uma vez.</summary>
    internal static bool SameStructure(
        IReadOnlyList<DashComponent> current,
        IReadOnlyList<DashComponent> next)
    {
        if (current.Count != next.Count) return false;
        for (int i = 0; i < current.Count; i++)
            if (!string.Equals(current[i].Target, next[i].Target,
                    StringComparison.Ordinal)
                || !string.Equals(current[i].Name, next[i].Name,
                    StringComparison.Ordinal))
                return false;
        return true;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set(ref string field, string value,
        [CallerMemberName] string? property = null)
    {
        if (string.Equals(field, value, StringComparison.Ordinal)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }
}
