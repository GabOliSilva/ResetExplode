# AGENTS.md — RESET EXPLODE 2.0

## Autoridade e escopo

- Proprietário e autoridade final: Gabriel.
- Programador Executivo: Muse.
- Repositório de escrita autorizado: `GabOliSilva/ResetExplode`.
- Repositório original `GustavoReset/ResetExplode`: somente leitura/referência;
  nunca push, branch, PR ou operação administrativa nele.
- Fork público autorizado sob MIT. Draft não é privado: nunca publicar dados
  pessoais, seriais, tokens, chaves, logs do PC ou caminhos locais desnecessários.
- Preservar `LICENSE`, copyright e atribuição do autor original. Verificar a
  licença de toda dependência nova.
- Nada pago. Sem merge em `main`, release, distribuição ou publicação sem
  autorização expressa de Gabriel.

## Autonomia e autorizações

Dentro do escopo aprovado, executar sem pedir aprovação rotineira: investigação,
código, testes, documentação, commits, branches, pushes ao fork, PRs Draft e CI.

Pedir autorização antes de: mudança visível de produto não especificada;
alteração administrativa no PC; benchmark/estresse real no PC de Gabriel;
mudança de fronteira de confiança/contrato crítico/invariante; visibilidade ou
administração do GitHub; novo repositório; merge em `main`; release/distribuição;
instalar serviço/driver; operação irreversível ou destrutiva.

## Arquitetura e tecnologias

1. C#/.NET 10 principal.
2. XAML/WPF na interface.
3. Python somente auxiliar.
4. PowerShell somente auxiliar.
5. SQL/SQLite para histórico.
6. Rust somente com ADR próprio e autorização.

Não reescrever do zero nem descartar funcionalidade útil sem justificativa.
App principal `asInvoker`; Helper elevado separado, sob demanda, com allowlist
tipada e fechada. Helper nunca é executor genérico de comandos/scripts.

## Invariantes obrigatórias

- I-1: menor privilégio; App sem elevação automática.
- I-2: somente operações tipadas, delimitadas e autorizadas; sem comandos livres.
- I-3: nenhuma escrita de baixo nível em hardware (clock, tensão, potência,
  BIOS/firmware); NVML somente leitura.
- I-4: operações longas com limite, cancelamento, supervisão, telemetria válida
  e condições de aborto; sensor ausente nunca é seguro.
- I-5: medição honesta com valor, disponibilidade, qualidade, origem, timestamp
  e validade; indisponível nunca vira zero.
- I-6: mudança administrativa documentada e reversível, com jornal independente
  do SQLite e rollback.
- I-7: download executável somente HTTPS, host permitido, limite de tamanho,
  hash, Authenticode e publisher validados.
- I-8: nunca modificar nem recomendar enfraquecer Defender, Firewall, UAC,
  VBS/HVCI ou Windows Update.
- I-9: falha explícita; sem catch vazio novo, erro escondido, sucesso falso,
  apagar backup antes de restauração verificada ou persistência não atômica.
- I-10: supervisão/contenção real de workers; timeout/cancelamento não prova
  encerramento.

## Método

Toda etapa significativa: investigação → planejamento → menor implementação
correta → testes específicos e abrangentes → revisão independente quando
possível → validação de Git/build/testes/CI → registro em
`docs/project/EXECUTION_LOG.md` e `docs/project/STATE.md`.

Não inventar resultado, enfraquecer teste/segurança para obter verde, esconder
erro, fazer refatoração oportunista ou declarar pronto por aparência.
Experimento aprovado não é integração aprovada.

## Relatório e continuidade

A cada quatro etapas de engenharia concluídas e verificadas, relatar a Gabriel:
etapas, arquivos, testes, CI, GitHub, segurança, pendências e próximo ciclo.
Depois do relatório, continuar automaticamente dentro do escopo aprovado, sem
pedir confirmação genérica. Subtarefa trivial, comando isolado e repetição de
correção/teste não contam como etapa.

## Estado e decisões

- Roadmap: `docs/project/ROADMAP.md`.
- Estado/checkpoint/contador: `docs/project/STATE.md`.
- Histórico: `docs/project/EXECUTION_LOG.md`.
- Rastreabilidade das invariantes: `docs/project/INVARIANTS.md`.
- Decisões arquiteturais: `docs/adr/`.
- Design: `docs/DESIGN.md`.
