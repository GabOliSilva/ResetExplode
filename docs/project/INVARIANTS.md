# Rastreabilidade das invariantes I-1 a I-10

Esta matriz registra onde cada invariante está implementada ou ainda pendente.
Presença nesta tabela não significa prova completa; o estado deve ser lido com
os testes e limitações indicados.

| Invariante | Implementação/evidência atual | Lacuna conhecida |
|---|---|---|
| I-1 menor privilégio | `app.manifest` do App `asInvoker`; Helper `requireAdministrator`; guarda automatizada; App abriu sem UAC no PC | Tweaks/drivers legados ainda fora do Helper |
| I-2 operações delimitadas | Allowlist tipada do Helper, parser fail-closed, HMAC, DACL mínima, rótulo Medium, rejeição remota | Identidade esperada e chave fora do argv pendentes (B1/B2) |
| I-3 sem escrita de hardware | Declarações/chamadores NVML de escrita removidos; OC somente leitura; guarda automatizada | Limpeza visual dos controles no XAML aguarda modularização |
| I-4 operações longas supervisionadas | Experimentos S4 e limites de sessão do Helper | Contenção de carga real não comprovada; C1–C5 pendentes |
| I-5 medição honesta | `Medicao`, SQLite NULL para indisponível, sensor ausente como indisponível, 0 W removido da exibição | Expiração/limpeza de valor antigo no monitoramento pendente (A0) |
| I-6 reversibilidade | RestoreAll honesto e persistência atômica inicial | Jornal independente/rollback completo de tweaks pendente (B5) |
| I-7 downloads seguros | DLL sem assinatura rejeitada; publishers verificados em fluxos existentes | Revogação WinVerifyTrust e pipeline completo pendentes (B3/B4) |
| I-8 proteções do Windows | Tweaks existentes não enfraquecem Defender/VBS/UAC/Update | Manter guarda em toda migração B5/B6 |
| I-9 falhas explícitas | Persistência atômica, backup preservado, erros de sessão/degradação honestos em fluxos novos | Catches vazios legados a auditar por área; falhas de leitura da sessão a endurecer |
| I-10 contenção real | Experimentos de Job Object/lifecycle/watchdog como evidência isolada | R5, watchdog externo e matriz V2 não validados; sem carga real |

Regra: nenhuma proteção pode ser removida para fazer teste passar. Mudança que
afete fronteira de confiança, contrato crítico ou invariante exige autorização
quando previsto no Prompt Master.
