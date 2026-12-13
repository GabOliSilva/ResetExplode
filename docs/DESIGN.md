# Design RESET EXPLODE 2.0

Principio: cada informacao no seu lugar, bonita, pratica e excelente.
Beleza a servico da leitura, nunca decoracao que esconde estado.

## Hierarquia da Visao geral
1. Saude agora: temperatura/carga/consumo CPU+GPU em destaque, grafico vivo.
2. Desempenho: nota do benchmark e acoes (rodar) no mesmo cartao.
3. Componentes: tabela viva (temperatura, carga, clock, consumo) por peca.
4. Memoria, disco, eventos e saude do PC como cartoes secundarios.

## Regras
- Monocromatico como base; cor so para estado (Ok/Warn/Danger) e acento.
- Numero grande em mono, unidade discreta, rotulo pequeno acima.
- Indisponivel e traco honesto, nunca zero (I-5).
- Aviso acionavel fica junto do problema, com botao que resolve.
- Espacamento consistente: cartao 18 de raio, 20 de padding, grade de 14.
- Nada de informacao duplicada em dois lugares com valores diferentes:
  uma fonte efetiva por metrica (monitor local ou Helper).
