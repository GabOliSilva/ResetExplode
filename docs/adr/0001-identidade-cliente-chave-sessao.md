# ADR 0001 — Identidade do cliente e chave de sessão App/Helper

- Estado: aceito sob o Prompt Master de 13/12/2026.
- Escopo: fronteira App `asInvoker` ↔ Helper elevado.
- Invariantes: I-1, I-2, I-7, I-9, I-10.

## Contexto e evidência

O desenho atual provou cross-elevation real: pipe com DACL mínima do SID do
usuário, rótulo Medium explícito, rejeição de cliente remoto, framing com
comprimento e HMAC-SHA256. Porém:

1. A chave de sessão viaja no `argv` do Helper. Linha de comando não é cofre;
   outro processo do mesmo usuário pode observá-la conforme permissões do
   Windows, e ela pode vazar para logs/diagnóstico.
2. `ServeOnceAsync` resolve PID/caminho/SHA-256 do cliente, mas a sessão longa
   `ServeSessionAsync` não resolve nem confere identidade.
3. HMAC atual autentica conhecimento da chave, não o processo. Não há número
   de sequência; frame capturado pode ser repetido na mesma sessão.
4. HMAC inválido na sessão longa responde erro e mantém a sessão aberta.
5. DACL por SID autentica usuário/sessão, não aplicativo. Malware executando
   como o mesmo usuário está dentro desse perímetro.

## Modelo de ameaças

Atores considerados:

- processo sem elevação de outro usuário/sessão: bloqueado por DACL, rótulo
  Medium e rejeição remota;
- processo do mesmo usuário sem a chave: não deve conseguir operar o Helper;
- processo do mesmo usuário que observa `argv`, enumera pipes ou tenta corrida
  de conexão: não deve obter a chave nem ser aceito como App;
- processo que substitui `ResetExplode.exe` ou `ResetExplode.Helper.exe` em
  diretório gravável pelo usuário: risco residual sem âncora de publisher;
- cliente legítimo comprometido: fora do alcance desta fronteira; allowlist,
  reversibilidade e confirmação continuam obrigatórias.

Não é objetivo defender contra administrador local, kernel comprometido ou
usuário que aprova UAC para binário substituído.

## Decisão

### 1. Chave fora do argv: bootstrap reverso

O App passa a ser o servidor do pipe de bootstrap/sessão e o Helper elevado o
cliente:

1. App gera nome de pipe aleatório de uso único e cria o pipe com DACL mínima
   do SID do usuário, rótulo Medium e rejeição de clientes remotos.
2. App inicia o Helper com `runas`, passando somente modo e nome do pipe.
   Nenhuma chave, token ou segredo vai no `argv`.
3. Helper conecta. O App obtém o PID pelo kernel
   (`GetNamedPipeClientProcessId`), resolve caminho e SHA-256 do processo e
   confere contra o Helper esperado: caminho canônico irmão do App
   (`ResetExplode.Helper.exe` no mesmo diretório), sem reparse point, e hash
   igual ao arquivo esperado em disco.
4. Só após essa conferência o App envia a chave de sessão aleatória de 32
   bytes pelo pipe. Conexão que falhar na identidade é encerrada sem receber
   chave; no máximo causa negação de serviço daquela tentativa.
5. A partir daí, pedidos e respostas usam frames autenticados.

Enquanto o bootstrap reverso não estiver implementado e provado no PC,
nenhuma operação administrativa nova entra no Helper. `ReadCpuSensors`
somente leitura pode permanecer no desenho atual como risco conhecido e
declarado.

### 2. Identidade esperada

- Caminho esperado é derivado do diretório do próprio executável, nunca de
  texto enviado pelo cliente.
- Comparação de caminho é canônica e case-insensitive no Windows; reparse
  points no caminho do executável esperado causam rejeição até haver política
  própria.
- SHA-256 do processo conectado deve igualar o SHA-256 do arquivo esperado.
- Isso prova “é o arquivo atualmente instalado ao lado”, não prova publisher.
  Portanto, operações administrativas exigem adicionalmente uma destas âncoras:
  diretório de instalação não gravável por usuário comum, Authenticode válido
  do publisher esperado, ou verificação equivalente aprovada em ADR próprio.
  Sem âncora, Helper fica limitado a operações somente leitura.
- Falha ao resolver PID, caminho, hash ou horário de criação do processo é
  rejeição fail-closed, com erro explícito e sem vazar segredo em log.

### 3. Frames v2, sequência e anti-replay

- Chaves direcionais derivadas da chave de sessão com HKDF-SHA256 e rótulos
  distintos para App→Helper e Helper→App.
- Cada frame carrega versão, direção, sequência `uint64` monotônica iniciando
  em 1 e payload tipado da allowlist.
- HMAC-SHA256 cobre cabeçalho e payload; comparação em tempo fixo.
- Sequência repetida, regressiva, fora de ordem, direção errada, HMAC inválido
  ou payload fora da allowlist encerram a sessão imediatamente.
- Timeout de ociosidade, teto absoluto, desconexão e confirmação de
  encerramento do Helper permanecem obrigatórios.

### 4. Logs

Logs podem registrar PID, resultado da conferência e tipo de erro. Nunca
registram chave, HMAC, nome completo do pipe de sessão em artefato público,
serial, caminho pessoal desnecessário ou payload administrativo sensível.

## Alternativas rejeitadas

- **Manter chave no argv:** simples, mas expõe o segredo que autentica a sessão.
- **DPAPI/Credential Manager do usuário:** protege contra outro usuário, não
  contra processo do mesmo usuário, que é o ator relevante.
- **Arquivo temporário com chave:** troca exposição de argv por corrida,
  resíduo em disco e ACL frágil.
- **Confiar só em DACL/HMAC:** autentica usuário e conhecimento da chave, não
  processo.
- **Hash fixo embutido do App no Helper:** quebra a cada build e cria falsa
  âncora se o par de binários for substituído junto.
- **Serviço permanente:** aumenta superfície e viola menor privilégio sob
  demanda sem necessidade comprovada.

## Consequências e plano B2

1. B2a: sessão atual passa a resolver/conferir identidade do cliente contra o
   App irmão, encerrar em HMAC inválido e adotar sequência anti-replay.
2. B2b: bootstrap reverso remove a chave do argv e prova cross-elevation no PC
   com cenários de cliente impostor, corrida de conexão, replay, HMAC errado,
   fora da allowlist e segundo cliente.
3. Somente depois de B2b e da âncora de instalação/publisher, B5/B6 podem ligar
   operações administrativas ao Helper.

## Testes de aceitação

- Cliente com caminho/hash divergente é rejeitado antes de receber chave.
- Replay e sequência fora de ordem encerram a sessão.
- HMAC inválido encerra a sessão.
- Segundo cliente não entra na sessão estabelecida.
- Chave não aparece em argv, log, exceção ou artefato de CI.
- Cross-elevation real: App sem elevação, Helper elevado, um UAC, sensores
  atualizando; recusa de UAC degrada honestamente.
- Nenhuma regressão de I-1/I-3 nas guardas automatizadas.
