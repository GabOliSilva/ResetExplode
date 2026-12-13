using Microsoft.Data.Sqlite;

namespace ResetExplode.Core;

/// <summary>
/// Histórico de medições em SQLite (data/schema.sql). Grava e lê medições
/// honestas: indisponível entra como NULL, nunca como zero.
/// </summary>
public sealed class Historico : IDisposable
{
    private readonly SqliteConnection _conexao;

    public Historico(string caminhoBanco)
    {
        _conexao = new SqliteConnection($"Data Source={caminhoBanco}");
        _conexao.Open();
        using SqliteCommand cmd = _conexao.CreateCommand();
        cmd.CommandText = Schema;
        cmd.ExecuteNonQuery();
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
        """;

    public long RegistrarComputador(string apelido)
    {
        using SqliteCommand cmd = _conexao.CreateCommand();
        cmd.CommandText = "INSERT INTO computadores (apelido) VALUES ($apelido); SELECT last_insert_rowid();";
        cmd.Parameters.AddWithValue("$apelido", apelido);
        return (long)(cmd.ExecuteScalar()
            ?? throw new InvalidOperationException("Falha ao registrar computador."));
    }

    public void Registrar(long computadorId, Medicao medicao)
    {
        if (!medicao.Valida())
            throw new ArgumentException("Medição inválida não entra no histórico.", nameof(medicao));
        using SqliteCommand cmd = _conexao.CreateCommand();
        cmd.CommandText = """
            INSERT INTO medicoes
                (computador_id, sensor, valor, unidade, disponivel, qualidade, origem, medido_em)
            VALUES ($pc, $sensor, $valor, $unidade, $disp, $qual, $origem, $quando);
            """;
        cmd.Parameters.AddWithValue("$pc", computadorId);
        cmd.Parameters.AddWithValue("$sensor", medicao.Sensor);
        cmd.Parameters.AddWithValue("$valor", (object?)medicao.Valor ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$unidade", medicao.Unidade);
        cmd.Parameters.AddWithValue("$disp", medicao.Disponivel ? 1 : 0);
        cmd.Parameters.AddWithValue("$qual", medicao.Qualidade);
        cmd.Parameters.AddWithValue("$origem", medicao.Origem);
        cmd.Parameters.AddWithValue("$quando", medicao.MedidoEm.ToString("o"));
        cmd.ExecuteNonQuery();
    }

    public List<Medicao> Ultimas(long computadorId, string sensor, int limite = 100)
    {
        using SqliteCommand cmd = _conexao.CreateCommand();
        cmd.CommandText = """
            SELECT sensor, valor, unidade, disponivel, qualidade, origem, medido_em
            FROM medicoes WHERE computador_id = $pc AND sensor = $sensor
            ORDER BY medido_em DESC LIMIT $limite;
            """;
        cmd.Parameters.AddWithValue("$pc", computadorId);
        cmd.Parameters.AddWithValue("$sensor", sensor);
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
                DateTimeOffset.Parse(leitor.GetString(6))));
        }
        return resultado;
    }

    public void Dispose() => _conexao.Dispose();
}
