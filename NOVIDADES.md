## Novidades da v0.17

**Versão completa desta publicação: 0.17.202** (a lateral do programa e o
`--versao` mostram a versão completa; v0.17 é a linha).

**Assistente de upgrade finalmente enxerga a sua memória RAM**
- Corrigido um defeito silencioso: na análise de gargalo, o programa
  nunca usava as informações da memória RAM, então dois conselhos do
  Assistente de upgrade nunca apareciam — o do segundo pente quando a
  memória trabalha em canal único e o de ativar o XMP/EXPO quando a
  memória está abaixo do perfil dela. Agora, ao iniciar a análise, o
  programa coleta essas informações em segundo plano e usa no fim.
- Honestidade mantida: se a coleta não terminar a tempo ou falhar, o
  assistente continua sem afirmar nada sobre a RAM (sem leitura, sem
  conselho) — nunca chuta.
- Por dentro: a base de movimento da interface ganhou a escala
  oficial de tempos (80 a 180 ms) com respeito ao movimento reduzido
  do Windows, guardada por testes; nenhuma animação nova aparece
  ainda — é a fundação para as próximas frentes de polimento.

**Remodelação Linear x Raycast: a cadeia de telas fechou, com as correções da revisão**
- Todas as telas estão agora no novo visual de vidro: Visão geral,
  Otimização, Gargalo, Sensores, Componentes, Sistema e as demais
  páginas (Ajustes, Relatório, Drivers, Inicialização, Apps,
  Benchmark, Teste de estresse, Overclock, Overlay e outras).
- As cores foram trocadas pelas cores certas do desenho novo
  (antes era a pele antiga com vidro por cima): fundo, cartões e
  textos seguem a tabela oficial, e o vidro ficou branco
  transparente de verdade, também no modo claro e no alto contraste.
- Letra pequena acabou: nenhum texto do programa fica abaixo de
  12px, o texto comum da janela subiu para 14px, e um teste
  automático confere isso em todas as telas e até no texto que o
  programa cria na hora — se voltar letra miúda, o teste barra.
- Foco de teclado com anel: quem navega com Tab enxerga um anel
  azul de 2px em volta do botão ou campo selecionado, igual em
  todos os controles, também guardado por teste automático.
- Honestidade nas leituras: quando o programa não consegue ler
  alguma coisa, ele diz SEM LEITURA em vez de fingir problema ou
  dizer que está tudo bem; no modo simples (Low), coleta incompleta
  vira "Quase tudo bem — ainda não consegui verificar tudo.".

**Remodelação Linear x Raycast: primeiras peças do novo visual no lugar**
- A remodelação completa da interface, com o Linear e o Raycast como
  referências, começou a entrar: as guardas automáticas do design
  system v2 estão ativas, os vidros do novo visual entraram na
  paleta do gerenciador de temas (valendo também no modo claro e no
  alto contraste) e o overlay e o aviso já usam o vidro flutuante
  novo, com as fontes nos pisos de leitura.
- Tema e componentes, a casca e a paleta Ctrl+K seguem em ajuste:
  os testes de guarda que protegem o comportamento atual barraram
  a primeira tentativa dessas frentes, e cada uma está sendo
  corrigida para entrar de novo, uma por vez, com testes verdes.
  Nada é integrado por cima de teste vermelho.
- As telas principais (Visão geral, Otimização, Gargalo e as
  demais) entram nas próximas versões, uma por vez, e cada uma só
  é dada como pronta depois da conferência visual.

**Fundação do novo visual (design system v2): preparação, sem mudança na tela**
- Começou a remodelação completa da interface com o Linear e o
  Raycast como referências: o programa ganhou os alicerces do novo
  visual — superfícies de vidro em três degraus, cantos mais
  generosos, escala de respiro entre os elementos e animações
  curtas de 120 a 180 ms, tudo guardado como medidas oficiais
  com teste que impede desvio em silêncio.
- Nesta versão nada muda na tela ainda: é a fundação. As telas
  passam a usar o novo visual nas próximas versões, uma por vez,
  e cada uma só é dada como pronta depois da conferência visual.
- Os pisos de leitura continuam os mesmos: texto do corpo em
  14 e nada abaixo de 12.

**Perfil "Antes de jogar" na Otimização: um clique, com desfazer**
- A página Otimização ganhou o cartão PERFIL: ANTES DE JOGAR.
  Um clique liga os ajustes de jogo (plano de energia de alto
  desempenho, Modo de Jogo, Game DVR desligado, otimizações para
  jogos em janela e aceleração do mouse desligada), fecha os
  programas sugeridos e limpa a memória — o mesmo trabalho do
  botão RESET OTIMIZA, agora junto com os ajustes.
- O ajuste de agendamento da GPU (HAGS) ficou de fora do perfil:
  ele pede administrador e só vale depois de reiniciar o PC,
  então não ajuda na hora de jogar.
- Antes de aplicar, o programa guarda como cada ajuste estava.
  RESTAURAR PERFIL devolve tudo ao estado anterior ao perfil —
  sem desfazer ajuste que você já tinha ligado por conta própria
  e sem apagar os valores originais do botão RESTAURAR ORIGINAIS.
- Aviso honesto, também escrito na tela: programa fechado pelo
  perfil não reabre sozinho depois; é preciso abrir de novo.

**Quem está pesando agora e o peso da inicialização, na Otimização**
- O cartão de checagens rápidas da página Otimização agora também
  mostra, numa amostra deste momento, quais programas estão
  pesando na CPU e no disco — com o número que o Windows está
  medindo na hora (não é média desde que o programa abriu).
- Embaixo, um resumo da inicialização: quantos programas abrem
  junto com o Windows, quantos estão ativos (esses pesam na
  entrada), quantos estão desativados ou sem arquivo (não pesam)
  e os nomes dos ativos. Programa que o programa não conseguiu
  ler aparece como "sem leitura", sem chute.
- Tudo continua só leitura: desativar, remover ou restaurar
  programas da inicialização segue na página Inicialização, com
  a restauração guardada como sempre foi.

**Checagens rápidas na Otimização: só olhar e apontar**
- A página Otimização ganhou um cartão de checagens rápidas que
  só lê, sem mudar nada: monitor rodando abaixo da taxa máxima
  que ele aceita (erro clássico: monitor de 144 Hz preso em
  60 Hz), memória em canal único (um módulo só, ou módulos no
  mesmo canal), memória rodando abaixo do perfil dela (XMP/EXPO
  provavelmente desligado na BIOS) e disco do sistema quase
  cheio.
- Cada checagem mostra o número lido e o que fazer. Quando o
  programa não consegue ler um dado, ele diz "sem leitura" em
  vez de chutar. Nada é alterado sozinho: ativar XMP/EXPO, por
  exemplo, continua sendo decisão sua na BIOS.

**Assistente de upgrade: o que trocar primeiro, com a prova na tela**
- No fim da análise de gargalo (FPS e gargalo), o programa agora
  mostra um assistente de upgrade: ele usa o que a própria análise
  mediu (quanto tempo cada parte ficou no limite) e diz por onde
  começar a troca, com o motivo — e o que aquela troca NÃO resolve.
- Sem medição válida, ele não chuta: pede para jogar durante a
  análise primeiro. Se a máquina estiver equilibrada ou o FPS
  estiver travado, o conselho é não trocar nada ainda. Se o limite
  for temperatura, o passo é refrigeração e limpeza, não peça nova.
- Antes de qualquer compra, ele manda conferir soquete, placa-mãe
  e fonte — dados que ele não lê, então ele pergunta em vez de
  afirmar. Sem preço e sem link de compra: é orientação honesta,
  não vitrine.

**Limpeza de memória mais segura e com resultado honesto**
- A limpeza de memória do RESET OTIMIZA não mexe mais em todo
  mundo: programas protegidos (sistema, segurança e drivers), o
  programa que você está usando na hora e o próprio RESET ficam
  de fora. Só o segundo plano comum é enxugado.
- O resultado agora vem separado, sem prometer demais: de um
  lado, os programas fechados e a memória deles (que volta quando
  você reabrir); do outro, quanto a disponibilidade subiu na hora
  com a limpeza — efeito temporário, porque o Windows traz as
  páginas de volta quando o programa volta a usar a memória.
  Antes os dois efeitos se misturavam num número só.

**Placa de vídeo antiga agora tem o DirectX medido de verdade**
- Em computadores antigos, a ficha da placa de vídeo só media o
  DirectX pelo caminho mais novo; quem não tinha esse caminho
  dependia de uma lista curta de modelos conhecidos, e fora dela
  o DirectX aparecia como traço. Agora o programa também mede
  pelo caminho do DirectX 11, que alcança placas antigas (como as
  dos computadores da época do Core i5-2500): o nível mostrado é o
  medido na placa, não um chute por nome. A leitura em máquina
  antiga de verdade será conferida no rodízio final de testes.

**Ficha do notebook não inventa placa saudável sem leitura**
- Na ficha da máquina, o estado da placa de vídeo vinha de uma
  leitura que, quando falhava, era tratada como "sem erro": a
  resolução de uma placa que não foi lida direito podia ser
  mostrada como se fosse a tela do notebook. Agora, sem leitura
  confirmada do estado, a placa aparece pelo nome, mas a
  resolução dela não disputa a tela; e aparelho USB ou porta
  USB-C/Thunderbolt só é tratado como "já desconectado" quando
  esse estado foi lido de verdade.

**Tendência da saúde não confunde menos uso com melhora**
- A tendência da saúde comparava só quantos problemas apareceram
  nos últimos 7 dias com os 7 dias anteriores. Se você usou menos
  o programa ou fez menos diagnósticos, apareciam menos problemas
  e ele dizia "melhorando" sem base. Agora ele também conta quanto
  diagnóstico foi feito: se os problemas caíram mas os diagnósticos
  também caíram, ele diz que não dá para concluir, em vez de
  afirmar uma melhora que pode não existir.

**Histórico apagado não volta mais pela cópia de segurança**
- Ao limpar o histórico, o programa guardava sem querer uma cópia
  com todos os eventos apagados; se algo falhasse na limpeza, essa
  cópia podia trazer o histórico de volta na abertura seguinte.
  Agora a cópia antiga é apagada primeiro e a limpeza não cria
  cópia nova: apagou, apagou de verdade. Se a cópia estiver em uso
  por outro programa, a limpeza avisa que não conseguiu e não muda
  nada, para você tentar de novo.

**Últimas conferências da atualização automática com regra testada**
- Por dentro: as duas últimas conferências antes de baixar uma
  atualização (provar que a pasta do programa aceita escrita e
  conferir o espaço livre em disco) viraram uma regra única com
  testes, deixando explícita a diferença entre elas: sem escrita
  a atualização é recusada com o aviso de sempre; se só não der
  para medir o espaço, o programa avisa no registro e segue, sem
  travar a atualização por uma unidade instável. O comportamento
  é o mesmo de antes.

**Leitura do registro de atualização com regra testada**
- Por dentro: quando o registro de uma atualização em andamento
  não pode ser usado, o programa decide por uma regra única com
  testes o que fazer: registro fora do formato ou grande demais
  é descartado; registro só ilegível no momento (arquivo em uso
  ou sem permissão) é mantido, porque a falha pode passar e ele
  é a pista da troca em andamento. O comportamento é o mesmo de
  antes.

**Limpeza depois da atualização com regra testada**
- Por dentro: a lista do que o programa apaga ao confirmar ou
  desfazer uma atualização (cópia de segurança, arquivos
  temporários e registros) virou uma regra única com testes. O
  comportamento é o mesmo de antes; a preparação abandonada
  continua sem apagar a cópia de segurança.

**Pacote de relatórios completo de novo no modo normal**
- Correção: o pacote "exportar tudo de uma vez" da página Relatório
  tinha parado de incluir a sessão de jogo e o resumo do episódio
  até no modo completo (um ajuste feito para o modo simples tinha
  escondido os dois em todo lugar). Agora, fora do modo simples,
  os dois arquivos voltam a entrar no pacote quando existem; no
  modo simples eles continuam de fora, como foi combinado.

**Placa de vídeo, Discos e Rede viraram uma tela só: Componentes**
- Frente da repaginação aprovada: as três telas que mostravam as
  peças da máquina viraram o destino único Componentes, no grupo
  Meu PC da lateral e na busca. A página abre com a placa de vídeo
  completa (especificações e sensores em tempo real), continua com
  o armazenamento (saúde, desgaste e temperatura de cada disco, com
  o botão de atualizar) e termina com a rede (adaptadores e o teste
  de conexão). Nada se perdeu: mudou o endereço, não o dado. Buscar
  por "placa de vídeo", "discos" ou "rede" leva ao mesmo lugar, e os
  atalhos da tela inicial e do Meu gabinete abrem a tela nova.

**FPS estimado e Gargalo viraram uma tela só: FPS e gargalo**
- Frente da repaginação aprovada: as duas telas que respondiam à
  mesma pergunta — "o jogo roda bem? e o que está limitando?" —
  viraram o destino único FPS e gargalo, no grupo Jogos da lateral
  e na busca. No topo fica a estimativa como era: escolhe o jogo, a
  resolução e a qualidade gráfica e vê quantos FPS esperar no seu
  PC. Logo abaixo fica o detector de gargalo: o equilíbrio entre
  processador e placa de vídeo, o veredito ao vivo com o jogo
  aberto, as leituras e a análise de sessão para exportar. Nada se
  perdeu: mudou o endereço, não o dado. Buscar por "fps estimado",
  "gargalo" ou "limitador" leva ao mesmo lugar, e o botão de sessão
  de jogo do Relatório abre a tela nova.

**Portas COM e Drivers seriais viraram uma tela só: Portas e dispositivos seriais**
- Frente da repaginação aprovada: as duas telas do público que usa
  Arduino, ESP32 e conversores seriais viraram o destino único
  Portas e dispositivos seriais, no grupo Avançado da lateral e
  na busca. No topo fica a parte das portas — o que está conectado
  agora, os números COM reservados, os registros fantasmas para
  remover e liberar números presos — e, logo abaixo, a parte dos
  drivers seriais, com o diagnóstico das placas, os drivers
  incluídos, os pacotes instalados e as ferramentas da IDE do
  Arduino. Nada se perdeu: mudou o endereço, não o dado. Buscar
  por "portas com", "drivers seriais" ou "arduino" leva ao mesmo
  lugar, e abrir a tela já carrega as duas partes.

**Sistema e Meu notebook viraram uma tela só: Minha máquina**
- Frente da repaginação aprovada: as duas telas que mostravam a
  mesma ficha com nomes diferentes viraram o destino único
  Minha máquina, na lateral e na busca. No topo fica a ficha da
  máquina — modelo, configuração, o que ela aguenta bem, os
  limites, as portas USB e o resumo para recomendar a um amigo —
  e, logo abaixo, os detalhes completos do sistema, categoria
  por categoria, como já eram. Nada de informação se perdeu:
  mudou o endereço, não o dado. Buscar por "sistema", "notebook"
  ou "minha máquina" leva ao mesmo lugar, e a tela existe tanto
  em computador de mesa quanto em notebook — numa mesa, a ficha
  mostra o gabinete.

**A tela inicial ganhou a quarta faixa: atalhos vivos com o dado de cada área**
- Décima segunda frente da repaginação aprovada: abaixo dos
  números ao vivo, a Visão geral agora mostra até três atalhos —
  Jogos, Histórico e Cuidados — e cada um já diz o dado real da
  sua área antes do clique: o último teste de jogo salvo, o evento
  mais recente e como está o disco C: (quanto está usado e quanto
  está livre). Cartão sem dado real não aparece: se ainda não há
  teste de jogo salvo, por exemplo, o atalho de Jogos fica fora
  até existir um — nada de cartão vazio só para enfeitar. No modo
  simples (Low), a faixa some.

**A tela inicial ganhou a terceira faixa: gráfico menor e três números grandes**
- Décima primeira frente da repaginação aprovada: o gráfico ao
  vivo da Visão geral ficou menor (mais enxuto) e, logo abaixo
  dele, três números grandes mostram de relance a temperatura da
  placa de vídeo, a carga do processador e o uso da memória RAM.
  São as mesmas leituras que a tabela de componentes já mostrava,
  atualizadas a cada segundo; quando alguma leitura não está
  disponível, o número mostra "—" em vez de um zero inventado.

**A tela inicial ganhou a segunda faixa: sua máquina ao lado do desempenho**
- Décima frente da repaginação aprovada: logo abaixo do veredito
  de saúde, a Visão geral agora mostra lado a lado o My home
  resumido (o desenho da sua máquina — gabinete ou notebook — com
  processador, placa de vídeo, memória e disco clicáveis) ocupando
  dois terços da largura, e o Desempenho (a nota do RESET BENCH e
  o botão RODAR BENCHMARK) em um terço. São os mesmos cartões que
  já existiam, só mudaram de lugar: o gráfico ao vivo, que dividia
  a linha com o desempenho, ficou com a largura inteira. No modo
  simples (Low), o placar do benchmark some e o My home fica.

**A tela inicial agora abre com a resposta: está tudo bem?**
- Nona frente da repaginação aprovada: a Visão geral ganhou um
  cartão grande no topo com o veredito da saúde do PC — "Está tudo
  bem", "Merece atenção" ou "Tem um problema que merece cuidado" —
  seguido de até 3 motivos (os mesmos itens da lista de saúde) e
  dos botões PEDIR AJUDA (abre o Relatório) e OTIMIZAR. A frase
  segue a régua testada da frente anterior: se alguma leitura não
  pôde ser feita, o cartão diz "quase tudo bem — não consegui
  verificar tudo" em vez de afirmar que está tudo bem; se a
  verificação falhar, o cartão avisa em vez de ficar mudo. No modo
  simples (Low), quem responde continua sendo o cartão do Low.

**A frase de saúde da tela inicial ganhou uma régua**
- Oitava frente da repaginação aprovada: antes de desenhar a tela
  inicial nova, a frase que resume a saúde do PC ("está tudo bem",
  "merece atenção", "tem um problema") ganhou uma regra escrita e
  testada. Problema de verdade (erro de hardware registrado) vem
  primeiro; coisa que não pôde ser lida nunca vira "está tudo bem"
  — vira "quase tudo bem, não consegui verificar tudo". Nada muda
  na tela ainda: é a preparação, testada, da tela inicial nova.

**Menu que respeita o formato da sua máquina**
- Sétima frente da repaginação aprovada: quando o programa comprova
  que o computador é de mesa (gabinete), o item "Meu notebook" some
  do menu lateral e da busca (Ctrl+K) — não faz sentido oferecer uma
  página de notebook para quem não tem um. Em notebook, ou enquanto
  o formato ainda não foi confirmado, tudo continua como estava:
  sem certeza, nada some. É a mesma detecção que já escolhe o
  desenho do My home na tela inicial.

**Gravação de sessão agora mora em Sensores**
- Sexta frente da repaginação aprovada: a gravação de sessão de
  sensores saiu do Histórico e foi para a página Sensores, onde as
  leituras nascem. É lá que ficam o botão GRAVAR SESSÃO, os tipos
  de marcador, o PARAR e os botões de exportar e comparar o CSV.
  Nada mudou no que é gravado nem no arquivo gerado: só o endereço.
  O botão SESSÃO DE SENSORES da página Relatório também passou a
  abrir a página certa, e abrir Sensores já mostra o estado atual
  da gravação, sem esperar.

**Ajustes em página própria**
- Quinta frente da repaginação aprovada: os Ajustes saíram de dentro
  do Histórico e viraram uma página própria, com item fixo de
  engrenagem no topo do menu lateral e presença na busca (Ctrl+K).
  É lá que ficam os alertas de temperatura, bateria e recurso, a
  Sentinela, a atualização automática, o modo Low e as preferências
  transferíveis. O Histórico ficou só com os eventos, as
  recomendações e a gravação de sessão. No modo Low, a página nova
  é que se chama Ajustes, como já aparecia no menu.

**Menu lateral reorganizado**
- Quarta frente da repaginação aprovada: os grupos do menu lateral
  ganharam nomes curtos e claros — Meu PC, Jogos, Desempenho,
  Cuidados e Avançado — sem repetir o nome do programa em cada um.
  Otimização e Inicialização foram para Desempenho; Relatório,
  Histórico, Drivers e Instalar apps para Cuidados; Integração
  para Avançado, junto das portas. Nenhuma tela mudou de lugar
  por dentro: é o mesmo programa, com o menu mais fácil de achar.

**Letras maiores e mais fáceis de ler**
- Terceira frente da repaginação aprovada: os textos do programa
  cresceram para os tamanhos do novo desenho — o texto comum passou
  a 14, e os rótulos e textos miúdos, que chegavam a 10, agora têm
  no mínimo 12. Vale para os botões, o menu lateral, as caixas de
  texto, as tabelas e os cartões. As telas continuam ganhando o
  restante do desenho frente a frente.

**Letras novas da repaginação Azul Sinal**
- Segunda frente da repaginação aprovada: o programa agora traz as
  próprias letras embutidas — uma para os títulos, uma para os textos
  e uma de largura fixa para os números (temperatura, uso e relógio
  não ficam "dançando" quando o valor muda de largura). A mesma cara
  aparece em qualquer computador, mesmo sem essas fontes instaladas.
  São fontes gratuitas de licença aberta, incluídas no programa.

**Nova cara do modo escuro: paleta Azul Sinal**
- Começou a repaginação completa da interface que você aprovou: o
  modo escuro trocou o preto puro por tons de azul-marinho (fundo,
  cartões e lateral), o azul de destaque ficou no tom aprovado e as
  cores de "tudo certo" e "atenção" ganharam os tons novos. É a
  fundação da nova direção visual; as telas ganham o restante do
  desenho frente a frente, e o modo claro continua como estava.

**Texto da bateria do notebook com testes**
- Por dentro, a frase que mostra o desgaste da bateria do notebook
  ganhou testes automáticos: desgaste válido aparece como percentual
  inteiro, nunca abaixo de 0% nem acima de 100%; quando o Windows
  não informa a saúde da bateria, a tela mostra a frase honesta de
  que a saúde não foi informada, em vez de um número inventado.
  Nada muda no que você vê; é a rede de proteção cobrindo uma regra
  que antes só era conferida na mão.

**Modo simples (Low): título da tela sem a categoria técnica**
- No modo simples, o título no topo da tela mostrava a categoria do
  menu completo na frente do nome da página (por exemplo, a categoria
  técnica dos jogos antes de "Jogos"), mesmo com essas categorias
  escondidas no modo simples. Agora o título é só o nome simples da
  página. No modo completo, nada muda.

**Modo simples (Low): texto da lateral legível e botão de administrador de volta**
- No modo simples, o texto que explica o modo na lateral do programa
  aparecia espremido numa coluna estreita, quebrando palavra por
  palavra. Agora ele ocupa a largura normal da lateral e dá para ler
  inteiro.
- No modo simples, quando faltava permissão de administrador para ler
  a temperatura e o consumo do processador, o aviso só mostrava a
  frase, sem botão. Agora o botão CORRIGIR aparece também no modo
  simples, igual ao modo completo: ele oferece reabrir o programa
  como administrador, e se você cancelar o programa continua aberto
  e utilizável, como sempre.

**Prefixo do arquivo novo e padrão das sobras da atualização com testes**
- Por dentro, mais duas montagens do caminho da atualização automática
  ganharam regra com testes automáticos: o começo do nome do arquivo
  novo temporário (que a abertura confere no registro da troca) e o
  padrão que procura as sobras de uma troca que falhou para limpar.
  Nada muda no que você vê; é a rede de proteção do desenvolvimento
  cobrindo as montagens que restavam soltas na troca.

**Registro da atualização preparada com testes**
- Por dentro, a montagem do registro que a atualização automática
  grava antes de trocar o programa (a fase inicial, os caminhos do
  executável atual, do novo e da cópia de segurança, as versões, a
  assinatura e o código da tentativa) e o nome da pasta onde ficam
  guardadas as configurações e o histórico ganharam regra com testes
  automáticos, incluindo a conferência de que o registro montado
  passa na validação fechada que a abertura faz. Nada muda no que
  você vê; é a rede de proteção do desenvolvimento cobrindo a
  montagem do registro da troca.

**Plano de arquivos da reversão da atualização com testes**
- Por dentro, mais duas decisões do caminho da atualização automática
  ganharam regra com testes automáticos: o plano de arquivos quando a
  atualização precisa voltar atrás (sem a cópia da versão anterior,
  nada se move; com ela, a versão que falhou sai primeiro guardada
  para análise e só então a anterior volta ao lugar) e a volta dos
  arquivos de configurações e histórico (só voltam se existirem no
  backup e se o destino não estiver atrás de um link). Nada muda no
  que você vê; é a rede de proteção do desenvolvimento cobrindo as
  últimas decisões da troca e da reversão.

**Decisão de entrada do atualizador com testes**
- Por dentro, a decisão de entrada do ajudante que troca o programa
  na atualização automática ganhou regra com testes automáticos:
  aberto como administrador, ele recusa sem tocar em nada (e sem nem
  ler o arquivo de controle); sem atualização preparada, não há nada
  a fazer; só com atualização preparada e sem administrador é que a
  troca segue. Nada muda no que você vê; é a rede de proteção do
  desenvolvimento cobrindo a porta de entrada do caminho de
  recuperação.

**Ordem das recusas antes de atualizar com testes**
- Por dentro, a decisão que escolhe o motivo quando a atualização
  automática não pode nem começar ganhou regra com testes automáticos:
  arquitetura sem suporte, programa aberto como administrador,
  executável não localizado, pasta de rede, pasta atrás de link e
  atualização já em andamento — nessa ordem exata, e quando duas
  coisas falham ao mesmo tempo o aviso continua sendo o da primeira.
  Nada muda no que você vê: os textos são os mesmos de antes; é a rede
  de proteção do desenvolvimento cobrindo a ordem das conferências do
  caminho de recuperação.

**Prova de escrita e arquivos temporários da atualização com testes**
- Por dentro, mais duas montagens do caminho da atualização automática
  ganharam regra com testes automáticos: o nome do arquivo que o
  programa cria e apaga rapidinho para provar que pode escrever na
  própria pasta antes de atualizar (sem pedir administrador) e o nome
  do arquivo temporário usado na gravação segura do registro da
  atualização e do marcador de confirmação — grava no temporário e só
  depois troca pelo definitivo, para nunca ficar arquivo pela metade.
  Nada muda no que você vê: é a rede de proteção do desenvolvimento
  cobrindo as montagens do caminho de recuperação.

**Textos e caminhos da troca da atualização com testes**
- Por dentro, os textos e caminhos que a troca da atualização monta
  ganharam regra com testes automáticos: o aviso que a versão nova
  recebe ao abrir (versão e código único da tentativa), o aviso da
  reversão, a trava que impede duas atualizações ao mesmo tempo, o
  nome do backup ".anterior", o nome do executável novo temporário e
  o nome onde a versão que falhou fica guardada para diagnóstico.
  Os testes conferem o formato exato e a ida e volta com a validação
  do registro: o que a preparação monta é exatamente o que a
  conferência aceita. Nada muda no que você vê: é a rede de proteção
  do desenvolvimento cobrindo as montagens do caminho de recuperação.

**Formato das versões e dos códigos do registro da atualização com testes**
- Por dentro, as duas últimas conferências de formato do registro da
  atualização automática ganharam testes automáticos próprios: a versão
  gravada no registro só vale no formato exato de três números, sem zero
  à esquerda, sem sinal e sem exagero de dígitos — qualquer desvio é
  recusado sem aproveitar pedaço nenhum; e os códigos de conferência
  (o hash, resumo digital do arquivo, e o código único de cada
  tentativa) só valem em letras minúsculas e números, no comprimento
  exato esperado. Nada muda no que você vê: é a rede de proteção do
  desenvolvimento cobrindo as últimas decisões de formato do caminho
  de recuperação do programa.

**Hash da troca, espera da confirmação e reversão protegida com testes**
- Por dentro, mais três decisões da atualização automática ganharam
  regra com testes automáticos: a conferência do hash (a assinatura
  digital resumida do arquivo) da cópia nova e do programa já trocado
  usa uma regra só, exata, e um hash que falta nunca conta como
  conferido; na espera pela abertura da versão nova, o sinal de
  confirmação tem prioridade — se a versão nova gravou o sinal, a
  atualização está confirmada mesmo que o processo feche logo depois;
  e a reversão (voltar para a versão anterior) continua bloqueada
  enquanto a versão que falhou estiver rodando, para não mover
  arquivo por baixo de programa aberto. Nada muda no que você vê:
  é a rede de proteção do desenvolvimento cobrindo mais decisões
  do caminho de recuperação do programa.

**Alvo da limpeza, restauração protegida e sinal de confirmação com testes próprios**
- Por dentro, mais três decisões da atualização automática ganharam regra
  com testes automáticos: a limpeza depois de uma atualização só mexe
  nos arquivos ao lado do programa que está rodando de verdade (um
  registro apontando para outra pasta não apaga nada); a restauração
  das suas configurações e do histórico é recusada se qualquer pasta
  do caminho for um link (atalho de pasta que aponta para outro
  lugar); e o sinal de "a versão nova abriu de verdade" ganhou o
  formato exato conferido nos dois lados — o que grava e o que
  confere usam a mesma regra, testada na ida e na volta. Nada muda
  no que você vê: é a rede de proteção do desenvolvimento cobrindo
  mais decisões do caminho de recuperação do programa.

**Mais três decisões da atualização automática com testes próprios**
- Por dentro, três decisões da atualização automática ganharam regra
  com testes automáticos: o programa não atualiza se a pasta de dados
  ou a pasta da atualização for um link (atalho de pasta que aponta
  para outro lugar — gravar ali escreveria fora do esperado); a
  conferência de espaço só recusa em unidade pronta e com espaço de
  verdade abaixo do necessário (pen drive fora ou unidade caída não
  travam nada, e o espaço exato no limite conta como suficiente); e
  o prazo para a versão nova confirmar que abriu continua sendo de
  90 segundos, agora com a fronteira exata coberta por teste. Nada
  muda no que você vê: é a rede de proteção do desenvolvimento
  cobrindo mais decisões do caminho de recuperação do programa.

**Portão do ajudante e sinal de confirmação com testes próprios**
- Por dentro, mais duas decisões da atualização automática ganharam
  regra com testes automáticos: o ajudante que troca o programa só
  entra em ação quando a troca ainda nem começou (nas outras fases,
  ele não toca em nada — quem cuida é a abertura seguinte) e o sinal
  de "a versão nova abriu de verdade" só vale se tiver sido gravado
  nesta abertura, com uma folga de 2 segundos; sinal velho, de uma
  tentativa anterior, não confirma nada. Os testes cobrem as
  fronteiras exatas dessas duas regras. Nada muda no que você vê: é
  a rede de proteção do desenvolvimento cobrindo o caminho de
  recuperação mais crítico do programa.

**Recusas da atualização automática com testes próprios**
- Por dentro, duas recusas de segurança da atualização automática
  ganharam regra com testes automáticos: o programa não atualiza
  quando não localiza o próprio executável, nem quando está rodando
  de uma pasta de rede (nesses casos, a orientação continua sendo
  baixar a versão nova na página de releases). Os testes cobrem os
  limites: caminho vazio recusa, caminho comum segue; só pasta de
  rede de verdade (a que começa com duas barras invertidas) recusa —
  pasta local ou com barras comuns não é confundida com rede. Nada
  muda no que você vê: é a rede de proteção do desenvolvimento
  cobrindo mais uma decisão que antes vivia só no meio do caminho.

**Conferência de espaço da atualização automática à prova de estouro**
- Por dentro, antes de baixar uma atualização, o programa confere se
  há espaço livre para guardar três cópias do executável (a nova, a
  cópia de trabalho e o backup da atual) mais uma margem de segurança.
  Esse cálculo agora é uma regra com testes automáticos próprios —
  incluindo os casos extremos: tamanho zero ou inválido conta só a
  margem, e um tamanho gigante não estoura mais a conta por dentro
  (antes, um número grande demais podia virar negativo e a
  conferência liberar a atualização sem espaço de verdade). Nada
  muda no que você vê: é o tipo de defeito silencioso que agora não
  volta sem o teste apitar.

**Atualização automática com decisões provadas por teste**
- Por dentro, a atualização automática (que troca o programa por uma
  versão nova e volta atrás se algo falhar) tomava decisões importantes
  sem teste próprio: quando uma tentativa anterior ainda bloqueia uma
  nova, quando o sinal de "a versão nova abriu de verdade" é aceito e
  quando a limpeza da abertura pode apagar arquivos. Essas três
  decisões agora são regras com testes automáticos da matriz completa,
  incluindo as fronteiras de tempo (1 hora) e a regra de nunca apagar
  o backup de uma atualização ainda não confirmada. Nada muda no que
  você vê: é o caminho de recuperação mais crítico do programa, e esse
  tipo de defeito silencioso agora não volta sem o teste apitar.

**Busca de páginas não fica aberta ao sair pelo teclado**
- Na busca de páginas (Ctrl+K), sair da lista de resultados usando
  só o teclado (tecla Tab) podia deixar a caixinha de resultados
  aberta sobre a tela, sem ninguém nela. Agora a caixinha fecha
  sempre que o foco sai da busca — da caixa de texto ou da lista —,
  do mesmo jeito que já fechava ao clicar fora ou apertar Esc.

**Publicação protegida contra troca antes da conferência final**
- Por dentro, o passo que prepara uma publicação oficial não mexe
  mais numa versão que já está publicada: antes, preparar de novo
  podia trocar os arquivos da versão pública antes da conferência
  final de origem, e uma falha no meio deixaria a versão pública
  trocada sem essa conferência. Agora a preparação recusa e pede
  conferência manual nesse caso; versão ainda não publicada segue
  o caminho normal, preparada escondida e conferida antes de aparecer.

**Medição de FPS com regras provadas por teste**
- Por dentro, a medição de quadros por segundo (FPS) do jogo em tela
  guarda os instantes de cada quadro de até 512 programas ao mesmo
  tempo. As decisões desse guarda — quando aceitar um programa novo,
  quando limpar os que fecharam e quando a leitura está velha demais
  para valer — agora são regras com testes automáticos próprios, em
  vez de trechos soltos dentro da coleta. Se um programa parou de
  mostrar quadros há mais de 2 segundos, a leitura some (sem número
  velho na tela); e a lista de programas medidos não cresce sem fim
  em sessões longas. Nada muda no que você vê: é o tipo de defeito
  silencioso que agora não volta sem o teste apitar.

**Leituras do Windows com descarte provado por teste**
- Por dentro, cada consulta de informações do sistema (processador,
  discos, placa de vídeo e outras) usa objetos do Windows que precisam
  ser liberados um a um, mesmo quando a leitura para no meio. Esse
  caminho agora tem testes automáticos que provam: tudo que foi lido é
  liberado exatamente uma vez, inclusive parando no meio ou com erro
  na leitura. É o tipo de vazamento silencioso que fazia o programa
  pesar depois de muito uso — agora ele não volta sem o teste apitar.

**Religar a aceleração do mouse não apaga mais os seus limiares**
- No ajuste "Desligar aceleração do mouse" da página de
  otimização, religar a aceleração pelo interruptor aplicava
  os valores padrão do Windows. Se você tinha limiares
  próprios, eles eram trocados sem aviso (só voltavam pelo
  "Restaurar originais"). Agora religar reaplica os valores
  que estavam guardados de antes; o padrão do Windows só
  entra quando nada foi guardado.

**A aba Inicialização não mostra mais estado que não conseguiu ler**
- Se o programa não conseguir ler se um item está ativado ou
  desativado, ele aparece como NÃO LIDO, em vez de aparecer
  como ATIVADO sem certeza. E se alguma fonte da lista (o
  registro do Windows ou a pasta Inicializar) falhar na
  leitura, o resumo no topo da aba avisa qual fonte falhou,
  em vez de mostrar a lista incompleta como se estivesse
  completa. É melhor avisar que não leu do que mostrar um
  estado inventado.

**A aba Inicialização agora entra no Histórico**
- Quando você ativa, desativa, remove ou restaura um programa
  que abre junto com o Windows, isso fica registrado na página
  Histórico, na categoria sistema, com o nome do programa e o
  que foi feito. Antes, essas ações não deixavam registro
  nenhum, diferente dos ajustes e da otimização. O registro
  nunca guarda o comando completo do programa, só o nome e a
  ação — e a restauração aparece só com as contagens.

**A tela do notebook não é mais confundida com o monitor externo**
- Na página do notebook, o item "Tela" só aparece quando a
  tela do próprio notebook foi identificada de verdade.
  Antes, com a tampa fechada e um monitor externo ligado, a
  resolução mostrada podia ser a do monitor externo, como se
  fosse a tela do notebook. Agora, sem essa certeza, o item
  simplesmente não aparece — é melhor não mostrar do que
  mostrar a tela errada. Em PC de mesa, nada muda.

**Os resultados agora explicam os quadros mais lentos**
- Onde os resultados mostravam só "1% low", agora aparece
  "Mínimos (1% low)": é a média dos quadros mais lentos, o
  número que mostra se o jogo engasga mesmo com FPS alto.
  Vale para a cena de placa de vídeo, a simulação de jogo,
  o teste de raios (ray tracing), o overlay e a linha do
  jogo ao vivo na página do gargalo. É só o nome na tela;
  os testes são os mesmos e os registros antigos guardam
  o texto antigo.

**Os resultados dos benchmarks agora falam português simples**
- A cena de placa de vídeo contava "Frames"; agora conta
  "Quadros". A simulação de jogo mostrava a "Thread principal"
  em "ms/frame"; agora é a "Tarefa principal" em "ms/quadro".
  Nos testes de memória e de CPU, "threads" viraram "tarefas"
  (inclusive na fase "Vários núcleos · N tarefas" e no rótulo
  "Tarefas"). É só o nome na tela; os testes são os mesmos e
  os registros antigos guardam o texto antigo.

**O benchmark de CPU agora fala português simples**
- Os modos do teste de CPU que apareciam como "Multi-core"
  e "Single-core" agora são "Vários núcleos" e "Um núcleo
  só": nos botões de escolha, nos rótulos do resultado, na
  tela inicial, nos eventos recentes e no relatório
  exportado. É só o nome na tela; o teste é o mesmo.

**O overlay agora fala português nos itens de desempenho**
- Os itens do overlay que mostravam o tempo de cada quadro
  chamavam esse tempo de "Frametime (ms)" e o gráfico dele de
  "Gráfico de frametime"; agora são "Tempo por quadro (ms)" e
  "Gráfico do tempo por quadro". O item do sensor mais quente
  da placa de vídeo, que aparecia como "Hotspot", agora é
  "Ponto mais quente", o mesmo nome que a lista de sensores
  já usa. A sua seleção de itens do overlay não muda.

**Por dentro: as configurações usam um relógio só ao serem conferidas**
- Ao conferir as configurações salvas, o programa usava o
  relógio da máquina em dois cortes que deveriam seguir o
  mesmo instante dos demais (a janela dos experimentos de
  energia e o prazo do carimbo da última verificação de
  atualização). Agora todos os cortes usam o mesmo instante,
  com testes que provam cada um sem depender da data real.

**A ficha do sistema agora mostra os periféricos**
- A página Sistema ganhou a seção "Periféricos": teclado,
  mouse, touchpad e impressora aparecem com tipo,
  fabricante, estado e versão do driver, quando o Windows
  informa. Touchpad só aparece quando o nome realmente
  afirma touchpad, e impressora de verdade se separa das
  "impressoras" de software (como a de gerar PDF), que não
  entram. Periférico que não está ligado no momento também
  não entra. Quando nada é encontrado, a seção diz "Não
  identificado", como as outras.

**Relatório: nome da impressora e de periférico Bluetooth ficam fora**
- No relatório exportado, o nome da impressora (que pode
  ser um nome dado por você) é substituído por "Impressora",
  e o periférico ligado por Bluetooth aparece só pelo tipo
  (por exemplo, "Mouse Bluetooth"). Entram só tipo,
  fabricante, estado e versão do driver. Na tela do seu PC,
  os nomes continuam aparecendo normalmente.

**A página do teste de estresse agora tem nome em português em todo lugar**
- O menu, o título da página, a busca (Ctrl+K), o evento
  que aparece no painel quando o teste para e o registro
  no histórico chamam a página de "Teste de estresse",
  como o restante da página já chamava. Quem buscar por
  "stress" continua achando a página. Registros antigos
  do histórico mantêm o nome antigo; só os novos nascem
  traduzidos.

**Diagnóstico da iluminação: sucesso agora diz "sem erro"**
- Nas linhas de diagnóstico da página de integração
  (iCUE, OpenRGB e Razer Chroma), o sucesso aparece
  como "sem erro", em português, em vez de "ok" em
  inglês no meio da frase. As mensagens de erro não
  mudam.

**Por dentro: a leitura do histórico não depende mais do relógio**
- A carga do histórico aceita uma data de referência
  combinada nos testes automáticos: a regra que limita
  evento futuro (até 5 minutos adiante) agora é provada
  com data fixa, fechando a terceira e última cópia
  dessa regra. Nada muda na tela nem no uso.

**Teste de rede fala "variação" em vez de "jitter"**
- No detalhe de cada alvo do teste de rede, o número que
  mostra quanto o tempo de resposta oscila agora se chama
  "variação", em português claro, em vez do termo em inglês
  "jitter". O aviso de rede local instável usa a mesma
  palavra. Os números não mudam.

**Por dentro: importar e recuperar sessões não dependem mais do relógio**
- A importação do arquivo CSV de uma sessão de sensores e
  a recuperação do diário de gravação aceitam uma data de
  referência combinada nos testes automáticos: a regra que
  separa leitura futura de leitura válida (até 5 minutos
  adiante) agora é provada com data fixa, e o resultado é o
  mesmo em qualquer dia ou hora. Nada muda na tela nem no
  uso.

**Título "Eventos recentes" do painel agora é título também para o leitor de tela**
- Quem navega por títulos com leitor de tela encontra
  também a seção "Eventos recentes" da tela inicial, no
  mesmo nível dos vizinhos "Meu computador" e "Saúde
  do PC". E o estilo de título de seção do programa já
  nasce nesse nível, para as próximas telas nascerem
  certas. Nada muda no visual.

**Por dentro: a lista de componentes do pacote avisa licença de driver não concluída**
- Os quatro grupos de drivers que acompanham o programa
  (CH340, CP210x, FTDI e Arduino) seguem com a licença
  marcada como "não concluída" na lista oficial de
  componentes (o SBOM) — e agora a geração dessa lista
  avisa isso em voz alta, uma vez por grupo, em vez de
  passar em silêncio. A lista em si não muda em nada.

**Por dentro: os testes do histórico de benchmarks não dependem mais do relógio**
- A conferência automática que separa medição futura de
  medição válida agora usa uma data fixa combinada, em
  vez de ler o relógio do computador a cada passo: o
  resultado é o mesmo em qualquer dia, hora ou fuso, e
  uma regressão nesse corte aparece na hora. Nada muda
  na tela nem no uso.

**Resolução nativa do monitor não perde mais a taxa por dado malformado**
- Se a lista de modos que o monitor declara trouxer uma
  taxa absurda (dado malformado da tela, como 5000 Hz),
  essa taxa não vence mais a taxa de verdade do modo
  nativo: a ficha do monitor volta a mostrar a taxa real
  (por exemplo, "1920x1080 @ 144 Hz") em vez de esconder
  a taxa por completo.

**Ajuste que o programa não conseguiu ler não aparece mais desligado**
- Na página de otimização, se o Windows não informar o
  plano de energia atual (a resposta vem sem o código do
  plano), o ajuste não mostra mais "desligado" como se
  estivesse tudo certo: a página avisa "Não foi possível
  ler", que é a verdade — não deu para saber.

**Por dentro: a leitura dos dados do notebook ficou testável**
- As contas que transformam os dados brutos do notebook
  (taxa de atualização da tela, identificação dos
  dispositivos USB e textos das peças) saíram de dentro
  do coletor para um módulo próprio coberto por testes
  automáticos. Nada muda na tela: é proteção para esse
  tipo de defeito não voltar.

**Por dentro: falha de teste no servidor agora é legível de verdade**
- Quando um teste automático falha na conferência do
  programa, o relatório de erros agora lê todos os arquivos
  de resultado (antes lia só o primeiro) e ignora arquivo
  corrompido em silêncio, sem esconder as falhas dos outros.
- Nada muda na tela nem no uso: é a rede de proteção do
  próprio desenvolvimento, para defeito não passar batido.

**Histórico vazio agora explica como criar o primeiro resultado**
- Nas páginas de teste (processador, placa de vídeo, ray
  tracing, simulação de jogo, memória e disco), quando
  ainda não há nenhum resultado, o histórico não mostra
  mais só "Nenhum resultado ainda.": ele diz qual teste
  falta rodar e que é só apertar INICIAR na própria página.

**Comparar com relatório de outro PC ficou honesto quando falta dado**
- Se o arquivo do relatório não traz a data ou a versão do
  programa que o gerou, o resumo da comparação agora diz
  isso com palavras ("sem data informada no arquivo",
  "versão não informada no arquivo"), em vez de mostrar a
  frase com buracos: "Relatório de  (versão ):".

**O nobreak (UPS), quando a máquina tem um, ganhou ficha própria**
- Na página do sistema (e no relatório) aparece a seção
  "Nobreak (UPS)" com nome, estado, carga da bateria,
  autonomia estimada e tempo rodando na bateria, tudo como
  o Windows relata.
- A seção só aparece quando há um nobreak de verdade:
  computador sem nobreak não ganha seção vazia. E número
  que o driver não sabe (carga ou autonomia fora da faixa
  possível) não é exibido, em vez de virar um valor
  inventado.

**A câmera e o Bluetooth da máquina ganharam ficha própria**
- Na página do sistema (e no relatório) apareceu a seção
  "Câmera e Bluetooth": cada câmera (a do notebook e as USB)
  e o adaptador Bluetooth mostram nome, fabricante, estado
  (funcionando, desativado ou com problema, como o Windows
  relata) e a versão do driver.
- Aparelho pareado no Bluetooth (celular, fone) não entra na
  ficha: ela é do adaptador da máquina, não dos seus
  aparelhos. E a versão do Bluetooth em si não é mostrada
  porque o Windows não expõe esse dado por essa leitura —
  sem fonte confiável, o campo não aparece, em vez de um
  número estimado.
- Computador sem câmera e sem Bluetooth mostra a seção como
  "Não identificado", sem erro e sem inventar dispositivo.

**A ficha da placa de vídeo integrada Intel agora diz o modelo dela**
- Em máquinas com vídeo integrado Intel antigo, o nome que o
  Windows mostra é genérico ("Intel HD Graphics") e a ficha
  não dizia qual é o modelo. Agora ela mostra o modelo de
  referência — por exemplo, HD Graphics 2000 num Core i5-2500
  e HD Graphics 3000 num i5-2500K — descoberto pelo código da
  placa e pelo modelo do processador, sempre marcado como
  "(referência)".
- Vale para as gerações mais comuns: HD 2000 a 630, UHD 610
  e 630, Iris e Iris Xe. Quando não dá para ter certeza do
  modelo, a ficha não inventa: o campo fica sem valor, como
  antes.

**A ficha de cada monitor ficou completa**
- Na página do sistema (e no relatório), cada monitor agora
  mostra, além do nome, do fabricante e do ano, a resolução
  nativa dele (a maior que o próprio monitor declara, com a
  taxa, por exemplo 1920x1080 @ 60 Hz), o tamanho da tela em
  polegadas e a conexão usada (HDMI, DisplayPort, VGA, painel
  interno do notebook e as demais que o Windows informa).
- Com dois monitores ligados, cada um mostra a ficha dele:
  nada de a taxa ou a resolução de um aparecer no outro.
- Monitor antigo que não declara tudo continua na lista com
  o que ele informa de verdade; o campo que falta simplesmente
  não aparece, em vez de mostrar um valor inventado ou um erro.


**O programa agora mostra o chipset e as controladoras da máquina**
- Na página do sistema (e no relatório) apareceu a seção
  "Chipset e controladoras": ela mostra o chipset da placa-mãe
  quando o próprio nome da placa o traz (por exemplo, o A320
  de uma PRIME A320M-K), marcado como "(referência)" porque
  vem do nome da placa, e lista as controladoras de disco
  (SATA e NVMe) e de USB pelo nome, com o fabricante, o estado
  e a versão do driver de cada uma.
- É a informação que decide qual driver baixar e o que dá
  para melhorar na máquina — e que antes não aparecia em
  lugar nenhum do programa.
- Se o nome da placa não trouxer o chipset, a seção não
  inventa um: ela mostra só o que o Windows informou de
  verdade, e controladora com problema aparece com o problema
  dito, em vez de sumir da lista.

**O programa agora mostra a segurança da plataforma da máquina**
- Na página do sistema (e no relatório) apareceu a seção
  "Segurança da plataforma": ela mostra se a máquina tem TPM
  (o chip de segurança) e qual a versão dele (2.0 ou 1.2), se
  ele está habilitado e ativado, se o Secure Boot (a proteção
  da inicialização) está ligado ou desligado e se o computador
  usa o modo novo de inicialização (UEFI) ou o antigo
  (BIOS Legacy/CSM).
- É a resposta direta para a pergunta "por que este computador
  não instala o Windows 11?": a seção mostra os fatos um por
  um, sem prometer nada — ter TPM, por exemplo, não garante
  sozinho que o Windows 11 seja aceito, porque o processador
  também precisa estar na lista oficial da Microsoft, e isso
  a seção não julga.
- Se o Windows não enxergar um TPM, a seção diz isso com
  todas as letras, em vez de esconder a linha; e Secure Boot
  desligado aparece como fato, não como defeito.

**O programa agora mostra as placas de rede do seu computador**
- Na página do sistema (e no relatório) apareceu a seção
  "Rede": ela mostra cada placa de rede de verdade da máquina
  — por exemplo, a placa do cabo e a do Wi-Fi, as duas ao
  mesmo tempo quando as duas existem — com o fabricante, o
  tipo (cabo ou Wi-Fi), a velocidade da conexão, se está
  conectada e a versão do driver.
- Adaptador virtual (de VPN ou de máquina virtual) não entra
  na lista: ele não é a conexão da pessoa e só confundia.
- O endereço que identifica a placa na rede (endereço MAC)
  não é mostrado nem vai para o relatório, como manda a
  regra de privacidade do programa.
- Se o Windows não conseguir informar a rede, a seção mostra
  "Não identificado", sem inventar modelo.

**O programa agora mostra o som do seu computador**
- Na página do sistema (e no relatório) apareceu a seção
  "Áudio": ela mostra cada dispositivo de som que o Windows
  enxerga — por exemplo, o chip de som da placa (Realtek) e a
  saída de som do cabo HDMI da placa de vídeo, os dois ao mesmo
  tempo — com o fabricante e o estado de cada um.
- Se um dispositivo estiver com problema, a seção diz isso com
  todas as letras ("Com problema (o Windows relatou erro)"),
  em vez de esconder o dispositivo: é justamente essa a pista
  de quando o computador fica sem som.
- Se o Windows não conseguir informar o som, a seção mostra
  "Não identificado", sem inventar modelo.

**Nomes, créditos e avisos mais claros**
- Na tela de sensores, os nomes que ainda apareciam em inglês
  foram traduzidos: a carga de cada núcleo ("CPU Core") agora
  aparece como "Núcleo", os núcleos de desempenho e de
  eficiência dos processadores Intel mais novos ganharam nome
  em português, e o uso e o total da memória da placa de vídeo
  também.
- Na tela do DDU (programa de limpar o driver da placa de
  vídeo), o aviso de que ele é um programa de outra empresa
  agora credita também o autor, Ghislain Harvey, e não só a
  empresa Wagnardsoft.
- No guia de overclock, o passo que libera os limites de
  energia da placa-mãe (PBO) agora avisa: em placa simples ou
  com a parte de energia fraca, liberar tudo pode esquentar a
  placa em vez de ajudar; nesses casos o guia aponta limites
  manuais mais leves ou o modo econômico (Eco Mode).

**Comparações honestas na sessão e no disco**
- Na gravação de sessão, a comparação de carga e consumo da
  placa de vídeo em volta de um marcador (travamento, tela
  apagada) agora só sai quando há leituras de verdade da
  placa dos dois lados do marcador. Antes, linhas gravadas
  sustentadas por outra leitura (por exemplo, só a
  temperatura do processador) contavam como se fossem
  leitura da placa, e a comparação podia sair apoiada em
  uma leitura só.
- Na verificação de superfície do disco, cancelar antes de
  ler qualquer parte agora mostra "—" na velocidade média,
  em vez de "0 MB/s": sem nada lido, não há velocidade
  para mostrar.

**"My home" chegou à tela inicial**
- A tela inicial ganhou o cartão "My home": uma figura
  simples da sua máquina — notebook, gabinete ou uma figura
  genérica quando o Windows não confirma o tipo — com as
  quatro peças principais em botões: processador, placa de
  vídeo, memória RAM e disco C:. Tocar numa peça abre a
  página dela, igual aos botões da tabela de componentes.
- Peça que o programa não conseguiu identificar não some:
  o botão fica lá dizendo que não foi identificada, para
  você saber que falta leitura, e não que falta a peça.
- O cartão também aparece no modo simples (Low), com os
  mesmos botões levando às mesmas páginas.

**Base do "My home" na tela inicial (preparação)**
- Começou a parte visual nova aprovada para a tela inicial: um
  cartão com a silhueta da sua máquina (notebook, gabinete ou
  genérica, conforme o que o Windows confirma) e as peças
  principais clicáveis. Nesta versão entrou a base testada
  dessa tela — a escolha da silhueta e das peças, com texto
  honesto quando uma peça não é identificada — e o cartão
  visível chega no próximo passo, junto da conferência
  visual. Nada muda no uso de hoje.

**Título honesto na saúde do PC**
- Na tela inicial, o item que confere erros de hardware dos
  últimos 7 dias não diz mais "Sem erros de hardware" quando o
  programa não conseguiu ler o registro do Windows. Nesse caso o
  título passa a ser "Erros de hardware (7 dias)" e a explicação
  embaixo continua dizendo que a leitura não foi possível — sem
  afirmar que está tudo bem quando não deu para conferir.

**Sensores lidos sem travar a janela**
- A leitura dos sensores (temperatura, clock, consumo) agora
  acontece em segundo plano e o resultado chega pronto para a
  tela, em vez de a janela ficar esperando cada leitura. Na
  prática, o programa fica mais leve ao navegar enquanto os
  sensores atualizam a cada segundo.
- Se uma leitura demorar, a seguinte não fica empilhando por
  cima: o programa usa a leitura mais recente e descarta a
  atrasada, e a conferência de temperatura velha para a
  proteção do teste de stress continua com a mesma régua
  de sempre (3 segundos).

**Foco do teclado visível nos controles deslizantes**
- Quem navega pelo teclado (tecla Tab) agora enxerga onde está
  nos controles deslizantes — os da página Iluminação e o de
  limite de energia. Antes, esses controles não mostravam
  nenhum sinal de foco: a pessoa apertava Tab e não sabia em
  qual controle estava. Agora uma borda acende ao redor do
  controle e o botão deslizante ganha um anel azul mais grosso.

**Driver embutido conferido antes de instalar e exports com rede de privacidade**
- Ao instalar um driver serial que vem dentro do programa
  (página Maker), a assinatura do catálogo de drivers (.cat)
  agora é conferida contra o fabricante do chip antes de o
  Windows receber qualquer arquivo — a mesma conferência que
  a restauração de backup já fazia. Se a assinatura não
  conferir, nada é instalado e o motivo aparece na tela.
- O resumo do notebook (o texto copiado para mandar a um
  amigo) e o resumo do episódio de desligamento passam por
  uma última conferência de privacidade na saída: qualquer
  linha com número de série, endereço de rede ou caminho do
  computador é trocada por um aviso de omissão, e o restante
  do texto sai normal.

**Busca em loja só para notebook, restauração protegida e fechamento honesto**
- Na página Meu notebook, as buscas em lojas só aparecem quando
  o computador é confirmado como notebook. Antes, um PC de mesa
  que o Windows não classificava ganhava buscas de "notebook"
  com o nome da placa-mãe, que levavam a anúncios errados.
- Restaurar um programa removido da inicialização não apaga
  mais em silêncio um atalho que o programa recriou depois:
  se já existir um atalho com o mesmo nome, a restauração
  para, explica e mantém o backup guardado.
- Ao fechar durante um teste de stress, se a parada das
  cargas não for confirmada, isso fica registrado no log do
  programa em vez de passar em silêncio.

**Programa mais leve a cada segundo e memória de vídeo honesta**
- A leitura dos discos e da rede, que é a parte mais demorada
  da atualização de sensores, agora acontece a cada 5 segundos
  em vez de a cada segundo: disco e rede quase não mudam de um
  segundo para o outro, e a janela fica mais leve. Temperatura,
  carga e consumo do processador e da placa de vídeo seguem
  atualizando a cada segundo, sem nenhuma folga nova nas
  proteções do teste de stress.
- Em computador com vídeo integrado Intel (o vídeo que vem
  dentro do processador), a memória reservada para o vídeo
  agora aparece como reservada do sistema, e não como se
  fosse memória de placa de vídeo dedicada.

**Sensores da CPU lidos uma vez por segundo, sem repetir a mesma conta**
- A cada segundo, o programa lia a temperatura, a carga e o
  consumo do processador várias vezes seguidas, uma para cada
  parte da tela que usa esses números. Agora ele lê uma vez
  e distribui o mesmo resultado para todas: menos trabalho
  repetido, com os mesmos números de antes.
- O consumo da placa de vídeo NVIDIA também era consultado
  várias vezes no mesmo segundo; agora a mesma leitura vale
  para todos os lugares da tela naquele instante.

**Páginas que abrem na hora e painel de sensores mais leve**
- As páginas Meu notebook, Discos e Energia guardam a
  leitura por alguns minutos: voltar a uma delas nesse
  intervalo mostra a leitura já feita na hora, sem esperar
  a coleta demorada do Windows de novo. O botão ATUALIZAR
  de cada página continua buscando a leitura do momento.
- O painel de sensores só avisa a tela quando o valor
  exibido muda de verdade; antes ele avisava todas as
  linhas a cada segundo, mesmo sem nada mudar, o que
  pesava no programa sem necessidade.

**Reversão da atualização mais segura**
- Se uma atualização precisasse ser desfeita, o programa
  parava a versão nova para restaurar a anterior. Se a
  versão nova fechasse sozinha bem nessa hora, a reversão
  podia abortar no meio do caminho. Agora esse fechamento
  é tratado como o resultado esperado, e a restauração
  segue normalmente.
- E se a versão nova continuasse rodando mesmo depois do
  pedido de parada, a reversão agora espera e não mexe em
  nenhum arquivo enquanto ela estiver aberta — tenta de
  novo numa próxima abertura, sem risco de misturar as
  versões.

**Checklist honesto no teto, rede sem nome no relatório e limpeza que não finge**
- Quando a contagem de erros de hardware batia no limite
  de leitura (1.000), a lista de verificação da tela
  inicial mostrava o número como se fosse exato. Agora
  mostra "1000+", deixando claro que pode haver mais.
- O relatório exportado não leva mais o nome do
  adaptador de rede (aquele nome que dá para renomear no
  Windows e pode identificar a pessoa ou a casa): fica só
  o tipo da conexão e a velocidade. Na tela do programa,
  o nome continua aparecendo normalmente.
- Ao limpar o histórico, se a cópia de segurança interna
  não pudesse ser apagada, o programa dizia que limpou
  mesmo assim — e os dados apagados continuavam
  recuperáveis dessa cópia. Agora a limpeza avisa que
  não foi possível concluir, para tentar de novo.

**Overlay sem valor congelado, instalação sem texto cru e privacidade reforçada**
- Se um sensor da placa de vídeo parava de atualizar, o
  overlay podia mostrar o valor congelado para sempre.
  Agora ele só usa leitura recente; sem leitura recente,
  mostra ausência, como o restante do programa.
- Quando a instalação de um programa falhava por um
  motivo desconhecido, a tela mostrava um código estranho
  e uma frase crua em inglês da ferramenta do Windows.
  Agora mostra uma frase simples em português; o detalhe
  técnico fica só no registro interno do programa.
- O filtro que protege o relatório e o registro interno
  de dados pessoais cobria dois formatos a menos: o
  endereço de rede escrito com pontos (formato de
  equipamentos de rede) e o número de série escrito com
  espaço depois da palavra "serial". Os dois agora são
  omitidos como os demais.

**Recomendação que não some mais, limitadores em português e restauração honesta**
- Se o aviso mais recente era da mesma área de um erro
  recente, a recomendação de aviso sumia inteira — mesmo
  havendo outro aviso, de outra área, para revisar. Agora
  o aviso de outra área aparece normalmente.
- Os limitadores de desempenho da placa de vídeo que
  apareciam em inglês (nos detalhes da GPU, no overlay e
  no painel) agora estão em português.
- O botão "Restaurar originais" da otimização anunciava
  todos os ajustes como restaurados, até os que nunca
  foram alterados. Agora só conta o que foi de fato
  alterado e restaurado.

**Números impossíveis não aparecem mais, e proteções novas nos bastidores**
- Tamanho negativo de arquivo não aparece mais como
  número negativo: vira "0 B". Contagem de erros de
  hardware negativa (valor impossível) vira 0.
- Alerta de disco crítico com título faltando não
  corre mais o risco de travar: usa "disco sem nome".
- A barrinha de progresso da instalação de programas
  fica sempre entre 0% e 100%, mesmo se a conta passar.
- Os argumentos extras de lançamento de jogos (como
  -novid e +fps_max) ganharam testes completos: um
  argumento parecido não é confundido com o certo, e
  o texto que a pessoa digitou nunca é reescrito.

**Arquivo da análise de gargalo mais honesto e gráfico inicial que explica o silêncio**
- No arquivo CSV da análise de gargalo, linha sem leitura
  completa de placa de vídeo e processador não diz mais
  que "nada estava no limite": diz "leitura parcial".
- A primeira coluna desse arquivo agora se chama
  "amostra" (é a ordem da leitura, não o segundo exato).
- Quando o gráfico da tela inicial ainda não tem leitura,
  ele diz se está coletando ou se está sem leitura naquela
  medida, em vez de mostrar só um traço sem explicação.

**Visão geral e Sistema sem silêncio, e menos trabalho à toa**
- Quando a placa de vídeo ou a unidade C: não são
  encontradas, a tela inicial diz isso na linha do
  componente, em vez de a linha simplesmente sumir.
- Na página Sistema, seção que o Windows não conseguiu
  informar (sistema, processador, placa de vídeo ou
  disco) mostra a explicação dentro da própria seção,
  em vez de abrir vazia.
- A análise de gargalo não gasta leitura a cada segundo
  quando a página está fechada e nenhuma análise está
  rodando: o programa fica mais leve nas outras telas.

**Fabricante da memória e ajustes sempre atuais**
- O fabricante da memória aparece com a escrita certa
  da marca (Kingston, Samsung, Corsair) mesmo quando a
  placa-mãe entrega o nome todo em letras maiúsculas —
  a mesma correção que a placa-mãe já tinha recebido.
- A página de otimização relê o estado dos ajustes do
  Windows toda vez que é aberta: se algo mudou por fora
  com o programa aberto, o interruptor mostra o estado
  verdadeiro, em vez do estado da primeira abertura.

**Bateria e disco com números consistentes entre as páginas**
- A leitura resumida da bateria (alertas, histórico e
  Meu notebook) usa as mesmas réguas da página de
  Energia: valor de sensor impossível (capacidade
  gigante ou carga de 255%) vira "sem leitura", não
  desgaste inventado nem carga impossível.
- A capacidade do disco é a mesma em todas as páginas:
  o tamanho de fábrica (480 GB, por exemplo) aparece
  igual em Sistema, Saúde e Meu notebook, em vez de um
  número menor que parecia outro disco.

**Máquina antiga identificada e modo Low sem atalho escondido**
- A placa de vídeo integrada antiga (HD Graphics dos
  processadores Sandy Bridge) mostra o DirectX dela
  também quando o programa do fabricante só diz o nome
  genérico: a identificação usa o código da placa.
- Na página inicial, o clock da placa de vídeo aparece
  também em placas AMD e Intel, não só em NVIDIA: a
  leitura usa o mesmo caminho do overlay.
- No modo Low (o simples), a tela inicial não oferece
  mais o botão que levava à otimização avançada, o
  aviso de sensor fica só com a explicação (sem botão
  de corrigir que pede administrador) e a página
  Relatório não abre nem inclui as áreas avançadas
  (jogo e overclock) — elas seguem no modo completo.

**Correções de honestidade da auditoria completa (20 frentes)**
- Com duas placas de vídeo iguais no mesmo PC, a ficha
  não copia mais a memória e os sensores da primeira
  para a segunda: sem como saber qual é qual, o campo
  fica sem leitura em vez de mostrar dado da outra placa.
- Carga e consumo da placa de vídeo vindos de sensor
  parado (leitura congelada) não aparecem mais como se
  estivessem ao vivo: sem leitura nova, viram ausência,
  igual à temperatura já fazia.
- O status da página Relatório era lido duas vezes pelo
  Narrador; agora cada exportação anuncia uma vez só.
- Se algo falhasse ao juntar o pacote "tudo de uma vez"
  (não só erro de gravação), o programa podia fechar ou
  ficar sem resposta; agora ele explica a falha na tela
  e continua aberto.
- A "Tela" do Meu notebook não usa mais a maior
  resolução ligada quando há mais de uma saída de vídeo:
  ela podia ser a do monitor externo. Sem prova da tela
  interna, o campo fica sem leitura em vez de errado.

**Máquina antiga mais bem identificada (relatório de usuário real)**
- Fabricante que a BIOS entrega em caixa alta ("INTEL")
  aparece na caixa certa ("Intel"), como no resto do
  programa.
- Placa de vídeo integrada antiga sem leitura do nível
  de recurso (caso da HD Graphics do Core i5-2500)
  mostra o DirectX de referência dela, rotulado
  "(referência)" — em vez de um traço sem explicação.

**Modo Low mais simples de verdade (a partir da sua avaliação)**
- A página inicial do Low não é mais o painel completo:
  somem o gráfico de temperatura, o painel de
  desempenho e a tabela técnica de componentes. Ficam
  a pergunta "Está tudo bem com o meu PC?", a resposta
  e a verificação de saúde.
- O aviso do Low na barra lateral virou uma frase
  curta, sem quebrar palavra por palavra.
- Os mini-sensores do rodapé da lateral (CPU/GPU e
  "teste parado") não aparecem no Low.

**Nova página Relatório: tudo para exportar em um lugar só**
- A navegação ganhou a página Relatório: um botão
  principal grande exporta o relatório completo do PC,
  com a explicação simples de enviar o arquivo para quem
  está te ajudando. O relatório continua anonimizado.
- "Exportar tudo de uma vez" junta em um arquivo zip só
  o que já existe (relatório, histórico, sessões,
  resumo do episódio, preferências e resumo do
  notebook); o que ainda não existe fica de fora e é
  avisado no fim — nada de arquivo vazio.
- Abaixo, os exports um por um abrem a página de cada
  um; os botões nas páginas de origem continuam lá.
- No modo Low, a página aparece como "Relatório", entre
  as principais, e a busca (Ctrl+K) também a encontra.

**Monitor e soquete honestos em máquina antiga (relatório de usuário real)**
- Se o Windows não entrega os dados do monitor (EDID) numa
  máquina, a seção Monitor mostra "Não identificado" em vez
  de um erro — na tela e no relatório exportado.
- Soquete genérico da BIOS ("SOCKET 0") não aparece mais
  como se fosse o soquete da placa; soquete de verdade
  (LGA1155, AM4) continua aparecendo.

**Modo Low completo na busca, no início e na primeira abertura**
- Busca (Ctrl+K) no Low só encontra as páginas do
  essencial, já com os nomes fáceis — ferramenta avançada
  não aparece nem procurando pelo nome dela.
- A página inicial do Low abre com a pergunta "Está tudo
  bem com o meu PC?" e a resposta em linguagem comum,
  vinda da verificação de saúde do painel.
- Na primeira abertura, um cartão pergunta como você
  prefere usar o programa — simples (Low) ou completo —
  e lembra a escolha; dá para trocar depois em Ajustes.

**Modo Low (começo): apresentação simples para quem está começando**
- Novo modo Low (em Ajustes, na página de Histórico): para
  quem está no primeiro PC, a navegação mostra só o
  essencial, com nomes fáceis — Minha máquina, Meu
  computador, Temperatura, Saúde, Jogos — e as ferramentas
  avançadas (teste de esforço, overclock, drivers e
  outras) ficam no modo completo, com aviso na lateral.
- Desligado por padrão e lembrado entre sessões; o modo
  completo continua sendo o padrão. É só apresentação:
  coleta e leituras não mudam.

**Gráfico e discos sem número inventado**
- Gráfico do painel: escala sem faixa válida não gera
  mais coordenada inválida (NaN) — o ponto cai na base,
  como já acontecia com leitura sem valor.
- Discos: unidade sem total legível mostra "—" também
  no percentual usado, em vez de "0 %" como se estivesse
  vazia de verdade.

**Relógio sem acusação de registro do futuro**
- Evento de relógio datado no futuro (relógio errado ou
  arquivo editado) agora é só contado como evidência e
  fica fora da conta de saltos: não gera mais indício de
  problema de relógio por um registro que ainda nem
  aconteceu, na mesma régua dos demais diagnósticos.

**Sensores e discos sem número incoerente**
- Sensores: os tipos restantes (fator, tempo, ruído e
  condutividade) ganharam a mesma régua de plausibilidade
  dos demais — valor absurdo do sensor vira ausência,
  não número na tela nem no histórico.
- Discos: unidade com leitura incoerente (livre maior que
  o total) não mostra mais espaço usado negativo, e
  unidade sem total legível mostra "—" em vez de
  "0 B usados" como se estivesse vazia de verdade.

**Tela do notebook certa e leituras sem número inventado**
- Meu notebook: a "Tela" agora vem do painel interno da
  máquina (identificado pela conexão/EDID), com a resolução
  nativa dele — a resolução do monitor externo ligado não
  aparece mais como se fosse a tela do notebook. Sem essa
  identificação, vale a leitura anterior.
- Otimizador: programa cuja memória o Windows não deixou
  ler (processo elevado ou de outro usuário) mostra "—"
  em vez de "0 MB" como se não usasse nada.
- Placa de vídeo (NVIDIA): consumo e limite de energia dos
  extras ao vivo passam pela mesma régua de plausibilidade
  do restante da ficha — valor absurdo do driver vira
  ausência, não número na tela.

**Identificação e nomes fiéis ao que a tela mostra**
- Página Sistema: a resolução não inventa mais taxa de
  atualização — quando o Windows só diz "padrão" (1 Hz), a
  tela mostra só a resolução, sem "1 Hz" como medição.
- Discos: horas ligado, erros e ciclos com teto de
  plausibilidade — código de "não suportado" do driver não
  vira mais bilhões de horas/erros no cartão de saúde; e o
  título do disco na página Sistema nunca nasce vazio.
- Drivers: adaptador de vídeo virtual/remoto (Parsec,
  spacedesk) não aparece mais como placa fantasma na lista.
- Placa de vídeo: o que vem do banco de especificações de
  fábrica (chip, processo, fillrates) agora diz
  "(referência)"; o que é medido da sua placa segue sem selo.
- Acessibilidade: listas do Maker anunciadas como seriais
  (não "da placa-mãe"), chips do Bench e do teste de
  estresse com o significado certo, opção "Desligado" em
  português e limite de energia do OC sem valor fictício
  antes da leitura da placa.

**Identificação honesta em disco, CPU, GPU e USB**
- Cartão de saúde do disco: sem a resposta da API de
  armazenamento, o barramento não é mais o código cru do
  Windows ("IDE"/"SCSI") — vale o que dá para provar (USB,
  NVMe) e o resto fica sem rótulo em vez de errado.
- Página Sistema: versão da BIOS com texto de preenchimento
  ("Default string") não aparece mais como versão; núcleos e
  threads sem leitura mostram "—", não "0".
- Placa de vídeo: o DirectX exibido segue o nível real da
  placa (nada de "DirectX 12" em placa de nível 11.1) e a
  revisão do chip vem rotulada como código técnico.
- Meu notebook/Meu PC: nome da controladora USB limpo e em
  português ("Intel USB 3.20 controladora USB"), sem o nome
  cru do driver em inglês.
- Drivers do Windows Update: tamanho pelo formatador único
  do programa (300 KB não vira mais "0 MB").
- Histórico: o cartão da sessão de sensores mostra o estado
  real ao abrir a página (gravando, parada ou nenhuma), sem
  afirmar "nenhuma sessão" antes de conferir.

**Monitor com nome de verdade**
- A página Sistema ganha a seção Monitor: nome do monitor
  ligado (marca e modelo do EDID, via WmiMonitorID), fabricante
  e ano de fabricação — antes o app não identificava o monitor
  em nenhuma página, só mostrava a resolução da placa de vídeo.
- Monitor desligado ou histórico não aparece; o número de série
  do monitor não é lido nem exibido, como nos demais seriais.

**Identificação amigável e estados que não inventam**
- Placa-mãe na aba Drivers e no guia de OC com o mesmo nome da
  página Sistema: marca comercial, sem razão social nem texto de
  preenchimento; fornecedor dos drivers também como marca.
- Localização da placa de vídeo traduzida ("Barramento PCI 1,
  dispositivo 0, função 0"); sensores com nome em português
  ("Pacote da CPU", "Ponto mais quente da GPU", "Núcleo 1",
  "Ventoinha 2") sem mudar a identificação interna.
- Tipo de unidade sem inglês cru: disco RAM e "Tipo não
  identificado" nos cartões de armazenamento.
- Nada inventado antes da leitura: o marcador de gargalo não
  nasce em "equilibrado", a página de OC abre "Detectando a
  placa de vídeo…", a lista de programas e o cartão Saúde do PC
  mostram que estão lendo (e explicam a falha), e as unidades
  mostram "Lendo as unidades…".

**Identificação sem placeholder e estados de leitura honestos**
- Página Sistema: modelo, nome/versão do produto, família, SKU e
  serial da placa-mãe usam a mesma régua do Meu notebook —
  "Unknown", "Not Applicable", "System Serial Number" e versão
  pura não aparecem mais como identidade da máquina.
- Placa de vídeo: fabricante fora da tabela (VMware, QEMU etc.)
  vira "Não identificado", sem hexadecimal como nome; CPU/GPU
  sem nome ganham cabeçalho honesto em vez de título vazio.
- Limpeza USB: dispositivo sem nome não mostra mais o
  identificador interno (que carrega o serial do aparelho) e a
  classe aparece traduzida ("Portas seriais", "Dispositivo USB").
- Saúde do disco: serial e firmware de preenchimento somem do
  cartão; cartão de unidade sem o sufixo do Windows
  ("ATA Device") no modelo do disco.
- Rede: tipo do adaptador sem nome cru em inglês — PPP vira
  "Discada/VPN (PPP)", dados móveis e túnel ganham nome, e o
  restante vira "Outro tipo de conexão".
- Estados de leitura: Maker não afirma "nenhuma placa" durante
  a varredura; Sistema mostra "Detectando…" e explica a falha
  no corpo da página; jogos dizem "buscando" enquanto a API não
  responde (sem declarar dados reais antes da hora); histórico
  de OC, integração (conectando/procurando) e gargalo
  ("Aguardando jogo") explicam o estado inicial.

**Menos código técnico na tela e vazios que se explicam**
- Placa de vídeo: limitador desconhecido do PerfCap não mostra mais
  hexadecimal ("Outro limitador", sem código) e o ID PCI aparece
  rotulado como detalhe técnico.
- Discos: número de série e firmware de preenchimento da BIOS
  ("To be filled by O.E.M.") somem, com a mesma régua da placa-mãe
  e da memória; bateria com fabricante/modelo de preenchimento
  também não mostra texto falso.
- Tipo de memória fora da tabela vira "—" (sem leitura), em vez do
  rótulo genérico repetido em cada módulo.
- Histórico: o resumo usa o nome da categoria como está no botão
  ("diagnósticos", "otimizações"), sem o código interno sem acento.
- Estados que faltavam: históricos de GPU, ray tracing, simulação,
  memória e disco explicam "Nenhum resultado ainda."; o cartão de
  drivers instalados explica inventário vazio; a página de USB e
  portas COM mostra "Procurando…" durante a varredura e não exibe
  mais o identificador cru do Windows sob o nome do dispositivo.

**Identificação de hardware honesta e estados que faltavam na tela**
- Página da placa de vídeo com o nome limpo, sem "(R)"/"(TM)", como
  as outras páginas já mostravam; fabricante Clevo reconhecido
  (base de notebooks vendidos no Brasil) e fabricante desconhecido
  sem código hexadecimal na tela.
- Memória: serial e part number de preenchimento da BIOS
  ("00000000", "XXXXXXXX") viram "sem leitura"; fabricante com
  código desconhecido não aparece mais como hexadecimal.
- Soquete da CPU: genérico some e CPU soldada de notebook é dita
  como soldada (BGA), em vez do código do pacote.
- Foco de teclado visível também nos botões de contorno; página da
  placa de vídeo sem leitura explica o estado; Histórico explica
  recomendações e comparações vazias; página Otimiza mostra
  "Lendo os ajustes…" em vez de ajustes desligados durante a
  leitura inicial.

**Formato e tipo da memória identificados pela tabela oficial**
- Formato do módulo de RAM segue a tabela oficial do Windows:
  SRIMM e SSMP com o nome certo (antes saíam trocados) e memória
  soldada de notebook aparece como BGA/FPBGA (soldada), em vez
  do genérico "Outro".
- Tipo de RAM reconhece também HBM3, além de LPDDR/HBM já
  identificados na versão anterior.

**Interface do disco, memória soldada e cancelamento honestos**
- Página Sistema não chama mais disco NVMe de "SCSI": a interface
  vem do barramento real que o Windows reporta (NVMe, SATA, USB),
  com o nome do aparelho como apoio quando a leitura completa
  não está disponível.
- Memória soldada de notebook ganha nome: LPDDR, LPDDR2, LPDDR3
  e LPDDR4 (e HBM/HBM2) deixam de aparecer como "Desconhecido".
- Cancelar uma operação externa não perde mais a prova de que o
  processo encerrou: quem cancela recebe a confirmação junto do
  cancelamento, e o texto só afirma "encerrado" com essa prova.

**Identificação de hardware com nome amigável**
- Fabricante da CPU sem a string crua do processador (Intel/AMD em
  vez de GenuineIntel/AuthenticAMD); fabricante da RAM traduz o
  código do fabricante quando conhecido (Samsung, SK hynix,
  Micron, Kingston) e mantém o texto original quando não conhece.
- Placa-mãe e BIOS sem texto de preenchimento do fabricante
  ("To be filled by O.E.M.", "Default string", versão pura como
  modelo) e com a marca como a pessoa conhece (ASUS, HP, MSI).
- Nome do disco sem o sufixo técnico do Windows ("ATA Device",
  "SCSI Disk Device") no cartão de discos, na página Sistema e
  no cartão Meu notebook.
- CPU e GPU com nome limpo também fora do Dashboard: CPU resumida
  como no painel e GPU sem "(R)"/"(TM)", com a marca preservada.
- Leitura USB do Meu notebook honesta no limite: com mais de 64
  aparelhos, a contagem mostra "64+" e explica o limite em vez
  de afirmar um número exato; ausência de USB-C é dita com a
  ressalva quando a leitura parou no limite.

**Afirmações só com leitura, foco e alertas no lugar certo**
- Rede: servidor que bloqueia ping não vira mais perda de 50% nem
  veredito RUIM; gargalo só afirma "nada no limite" com carga de
  GPU e CPU lidas; sem índice de equilíbrio o marcador some em vez
  de ficar no centro; ECC sem largura informada não é "Não"; salto
  de relógio/potência mostra direção, sem número negativo cru.
- Leitor de tela: preset do overlay e tema anunciam o nome certo;
  download da atualização anuncia uma vez só; Esc da busca e parar
  a sessão devolvem o foco ao lugar certo; alerta urgente tem
  canal assertivo próprio, sem ser sobrescrito por progresso.
- Caixa-preta da sessão força o disco a cada linha; cópias de
  configurações corrompidas ganham poda e teto; diagnóstico de
  iluminação sem caminho com nome de usuário nem id de aparelho;
  temporário de bench em unidade removível é recolhido; PNG do
  cartão gravado sem truncar o anterior.

**Afirmações só com leitura que sustenta, anúncios completos**
- Kernel-Power 41 sem campos legíveis não vira mais "corte sem
  tela azul": indício próprio, sem concluir energia.
- Sessão sem leitura de temperatura não afirma "sem aquecimento
  prévio"; PerfCap nomeia todos os limitadores NVML e bit
  desconhecido não vira "Nenhum".
- Jogos: GPU/CPU fora da tabela não ganham índice inventado — sem
  estimativa local, dito na página, equilíbrio honesto. Erro de
  busca de FPS cancelada não sobrescreve a nova.
- Leitor de tela: stress anuncia início, marcos e desfecho mesmo
  fora da página; gravar sessão foca o MARCADOR e parar foca
  EXPORTAR; auditoria de energia, evidência de tela azul, busca de
  backups, preset de argumento, programa auxiliar e busca de jogos
  vazia ganham retorno audível.
- Última linha do winget/pnputil saneada antes da tela e plano de
  energia personalizado sem GUID no pacote anonimizado.

**Temporários, fechamento e anúncios**
- Pastas temporárias próprias antigas (bench, drivers, SDK) são
  recolhidas na abertura, com 2 dias de idade mínima e sem tocar
  pasta alheia; antes acumulavam para sempre após fechamento/crash.
- Coleta de abertura terminando depois de fechar não religa mais
  subsistemas nem escreve na janela fechada.
- Leitor de tela: Ctrl+K, checklist de energia e atualização
  anunciam cada fato uma vez só; o download da atualização anuncia
  início e marcos; o botão PARAR de Drivers/Maker recebe o foco de
  quem acionou pelo teclado.
- Erro na tela não vaza sobrenome com espaço do caminho do usuário.
- Veredito só com leitura que sustenta: disco sem dado de saúde não
  é mais "SAUDÁVEL", driver NVIDIA sem versão legível não afirma
  estar atualizado e prontidão de despejo com paginação desconhecida
  ganha ressalva. Id de histórico importado fora do formato é
  rejeitado.

**Correções da validação em notebook real**
- Meu notebook mostra o nome comercial do modelo (ex.: IdeaPad
  Gaming 3) em vez do código curto da BIOS, e display virtual
  (MS Idd Device) não aparece mais como placa de vídeo.
- Canais de RAM por controladora (Intel Controller0/1 são canais
  diferentes) e saúde de NVMe interno sem leitura com explicação
  própria, sem texto de pendrive.
- USB: aparelho final na classe de hubs vira "nó hub/composite do
  aparelho"; hub de verdade continua hub. CSV de gargalo sem FPS
  não afirma limitador (SemJogo/SemSensor) e o resumo de sensores
  explica temperatura de CPU sem leitura.

**Anúncios, prazos e afirmações com prova**
- Leitor de tela: cada desfecho é anunciado uma vez só (antes,
  histórico/notebook/diagnóstico/sessão anunciavam em dobro, e o
  status da gravação inundava a cada amostra).
- Varredura de superfície cancelada ou rápida não afirma mais
  disco limpo: selo INCOMPLETO e veredito só da parte lida.
- Comparação com relatório de outro PC: arquivo adulterado não
  inverte mais o veredito; log também redige IPv6 e MAC sem
  separador.
- Download que estoura o prazo diz "demorou demais", não
  "cancelado". Sentinela só afirma CSV guardado se gravou; bench
  de disco só afirma arquivo apagado com prova; ajustes do jogo
  só são "desfeitos" depois de desfazer de verdade.
- Contagem de erros exatamente no teto não vira "1000+", e
  textos com contagem 1 usam o singular.

**Backup, temporários e página de jogos**
- Backup geral de drivers ganha pasta única por execução (antes dois
  backups no mesmo minuto se misturavam) e marcador
  BACKUP-INCOMPLETO.txt que só sai quando a exportação termina bem:
  backup parcial continua identificado na pasta.
- Pastas temporárias do instalador de driver de sucesso são varridas
  por idade (2 dias) antes do próximo download, sem tocar pasta
  alheia nem recente.
- Página de jogos: busca sem resultado explica em vez de mostrar a
  grade vazia muda, e salvar/remover a chave da API confirma na tela
  (falha ao salvar também é dita).

**Correções de leitura e comportamento**
- Alerta de ventoinha sem leitura de carga/temperatura não inventa
  mais "0% a 0 °C" (nem no histórico). Contagens que batem no teto
  de leitura aparecem como piso ("100+ erros"), e erro de leitura
  não vira "0 / 0". Importar preferências avisa perfis que ficaram
  de fora pelo limite de 1.000. PARAR no Maker/drivers não apaga o
  veredito já concluído e o cancelamento é anunciado; diário de
  restauração do jogo preserva pendência antiga; backup de
  inicialização sumido não é mais "restaurado" em silêncio.
- Revarredura USB preserva seleção e foco do teclado; PARAR a
  instalação de apps não afirma "não instalado" sem prova; os três
  diagnósticos da aba OC não disputam mais o mesmo resumo; variação
  do painel usa o tempo real coletado e a referência do bench não
  inventa núcleos com SMT.
- Instalador de driver que falha ou é cancelado não deixa mais
  arquivo grande acumulando na pasta temporária. Ao jogar, o perfil
  acompanha o processo certo do jogo (não o launcher/anti-cheat) e
  a prioridade só vai para ele. Timeout de programa externo só diz
  "encerrado" quando o encerramento foi confirmado.
- Painel inicial atualiza os números sem derrubar o foco do
  teclado; seleção de aplicativos trava durante a instalação (a
  fila não muda no meio); e o foco ganha destino ao terminar
  restaurar inicialização, checklist de energia e remover
  programa auxiliar.
- Comparações a partir de zero sem veredito falso: perda 0% que vira
  50% aparece como piora (sem percentual inventado) e 0% contra 50%
  no outro PC não é mais "praticamente igual". Importação de
  histórico conta só o que o teto de 1.000 retém e avisa o que sai;
  CSV de sessão com lixo não vira amostra vazia nem perde o
  marcador; exportação de preferências avisa perfis omitidos.
- Windows Update: sucesso com erros não é mais "concluída", download
  com erro não instala subconjunto e a lista fica para tentar de
  novo. Falha antes da troca da atualização não reverte mais para
  versão ainda mais antiga. Cancelar a verificação diz a fase real
  e o plural de contagem 1 foi corrigido nos textos restantes.
- Diagnóstico de desligamentos: o salto de relógio ao despertar do
  sono não é mais acusado como salto para trás (sinal corrigido);
  durações não voltam a zero na hora cheia nem ficam negativas com
  ajuste de relógio; veredito pelo número exibido também no RT, no
  gargalo e nas fronteiras de tempo/desgaste de bateria.
- Serviços locais/remotos gotejando resposta não prendem mais a
  operação sem prazo (HTTP, OpenRGB); varreduras Maker/USB com teto
  e fora da janela, sem engasgar a interface.
- Veredito pelo número exibido também em rede, Meu notebook, cartão
  de jogo, experimento de energia e comparação de histórico: nada de
  "Latência alta (80 ms)" nem selo FRACO com 60 FPS na tela.
- Falha ao salvar o histórico não diverge mais memória do disco;
  PARAR vale entre pacotes na restauração serial e na varredura fina
  de disco; o launcher acompanha o executável exato do jogo sem
  aprender launcher/anti-cheat como perfil; iluminação não
  reconecta depois de fechar a janela.
- Evidência de USB-C não conta mais dispositivo fantasma (dock que
  já foi plugado um dia) e os vereditos de bateria e disco seguem o
  número exibido na tela (50% não vem mais com veredito de faixa
  abaixo de 50).
- Retry da troca da atualização com teto e espera honesta, e o
  watchdog do stress arma antes das cargas.

**Meu notebook**
- Polimento da página: capacidade só com teste pertinente feito
  (disco sozinho não afirma multitarefa/edição), superaquecimento do
  stress vira limite mesmo sem benchmark, marca sem duplicação
  (Positivo/LG/Gigabyte), iGPU moderna reconhecida, tela e disco só
  do hardware físico e estados inicial/de erro sem botão morto.
- A página ganhou a seção USB e USB-C: barramentos detectados pela
  geração declarada das controladoras, evidência de porta USB-C pelo
  gerenciador do firmware (UCSI) quando ele existe, hubs e aparelhos
  USB conectados agora. O Windows não expõe quantos conectores
  físicos a máquina tem nem o formato das portas comuns, e a seção
  diz isso em vez de chutar um número.
- Nova página Meu notebook: modelo detectado pelo Windows (sem
  número de série), configuração, limites e capacidades a partir
  dos testes já feitos no Reset e busca do mesmo modelo no
  Mercado Livre, Amazon Brasil, KaBuM! e Pichau, sem link de
  afiliado e com aviso de que o mesmo modelo é vendido com
  configurações diferentes. Dá para copiar um resumo ou salvar
  o cartão como imagem para recomendar a um amigo. Sem testes
  feitos, nenhuma capacidade é afirmada; em PC de mesa a página
  avisa que a visualização é para notebooks.

**Primeira publicação deste fork**
- Este é o fork de Gabriel do RESET EXPLODE, projeto original de Gustavo
  (github.com/GustavoReset/ResetExplode), sob a mesma licença MIT. Esta
  publicação reúne a modernização feita no fork: base modular testada,
  acessibilidade (leitor de tela, teclado, alto contraste), histórico e
  recomendações, privacidade do relatório e distribuição verificável.
- O binário não tem assinatura digital paga, então o SmartScreen pode
  avisar na primeira abertura. Confira o download com o `SHA256SUMS.txt`
  desta release (`Get-FileHash` no PowerShell); o `sbom.spdx.json` lista
  os componentes e a atestação do GitHub prova a origem do build.
- Temperatura e consumo da CPU usam o driver PawnIO: o app abre sem
  administrador e explica o que falta; o botão CORRIGIR faz a ação do
  caso (reabrir como administrador, ou instalar o PawnIO com confirmação
  e pedir para fechar e abrir o programa). Nada é instalado sem você pedir.
- O executável x86 é experimental: sensores de CPU, ray tracing e
  iluminação Corsair podem não estar disponíveis em 32 bits.
- **Qual arquivo baixar:** para Windows 10/11 de 64 bits, o
  `ResetExplode.zip` (executável + LEIA-ME, LICENSE, avisos de
  terceiros, PRIVACY e SECURITY). O `ResetExplode-x86.zip` é só para
  Windows de 32 bits. Os executáveis avulsos vão sem os documentos;
  `SHA256SUMS.txt` e `sbom.spdx.json` são downloads separados da mesma
  release, para conferir o que você baixou.

**Honestidade de leitura e consentimento**
- Gargalo sem nenhum sensor respondendo diz "sem leitura de
  sensores" em vez de "nada no limite"; sessão de gargalo só dá
  veredito com amostras suficientes de jogo e sensor, mostrando a
  cobertura. Zero deixou de ser exibido como medição no overlay e
  nos benchmarks (1% low sem leitura vira "—"), e o 1% low ao vivo
  só aparece com amostra suficiente.
- VRAM do painel usa a mesma leitura do overlay também em GPU AMD.
- Extras da GPU NVIDIA (utilização, P-state, PCIe, consumo) com
  leitura implausível também viram ausência, e a janela não trava
  mais ao varrer USB/COM, fechar programa que prende porta, limpar
  o cache da Arduino IDE nem ao digitar argumentos extras do jogo
  (salvamento agrupado, sem perder o texto ao fechar).
- Arquivo de dados como link (configurações, histórico, cache, log,
  diário da sessão, CSV da sentinela, DLL do Corsair) também não
  recebe gravação: nada para no alvo do link.
- As subpastas de dados (backup de inicialização, drivers seriais e
  atualização) atrás de link também são recusadas: nada grava no
  alvo, e restaurar não traz arquivo de lá.
- Apagar pasta temporária do programa não atravessa mais junção ou
  atalho interno (o alvo fica intacto), a DLL do Corsair conferida
  não pode ser trocada antes de carregar, a pasta de dados atrás de
  link é recusada em vez de gravar fora dela, e assumir/devolver o
  controle da iluminação não congela mais a janela.
- Mais leituras implausíveis viram "sem leitura": temperatura
  negativa, dados/taxa negativos, clock/consumo/ventoinha gigantes,
  métrica de histórico negativa ou astronômica e sentinela de
  bateria (milhões de Wh/ciclos) não aparecem nem decidem. A aba
  Maker não congela mais ao abrir/plugar placa, fechar programa que
  prende porta e limpar cache não rodam no meio da instalação da
  Arduino IDE, abrir o OpenRGB com duplo clique não abre dois
  servidores, atalho auxiliar do jogo só abre com alvo .exe local
  sem argumentos embutidos e varredura do registro com entradas
  demais é recusada antes de prender a janela.
- Leitura implausível de sensor vira "sem leitura" em vez de medição:
  temperatura sentinela de placa-mãe (255 °C), carga/controle fora de
  0-100%, ventoinha negativa, VRAM usada acima do total, carga de
  bateria acima de 100% e FPS de rajada de carregamento não aparecem
  nem decidem diagnóstico. Falha ao assumir o controle da iluminação
  devolve os dispositivos já adquiridos e avisa, sem travar o resto.
- Restaurar drivers seriais e programas de inicialização só devolve
  o que a confirmação lista, item a item; download do SDK Corsair
  com as mesmas travas de porta/release do atualizador.
- Busca de sensores e jogos sem diferenciar acento ("nucleo" acha
  "Núcleo", "tensao" acha a categoria Tensão) e busca sem resultado
  agora explica na tela em vez de mostrar a tabela vazia em silêncio.
- DDU e instalador de driver de vídeo são reconferidos (hash e
  assinatura) no instante de abrir, depois de qualquer confirmação
  ou ponto de restauração; com o programa aberto como administrador,
  a confirmação avisa que eles herdarão administrador sem a tela do
  Windows mostrar o publicador.
- Iluminação OpenRGB não trava mais a janela se o servidor parar de
  responder: as cores vão por uma fila em segundo plano e só a
  última de cada dispositivo é enviada.

**Banco de placas de vídeo antigas e variantes**
- A página Placa de vídeo agora reconhece também placas mais antigas:
  AMD RX 400/500 (incluindo a RX 570), RX Vega, RX 5000/6000, NVIDIA
  GTX 900/1000/1600, RTX 2000/3000 e Intel Arc A380–A770, com chip,
  arquitetura, processo, shaders, ROPs/TMUs, memória, clocks de
  referência, TDP e lançamento. Quando o mesmo código de hardware cobre
  vários modelos (ex.: RX 470/480/570/580/590), o modelo é confirmado
  pelo nome; sem confirmação, o programa prefere dizer que a placa está
  fora do banco a mostrar especificação de outra placa.
- A página Sistema não mostra mais a memória de vídeo limitada a 4 GB
  do WMI; o total real continua na página Placa de vídeo.
- O driver AMD das RX 400/500 e RX Vega também é procurado na página
  oficial do modelo.
- Polimentos da validação: sensor de CPU sem leitura não aparece mais
  como 0, "False" virou "Não", apps não vêm pré-selecionados, o selo do
  ajuste não sobrepõe o título, controles de OC contidos nascem
  desabilitados e a página de gargalo aguarda um jogo antes de
  diagnosticar.

**Limpeza profunda de driver com DDU guiado**
- Na página de Drivers, um assistente guia a limpeza profunda com o
  DDU (Display Driver Uninstaller, da Wagnardsoft) quando a
  desinstalação normal falha ou ao trocar de marca de placa. O DDU
  não vem dentro do RESET EXPLODE e o programa não baixa o DDU por
  você: ele abre a página oficial, confere o preparo (driver novo
  baixado antes, backup/ponto de restauração, chave do BitLocker e
  senha, internet desconectada, modo de segurança) e a assinatura do
  executável que você baixou e extraiu, orienta a limpeza e a
  reinstalação e registra o passo no histórico, sem caminho do seu PC.

**Atualização automática, sem script**
- O programa confere a release oficial no máximo uma vez por dia ao
  abrir (desligável na página de Histórico), avisa se houver versão
  nova e, com a sua confirmação, baixa o executável, confere o SHA-256
  contra o `SHA256SUMS.txt`, substitui o arquivo e reabre sozinho.
  Configurações e histórico são mantidos; se a versão nova não abrir, a
  anterior volta automaticamente. Nunca pede administrador para
  atualizar. Vale a partir desta primeira publicação: as próximas
  versões chegam sozinhas.

**Diagnóstico de desligamento mais completo**
- O diagnóstico guiado agora diz também a categoria de quem acordou o
  PC (botão, timer/tarefa, rede, dispositivo, tampa), sem expor nome de
  dispositivo ou tarefa, e a comparação antes/depois do histórico
  passou a incluir rede, disco e sessão de jogo de verdade.

**Evidência de tela azul**
- No diagnóstico guiado, o botão **EVIDÊNCIA DE TELA AZUL** verifica
  (somente leitura) se o Windows gravaria despejo de memória numa tela
  azul: tipo de despejo, reinício automático, arquivo de paginação e
  minidespejos guardados, com veredito e próximo passo manual. A mesma
  foto entra no resumo do episódio exportado, sem caminhos do seu PC.

**O que a modernização entrega**
- **Acessibilidade:** leitor de tela com anúncios de início, marcos e
  desfecho, progresso consultável, foco preservado, alto contraste do
  Windows, movimento reduzido e busca de páginas com Ctrl+K.
- **Histórico e recomendações:** histórico unificado local (benchmarks,
  rede, disco, sessão de jogo e gargalo), antes/depois completo,
  exportação e importação por merge validado, comparação com o relatório
  JSON de outro PC sem mesclar no histórico e recomendações a partir
  do que foi medido. Relatório em HTML/JSON/CSV sem nome da máquina,
  anonimizado por padrão, com IP/MAC omitidos.
- **Preferências transferíveis:** exportar/importar ajustes por arquivo
  manual, sem segredos, backups ou caminhos do seu PC.
- **Alertas:** temperatura sustentada, ventoinha da GPU parada sob carga,
  ventoinha da placa-mãe parada (a que nunca girou só avisa com a
  sentinela ligada, porque header vazio também lê 0 rpm), saúde de
  disco, bateria (carga baixa e desgaste) e recurso (RAM acima
  de 92% por 60 s e disco quase cheio), cada um com interruptor.
- **Sessão de sensores e tendência:** grave temperatura, carga, consumo, clocks,
  ventoinhas (GPU e placa-mãe) e RAM de CPU/GPU a cada segundo (até 2 horas) com marcadores tipados
  (início de carga, travamento, tela apagou, clique/barulho) e exporte em
  CSV sem dados pessoais, com caixa-preta local: se o PC desligar ou
  travar durante a gravação, a sessão interrompida é recuperada na
  próxima abertura do Histórico; fechar o programa gravando encerra
  limpo e restaura as amostras sem falso alarme. A **sentinela**
  (opcional, desligada por padrão) arma essa caixa-preta sozinha ao
  abrir o programa e, ao encher 2 horas, guarda o CSV e rearma —
  nunca por cima de uma sessão recuperada aguardando exportação. Ao parar, mostra a assinatura do episódio (salto de
  carga/potência sem aquecimento × aquecimento prolongado, só indícios);
  cada marcador mostra o que as amostras fizeram 30 s antes/depois
  dele (carga, potência e temperaturas, só indícios); o botão COMPARAR CSV confronta a sessão atual com um CSV exportado
  antes de uma intervenção, sem mesclar no histórico; a página de
  Histórico mostra a tendência de
  saúde comparando avisos/erros das duas últimas semanas. Para suporte,
  `ResetExplode.exe --resumo-historico resumo.txt` grava um resumo em
  texto do histórico local sem abrir a janela.
- **Diagnóstico guiado de desligamentos:** na página de overclock, o
  botão ANALISAR DESLIGAMENTOS lê os eventos do Windows (Kernel-Power 41,
  EventLog 6008, WHEA e falhas de driver de vídeo) e lista indícios
  ordenados — sem afirmar causa — para orientar a investigação de PC que
  desliga ou trava sozinho, incluindo o padrão temporal (rajada em 24 h,
  aceleração, corte logo após ligar e logo após acordar de suspensão),
  suspensão sem despertar, suspensão interrompida como indício próprio,
  desligamento limpo, salto de relógio (o de sincronização após acordar
  não acusa) e o contexto do episódio (idade, menor intervalo e erros
  próximos ao registro, sem afirmar causa). O botão AUDITAR ENERGIA fotografa, só
  lendo, plano, Inicialização Rápida, timeouts, timers de despertar,
  USB, PCIe e estado do processador antes de mudar uma variável. Abaixo dele, o **checklist
  experimental de energia** registra um passo por vez (backup,
  conectores, tomada, ventoinhas, cabo PCIe, cargas curtas) com o
  desfecho, trava carga após bloqueio de segurança e mostra o veredito
  pós-intervenção sem afirmar causa nem "resolvido" cedo demais. Tela
  azul mostra o código dominante traduzido (área provável, sem provar
  causa); o resumo do episódio exportável traz a linha do tempo
  (ligou, passo, marcador, corte) em tempo relativo; e a central de
  recomendações avisa quando a janela de observação de um passo vence.
- **Elevação sob demanda:** o app abre sem administrador e continua
  utilizável; ações que precisam de elevação pedem UAC na hora e
  cancelar não fecha o programa nem altera nada.
- **Em teste nesta versão:** RESET INTEGRAÇÃO (iluminação Corsair
  iCUE, OpenRGB e Razer Chroma), RESET DRIVER (inventário, NVIDIA/AMD,
  Windows Update e backup de drivers) e RESET JOGOS (inicializador,
  perfil por jogo e opções da Steam) são primeiras versões — use com
  atenção e relate problemas pela issue de bug deste repositório; vulnerabilidades, pelo canal privado do SECURITY.md.

**Correções e melhorias pedidas pela comunidade**
- **Clock da CPU (GustavoReset/ResetExplode#13):** a Visão Geral, o overlay e o RESET BENCH agora mostram o clock dos núcleos que estão trabalhando
  (carga a partir de 10%), como o Gerenciador de Tarefas, em vez da média de todos os núcleos, que caía por causa dos parados.
- **Stress test (GustavoReset/ResetExplode#7):** o registro agora é redimensionável (arraste a divisória entre o gráfico e o registro) e mostra CPU, GPU e RAM da máquina.
- **Sistema (GustavoReset/ResetExplode#7):** a data de instalação do Windows aparece em Sistema operacional, e Placa-mãe e BIOS ganhou o bloco
  "Computador / notebook" com fabricante, modelo, família e SKU (útil em notebooks Acer Nitro e outros que só trazem um código na placa-mãe).
- **Discos (GustavoReset/ResetExplode#7):** novo teste de **setores defeituosos**, só leitura (modo rápido de 10% ou completo), com cancelamento.
- **Janela maximizada (GustavoReset/ResetExplode#7):** não fica mais atrás da barra de tarefas, em qualquer lado da tela.
- **Segurança (GustavoReset/ResetExplode#5):** `SECURITY.md` (dentro dos zips) com canal privado para relatar vulnerabilidades, e `SHA256SUMS.txt` como download separado de cada release.
- **Windows 32 bits (GustavoReset/ResetExplode#6):** a release traz também `ResetExplode-x86.exe` (experimental: sensores de CPU, ray tracing e
  iluminação Corsair podem não estar disponíveis em 32 bits).

**Revisão final pré-publicação e interface (0.17.5)**
- Release por tag agora é reconhecida pela atualização automática
  (título oficial e tag curta concordando com a versão completa).
- Falha de rede no download da atualização tem retorno claro em
  português; progresso não inunda o leitor de tela e o botão de
  cancelar se anuncia pelo nome certo.
- Painel inteiro nos cartões de vidro do modelo visual aprovado,
  navegação com indicador de página atual, busca Ctrl+K com seleção
  visível e contraste corrigido nos painéis de cena no modo claro.
- Banco de GPUs sem chave duplicada e sem casar a RX 580 2048SP com a
  especificação da 580 comum; checklist do DDU guiado com fonte única
  e anúncio ao leitor de tela.
- Documentos alinhados ao comportamento real (rede ao abrir,
  inventário de dados, drivers embutidos sem afirmação de licença
  sem base).

**Qualidade medida por defeito que não volta (0.17.6)**
- Atualização automática: o arquivo de controle da troca agora é
  conferido em formato fechado antes de qualquer limpeza ou troca;
  arquivo adulterado na pasta do usuário não apaga nem executa nada,
  e o ajudante de atualização nunca roda como administrador.
- Stress test: se o sensor de temperatura que existia no início
  parar de responder, o teste aborta em vez de seguir sem proteção;
  RAM que não alocou nenhum bloco aborta o teste (e torna a
  verificação de overclock inconclusiva, nunca "estável"); "Parado"
  só aparece depois que as threads realmente encerraram.
- 1% low com definição única em todo o programa (média dos piores
  1% de frametimes) e aquecimento de 2 s fora das contas da cena de
  jogo: valores de 1% low podem mudar em relação às versões
  anteriores, para o número que o jogador sente como engasgo.
- Sessão de gargalo diagnostica só o trecho com jogo: tempo de
  desktop não domina mais o veredito nem vira média de "jogo" no
  histórico; sem jogo detectado, o resultado diz isso.
- Cartões de vidro do modelo visual aprovado nas páginas internas
  com rolagem (Histórico, Discos, Drivers, Integração, Overlay,
  Otimização, Inicialização, Apps, Portas COM, Drivers seriais,
  Energia e Rede).
- Instalar aplicativos/PawnIO a partir de abertura como
  administrador é recusado com explicação (o winget fica em pasta
  do usuário); abrir jogo/auxiliares/OpenRGB elevado pede
  confirmação; fechar programas em segundo plano só toca nos
  processos que foram listados.

**Qualidade e vidro do Gargalo (0.17.7)**
- Stress test não começa por cima de benchmark, verificação de
  overclock ou teste de rede (a supervisão térmica pausaria durante
  a cena de GPU); sensor de temperatura congelado em valor velho
  conta como ausência e aborta o teste vencida a carência.
- Plano de energia: falha do powercfg nunca vira sucesso declarado —
  sem ler o plano atual, o alto desempenho temporário do jogo não é
  ativado e o ajuste não grava backup vazio; restauração que falha
  preserva o backup em vez de apagá-lo.
- Página Gargalo com cartões de vidro do modelo visual aprovado,
  incluindo o cartão de alerta ao vivo.
- Fechar programas que prendem portas COM reconfere a identidade de
  cada processo antes de fechar e só conta quem realmente saiu;
  driver serial ilegível não é mais mostrado como "sem driver".
- Processo externo que não morre após timeout/cancelamento não
  prende mais a operação: a espera tem teto e a desistência fica
  registrada.

**Vidro em todas as páginas e parada do stress (0.17.8)**
- Todas as páginas com cartões de vidro do modelo visual aprovado,
  incluindo Sistema, Launcher, Sensores, Placa de vídeo, Jogos,
  Benchmark, Overclock e Stress; cartão de alerta continua
  invertido quando há alerta.
- Parar o stress test não trava mais a janela enquanto as threads
  encerram; a verificação de estabilidade só dá o veredito depois
  que a carga realmente parou.
- Temperatura de GPU zerada ou inválida não conta mais como leitura
  na supervisão térmica.
- Drivers seriais: backup conferido antes de remover pacote, backup
  geral parcial declarado como parcial, redetecção do dispositivo
  conferida e códigos de sucesso do Windows (reiniciar para
  finalizar) tratados como sucesso.

**Supervisão térmica antes do painel (0.17.9)**
- A parada de segurança do stress test não depende mais do painel:
  a supervisão roda antes dos textos da tela, e se ela mesma falhar
  o teste aborta em vez de seguir sem supervisão. Sensor que some
  aborta após 5 segundos medidos de verdade (antes eram 5 ticks do
  relógio da janela, que atrasavam sob carga).
- A duração do stress usa relógio monotônico: ajuste de hora do
  Windows durante o teste não encerra antes nem prorroga a carga.
- A verificação de estabilidade de overclock não aprova mais com
  sensor congelado ou sumido: sem leitura viva, o resultado é
  inconclusivo, nunca "estável".
- Fechar a Steam com o programa como administrador agora avisa que
  o steam.exe herdaria o privilégio, como já acontecia ao jogar.
- Falhas que só apareciam na tela (apps, discos, rede, energia,
  inicialização, iluminação, relatório) agora também ficam no
  registro do programa, para diagnóstico.

**Sensor congelado e janela travada não seguram a carga (0.17.10)**
- Sensor que para de responder sem erro, ou que some da lista,
  agora é percebido: leitura velha ou grupo de sensores inteiro
  parado durante o teste conta como ausência e o stress aborta
  (a verificação de overclock fica inconclusiva) em vez de seguir
  com temperatura congelada abaixo do limite.
- Se a janela do programa travar durante o stress ou a verificação
  de overclock, um vigia fora da janela percebe o silêncio da
  supervisão em 10 segundos e interrompe a carga por segurança,
  registrando o motivo.
- Falhas que sumiam sem registro (alertas de bateria/disco,
  instalador do PawnIO, USB, exportar histórico) agora ficam no
  registro do programa; conexão com o OpenRGB e consultas de
  processo não deixam mais recursos pendentes.

## Novidades da v0.16 (herdado do projeto original, antes deste fork)

**Nova página · RESET FERRAMENTAS › Inicialização**
- Lista os programas que abrem junto com o Windows: chaves Run do registro (usuário, todos os usuários, 32 e 64 bits)
  e pastas Inicializar, com descrição, fabricante e aviso quando o arquivo do programa não existe mais.
- Interruptor para ativar/desativar, igual ao Gerenciador de Tarefas: a entrada continua lá e pode ser religada.
- Botão **REMOVER** com confirmação; o programa continua instalado e tudo pode ser desfeito em **Restaurar removidos**.

**Nova página · RESET FERRAMENTAS › Instalar apps**
- Os essenciais depois de formatar o PC: Steam, Google Chrome, Discord, Lightshot, 7-Zip, WinRAR e VLC.
- Instala pelo winget (instalador de pacotes da Microsoft que já vem no Windows): versão oficial mais recente,
  sem janelas, um app de cada vez, com o resultado de cada um na lista.
- Mostra o que já está instalado; se o winget ainda não existir (PC recém-formatado), um botão abre a Microsoft Store
  para atualizar o "Instalador de Aplicativo".

**Nova categoria · RESET MAKER** (Arduino, ESP32 e conversores USB-serial)
- **Portas COM**: a limpeza de dispositivos fantasmas e de números COM presos saiu de Otimização e ganhou página própria.
- **Drivers seriais**: diagnóstico das placas com CH340/CH341, CP2102/CP210x, FTDI, Prolific PL2303 e Arduino
  (sem driver, código 10, código 43, FTDI falsificado travado em PID 0000), com a orientação de cada caso.
- **REINSTALAR** remove o dispositivo e faz o Windows detectar de novo com o melhor driver.
- Lista as versões de driver guardadas no Windows para cada chip, com **REMOVER** (backup antes): volta para uma versão
  anterior quando a nova não funciona com clones, ou desinstala de vez. **Restaurar removidos** desfaz.
- **Drivers incluídos no app**: CH340 4.0, CP210x 11.6, FTDI 2.12.36.20 e Arduino, oficiais e assinados, instalam sem internet
  (ideal logo depois de formatar), com a placa conectada ou não. Também abre a página oficial de cada fabricante.
- **Arduino IDE**: instalar/atualizar pelo winget, fechar programas que prendem a porta COM e limpar o cache de índices
  quando a IDE trava em "Downloading index".

**Novo benchmark · Ray tracing (GPU)**
- Teste em Direct3D 12 com DXR 1.1 que usa os núcleos de ray tracing (RTX 20+, Radeon RX 6000+, Intel Arc): 4 mil objetos,
  reflexos de reflexos, sombras suaves, oclusão de ambiente e iluminação indireta, com a cena refeita a cada frame.
- Feito para comparar com confiança: aquecimento sem medir, 3 passadas iguais, nota pela mediana e variação entre passadas
  (selo de "resultado confiável" abaixo de 3%); tempo de frame medido pelo relógio da própria GPU.
- Presets Normal, Alta e Extrema em 1080p, 1440p e 4K; histórico comparando só resultados do mesmo preset e resolução.
- Referência: RX 9070, Alta 1440p = 878 pts (87,8 FPS), variação 0,5%.

**Overlay personalizável**
- Na aba Overlay, escolha o que aparece: FPS, frametime, 1% low, gráfico; GPU (uso, temperatura, hotspot, clock do núcleo,
  clock da memória, consumo, tensão, ventoinha, limitador NVIDIA); VRAM (usada, %, temperatura); CPU (uso, núcleo mais
  ocupado, temperatura, clock médio, clock máximo, consumo); RAM (GB, %); nome do jogo e hora. Atalhos SÓ FPS, PADRÃO e TUDO.
- Cada componente vira uma linha só com os itens escolhidos; a escolha fica salva e vale na hora.

**RESET JOGOS**
- Novo atalho em Extras: **-allow_third_party_software** (CS2), que libera captura de jogo do OBS, ReShade e overlays
  bloqueados pelo modo confiável; o aviso sobre o Fator de Confiança aparece ao passar o mouse.

**Abertura mais rápida**
- A janela aparece em ~0,5 s (antes ~4,6 s). Informações do sistema, sensores e placa de vídeo carregam em paralelo,
  em segundo plano, e cada página é preenchida quando a sua parte fica pronta.
- O aviso "sem sensor da CPU" não aparece mais por engano enquanto o hardware ainda está sendo detectado.

**Correção · Overlay de jogos**
- O overlay agora fica por cima de jogos em janela sem borda que também se marcam como "sempre no topo"
  (ex.: GTA V e Cyberpunk 2077), inclusive depois de Alt+Tab.
- Aparece no monitor onde o jogo está, não só no monitor principal.































