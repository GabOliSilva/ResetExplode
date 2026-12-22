namespace ResetExplode;

/// <summary>
/// Progresso de benchmark compartilhado entre a thread de trabalho
/// e o timer da janela como snapshot IMUTÁVEL. Antes era uma tupla
/// local mutável (Phase, Frac) escrita pelo worker e lida pelo
/// timer: ValueTuple é struct, a atribuição escreve os dois campos
/// sem atomicidade e o timer podia ler um par rasgado (fase nova
/// com fração velha). Publicar troca a referência inteira por um
/// snapshot novo; ler devolve um par que sempre existiu junto.
/// </summary>
internal sealed class BenchProgress
{
    internal sealed record Snapshot(string Phase, double Frac);

    private Snapshot _current = new("Preparando…", 0);

    internal void Publish(string phase, double frac) =>
        Volatile.Write(ref _current, new Snapshot(phase, frac));

    internal Snapshot Read() => Volatile.Read(ref _current);
}
