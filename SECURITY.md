# Política de segurança

Obrigado por ajudar a manter o RESET EXPLODE seguro. O programa abre sem elevação (asInvoker) e só pede
administrador sob demanda, nas ações que mexem em drivers, serviços e configurações do Windows — por isso
levamos relatos de segurança a sério.

## Como reportar uma vulnerabilidade

Este repositório é um **fork de modernização** do RESET EXPLODE original de Gustavo.
Relatos sobre **este fork** devem ir pelo canal privado deste repositório; o e-mail
abaixo é do autor do projeto original.

**Não abra uma issue pública com os detalhes.** Use um destes canais privados:

1. **Relato privado do GitHub (preferido, para este fork):** na aba **Security** deste
   repositório, clique em **Report a vulnerability**. Se esse botão não estiver
   disponível, abra uma issue **sem nenhum detalhe da vulnerabilidade** pedindo
   um canal privado — os detalhes só vão pelo canal privado.
2. **E-mail do projeto original (só para o projeto original, não para este fork):**
   gustavo@resethub.com.br, com o assunto `[SEGURANÇA] RESET EXPLODE`.

Inclua, se possível: versão do programa, passos para reproduzir, o impacto que você enxergou e, se tiver, uma sugestão de correção.

## O que esperar

- Procuramos confirmar o recebimento em até **7 dias**.
- Procuramos avaliar e responder com um plano em até **30 dias**.
  É um projeto mantido por uma pessoa, sem equipe de suporte: os prazos
  são meta de boa-fé, não compromisso contratual.
- Quando a correção sair, publicamos uma nova versão e damos o crédito a você (se quiser).

## Versões que recebem correções

Apenas a **versão mais recente** publicada na página de Releases deste
repositório; antes dela, a correção entra direto no código-fonte
(branch `main`). Releases fixas de tag são
retratos históricos e não recebem correção retroativa: a correção sai
numa nova versão mais recente.

## Sobre alertas de antivírus

O executável ainda **não é assinado digitalmente** e usa funções administrativas do Windows (sensores, drivers, ajustes de
sistema), o que pode gerar falsos positivos em alguns antivírus. Para conferir o arquivo que você baixou, compare o hash
SHA-256 do arquivo baixado (`Get-FileHash .\ResetExplode.exe` ou `Get-FileHash .\ResetExplode.zip`) com o
`SHA256SUMS.txt` anexado à release, que traz o hash dos exes, dos zips e do `sbom.spdx.json`. A release também traz `sbom.spdx.json` e atestação de proveniência do GitHub Actions, verificável com `gh attestation verify <arquivo> --repo GabOliSilva/ResetExplode`. O código-fonte completo está neste repositório.

## Privacidade

Sem telemetria nem conta: os contatos de rede e os dados locais estão inventariados em [PRIVACY.md](PRIVACY.md).

## Atualização automática

O programa pode conferir a release oficial deste fork no GitHub (no
máximo uma vez por dia ao abrir, desligável) e, só com confirmação do
usuário, baixar o executável novo conferindo o SHA-256 contra o
`SHA256SUMS.txt` da release antes de substituir o atual, com volta
automática à versão anterior se a nova não abrir. Ele nunca baixa da
branch `main`, nunca atualiza elevado e nunca pede administrador só
para atualizar.

Limite honesto: o binário não tem assinatura digital paga (custo zero do
projeto), então o SHA-256 prova integridade contra o que a release
declara, e a origem é a conta oficial do fork no GitHub via HTTPS — não
é uma assinatura criptográfica do mantenedor. Quem desconfiar pode
desligar a verificação automática e conferir o download manualmente
contra o `SHA256SUMS.txt` e a atestação de proveniência.
