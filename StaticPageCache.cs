namespace ResetExplode;

/// <summary>
/// Validade da leitura em cache das páginas quase estáticas
/// (Meu notebook, Discos e Energia). A coleta delas é WMI pesada
/// (o NotebookCollector faz ~15 consultas; a saúde de disco inclui a
/// consulta lenta de confiabilidade de armazenamento; a bateria faz
/// 5+ consultas root\WMI) e o dado mal muda em minutos: reabrir a
/// página dentro da validade mostra a leitura já feita na hora, sem
/// nova coleta. O botão ATUALIZAR de cada página força a releitura
/// (anunciar = true), e leitura que falhou nunca entra no cache —
/// quem chama só carimba o instante depois de uma coleta com sucesso.
/// </summary>
internal static class StaticPageCache
{
    /// <summary>Validade do cache: 5 minutos. Notebook, discos e
    /// bateria são quase estáticos nessa escala e as três páginas têm
    /// botão de atualizar manual para quem quer dado do instante.</summary>
    internal static readonly TimeSpan MaxAge = TimeSpan.FromMinutes(5);

    /// <summary>Cache aproveitável? Exige leitura anterior com
    /// sucesso (carimbo presente), sem forçar, relógio sem voltar
    /// atrás e idade menor que a validade (no limite exato, relê).</summary>
    internal static bool IsFresh(DateTimeOffset? readAt, bool force, DateTimeOffset now) =>
        !force && readAt is DateTimeOffset t && now >= t && now - t < MaxAge;
}
