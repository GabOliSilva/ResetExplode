# ADR — Linguagens do RESET EXPLODE 2.0

Decisão do Gabriel (12/12/2026): arquitetura confiável, não coleção de
tecnologias populares. Nada pago no projeto.

| Prioridade | Linguagem | Papel no projeto |
|---|---|---|
| 1 | C# (.NET 10) | Programa principal, Helper, testes |
| 2 | XAML/WPF | Interface |
| 3 | Python | Ferramentas auxiliares (tools/python) |
| 4 | PowerShell | Administração/automação Windows (tools) |
| 5 | SQL (SQLite) | Dados e histórico de medições (data/schema.sql) |
| 6 | Rust | Só com ADR próprio, para componente nativo que justifique |

Regras:
- Produto é C#; Python/PowerShell nunca viram dependência de runtime do App.
- SQL entra pelo histórico, com medições carregando valor, disponibilidade,
  qualidade, origem e timestamp (I-5) — ausência nunca vira zero.
- Rust não entra por ranking: entra se um componente nativo provar
  necessidade que C# + P/Invoke não atendem com segurança.
