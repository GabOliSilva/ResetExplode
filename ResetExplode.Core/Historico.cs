using Microsoft.Data.Sqlite;

namespace ResetExplode.Core;

/// <summary>
/// Histórico de medições em SQLite. Grava e lê medições honestas:
/// indisponível entra como NULL, nunca como zero. O apelido do computador é
/// genérico por padrão; nenhum serial ou identificador de hardware é gravado.
/// </summary>
public sealed class Historico : IDisposable
{
    private readonly SqliteConnection _conexao;
    private readonly object _gate = new();
    private bool _disposed;

    public Historico(string caminhoBanco)
    {
        string? diretorio = Path.GetDirectoryName(Path.GetFullPath(caminhoBanco));
        if (!string.IsNullOrEmpty(diretorio))
            Directory.CreateDirectory(diretorio);

        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = caminhoBanco,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            ForeignKeys = true,
            DefaultTimeout = 5,
        };
        _conexao = new SqliteConnection(builder.ToString());
        try
        {
            _conexao.Open();
            using SqliteCommand cmd = _conexao.CreateCommand();
            cmd.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; " +
                              "PRAGMA busy_timeout=5000; " + Schema + MigracaoComputadores;
            cmd.ExecuteNonQuery();
        }
        catch
        {
            _conexao.Dispose();
            throw;
        }
    }

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS computadores (
            id INTEGER PRIMARY KEY,
            apelido TEXT NOT NULL,
            criado_em TEXT NOT NULL DEFAULT (datetime('now')));
        CREATE TABLE IF NOT EXISTS medicoes (
            id INTEGER PRIMARY KEY,
            computador_id INTEGER NOT NULL REFERENCES computadores(id),
            sensor TEXT NOT NULL,
            valor REAL,
            unidade TEXT NOT NULL,
            disponivel INTEGER NOT NULL CHECK (disponivel IN (0, 1)),
            qualidade TEXT NOT NULL CHECK (qualidade IN ('boa', 'degradada', 'invalida')),
            origem TEXT NOT NULL,
            medido_em TEXT NOT NULL,
            CHECK ((disponivel = 1 AND valor IS NOT NULL)
                OR (disponivel = 0 AND valor IS NULL)));
        CREATE INDEX IF NOT EXISTS idx_medicoes_sensor_tempo
            ON medicoes (computador_id, sensor, medido_em);
        CREATE INDEX IF NOT EXISTS idx_medicoes_tempo
            ON medicoes (computador_id, medido_em DESC);
        """;

    // Bancos antigos podem ter apelidos duplicados: funde no menor id antes
    // do indice unico, sem apagar medicoes.
    private const string MigracaoComputadores = """
        UPDATE medicoes SET computador_id = (
            SELECT MIN(c2.id) FROM computadores c2
            JOIN computadores c1 ON c1.id = medicoes.computador_id
            WHERE c2.apelido = c1.apelido)
        WHERE computador_id IN (
            SELECT c.id FROM computadores c
            WHERE c.id <> (SELECT MIN(c2.id) FROM computadores c2 WHERE c2.apelido = c.apelido));
        DELETE FROM computadores
        WHERE id <> (SELECT MIN(c2.id) FROM computadores c2 WHERE c2.apelido = computadores.apelido);
        CREATE UNIQUE INDEX IF NOT EXISTS idx_computadores_apelido
            ON computadores (apelido);
        """;

    public long RegistrarComputador(string apelido)
    {
        lock (_gate)
        {
            GarantirAberto();
            using SqliteCommand cmd = _conexao.CreateCommand();
            cmd.CommandText = "INSERT INTO computadores (apelido) VALUES ($apelido); SELECT last_insert_rowid();";
            cmd.Parameters.AddWithValue("$apelido", apelido);
            return (long)(cmd.ExecuteScalar()
                ?? throw new InvalidOperationException("Falha ao registrar computador."));
        }
    }

    public long ObterOuRegistrarComputador(string apelido)
    {
        lock (_gate)
        {
            GarantirAberto();
            using SqliteCommand cmd = _conexao.CreateCommand();
            cmd.CommandText = """
                INSERT INTO computadores (apelido) VALUES ($apelido)
                ON CONFLICT(apelido) DO NOTHING;
                SELECT id FROM computadores WHERE apelido = $apelido;
                """;
            cmd.Parameters.AddWithValue("$apelido", apelido);
            return (long)(cmd.ExecuteScalar()
                ?? throw new InvalidOperationException("Falha ao registrar computador."));
        }
    }

    private void GarantirAberto()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(Historico));
    }

    public void Registrar(long computadorId, Medicao medicao) =>
        RegistrarLote(computadorId, new[] { medicao });

    public void RegistrarLote(long computadorId, IReadOnlyCollection<Medicao> medicoes)
    {
        if (medicoes.Count == 0)
            return;
        foreach (Medicao medicao in medicoes)
        {
            if (!medicao.Valida())
                throw new ArgumentException("Medição inválida não entra no histórico.", nameof(medicoes));
        }

        lock (_gate)
        {
            GarantirAberto();
            using SqliteTransaction transacao = _conexao.BeginTransaction();
            using SqliteCommand cmd = _conexao.CreateCommand();
            cmd.Transaction = transacao;
            cmd.CommandText = """
                INSERT INTO medicoes
                    (computador_id, sensor, valor, unidade, disponivel, qualidade, origem, medido_em)
                VALUES ($pc, $sensor, $valor, $unidade, $disp, $qual, $origem, $quando);
                """;
            SqliteParameter pc = cmd.Parameters.Add("$pc", SqliteType.Integer);
            SqliteParameter sensor = cmd.Parameters.Add("$sensor", SqliteType.Text);
            SqliteParameter valor = cmd.Parameters.Add("$valor", SqliteType.Real);
            SqliteParameter unidade = cmd.Parameters.Add("$unidade", SqliteType.Text);
            SqliteParameter disp = cmd.Parameters.Add("$disp", SqliteType.Integer);
            SqliteParameter qual = cmd.Parameters.Add("$qual", SqliteType.Text);
            SqliteParameter origem = cmd.Parameters.Add("$origem", SqliteType.Text);
            SqliteParameter quando = cmd.Parameters.Add("$quando", SqliteType.Text);
            pc.Value = computadorId;

            foreach (Medicao medicao in medicoes)
            {
                sensor.Value = medicao.Sensor;
                valor.Value = (object?)medicao.Valor ?? DBNull.Value;
                unidade.Value = medicao.Unidade;
                disp.Value = medicao.Disponivel ? 1 : 0;
                qual.Value = medicao.Qualidade;
                origem.Value = medicao.Origem;
                quando.Value = medicao.MedidoEm.ToUniversalTime().ToString("o");
                cmd.ExecuteNonQuery();
            }
            transacao.Commit();
        }
    }

    public List<Medicao> Ultimas(long computadorId, string sensor, int limite = 100) =>
        Consultar(computadorId, sensor, desdeUtc: null, limite);

    public List<Medicao> Consultar(
        long computadorId,
        string? sensor = null,
        DateTimeOffset? desdeUtc = null,
        int limite = 1000)
    {
        if (limite <= 0)
            throw new ArgumentOutOfRangeException(nameof(limite));
        lock (_gate)
        {
            GarantirAberto();
            using SqliteCommand cmd = _conexao.CreateCommand();
            cmd.CommandText = """
                SELECT sensor, valor, unidade, disponivel, qualidade, origem, medido_em
                FROM medicoes
                WHERE computador_id = $pc
                  AND ($sensor IS NULL OR sensor = $sensor)
                  AND ($desde IS NULL OR medido_em >= $desde)
                ORDER BY medido_em DESC, id DESC
                LIMIT $limite;
                """;
            cmd.Parameters.AddWithValue("$pc", computadorId);
            cmd.Parameters.AddWithValue("$sensor", (object?)sensor ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$desde",
                desdeUtc is DateTimeOffset desde
                    ? desde.ToUniversalTime().ToString("o")
                    : DBNull.Value);
            cmd.Parameters.AddWithValue("$limite", limite);
            using SqliteDataReader leitor = cmd.ExecuteReader();
            var resultado = new List<Medicao>();
            while (leitor.Read())
            {
                resultado.Add(new Medicao(
                    leitor.GetString(0),
                    leitor.IsDBNull(1) ? null : leitor.GetDouble(1),
                    leitor.GetString(2),
                    leitor.GetInt32(3) == 1,
                    leitor.GetString(4),
                    leitor.GetString(5),
                    DateTimeOffset.Parse(leitor.GetString(6), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind)));
            }
            return resultado;
        }
    }

    public sealed record Resumo(
        long Total, long Disponiveis, double? Minimo, double? Media, double? Maximo);

    public Resumo Resumir(
        long computadorId, string? sensor = null, DateTimeOffset? desdeUtc = null)
    {
        lock (_gate)
        {
            GarantirAberto();
            using SqliteCommand cmd = _conexao.CreateCommand();
            cmd.CommandText = """
                SELECT COUNT(*), COALESCE(SUM(disponivel), 0),
                       MIN(valor), AVG(valor), MAX(valor)
                FROM medicoes
                WHERE computador_id = $pc
                  AND ($sensor IS NULL OR sensor = $sensor)
                  AND ($desde IS NULL OR medido_em >= $desde);
                """;
            cmd.Parameters.AddWithValue("$pc", computadorId);
            cmd.Parameters.AddWithValue("$sensor", (object?)sensor ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$desde",
                desdeUtc is DateTimeOffset desde
                    ? desde.ToUniversalTime().ToString("o")
                    : DBNull.Value);
            using SqliteDataReader leitor = cmd.ExecuteReader();
            leitor.Read();
            return new Resumo(
                leitor.GetInt64(0), leitor.GetInt64(1),
                leitor.IsDBNull(2) ? null : leitor.GetDouble(2),
                leitor.IsDBNull(3) ? null : leitor.GetDouble(3),
                leitor.IsDBNull(4) ? null : leitor.GetDouble(4));
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
                return;
            _disposed = true;
            _conexao.Dispose();
        }
    }
}
