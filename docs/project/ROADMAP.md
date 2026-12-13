# Roadmap — RESET EXPLODE 2.0

Data-base: 13/12/2026. Estados: concluído/verificado, em andamento, pendente,
bloqueado por autorização ou por evidência. Uma etapa só conta no ciclo de
quatro quando concluída e verificada.

## Base já entregue e verificada

- [x] Fail-closed inicial, persistência atômica, RestoreAll honesto e testes.
- [x] NVML somente leitura; controles de escrita de OC desabilitados.
- [x] Migração para .NET 10 LTS.
- [x] Helper elevado sob demanda com allowlist tipada.
- [x] Pipe S4.6: DACL mínima por SID, rótulo Medium, rejeição remota, framing,
  HMAC, PID/identidade do cliente e prova cross-elevation no PC.
- [x] App `asInvoker`; sensores reais de CPU pelo Helper no dashboard.
- [x] Sessão longa do Helper para monitoramento contínuo (CI verde; confirmação
  final de atualização contínua no PC ainda pendente).
- [x] Core com medição honesta, schema/histórico SQLite e CSV inicial.
- [x] Sistema de design inicial documentado.
- [x] Guardas automatizadas I-1/I-3.

Nada acima está mergeado em `main`, publicado ou pago.

## Fase A — Consolidação

- [x] A0. Corrigir pontas de honestidade/concorrência do monitoramento:
  expiração de valor antigo, limpar valor quando sensor ficar indisponível,
  impedir loops concorrentes no duplo clique, tratar falha de leitura sem matar
  a sessão silenciosamente e confirmar encerramento do Helper no descarte.
- [ ] A1. Modularizar `MainWindow.xaml` (~240 KB) em UserControls por página,
  preservando bindings, eventos, recursos e navegação.
- [ ] A2. Aplicar `docs/DESIGN.md` tela por tela. Mudanças visíveis além do já
  aprovado serão agrupadas para autorização de Gabriel.
- [x] A3. Alimentar SQLite a partir do monitoramento, sem bloquear a UI,
  com timestamp correto, indisponível como NULL e privacidade preservada.
- [x] A4. (CI verde; validação visual no PC pendente) Histórico na interface com filtros/visualização e exportação CSV.
  CSV deve ter escape, precisão completa e identificação do computador sem
  expor serial.

## Fase B — Fronteira completa de segurança

- [x] B1. ADR 0001 escrito e aceito sob o Prompt Master. ADR de identidade do cliente e chave de sessão: caminho/hash esperado,
  distribuição da chave fora do argv, replay/falsificação e modelo de ameaças.
- [ ] B2. Conferir identidade esperada fail-closed na sessão; sequência/
  anti-replay; HMAC inválido encerra a sessão.
- [ ] B3. WinVerifyTrust com revogação e falha explícita em resultado
  inconclusivo, sem aceitar silenciosamente.
- [ ] B4. Pipeline I-7 completo de downloads executáveis/drivers.
- [ ] B5. Tweaks no Helper por allowlist tipada, jornal independente e rollback.
- [ ] B6. Drivers no Helper integrados ao I-7, com estado consistente em falha.

## Fase C — Contenção de carga

- [ ] C1. Concluir e validar Lifecycle R5, incluindo `WAIT_FAILED`.
- [ ] C2. Watchdog externo validado em falha, timeout e perda de comunicação.
- [ ] C3. Executar e documentar os 48 cenários da matriz V2.
- [ ] C4. S4.6 ponta a ponta: bootstrap, elevação, pipe, identidade, chave,
  autenticação, allowlist, lifecycle e encerramento.
- [ ] C5. Benchmark/estresse real somente após contenção comprovada e com
  autorização expressa para o PC de Gabriel. Sem escrita de clock/tensão/potência.

## Fase D — Produto

- [ ] D1. Comparação entre computadores somente entre medições compatíveis.
- [ ] D2. Relatórios detalhados e gráficos sem preencher lacunas com ficção.
- [ ] D3. Diagnóstico Windows ampliado, prioritariamente somente leitura.
- [ ] D4. RESET Intelligence somente sobre dados reais e verificáveis,
  declarando insuficiência quando houver.
- [ ] D5. Integração, navegação, consistência e desempenho do produto.

## Fase E — Lançamento gratuito

- [ ] E1. Endurecer CI de release: Actions por SHA completo, permissões mínimas,
  sem publicação a cada push em `main`, sem `contents: write` desnecessário.
- [ ] E2. SHA256SUMS e investigação/implementação de atestação gratuita real.
- [ ] E3. Avaliar Microsoft Store sem criar conta, aceitar contrato ou submeter
  sem autorização e elegibilidade.
- [ ] E4. README, SECURITY.md, manual, limitações, verificação de integridade,
  notas de versão e atribuições/licenças.
- [ ] E5. Validação final completa e relatório, sem publicar.

## Pontas soltas permanentes até serem fechadas com evidência

Identidade sem hash esperado; chave no argv; `MainWindow.xaml` grande; R5 não
validada; watchdog/matriz V2/S4.6 completo pendentes; revogação WinVerifyTrust
desabilitada; catches vazios legados a auditar por área tocada; CI de release
insegura; I-7 incompleto; tweaks/drivers fora do Helper; histórico sem
alimentação/UI completas; comparação/gráficos/RESET Intelligence pendentes;
SPD/Super I/O somente leitura com ADR próprio; divergência de versão exibida
v0.16 versus csproj 0.17.0, cuja correção visível exige aprovação.
