# Estado do projeto — RESET EXPLODE 2.0

Atualizado em 13/12/2026 a partir do Prompt Master e da conferência do estado
real local/remoto.

## Governança

- Proprietário/autoridade final: Gabriel.
- Programador Executivo: Muse.
- Escrita autorizada somente em `GabOliSilva/ResetExplode`.
- `GustavoReset/ResetExplode` é referência somente leitura.
- Licença MIT e copyright original preservados.
- Nada pago; sem merge em `main`, release ou publicação sem autorização.
- Relatório obrigatório a cada quatro etapas concluídas e verificadas, seguido
  de continuação automática dentro do escopo aprovado.

## Checkpoint conferido

- PRs Draft abertos e empilhados no fork: #1 a #14.
- Branches posteriores de validação/monitoramento/design/CSV existem no fork;
  última CI conferida: run `49062957344`, branch `muse/relatorio-csv`,
  commit remoto `069c611`, concluída com sucesso.
- Nada mergeado em `main`, publicado ou pago.
- App `asInvoker`, Helper elevado sob demanda e sensores reais já provados no PC.
- Monitoramento contínuo, design e CSV têm CI verde; confirmação final do
  monitoramento contínuo no PC e aplicação visual tela por tela ainda pendentes.
- Workflow legado `publicar.yml` continua perigoso se houver merge em `main`:
  publica release, usa tags mutáveis de Actions e `contents: write`. Não mergear.
- Identidade Git local de trabalho sem e-mail pessoal: `Muse <muse@local>`.
- Remote local de escrita corrigido para o fork; upstream original com push
  desabilitado.

## Ciclo atual

- Contador: **4/4 etapas verificadas por CI; relatório do ciclo devido**.
- Governança publicada no PR Draft #15 com CI verde.
- A0 publicada no PR Draft #16, commit `3058916`, CI run `49064793245` verde.
  Validação no PC confirmada por Gabriel em 13/12/2026: temperatura e potência do processador atualizam continuamente. Janela de console do Helper observada e ocultada na correção seguinte.
- Ciclo atual:
  1. A0 — concluída e validada no PC; janela do Helper ocultada.
  2. A3 — PR Draft #17, CI verde; histórico SQLite alimentado pelo monitoramento.
  3. A4 — PR Draft #18, CI verde; histórico na interface com filtros/resumo/CSV.
  4. B1 — ADR 0001 de identidade/chave concluído.
- A1/A2 seguem no roadmap; a modularização do XAML é estrutural e a reforma
  visual além do aprovado será agrupada para autorização.

## Bloqueios e decisões futuras

- Carga real no PC: somente após contenção comprovada e autorização expressa.
- Merge/release/publicação/Store: somente com autorização expressa.
- Correção da versão exibida: mudança visível, agrupar para aprovação.
- Operação administrativa nova no Helper: exige B1/B2 antes de confiar na sessão.
