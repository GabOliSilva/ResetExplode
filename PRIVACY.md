# Privacidade — RESET EXPLODE

O RESET EXPLODE **não tem telemetria, conta, anúncios nem coleta de uso**.
Nada sai do seu PC por iniciativa do programa: todo contato de rede abaixo
acontece só quando você clica na ação correspondente, e vai apenas para o
serviço daquela ação.

## Contatos de rede (só sob ação sua)

| Ação | Para onde | O que é enviado |
|---|---|---|
| Estimativa de FPS (com chave configurada por você) | `howmanyfps.com` | Modelo de CPU e GPU, jogo, resolução, upscaling e a sua chave da API. Respostas ficam em cache local por 7 dias. |
| Teste de rede | `speed.cloudflare.com` | Tráfego de medição (download/upload) e ping; nenhum dado do PC além do necessário para a conexão. |
| Verificar/baixar driver de GPU | `gfwsl.geforce.com`, `download.nvidia.com`, `international.download.nvidia.com`, `us.download.nvidia.com`, `www.amd.com`, `drivers.amd.com` | Modelo da GPU na consulta; o download é do instalador oficial, com assinatura conferida antes de abrir. |
| Baixar o SDK da Corsair (com confirmação) | `api.github.com`, `github.com`, `objects.githubusercontent.com`, `release-assets.githubusercontent.com`, `codeload.github.com` | Consulta da release oficial e download do pacote (o GitHub redireciona o arquivo para um dos hosts de download listados; qualquer outro host é recusado); a DLL só é instalada com assinatura válida da Corsair. |
| Instalar apps / PawnIO | winget (Microsoft) | O identificador do pacote escolhido; o winget baixa do fabricante e confere o arquivo. |
| Páginas oficiais (drivers, suporte, OpenRGB) | Sites dos fabricantes (`www.nvidia.com`, `www.amd.com`, `www.intel.com`, `www.asus.com`, `www.msi.com`, `www.gigabyte.com`, `www.asrock.com`, `www.dell.com`, `support.lenovo.com`, `support.hp.com`, `www.acer.com`, `www.wch-ic.com`, `www.silabs.com`, `ftdichip.com`, `www.prolific.com.tw`, `www.arduino.cc`, `openrgb.org`) | Só abre o navegador no endereço oficial; nada é enviado pelo programa. |
| Iluminação Razer/OpenRGB | `localhost` (seu próprio PC) | Comandos de cor para o Razer Synapse/OpenRGB locais; não sai da máquina. |

Como qualquer conexão, esses serviços enxergam o seu endereço IP ao
responder — é assim que a internet funciona. O programa não adiciona
identificadores próprios a essas consultas.

## Dados que ficam no seu PC

Tudo fica em `%AppData%\ResetExplode` (pasta do seu usuário):

- `settings.json` — preferências, perfis de jogo, resultados de benchmark,
  backups para desfazer ajustes/inicialização e a chave da API HowManyFPS
  **cifrada com DPAPI** (só o seu usuário do Windows lê; nunca em texto puro).
- `history.json` — histórico local de eventos (benchmarks, diagnósticos,
  otimizações, relatórios, alertas), sem nome da máquina, séries ou caminhos.
- `fps-cache.json` — respostas da estimativa de FPS (7 dias).
- `logs\reset-explode.log` — log de diagnóstico local, com rotação por tamanho.
- `DriversSeriais\`, `Startup\` — backups para desfazer remoções.
- `iCUESDK.x64_2019.dll` — somente se você baixar o SDK da Corsair.

Cópias `.bak` e `.corrompido-*` podem existir ao lado de `settings.json` e
`history.json` para recuperação. Para apagar tudo, feche o programa e
exclua a pasta `%AppData%\ResetExplode` — o programa recria o necessário
na próxima abertura, com os padrões.

## Relatório exportado

O relatório (HTML/JSON/CSV) é gerado localmente, onde você mandar salvar.
Ele usa "Computador" em vez do nome da máquina e omite números de série,
UUID/GUID, endereços MAC e IP local — inclusive quando esses valores
aparecem sob um título inocente. Revise o arquivo antes de enviar a
terceiros, como faria com qualquer documento do seu PC.
