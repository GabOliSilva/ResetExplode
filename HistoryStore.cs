using System.IO;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>Evento do histórico unificado local. Não contém nome da máquina, série ou caminho do usuário.</summary>
public sealed record HistoryEvent(
    string Id,
    DateTimeOffset TimestampUtc,
    string Category,
    string Title,
    string Summary,
    string Severity,
    IReadOnlyDictionary<string, double> Metrics);

/// <summary>
/// Histórico local simples em JSON atômico, sem dependência externa.
/// Mantém no máximo 1.000 eventos, recupera da cópia .bak e preserva arquivo corrompido.
/// </summary>
public sealed class HistoryStore
{
    public const int MaxEvents = 1000;
    internal const int MaxImportChars = 5_000_000;
    internal const int MaxImportEvents = 5000;
    private const int SchemaVersion = 1;
    private static readonly HashSet<string> Categories = new(StringComparer.OrdinalIgnoreCase)
    {
        "benchmark", "diagnostico", "otimizacao", "jogo", "sistema", "relatorio", "atualizacao",
    };
    private static readonly HashSet<string> Severities = new(StringComparer.OrdinalIgnoreCase)
    {
        "info", "sucesso", "aviso", "erro",
    };

    private readonly object _gate = new();
    private readonly string _filePath;
    private List<HistoryEvent> _events;

    // MF-HISTORICO-FILA (C3): gravação em segundo plano dos eventos
    // registrados pela tela. _persistedEvents é o último estado que o
    // disco confirmou; _saveDirty marca memória à frente do disco.
    // MF-HISTORICO-GRAVACAO-CUSTO (A-1 da reanálise fina): a fila era
    // uma cadeia de ContinueWith que crescia um elo por evento, para
    // sempre, e cada elo regravava o histórico inteiro. Agora há UM
    // laço de drenagem por vez (_saveRunning): eventos que chegam
    // durante uma gravação coalescem na passada seguinte, e rajada
    // em repouso vira uma gravação só.
    private List<HistoryEvent> _persistedEvents;
    private bool _saveDirty;
    private bool _saveRunning;
    private Task _saveLoop = Task.CompletedTask;
    private int _queuedSavePasses;

    /// <summary>Passadas físicas de gravação da fila (prova de
    /// coalescência da rajada; leitura sob a trava).</summary>
    internal int QueuedSavePasses
    {
        get { lock (_gate) return _queuedSavePasses; }
    }

    /// <summary>Gancho de teste chamado no topo de cada passada, FORA
    /// da trava: segurar a primeira passada simula a rajada chegando
    /// durante a gravação, de forma determinística.</summary>
    internal Action? QueuedSavePassHookForTests;

    public string? LoadWarning { get; private set; }

    public HistoryStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(AppSettings.Folder, "history.json");
        _events = LoadFromDisk(out string? warning);
        _persistedEvents = _events.ToList();
        LoadWarning = warning;
    }

    public IReadOnlyList<HistoryEvent> Query(string? category = null, DateTimeOffset? sinceUtc = null, int take = 100)
    {
        if (take <= 0) return Array.Empty<HistoryEvent>();
        lock (_gate)
        {
            return _events
                .Where(e => category == null || e.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
                .Where(e => sinceUtc == null || e.TimestampUtc >= sinceUtc.Value)
                .OrderByDescending(e => e.TimestampUtc)
                .Take(Math.Min(take, MaxEvents))
                .ToList();
        }
    }

    private static HistoryEvent CreateItem(
        string category,
        string title,
        string summary,
        string severity,
        IReadOnlyDictionary<string, double>? metrics,
        DateTimeOffset? timestampUtc)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return new HistoryEvent(
            Guid.NewGuid().ToString("N"),
            ClampTimestamp(timestampUtc ?? now, now),
            Normalize(category, Categories, "sistema"),
            CleanSensitiveText(Truncate(title, 120)),
            CleanSensitiveText(Truncate(summary, 500)),
            Normalize(severity, Severities, "info"),
            SanitizeMetrics(metrics));
    }

    private List<HistoryEvent> WithItem(HistoryEvent item) =>
        _events.Append(item)
            .OrderByDescending(e => e.TimestampUtc).Take(MaxEvents)
            .OrderBy(e => e.TimestampUtc).ToList();

    /// <summary>Marca o estado atual como o que o disco confirmou.
    /// Chamado sob _gate depois de cada SaveLocked com sucesso.</summary>
    private void MarkPersistedLocked()
    {
        _persistedEvents = _events.ToList();
        _saveDirty = false;
    }

    public HistoryEvent Append(
        string category,
        string title,
        string summary,
        string severity = "info",
        IReadOnlyDictionary<string, double>? metrics = null,
        DateTimeOffset? timestampUtc = null)
    {
        var item = CreateItem(category, title, summary, severity, metrics, timestampUtc);
        lock (_gate)
        {
            // Salvar falhou: memória volta ao estado anterior, senão o
            // evento "não gravado" reaparecia no próximo salvamento.
            var previous = _events;
            _events = WithItem(item);
            try { SaveLocked(); MarkPersistedLocked(); }
            catch { _events = previous; throw; }
        }
        return item;
    }

    /// <summary>
    /// Registra sem gravar o disco na thread de quem chama (C3): o
    /// Flush(flushToDisk: true) + File.Replace do Append prendiam a
    /// interface a cada evento. O evento entra na memória na hora (a
    /// consulta enxerga) e a gravação roda em fila de fundo, em ordem.
    /// Se a gravação falhar, a memória volta ao último estado que o
    /// disco confirmou — a mesma semântica de rollback do Append:
    /// evento não gravado não fica na memória fingindo que gravou.
    /// Persistência garantida após FlushQueuedSavesAsync().
    /// </summary>
    public HistoryEvent AppendQueued(
        string category,
        string title,
        string summary,
        string severity = "info",
        IReadOnlyDictionary<string, double>? metrics = null,
        DateTimeOffset? timestampUtc = null)
    {
        var item = CreateItem(category, title, summary, severity, metrics, timestampUtc);
        lock (_gate)
        {
            _events = WithItem(item);
            _saveDirty = true;
            if (!_saveRunning)
            {
                _saveRunning = true;
                _saveLoop = Task.Run(DrainQueuedSaves);
            }
        }
        return item;
    }

    /// <summary>Laço único de drenagem da fila: cada passada grava o
    /// estado inteiro atual sob a trava; evento que chegou durante a
    /// gravação marca _saveDirty de novo e ganha UMA passada seguinte
    /// (coalescência), nunca um elo novo de cadeia. Falha contida aqui
    /// dentro: desfaz até o último estado gravado e registra — nunca
    /// lança para quem registrou. O catch é amplo de propósito
    /// (MF-HISTORYSTORE-CAUDA): SaveLocked também falha fora de
    /// IOException/UnauthorizedAccessException/JsonException
    /// (serialização, File.Replace, criação da pasta) e uma exceção
    /// fora da lista matava este laço com _saveRunning preso em true —
    /// a fila morria em silêncio e nenhum evento seguinte gravava.</summary>
    private void DrainQueuedSaves()
    {
        while (true)
        {
            QueuedSavePassHookForTests?.Invoke();
            lock (_gate)
            {
                if (!_saveDirty)
                {
                    _saveRunning = false;
                    return;
                }
                _queuedSavePasses++;
                try
                {
                    SaveLocked();
                    MarkPersistedLocked();
                }
                catch (Exception ex)
                {
                    _events = _persistedEvents.ToList();
                    _saveDirty = false;
                    AppLog.Warn("historico",
                        "Não foi possível gravar o histórico em segundo plano; " +
                        "os eventos ainda não gravados foram retirados da memória.", ex);
                }
            }
        }
    }

    /// <summary>Tarefa da fila de gravação em fundo: aguardar é a
    /// drenagem coordenada (testes e fechamento do programa).</summary>
    internal Task FlushQueuedSavesAsync()
    {
        lock (_gate) return _saveLoop;
    }

    /// <summary>Há gravação em fundo pendente ou em voo?</summary>
    internal bool HasPendingSave
    {
        get { lock (_gate) return _saveDirty || _saveRunning; }
    }

    /// <summary>
    /// Instante gravado nunca fica no futuro além da tolerância de
    /// relógio (5 min, a mesma da importação): com o relógio adiantado,
    /// evento futuro ocuparia o topo, expulsaria eventos reais no corte
    /// de 1.000 e ficaria invisível para tendências/recomendações.
    /// </summary>
    internal static DateTimeOffset ClampTimestamp(
        DateTimeOffset timestampUtc, DateTimeOffset nowUtc)
    {
        DateTimeOffset timestamp = timestampUtc.ToUniversalTime();
        DateTimeOffset limit = nowUtc.ToUniversalTime().AddMinutes(5);
        return timestamp > limit ? nowUtc.ToUniversalTime() : timestamp;
    }

    /// <summary>Apaga todos os eventos (arquivo e cópia .bak) a pedido do usuário.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            // F11.1: a cópia .bak é apagada ANTES de esvaziar, e o
            // salvamento da limpeza não gera cópia nova. Na ordem
            // anterior, salvar o histórico vazio passava pelo
            // File.Replace comum, que depositava o histórico inteiro
            // pré-limpeza no .bak; só depois a limpeza tentava apagar
            // essa cópia — se a exclusão falhasse (ou o processo
            // caísse entre os dois passos), o histórico "apagado"
            // seguia vivo no .bak e ressuscitava na carga seguinte
            // que recuperasse da cópia. Apagando primeiro, uma falha
            // aqui não muda nada: memória, arquivo principal e a
            // própria cópia seguem como estavam, a limpeza inteira
            // falha (C-26: ClearSafe devolve false e a tela avisa)
            // e o usuário tenta de novo.
            try { if (File.Exists(_filePath + ".bak")) File.Delete(_filePath + ".bak"); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn("historico", "Não foi possível apagar a cópia de segurança do histórico.", ex);
                throw new IOException(
                    "Não foi possível apagar a cópia de segurança do histórico.", ex);
            }
            // Limpeza que falhou ao salvar não pode esvaziar a memória:
            // o próximo evento gravado apagaria o histórico antigo
            // apesar de a tela ter dito que a limpeza falhou.
            var previous = _events;
            _events = new List<HistoryEvent>();
            try { SaveLocked(createBackup: false); MarkPersistedLocked(); }
            catch { _events = previous; throw; }
        }
    }

    /// <summary>JSON exportável do histórico (mesmo formato do arquivo local).</summary>
    public string ExportJson()
    {
        lock (_gate)
        {
            return JsonSerializer.Serialize(
                new HistoryFile(SchemaVersion, _events),
                JsonOptions.Indented);
        }
    }

    // NewCount/Added contam só o que fica retido após o teto de 1.000:
    // prometer "10 novos" que o corte descarta seria fato falso.
    // NotRetained = novos que não entram pelo teto; EvictedLocal =
    // eventos locais que saem pelo teto para os novos entrarem.
    internal sealed record ImportPreview(
        IReadOnlyList<HistoryEvent> Events,
        int NewCount,
        int DuplicateCount,
        int RejectedCount,
        int NotRetainedCount = 0,
        int EvictedLocalCount = 0);

    internal sealed record ImportResult(
        int Added, int Duplicates, int Rejected, int Total,
        int NotRetained = 0, int EvictedLocal = 0);

    /// <summary>
    /// Valida uma exportação sem alterar o histórico atual. Evento futuro
    /// (além de 5 min de tolerância de relógio) é rejeitado para não
    /// expulsar eventos reais no corte de 1.000; título/resumo com IP
    /// local, MAC, UUID ou caminho de outra máquina é omitido.
    /// </summary>
    internal bool TryPreviewImport(
        string? json, DateTimeOffset nowUtc,
        out ImportPreview? preview, out string error)
    {
        preview = null;
        error = "";
        if (json is { Length: > MaxImportChars })
        {
            error = "O arquivo de histórico é grande demais.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "O arquivo de histórico está vazio.";
            return false;
        }

        HistoryFile? file;
        try
        {
            file = JsonSerializer.Deserialize<HistoryFile>(json);
        }
        catch (JsonException)
        {
            error = "O arquivo de histórico não é um JSON válido.";
            return false;
        }
        if (file == null || file.Version != SchemaVersion || file.Events == null)
        {
            error = "Este arquivo não é uma exportação de histórico do RESET EXPLODE.";
            return false;
        }
        if (file.Events.Count > MaxImportEvents)
        {
            error = "O arquivo de histórico tem eventos demais.";
            return false;
        }

        DateTimeOffset futureLimit = nowUtc.ToUniversalTime().AddMinutes(5);
        var valid = new List<HistoryEvent>();
        int rejected = 0;
        foreach (HistoryEvent? item in file.Events)
        {
            if (item == null || !IsProducedId(item.Id) ||
                item.TimestampUtc > futureLimit ||
                item.TimestampUtc.Year < 2000)
            {
                rejected++;
                continue;
            }
            valid.Add(SanitizeImported(item));
        }

        var distinct = valid
            .OrderByDescending(e => e.TimestampUtc)
            .DistinctBy(e => e.Id, StringComparer.OrdinalIgnoreCase)
            .OrderBy(e => e.TimestampUtc)
            .ToList();
        int duplicatesInFile = valid.Count - distinct.Count;
        lock (_gate)
        {
            var existing = _events.Select(e => e.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            int duplicates = duplicatesInFile +
                distinct.Count(e => existing.Contains(e.Id));
            var incoming = distinct.Where(e => !existing.Contains(e.Id)).ToList();
            var retained = _events.Concat(incoming)
                .OrderByDescending(e => e.TimestampUtc)
                .Take(MaxEvents).ToList();
            var retainedIds = retained.Select(e => e.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            int added = incoming.Count(e => retainedIds.Contains(e.Id));
            int evicted = _events.Count(e => !retainedIds.Contains(e.Id));
            preview = new ImportPreview(distinct, added, duplicates, rejected,
                incoming.Count - added, evicted);
        }
        return true;
    }

    /// <summary>
    /// Mescla a prévia por Id (o evento local existente vence), mantém os
    /// 1.000 mais recentes e grava atomicamente. Se salvar falhar, a
    /// memória volta ao estado anterior.
    /// </summary>
    internal ImportResult ApplyImport(ImportPreview preview)
    {
        lock (_gate)
        {
            var previous = _events;
            var existing = previous.Select(e => e.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var incoming = preview.Events
                .Where(e => !existing.Contains(e.Id))
                .ToList();
            _events = previous.Concat(incoming)
                .OrderByDescending(e => e.TimestampUtc)
                .Take(MaxEvents)
                .OrderBy(e => e.TimestampUtc)
                .ToList();
            var retainedIds = _events.Select(e => e.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            int added = incoming.Count(e => retainedIds.Contains(e.Id));
            int evicted = previous.Count(e => !retainedIds.Contains(e.Id));
            // NewCount+NotRetained = novos na prévia; o que sumiu daí
            // virou duplicado entre a prévia e a aplicação.
            int duplicates = preview.DuplicateCount +
                Math.Max(0, preview.NewCount + preview.NotRetainedCount -
                    incoming.Count);
            try
            {
                SaveLocked();
                MarkPersistedLocked();
            }
            catch
            {
                _events = previous;
                throw;
            }
            return new ImportResult(
                added, duplicates, preview.RejectedCount, _events.Count,
                incoming.Count - added, evicted);
        }
    }

    /// <summary>
    /// Mantém só as cópias .corrompido-* mais recentes: preservar para
    /// diagnóstico não pode virar acúmulo sem fim na pasta do usuário.
    /// </summary>
    /// <summary>Teto de cópias corrompidas examinadas na limpeza.</summary>
    internal const int MaxCorruptedScan = 1_000;

    internal static void PruneCorruptedCopies(string filePath, int keep = 3) =>
        PruneCorruptedCopies(filePath, keep, MaxCorruptedScan);

    internal static void PruneCorruptedCopies(
        string filePath, int keep, int maxScan)
    {
        try
        {
            string? folder = Path.GetDirectoryName(filePath);
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            string prefix = Path.GetFileName(filePath) + ".corrompido-";
            // Pasta gravável pelo usuário: materializar e ordenar
            // todas as cópias sem teto prendia a abertura com
            // arquivos plantados. Truncando, não apaga nada: sem
            // enxergar todas, não dá para saber quais são as mais
            // recentes (falha fechada, aviso uma vez).
            var copies = AppInstaller.TakeCapped(
                Directory.EnumerateFiles(folder, prefix + "*"),
                maxScan, out bool truncated);
            if (truncated)
            {
                AppLog.WarnOnce("historico",
                    "Cópias de histórico corrompido demais; limpeza adiada sem apagar nenhuma.");
                return;
            }
            foreach (string old in copies
                         .OrderByDescending(f => f, StringComparer.Ordinal)
                         .Skip(Math.Max(0, keep)))
            {
                try { File.Delete(old); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    AppLog.Warn("historico", "Não foi possível apagar cópia antiga de histórico corrompido.", ex);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Warn("historico", "Não foi possível limpar cópias de histórico corrompido.", ex);
        }
    }

    private List<HistoryEvent> LoadFromDisk(out string? warning)
    {
        warning = null;
        if (!File.Exists(_filePath)) return new List<HistoryEvent>();
        try
        {
            return Read(_filePath);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            string backup = _filePath + ".bak";
            try
            {
                if (File.Exists(backup))
                {
                    List<HistoryEvent> recovered = Read(backup);
                    warning = "O histórico estava corrompido e foi recuperado da cópia de segurança.";
                    AppLog.Warn("historico", warning, ex);
                    return recovered;
                }
            }
            catch (Exception backupEx) when (backupEx is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                AppLog.Warn("historico", "A cópia de segurança do histórico também estava ilegível.", backupEx);
            }
            try
            {
                File.Copy(_filePath,
                    _filePath + ".corrompido-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), overwrite: false);
            }
            catch (Exception copyEx) when (copyEx is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn("historico", "Não foi possível preservar cópia do histórico corrompido.", copyEx);
            }
            PruneCorruptedCopies(_filePath);
            warning = "O histórico estava corrompido e não pôde ser recuperado.";
            AppLog.Warn("historico", warning, ex);
            return new List<HistoryEvent>();
        }
    }

    private static List<HistoryEvent> Read(string path) =>
        Read(path, DateTimeOffset.UtcNow);

    internal static List<HistoryEvent> Read(string path, DateTimeOffset nowUtc)
    {
        HistoryFile? file = JsonSerializer.Deserialize<HistoryFile>(LocalFiles.ReadTextCapped(path, MaxImportChars));
        if (file == null || file.Version != SchemaVersion || file.Events == null)
            throw new InvalidDataException("Versão ou estrutura de histórico inválida.");
        // Arquivo editado à mão pode trazer campos nulos, categoria/severidade
        // fora das listas, métricas inválidas e Id repetido: saneia na leitura
        // com as mesmas regras do Append, mantendo o evento mais recente de
        // cada Id, em vez de derrubar quem consome o histórico.
        // Relógio adiantado e depois corrigido (ou arquivo editado) não
        // pode deixar evento futuro no topo para sempre: mesma regra da
        // gravação/importação — futuro além de 5 min é limitado ao agora
        // e ano anterior a 2000 é corrupção, fora da leitura.
        DateTimeOffset now = nowUtc;
        return file.Events
            .Where(e => e != null && IsProducedId(e.Id) &&
                        e.TimestampUtc.Year >= 2000)
            .Select(e => SanitizeLoaded(e with
            {
                TimestampUtc = ClampTimestamp(e.TimestampUtc, now),
            }))
            .OrderByDescending(e => e.TimestampUtc)
            .DistinctBy(e => e.Id, StringComparer.OrdinalIgnoreCase)
            .Take(MaxEvents)
            .OrderBy(e => e.TimestampUtc).ToList();
    }

    /// <summary>Grava o estado atual. Com createBackup, a substituição
    /// do arquivo principal deposita o conteúdo anterior no .bak (a
    /// recuperação de arquivo corrompido lê dele). Sem createBackup —
    /// só a limpeza (Clear) — a substituição não gera cópia: gerar
    /// depositaria justamente o histórico que o usuário mandou
    /// apagar (F11.1).</summary>
    private void SaveLocked(bool createBackup = true)
    {
        string? folder = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(folder))
        {
            // Pasta do histórico atrás de link gravaria fora dela.
            if (AppSettings.IsLink(folder))
                throw new IOException(
                    "A pasta do histórico é um link (junction/symlink); por segurança, nada foi gravado nela.");
            Directory.CreateDirectory(folder);
        }
        AppSettings.EnsureNotLinkFile(_filePath);
        AppSettings.EnsureNotLinkFile(_filePath + ".bak");
        string json = JsonSerializer.Serialize(
            new HistoryFile(SchemaVersion, _events),
            JsonOptions.Indented);
        string temp = _filePath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(_filePath))
                File.Replace(temp, _filePath,
                    createBackup ? _filePath + ".bak" : null,
                    ignoreMetadataErrors: true);
            else
                File.Move(temp, _filePath);
        }
        finally { AtomicFile.TryDeleteTemp(temp, "historico"); }
    }

    /// <summary>Id no formato que o próprio programa produz (GUID "N",
    /// 32 hex). Arquivo importado com Id = caminho/MAC era aceito,
    /// persistido e reexportado, quebrando a garantia de histórico sem
    /// dado pessoal.</summary>
    internal static bool IsProducedId(string? id) =>
        id != null && Guid.TryParseExact(id.Trim(), "N", out _);

    private static HistoryEvent SanitizeLoaded(HistoryEvent e) => new(
        e.Id.Trim(),
        e.TimestampUtc.ToUniversalTime(),
        Normalize(e.Category, Categories, "sistema"),
        CleanSensitiveText(Truncate(e.Title, 120)),
        CleanSensitiveText(Truncate(e.Summary, 500)),
        Normalize(e.Severity, Severities, "info"),
        SanitizeMetrics(e.Metrics));

    private static HistoryEvent SanitizeImported(HistoryEvent e) =>
        SanitizeLoaded(e);

    /// <summary>
    /// Título/resumo com caminho local, MAC, UUID ou IP local não entram
    /// no histórico (nem na gravação, nem na leitura, nem na importação):
    /// mensagem de exceção com C:\Users\&lt;nome&gt; vazava para a
    /// exportação e para o resumo headless "anonimizado".
    /// </summary>
    private static string CleanSensitiveText(string? value)
    {
        string text = value ?? "";
        return ReportBuilder.HasSensitiveValue(text) || ContainsLocalPath(text)
            ? "[omitido por privacidade]"
            : text;
    }

    private static readonly Regex LocalPath = new(
        @"(?:[A-Za-z]:[/\\]|\\\\[^\\\s]+[/\\]|/home/|/Users/|%[A-Za-z_][A-Za-z0-9_]*%[/\\]|~[/\\])",
        RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

    internal static bool ContainsLocalPath(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        try { return LocalPath.IsMatch(value); }
        catch (RegexMatchTimeoutException) { return true; }
    }

    private static string Normalize(string? value, HashSet<string> allowed, string fallback) =>
        value != null && allowed.Contains(value.Trim()) ? value.Trim().ToLowerInvariant() : fallback;

    internal static string Truncate(string? value, int max)
    {
        string text = (value ?? "").Trim();
        if (text.Length <= max) return text;
        // Não cortar par de surrogates (emoji) ao meio: geraria Unicode
        // inválido no JSON e na tela.
        int cut = max;
        if (cut > 0 && char.IsHighSurrogate(text[cut - 1])) cut--;
        return text[..cut];
    }

    private static Dictionary<string, double> SanitizeMetrics(
        IReadOnlyDictionary<string, double>? metrics)
    {
        if (metrics == null) return new Dictionary<string, double>();
        // Chaves normalizadas (sem espaços, minúsculas, até 60) podem colidir
        // depois do corte: mantém a primeira em vez de lançar exceção, para
        // registrar histórico nunca derrubar o fluxo principal.
        var result = new Dictionary<string, double>();
        foreach ((string key, double value) in metrics)
        {
            if (result.Count >= 20) break;
            // Métrica de histórico é sempre >= 0 nos produtores; negativa
            // ou astronômica (arquivo importado/editado) não vira fato na
            // tela nem na comparação — mesmo teto do DiskHealth.Num.
            if (string.IsNullOrWhiteSpace(key) || !double.IsFinite(value) ||
                value < 0 || value > 1e12 ||
                ReportBuilder.HasSensitiveValue(key) || ContainsLocalPath(key))
                continue;
            string normalized = Truncate(key, 60).ToLowerInvariant();
            if (!result.ContainsKey(normalized)) result[normalized] = value;
        }
        return result;
    }

    private sealed record HistoryFile(int Version, List<HistoryEvent> Events);
}

/// <summary>Fachada segura: registrar histórico nunca derruba o fluxo principal.</summary>
public static class History
{
    private static readonly Lazy<HistoryStore> Store = new(() => new HistoryStore());

    public static string? LoadWarningSafe
    {
        get
        {
            try { return Store.Value.LoadWarning; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                AppLog.Warn("historico", "Não foi possível ler o aviso do histórico.", ex);
                return "Não foi possível ler o histórico local.";
            }
        }
    }

    public static IReadOnlyList<HistoryEvent> QuerySafe(string? category = null, int take = 100)
    {
        try
        {
            return Store.Value.Query(category, take: take);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("historico", "Não foi possível consultar o histórico.", ex);
            return Array.Empty<HistoryEvent>();
        }
    }

    public static bool ClearSafe()
    {
        try { Store.Value.Clear(); return true; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("historico", "Não foi possível limpar o histórico.", ex);
            return false;
        }
    }

    public static string? ExportJsonSafe()
    {
        try { return Store.Value.ExportJson(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("historico", "Não foi possível exportar o histórico.", ex);
            return null;
        }
    }

    internal static bool TryPreviewImportSafe(
        string json, out HistoryStore.ImportPreview? preview, out string error)
    {
        try
        {
            return Store.Value.TryPreviewImport(
                json, DateTimeOffset.UtcNow, out preview, out error);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("historico", "Não foi possível validar a importação do histórico.", ex);
            preview = null;
            error = "Não foi possível validar o arquivo de histórico.";
            return false;
        }
    }

    internal static bool ApplyImportSafe(
        HistoryStore.ImportPreview preview,
        out HistoryStore.ImportResult? result, out string error)
    {
        try
        {
            result = Store.Value.ApplyImport(preview);
            error = "";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("historico", "Não foi possível importar o histórico.", ex);
            result = null;
            error = "Não foi possível salvar o histórico importado; nada foi alterado.";
            return false;
        }
    }

    /// <summary>
    /// Registra pela fila de fundo (MF-HISTORICO-FILA, C3): quem chama
    /// — handlers da interface, na maioria — nunca paga o Flush para o
    /// disco nem a substituição do arquivo. O evento aparece na
    /// consulta na hora; a gravação é drenada em ordem em segundo
    /// plano e no fechamento (FlushQueuedSavesAsync).
    /// </summary>
    public static void RecordSafe(
        string category,
        string title,
        string summary,
        string severity = "info",
        IReadOnlyDictionary<string, double>? metrics = null)
    {
        try
        {
            Store.Value.AppendQueued(category, title, summary, severity, metrics);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("historico", "Não foi possível registrar evento no histórico.", ex);
        }
    }

    /// <summary>Drenagem da fila de gravação do histórico: o
    /// fechamento aguarda esta tarefa (com teto) fora da thread da
    /// janela antes de fechar de verdade.</summary>
    internal static Task FlushQueuedSavesAsync()
    {
        try { return Store.Value.FlushQueuedSavesAsync(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn("historico", "Não foi possível drenar a fila do histórico.", ex);
            return Task.CompletedTask;
        }
    }

    internal static bool HasPendingSaveSafe
    {
        get
        {
            try { return Store.Value.HasPendingSave; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                AppLog.Warn("historico", "Não foi possível consultar a fila do histórico.", ex);
                return false;
            }
        }
    }
}



