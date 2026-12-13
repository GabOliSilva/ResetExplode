-- Historico de medicoes (SQLite). I-5: ausencia nunca vira zero;
-- valor NULL + disponivel=0 registra indisponibilidade honesta.
PRAGMA journal_mode = WAL;
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS computadores (
    id INTEGER PRIMARY KEY,
    apelido TEXT NOT NULL,
    criado_em TEXT NOT NULL DEFAULT (datetime('now'))
);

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
    CHECK ((disponivel = 1 AND valor IS NOT NULL) OR (disponivel = 0 AND valor IS NULL))
);

CREATE INDEX IF NOT EXISTS idx_medicoes_sensor_tempo
    ON medicoes (computador_id, sensor, medido_em);
