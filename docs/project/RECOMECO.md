# Recomeço — fundação profissional

Base limpa: main do fork, sem reaproveitar branches ou decisões anteriores.
Regras do proprietário: executar autonomamente, parar só quando pertinente e
não utilizar nem envolver nada pago no projeto.

Ordem: reconhecimento, fundação/testes/CI, contenção de riscos, fronteira de
privilégio, modularização gradual, histórico/recomendações/relatórios e expansão.

Checkpoint: Fundação 01-06 integrada (PR #24), Privilégio 01 asInvoker (PR #25), Histórico 01-02 e Privilégio 02 (HAGS/HKLM eleva sob demanda). Privilégio 03 / Modularização 01: fronteira de privilégio extraída para `Privilege.cs`, com ações administrativas tipadas em lista fechada, relançamento elevado carregando só o contexto da ação (sem executar nada automaticamente) e testes da decisão/parse. Modularização 02: cálculo puro de FPS/frametime/1% low extraído do FrameMonitor (coleta ETW) para `FrameStatistics.cs`, com testes de ritmo estável, janela de 1 s, percentil 99, limite de recentes e divisão por zero; comportamento preservado.
Modularização 03: regras puras do gargalo (classificação, textos, equilíbrio e sessão) extraídas da coleta
de sensores para `BottleneckRules.cs`, com limiares nomeados e testes de cada limiar/prioridade; o
`BottleneckAnalyzer` ficou só com a coleta e delega. Modularização 04: testes do parser VDF da Steam
(`libraryfolders.vdf` realista, escapes, ida e volta, edição e entradas malformadas). Modularização 05:
integridade dos catálogos (overlay e banco de GPUs) e `GpuSpecDb.Find` tolerante a nome ausente.
Modularização 06: testes de formatação/ordem/categorias do `SensorRow`. Distribuição 01: publicação
continua manual (`workflow_dispatch`), agora com trava de testes antes de empacotar e `SHA256SUMS.txt`
com hash dos exes e dos zips. Documentação de privilégio alinhada ao asInvoker (SECURITY.md e LEIA-ME.txt).
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas frentes: seguir a
modularização gradual nos módulos restantes com lógica pura, histórico/recomendações e produto.
