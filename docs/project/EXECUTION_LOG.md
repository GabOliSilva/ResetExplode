# Registro de execução — RESET EXPLODE 2.0

## 12–13/12/2026 — base anterior ao Prompt Master

- Auditoria inicial e profissionalização em branches/PRs Draft empilhados no
  fork autorizado, sem merge em `main`, publicação ou custo.
- Entregas verificadas por CI Windows e, nos gates aplicáveis, no PC de Gabriel:
  fail-closed/persistência, NVML somente leitura, .NET 10, Helper tipado,
  pipe S4.6 cross-elevation, App `asInvoker`, sensores reais no dashboard,
  monitoramento contínuo, design inicial, Core/SQLite/CSV e guardas I-1/I-3.
- Limitações declaradas permanecem no roadmap: identidade sem hash esperado,
  chave no argv, XAML grande, contenção de carga não comprovada, revogação
  WinVerifyTrust, catches legados, CI de release, I-7 e migrações ao Helper.

## 13/12/2026 — Prompt Master e pré-execução

- Prompt Master recebido e adotado como governança do projeto.
- Conferidos estado Git local, remotes, branches, PRs Draft #1–#14, última CI,
  `LICENSE` MIT, projetos .NET, dependências, workflows e identidade Git local.
- Divergência encontrada e corrigida localmente: o remote de escrita apontava
  para o repositório original. Passou a apontar exclusivamente para
  `GabOliSilva/ResetExplode`; o original ficou como upstream somente leitura,
  com push desabilitado. Nenhum push ao original foi feito.
- Identidade Git local configurada sem dado pessoal: `Muse <muse@local>`.
- Criados/atualizados `AGENTS.md`, roadmap, estado, registro e rastreabilidade
  das invariantes. Contador do novo ciclo iniciado em 0/4.
- Workflow legado de release identificado como risco de merge em `main`; segue
  proibido mergear/publicar sem autorização e endurecimento prévio.

## 13/12/2026 — A0 monitoramento honesto

- Divergência encontrada: a pilha remota tinha sessão do Helper e testes, mas
  não o cliente de sessão/polling contínuo no App. A0 integrou esse caminho.
- Leitura do Helper expira em 6 segundos por relógio monotônico; indisponível
  limpa valor; unidade distingue temperatura e potência `Package`; valores
  não finitos/não positivos viram indisponíveis.
- Duplo clique/loops concorrentes bloqueados; requests serializados; sessão
  envenenada após falha parcial; descarte aguarda e observa confirmação.
- Helper reutiliza cache LibreHardwareMonitor, devolve `erro:sensores:<tipo>`
  sem matar a sessão silenciosamente e encerra sessão se leitura travar >10s.
- Revisão independente encontrou bloqueantes antes do push; foram corrigidos.
- PR Draft #16, commit `3058916`, CI Windows run `49064793245`: sucesso.
- Validação no PC confirmada por Gabriel: temperatura/potência do processador atualizam continuamente. A janela de console do Helper ficou visível em segundo plano; correção oculta a janela na inicialização. Sem merge, release ou publicação.

## 13/12/2026 — A3/A4/B1

- A0 validada no PC por Gabriel; janela de console do Helper ocultada.
- A3: PR Draft #17, commit `a1e3594`, CI run `49065624751` verde. Histórico
  SQLite local alimentado a cada 10s, fora da UI, indisponível como NULL,
  apelido genérico sem serial.
- A4: janela de histórico com filtros por sensor/período, resumo agregado do
  filtro inteiro, grade das 1.000 mais recentes e CSV escapado/preciso sem
  truncamento silencioso. CI run `49066213216` verde, commit `705ee6a`.
- B1: ADR 0001 decide bootstrap reverso para tirar a chave do argv, identidade
  por PID/caminho/hash do executável irmão, frames com sequência anti-replay e
  gate de âncora de instalação/publisher antes de operação administrativa.
