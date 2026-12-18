# Privacidade — RESET EXPLODE

O RESET EXPLODE **não tem telemetria, conta, anúncios nem coleta de uso**.
A única consulta que o programa faz ao abrir é a verificação de
atualização (no máximo uma vez por dia, desligável na página de
Histórico), que só pergunta ao GitHub qual é a release oficial mais
recente e não envia dado nenhum do seu PC. Todo outro contato de rede
abaixo acontece quando você clica na ação correspondente ou abre a
página daquela função (a tabela diz qual é o gatilho de cada um), e vai
apenas para o serviço daquela ação.

## Contatos de rede

| Ação | Para onde | O que é enviado |
|---|---|---|
| Estimativa de FPS (com chave configurada por você; consultada ao abrir a página de jogos, nunca na abertura do programa) | `howmanyfps.com` | Modelo de CPU e GPU, jogo, resolução, upscaling e a sua chave da API. Respostas ficam em cache local por 7 dias. |
| Teste de rede | `speed.cloudflare.com`, `www.cloudflare.com`, `1.1.1.1`, `8.8.8.8` e o seu roteador | Tráfego de medição (download/upload), ping para o roteador, para `1.1.1.1` (Cloudflare) e `8.8.8.8` (Google) e uma consulta DNS de `www.cloudflare.com` para medir o tempo de resolução; nenhum dado do PC além do necessário para a conexão. |
| Verificar/baixar driver de GPU (a verificação começa ao abrir a página de drivers) | `www.nvidia.com`, `gfwsl.geforce.com`, `download.nvidia.com` e seus subdomínios (como `international.download.nvidia.com` e `us.download.nvidia.com`; qualquer outro host é recusado), `www.amd.com`, `drivers.amd.com` | Modelo da GPU na consulta aos sites da NVIDIA/AMD; o download é do instalador oficial, com assinatura conferida antes de abrir. |
| Atualização do programa (verificação automática ao abrir, no máximo uma vez por dia e desligável; download só com a sua confirmação) | `api.github.com`, `github.com`, `objects.githubusercontent.com`, `release-assets.githubusercontent.com` | Só a consulta da release oficial do fork e, se você confirmar, o download do executável dela (o GitHub redireciona o arquivo para um dos hosts de download listados; qualquer outro host é recusado). Nenhum dado do PC é enviado; o programa se identifica só como aplicativo (User-Agent `ResetExplode`). O executável baixado só substitui o atual depois de conferir o SHA-256 contra o `SHA256SUMS.txt` da release, e a versão anterior fica guardada ao lado (`.anterior`) até a próxima abertura, para voltar sozinha se a nova não abrir. |
| Baixar o SDK da Corsair (com confirmação) | `api.github.com`, `github.com`, `objects.githubusercontent.com`, `release-assets.githubusercontent.com`, `codeload.github.com` | Consulta da release oficial e download do pacote (o GitHub redireciona o arquivo para um dos hosts de download listados; qualquer outro host é recusado); a DLL só é instalada e carregada com assinatura válida da Corsair, conferida também antes de cada carregamento. |
| Drivers pelo Windows Update | Serviço Windows Update do próprio Windows (Microsoft) | A busca/instalação é feita pelo serviço do Windows, como na tela de Configurações; o programa só pede a lista de drivers e a instalação dos que você escolher. |
| Instalar apps / PawnIO / Arduino IDE (Maker) | winget (Microsoft) | O identificador do pacote escolhido; o winget baixa do fabricante e confere o arquivo. Se o winget ainda não existir, um botão abre a Microsoft Store na página do "Instalador de Aplicativo" (`ms-windows-store://`) para você atualizar. |
| Páginas oficiais (drivers, suporte, OpenRGB) | Sites dos fabricantes (`www.nvidia.com`, `www.amd.com`, `www.intel.com`, `www.asus.com`, `www.msi.com`, `www.gigabyte.com`, `www.asrock.com`, `www.dell.com`, `support.lenovo.com`, `support.hp.com`, `www.acer.com`, `www.wch-ic.com`, `www.silabs.com`, `ftdichip.com`, `www.prolific.com.tw`, `www.arduino.cc`, `openrgb.org`, `www.wagnardsoft.com`) | Só abre o navegador no endereço oficial; o programa não baixa nada desses sites. Na busca da MSI, o modelo da placa-mãe vai no endereço da busca. No assistente DDU guiado, o clique só abre a página/guia oficiais da Wagnardsoft; o programa não baixa nem envia nada ao site, e o DDU em si é baixado e aberto pelo próprio usuário, fora do RESET EXPLODE. |
| Iluminação Razer/OpenRGB (conecta ao abrir a página de integração) | `localhost` (seu próprio PC) | Comandos de cor para o Razer Synapse/OpenRGB locais; não sai da máquina. |
| Abrir loja/jogo | Microsoft Store (`ms-windows-store://`), Steam (`steam://rungameid/`) e lançadores das lojas | Só abre o outro programa no item/jogo que você escolheu; quem conversa com a loja é ela, com a sua conta nela. |
| Buscar o mesmo modelo de notebook (página Meu notebook, só ao clicar na loja) | `lista.mercadolivre.com.br`, `www.amazon.com.br`, `www.kabum.com.br`, `www.pichau.com.br` | Só abre o navegador na busca da loja escolhida; o fabricante e o modelo do notebook vão no endereço da busca. Sem link de afiliado, sem preço/estoque afirmado e nenhum outro dado do PC. |

Como qualquer conexão, esses serviços enxergam o seu endereço IP ao
responder — é assim que a internet funciona. O programa não adiciona
identificador seu a essas consultas; nas consultas de driver/SDK ele se
identifica só como aplicativo (User-Agent `ResetExplode`), sem dado da
máquina nem dado pessoal.

## Dados que ficam no seu PC

Os dados do programa ficam em `%AppData%\ResetExplode` (pasta do seu usuário):

- `settings.json` — preferências, perfis de jogo (incluindo caminhos de
  executáveis de jogos/programas auxiliares e argumentos que você
  configurou), resultados de benchmark, backups para desfazer
  ajustes/inicialização, estado da atualização automática (última
  verificação e versões recusada/com falha/maior vista) e a chave da API
  HowManyFPS **cifrada com DPAPI** (só o seu usuário do Windows lê; nunca
  em texto puro).
- `history.json` — histórico local de eventos (benchmarks, diagnósticos,
  otimizações, relatórios, alertas), sem nome da máquina; o diagnóstico de rede grava só números e veredito, sem IP local, gateway, DNS ou adaptador, séries ou caminhos.
- `fps-cache.json` — respostas da estimativa de FPS (7 dias).
- `logs\reset-explode.log` — log de diagnóstico local, com rotação por tamanho.
- `sessao-sensores.diario` / `sessao-sensores-recuperada.diario` — caixa-preta
  da gravação de sessão de sensores (só as leituras gravadas), para recuperar
  a sessão se o PC desligar durante a gravação; apagada na parada limpa ou
  ao iniciar outra gravação.
- `DriversSeriais\`, `Startup\` — backups para desfazer remoções.
- `atualizacao\<versão>\` — área temporária da atualização automática:
  executável baixado e conferido aguardando a troca (apagada depois da
  instalação ou da recusa).
- `iCUESDK.x64_2019.dll` — somente se você baixar o SDK da Corsair.

Cópias `.bak` e `.corrompido-*` podem existir ao lado de `settings.json` e
`history.json` para recuperação. Para apagar esses dados, feche o programa e
exclua a pasta `%AppData%\ResetExplode` — o programa recria o necessário
na próxima abertura, com os padrões. Apagar a pasta **não desfaz** as
alterações da seção seguinte, que ficam fora dela.

Fora dessa pasta, só o que você pedir explicitamente:

- **Backup de drivers** — exportado para `Documentos\ResetExplode-Drivers`
  (pasta com data/hora), para você guardar ou apagar quando quiser.
- **Atualização automática** — ao instalar uma versão nova confirmada por
  você, a anterior fica guardada ao lado do executável com sufixo
  `.anterior` até a próxima abertura bem-sucedida (para voltar sozinha se
  a nova não abrir); depois é apagada.
- **Benchmarks** — arquivos temporários de medição: pasta
  `ResetExplodeBench-<identificador aleatório>` na unidade escolhida para
  o teste de disco e no `%TEMP%` para o teste de memória; são apagados ao
  fim do teste. Downloads temporários de driver/SDK
  também usam pastas `ResetExplode-*` no `%TEMP%` durante a instalação.
- **Exportações** — relatório, histórico, preferências, CSV da sessão de
  gargalo, CSV da sessão de sensores e resumo `--resumo-historico`
  exportados vão para onde você mandar salvar, e só existem se você
  exportar. Os CSVs de sessão não levam nome de processo, jogo ou máquina. Ao
  importar histórico, eventos futuros são rejeitados e título/resumo com
  IP local, MAC, UUID ou caminho de outra máquina é omitido. O arquivo de
  preferências leva tema, alertas, overlay e opções de perfis de lojas;
  nunca leva chave da API, backups de restauração, caminhos de
  executáveis, programas auxiliares nem argumentos extras.

## Alterações fora da pasta do programa (só sob ação sua)

Estas alterações acontecem apenas quando você usa o recurso correspondente,
e apagar `%AppData%\ResetExplode` não as desfaz — use o botão de restaurar
do próprio recurso:

- **Steam** — ao aplicar opções de inicialização de um jogo, o programa
  edita o `localconfig.vdf` da sua conta na pasta da Steam e guarda uma
  cópia `localconfig.vdf.resetexplode.bak` ao lado dele.
- **Registro do Windows** — preferência de GPU e compatibilidade por jogo,
  ajustes do Windows que você aplicar (com os valores originais guardados
  em `settings.json` para restaurar), programas de inicialização
  ativados/desativados/removidos e reservas de portas COM (ComDB) ao
  liberar números de porta serial.
- **Arduino** — a limpeza de índices do Maker apaga arquivos em
  `%LocalAppData%\Arduino15` (índices baixados pelo Arduino IDE, que ele
  baixa de novo quando precisar).
- **Drivers e programas instalados/removidos** — instalar ou remover
  driver de GPU, driver pelo Windows Update, driver serial embutido ou
  pacote de driver (via `pnputil` do Windows), e instalar aplicativos,
  PawnIO ou Arduino IDE pelo winget, altera o Windows como qualquer
  instalador; desfazer é pelo Gerenciador de Dispositivos/winget ou pelo
  botão de restaurar do próprio recurso, quando houver.
- **Jogo e otimização** — enquanto joga com o perfil, o plano de energia
  pode trocar para Alto desempenho (e volta depois); programas
  auxiliares escolhidos por você são abertos e, se marcado, fechados ao
  sair do jogo; a otimização pode fechar programas que você confirmar.

## Relatório exportado

O relatório (HTML/JSON/CSV) é gerado localmente, onde você mandar salvar.
Ele usa "Computador" em vez do nome da máquina e omite números de série,
UUID/GUID, endereços MAC e IP local — inclusive quando esses valores
aparecem sob um título inocente. O nome da impressora e o nome de
periférico ligado por Bluetooth também ficam fora do relatório (podem
ser nomes dados por você); entram só o tipo, o fabricante, o estado e
a versão do driver. Revise o arquivo antes de enviar a
terceiros, como faria com qualquer documento do seu PC.

