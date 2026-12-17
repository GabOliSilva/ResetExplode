# Recomeço — fundação profissional

> **Estado atual (2026-12-16):** entregas até Qualidade 255 integradas
> com CI verde (build-test + smoke-publish), versão 0.17.74; sem release
> publicada (decisão de Gabriel: ele decide a primeira publicação
> manual; drivers embutidos mantidos por ora com manifesto/hashes/
> SBOM/avisos e declaração honesta de risco, .NET 8 mantido até depois
> da primeira publicação, relato privado de vulnerabilidade ativado,
> Linear com escrita). Validação real no PC: v0.17.4 aprovada (RX 570
> Polaris 20/GCN 4/8 GB GDDR5 ASUS, rodinha GAB-6 resolvida, DDU
> guiado, relatório/histórico/CSV limpos).
> PRs #772–#777: instalador de driver limpa a pasta temporária em
> falha/cancelamento, acompanhamento de jogo troca do processo fraco
> para o exato com prioridade só no certo, timeout externo só afirma
> encerrado com morte confirmada, painel atualiza sem destruir foco,
> seleção de apps travada durante instalação e foco terminal com
> destino (inicialização/energia/ajudantes).
> PRs #764–#770: comparação a partir de zero sem veredito falso,
> importação de histórico contando só o retido pelo teto, CSV de
> sessão sem amostra vazia/marcador preservado, exportação de
> preferências sinalizando omitidos, Windows Update sem sucesso
> falso e com lista mantida em erro, plural de contagem 1,
> cancelamento da atualização na fase real e falha pré-troca sem
> downgrade.
> PRs #757–#762: sinal do salto de relógio (NewTime antes de
> OldTime), durações com minutos totais/monotônicas, veredito pelo
> exibido (RT/gargalo/fronteiras), prazo total HTTP/OpenRGB e
> tetos/varreduras Maker/USB fora da UI.
> PRs #751–#755: veredito pelo valor exibido (rede/notebook/jogos/
> experimento/histórico), histórico sem divergência memória/disco,
> PARAR entre pacotes seriais e na varredura fina de disco, launcher
> no executável exato sem aprender processo fraco e iluminação sem
> reconectar após fechar a janela.
> PRs #738 e #740 (pedido de Gabriel): seção USB e USB-C na página
> Meu notebook — geração pelo nome declarado da controladora,
> USB-C só com evidência UCSI/controladora Type-C, hubs e
> aparelhos conectados; Windows não expõe número/formato dos
> conectores físicos e a tela diz isso sem chutar.
> PRs #726 e #730 (pedido de Gabriel): página Meu notebook —
> modelo sem serial, limites/capacidades pelos testes do Reset,
> busca do mesmo modelo nas lojas sem afiliado, resumo/PNG para
> recomendar; aguardando revalidação visual em notebook real.
> PRs #718–#720: delta do painel sem seta em zero arredondado e
> plural pelo valor exibido ("1 dia atrás"); runtime Steam só com
> fronteira de palavra (jogo "Protonaut" não some da biblioteca) e
> CN entre aspas com vírgula inteiro na exibição da assinatura; teto
> do backup Maker para a varredura na hora (link/profundidade/teto)
> e unsubscribe do Corsair no finally.
> PRs #715–#717: corte de texto livre sem partir emoji ao meio
> (confirmação do Jogar, resumo, diagnóstico, gráfico, log) e
> variação exibida sem sinal em zero arredondado (sem "-0,0%").
> PRs #712–#714: data do driver embutido comparada como data (não
> texto) e versão de driver normalizada (zero à esquerda/componentes),
> para o JÁ INSTALADO da aba Maker não falhar por formatação.
> PRs #708–#711: correspondência por palavra inteira — .exe do jogo
> (Crash Bandicoot/SpaceForce não são auxiliares, acento e nome curto),
> adaptador GPU (RX 570 não casa RX 5700) e app instalado
> (SteamTools não marca Steam).
> PRs #669–#673: tetos plausíveis de dados/taxa/tensão nos sensores;
> Convert WMI seguro por item (discos/RAM) com soma saturada; teto da
> fila de frames ETW e de processos rastreados; erro na tela sem
> caminho do PC (UserErrorText); classe de dispositivo em português.
> PRs #675–#679: erro na tela sem caminho do PC em todas as páginas
> (UserErrorText, guarda de fonte); estados vazios explicados
> (histórico filtrado, busca de jogos); pluralização com 1 sem "(s)"
> (PluralText); sessão ETW descartada uma vez só (troca atômica);
> geração da sessão Razer (cor/heartbeat não vazam para sessão nova).
> PRs #681–#683: watchdog com trava única (disparo da sessão antiga
> não grava na nova); delegate de estado Corsair único e callback
> contido; zero vira sem leitura no overlay e na página Sistema.
> PRs #685–#689: carga órfã do OC bloqueia outros testes de verdade;
> discos gêmeos não herdam sensores um do outro; nota da cena de jogo
> comparável só na mesma resolução; gargalo e CpuLoad só com leitura
> fresca; rede sem medição (DNS/download/carga/upload) não sai
> ESTÁVEL.
> PRs #691–#695: experimento sem base não inventa mediana de 0,0 h;
> perda 0% e jitter 0 contam na comparação do histórico (zero
> legítimo); plural certo sem "(s)" nas apresentações; upload conta
> bytes enviados, não só POST completo (link lento não submede);
> foco do teclado volta à lista de inicialização após
> ativar/desativar/remover.
> PRs #697–#701: falha de leitura não vira ausência (Maker/Energia);
> plural certo sem "(s)" no diagnóstico de desligamentos e textos
> restantes; diário do jogo só some com auxiliares fechados e
> auxiliar sem diário fecha na hora; COM do Windows Update liberado
> na hora; geração USB/unidades contra leitura velha. Candidatos
> mapeados e NÃO feitos: ex.Message cru restante fora das páginas
> (discos, NVIDIA/AMD, biblioteca, benches GPU/RT, GPU info,
> OpenRGB/Razer, rede, OC, otimizador, tweaks, Corsair) — conferir
> quais chegam à tela e passar pelo UserErrorText.
> PRs #509–#512: sucesso do pnputil conferido (backup com .inf antes
> da remoção forçada, backup geral parcial honesto, redetecção
> conferida, 3010/259 como sucesso, logs de falha sem argumentos);
> vidro nas páginas Grid e depois em Benchmark/OC/Stress — todas as
> páginas no modelo aprovado, inversão de alerta preservada sem
> fosco escondido, aguardando revalidação visual de Gabriel; parada
> do stress sem bloquear a janela (sondagem no tick), verificador OC
> aguarda a parada antes do veredito, temperatura de GPU 0/NaN não é
> leitura, RAM cancela por fatias, snapshot só da execução atual.
> Gabriel revalidou a v0.17.6 no PC em 2026-12-14 ~18:38 -03
> (capturas aprovadas, Ctrl+K visível, gargalo aguardando jogo,
> benchmark 2.618, rodinha em página longa perfeita) e a v0.17.7
> visualmente em 2026-12-14 ~19:20 -03, com capturas de todas as
> abas. PRs #514–#518: duração do stress por relógio monotônico;
> supervisão térmica antes do painel cosmético, com carência de
> sensor por tempo (5 s) e falha de supervisão abortando; OC sem
> aprovar com sensor congelado/sumido; aviso de elevação herdada ao
> fechar a Steam; falha que só ia para a tela deixando registro.
> PRs #520–#523: idade de leitura por sensor (visita ≤ 3 s) e grupo
> de hardware congelado (> 30 s sem mudança sob carga) contam como
> ausência na supervisão do stress/OC, principal velho cai para
> núcleo vivo; watchdog de silêncio da supervisão (10 s, fora da
> janela) interrompe a carga se o tick travar, no stress e no OC;
> falhas fire-and-forget/PawnIO/USB/exportar histórico com log;
> handles de processo descartados e OpenRGB com cancelamento.
> PRs #525–#531: diário de sessão ignora instante extremo sem
> derrubar a recuperação; gargalo sem sensor/com poucas amostras não
> inventa veredito (cobertura exibida); zero é sem leitura no overlay
> e nos benchmarks, 1% low ao vivo exige 100 frametimes e cena sem
> frame válido é falha; restauração Maker só com backup reconhecido
> listado na confirmação e cache Arduino recusa link; SDK Corsair
> com trava de porta/release e inicialização só do lote exibido com
> escopo; sensor que falha não cega os demais, fechamento contido
> passo a passo e timer de atualização parado ao fechar; VRAM do
> painel com fallback LHM igual ao overlay (GPU AMD).
> Gabriel revalidou a v0.17.11 no PC em 2026-12-14 23:55 -03 (Tab,
> rodinha e Ctrl+K funcionando; Visão geral e Gargalo aprovados nas
> capturas, VRAM em uso 8%, Gargalo aguardando jogo) e mandou voltar
> aos trabalhos. PRs #533–#537: busca sem acento com estado vazio nos
> sensores e categoria buscável digitando; DDU reconferido ao lançar
> (confirmar, reconferir, abrir) com assinante real e aviso de
> elevação herdada; instalador GPU com hash do download reverificado
> após o ponto de restauração e o mesmo aviso; OpenRGB fora da
> janela com fila coalescente, gate de escrita e geração
> anti-quadro-velho.
> Gabriel revalidou a v0.17.12 no PC em 2026-12-15 02:12 -03 (busca
> "video" sem acento achou Placa de vídeo; busca sem resultado mostrou
> estado vazio; lateral v0.17.12) e mandou continuar em ritmo enxuto,
> com a versão top no PC dele como objetivo antes de qualquer etapa
> comercial. PRs #539–#540: Corsair fora da janela (fila coalescente,
> gate do SDK, geração anti-quadro-velho) e página oficial aberta de
> instância elevada sem herdar administrador. PRs #542–#543: handles
> de registro/processo sempre descartados (chave-base encadeada,
> OpenSubKey?.GetValue, GetCurrentProcess) e consultas WMI pelo
> ajudante único WmiQuery, que descarta coleção e objetos inclusive
> em break/return; guardas novas em QualityGuardTests. PR #545:
> Process.Start sempre descartado ou acompanhado (14 pontos de
> dispara-e-esquece descartam o handle na hora; processo da troca de
> atualização descartado na confirmação e na reversão), com guarda.
> Gabriel revalidou a v0.17.15 no PC em 2026-12-15 à tarde (lateral
> v0.17.15, leituras normais, CPU 47,5 °C e GPU 38 °C nas capturas).
> PR #547: MainModule sempre descartado (3 pontos, um em laço sobre
> todos os processos na busca do jogo), com guarda. PR #549: socket
> do OpenRGB descartado também na recusa de conexão (o Shutdown do
> catch externo não alcançava o TcpClient local), com guarda;
> auditoria das demais classes descartáveis sem vazamento novo.
> PR #551: EventRecord sempre descartado sem leitura extra no teto
> (laços de ReadEvent em while; o for lia um registro a mais ao bater
> o teto e ele nunca era descartado), com guarda.
> Gabriel revalidou a v0.17.18 no PC em 2026-12-15 (leituras
> normais; stress de GPU curto autorizado, 1 min 720p Normal sem
> MSAA, 64 FPS médios, máx. 64 °C, encerramento limpo, sem
> desligamento; nunca overclock). PR #553: extração da DLL do SDK
> Corsair com teto durante a cópia (o tamanho declarado no zip pode
> mentir; ExtractToFile escreveria o expandido inteiro antes da
> conferência), parcial apagado com registro, teste no teto/acima/
> vazio; CI inicial falhou na guarda de catch silencioso e foi
> corrigido na PR.
> Gabriel revalidou a v0.17.19 no PC em 2026-12-15 e autorizou
> abrir/rodar no PC e continuar atualizando. PR #555: leitura do
> diário de sessão com teto por linha (1024 caracteres) e de
> varredura total — linha gigante corrompida vira lixo ignorado sem
> alocar sem limite nem perder as linhas válidas seguintes
> (File.ReadLines alocava a linha toda antes do teto de linhas).
> Gabriel revalidou a v0.17.20 no PC em 2026-12-15. PR #557:
> int.Parse com teto de dígitos na resolução do perfil de jogo
> (absurda/zero ignorada sem estourar) e no índice PHYSICALDRIVE
> do WMI (referência corrompida ignorada item a item, sem todos
> os discos perderem as letras). PR #559: espera do fence do
> benchmark RT em fatias com prazo de 30 s e leitura de
> cancelamento (WaitOne sem teto prendia a thread e o botão
> CANCELAR se a GPU não sinalizasse); drenagem do finally com
> prazo curto de 2 s, guarda nova em QualityGuardTests.
> PR #561: journal e marcador da atualização com teto de leitura
> (LocalFiles.ReadTextCapped; marcador relido a cada 500 ms por até
> 90 s e journal lido em toda abertura, inclusive elevada, eram
> File.ReadAllText sem teto em pasta gravável), guarda nova.
> PR #563: cabeçalho com leitura completa garantida (ReadAtLeast
> nos 4 pontos: DLL do SDK Corsair candidata/extraída e cabeçalho
> DOS/assinatura PE do executável da atualização — Stream.Read
> parcial rejeitava arquivo válido), guarda nova.
> PR #565: busca do .exe principal do jogo com teto de varredura
> (10.000 executáveis examinados) e sem seguir junção/link — pasta
> de instalação enorme ou junção para a pasta-mãe enumerava sem
> limite e materializava todos os .exe antes de escolher.
> PR #567: backups de drivers seriais do Maker com varredura com
> teto (10.000 .inf, profundidade 3) e sem seguir junção/link, e
> conferência do backup exportado sem junção — pasta de backups
> gravável com árvore plantada ou junção para a pasta-mãe prendia
> a página Maker/restauração.
> PR #569: staging da Arduino IDE medida sem seguir junção/link e
> com teto de varredura (100.000 itens); com link interno, ou teto
> atingido sem conferir a árvore inteira, a limpeza recusa apagar a
> staging e explica — antes a soma AllDirectories atravessava a
> junção e a exclusão recursiva não sabia do link.
> PR #571: manifestos da biblioteca de jogos com teto de varredura
> (10.000 por loja: Steam/Epic em pasta gravável e subchaves
> GOG/Ubisoft; para de enumerar ao detectar o excedente, com
> registro ao truncar).
> PR #573: zip do SDK Corsair com teto de entradas (10.000; acima
> disso recusa sem extrair e tenta o próximo candidato — antes só
> havia teto de download e de DLL). PR #574: fontes de inicialização
> com teto de varredura (1.000 itens por fonte: pasta Inicializar e
> chaves Run; para de enumerar ao detectar o excedente).
> PR #576: aplicativos instalados com teto de varredura (5.000
> subchaves Uninstall por fonte, HKCU gravável incluída). PR #577:
> busca assistida do DDU com teto de subpastas (2.000 por pasta
> comum); truncando, um único achado não autoseleciona e cai para a
> escolha manual.
> PR #579: procura da Arduino IDE com teto de subchaves Uninstall
> (5.000 por fonte, reaproveitando TakeCapped). PR #580: busca do
> OpenRGB com teto de pastas (100 candidatas OpenRGB* por pasta
> comum e 100 subpastas de cada uma). PR #582: userdata da Steam
> com teto de contas (1.000) ao procurar o localconfig mais
> recente. PR #583: limpeza do cache da Arduino IDE com teto de
> índices (1.000); truncando, não afirma limpeza completa.
> PR #585: conferência do backup exportado com teto de profundidade
> (3; .inf só fundo demais não conta como backup). PR #586: limpeza
> de cópias corrompidas do histórico com teto (1.000); truncando,
> não apaga nenhuma. PR #588: auditoria de minidespejos com teto
> (1.000); truncando, contagem/idade desconhecidas. PR #589:
> rotação da sentinela com teto de nomes (5.000); truncando, não
> apaga nenhum. PR #590: sobras ".falhou-*" da atualização com
> teto (1.000 por abertura, resto na próxima). PR #592: contagem
> do backup de drivers com teto (5.000; truncando, "mais de N").
> PR #593: valores do registro da GPU com teto (1.000). PR #594:
> portas COM do SERIALCOMM com teto (1.000).
> PRs #596-#600: plausibilidade de leitura — VRAM percentual só com
> usado <= total, cartão de bateria só com carga 0-100 e capacidade/
> ciclos positivos, FPS ao vivo com teto de 10.000 (rajada de
> carregamento vira sem leitura), sensor implausível (temperatura
> acima de 130, percentual fora de 0-100, ventoinha negativa) vira
> sem leitura também no RawValue, e aquisição de iluminação contida
> devolvendo dispositivos em falha parcial.
> PRs #603-#606: extras NVML plausíveis (utilização/P-state/PCIe/
> consumo implausíveis viram ausência); varredura USB/COM fora da UI
> com geração anti-resultado-velho; detentores de porta e limpeza de
> cache do Maker fora da UI com trava contra clique duplo; digitar
> argumentos extras do jogo com debounce de 600 ms e flush ao trocar
> de jogo/fechar (antes fsync a cada tecla). Gabriel revalidou a
> v0.17.36 no PC.
> PRs #608-#611: exclusão de temporários sem seguir link interno
> (benchmark/Corsair/Maker, teto de 100.000 itens, raiz do Maker não
> vaza mais); DLL Corsair segurada com FileShare.Read entre verificar
> assinatura e carregar, pasta/arquivo link recusados; pasta de dados
> %AppData%\ResetExplode atrás de link recusada em configurações,
> histórico, diário, CSV da sentinela, cache e DLL (log não grava);
> assumir/devolver iluminação fora da UI com trava de ocupado e sem
> ligar o timer se fechar adquirindo. Candidatos mapeados encerrados;
> restam subpastas de dados atrás de link (Startup/DriversSeriais/
> atualizacao) e defeitos novos.
> PRs #614-#616: EnsureSubfolder recusa link em cada nível e segmento
> inválido; backups Startup/DriversSeriais e atualização
> (staging/ajudante/journal/backup de dados) usam o helper, restaurar
> não traz arquivo de pasta atrás de link e o preflight recusa antes
> do download. Candidato seguinte: arquivos de dados como link
> (log/diário/CSV/DLL Corsair gravando no alvo).
> PRs #618-#620: EnsureNotLinkFile recusa arquivo de dados link —
> settings/history/cache/log, diário da sessão (degrada para memória
> com aviso) e CSV da sentinela, DLL Corsair e backup/reversão da
> atualização. Varredura de links (pasta, subpasta, arquivo) fechada
> nos caminhos mapeados; restam defeitos novos e a próxima etapa da
> base de qualidade/produto para a versão top.
> PRs #622-#624: resumo headless só .txt sem sobrescrever nem seguir
> link (recusar elevação quebrou o smoke do CI elevado e foi
> revertido na mesma PR); toast após fechar não mantém processo
> vivo; consultas WMI com timeout de 10s. Candidatos mapeados:
> manifesto de hash na restauração de driver serial, exportações
> com escrita atômica, limpeza Arduino via DeleteTreeNoLinks,
> restauração de plano de energia ao fechar com jogo aberto e
> PARAR honesto nas etapas do Windows Update.
> PRs #626-#627: staging da Arduino IDE apagado sem seguir link
> (DeleteTreeNoLinks) e exportações com escrita atômica
> (AtomicFile: temporário + flush + Replace; falha preserva o
> arquivo anterior).
> PRs #629-#631: os três candidatos restantes fechados — diário de
> restauração do perfil de jogo (fechar o app com o jogo aberto não
> deixa plano de energia/auxiliares para trás; abertura seguinte
> desfaz), manifesto SHA-256 do backup de driver serial conferido
> na restauração e PARAR honesto nas etapas do Windows Update.
> PRs #634-#637: dono explícito do canal de benchmarks (clicar em
> outro teste não cancela mais o alheio; OC e rede se enxergam);
> overlay/RT/iluminação não ressuscitam após fechar a janela;
> leitura inicial da página Otimiza com trava; backup de drivers
> sem seguir junção em Documentos, GOG confinado à pasta do jogo,
> ComDB só na faixa 32-512; bordas das regras puras (relatório
> importado sem negativo/Infinity, empate de gargalo por
> severidade, tela azul duplicada sem contagem dupla, versão de
> driver sem overflow/sufixo).
> PR #639: pausa de sensores por contador (quem termina primeiro
> não religa a leitura no meio da cena do outro) e ByteSize com
> cultura explícita.
> PRs #641-#643: os três candidatos mapeados fechados — perfil
> plantado no settings.json não vira execução no Jogar (exe só .exe
> local/absoluto, auxiliar só nas extensões do seletor, confirmação
> de elevado listando o que vai abrir); assinante Authenticode como
> nome legal inteiro (palavra solta tipo "NVIDIA Fans LLC" recusa);
> OpenRGB sem corrida no registro de dispositivos nem no shutdown.
> Candidatos mapeados anteriores esgotados.
> PRs #645-#647 (auditoria de contenção): a cerca do Jogar vale
> também para o exe descoberto varrendo InstallDir (share/Downloads
> não executa); SteamPath do registro só pasta local/absoluta
> (UNC/relativo recusado antes de steam.exe -shutdown e da escrita
> do localconfig); OpenRGB fora de Program Files — inclusive
> Programs do usuário — pede confirmação com caminho, e a de
> elevado mostra o exe.
> PRs #649-#655 (três auditorias somente leitura): sensor
> implausível em todos os tipos vira sem leitura; métrica de
> histórico negativa/gigante omitida; bateria WMI com teto;
> Maker enumera fora da UI com travas cruzadas IDE/holders/cache;
> abrir OpenRGB com trava; atalho auxiliar só com alvo .exe local
> sem args embutidos e confirmação de elevado com caminho completo;
> enumeração do registro recusada acima de 50.000 antes de
> materializar. PRs #657–#661: NVML plausível fora dos extras
> (overlay/OC/ficha, sem estouro no EffectiveGbps); 1% low sem FPS
> vira sem leitura e rótulo declara a janela de 10 s; trava de
> leitura entre conferir e lançar instalador de driver/DDU
> (TOCTOU); restauração serial exige manifesto válido e .cat
> assinado pelo fabricante do chip ou Microsoft; scans fora da UI
> (localconfig da Steam, Uninstall dos apps, processos do Otimiza).
> PRs #663–#667: burn da verificação OC sempre sondado (sem
> curto-circuito que deixava a GPU em carga órfã); regex de
> privacidade com timeout e falha fechado (texto externo gigante não
> trava abertura/importação); valor Run não textual ilegível e não
> removível (backup não grava "System.String[]"); Save das
> configurações serializado e ExePath com teto; página OC contida
> explica o porquê na abertura. Candidatos mapeados: tetos dos
> sensores de dados/taxa, Convert WMI seguro por item, teto da fila
> de frames ETW, ex.Message cru na UI, classe de dispositivo em
> inglês, estados vazios, pluralização, watchdog geração×CAS,
> Razer sem geração, delegate Corsair único.
> PRs #703–#706: ex.Message cru fora das páginas fechado — todo erro
> que chega à tela/histórico passa pelo UserErrorText (frase curta,
> sem caminho do PC), com guarda estática para todo .cs da raiz;
> detalhe completo só no log local.
> Pendências de Gabriel (não bloqueiam): revalidar a v0.17.57 no PC
> em lote com o script completo baixar-e-abrir-reset-explode.ps1
> (conferir v0.17.57 na lateral, leituras normais; aba Maker e página Energia normais; Jogar num jogo do perfil com auxiliar; buscar drivers no Windows Update; plugar/remover pendrive; página de
> inicialização alternando um programa pelo teclado e conferindo o
> foco; teste de rede completo; página de discos
> normal; rodar a cena de jogo na resolução de sempre e conferir o
> histórico; teste de rede completo conferindo o veredito; gargalo
> com jogo normal; buscar um jogo que não existe e conferir a explicação; filtrar o histórico numa categoria vazia; abrir a página de drivers e conferir classes em português; abrir discos e sistema/RAM normais, sem "0 B"/"0 MHz"/"0x0"; overlay com jogo normal, sem "0 °C"/"0 MHz" quando faltar leitura; histórico normal; com um benchmark
> rodando, clicar em outro teste e conferir que bloqueia sem
> cancelar o primeiro; fechar o app durante bench com overlay
> ligado e conferir que sai limpo e reabre; abrir a página Otimiza
> e tentar aplicar ajuste de imediato; Jogar num jogo do perfil e
> conferir que abre normal; atualização automática dormente; sem
> carga pesada enquanto backup/chave do BitLocker não confirmados,
> stress só curto/mediano e nunca overclock).
> Publicação, renomear e vender continuam fora de pauta até a
> versão top.
> PRs #453–#461 (este checkpoint): comparador de histórico casando com
> as chaves reais de rede/disco/jogo (antes nunca apareciam);
> confirmação Sim/Não com padrão Não e diálogo com dono; data futura
> fora do topo do histórico local e dos benches; CSV de sessão com data
> extrema ignorado sem derrubar a comparação, frametime/passada RT
> inválidos descartados e barra de CPU sem NaN; fonte do despertar por
> categoria fechada sem texto bruto (linha do tempo e contexto);
> latest via candidato draft com fases preparar/finalizar e atestação
> só dos seis assets recebidos entre elas (NOTAS fora dos sujeitos);
> foco preservado ao esconder o PARAR e em IsEnabled por expressão;
> overlay/RAM sem valor implausível; página oficial só https e redação
> do log com teto/timeout.
> PRs #463–#467: InstallBundledAsync com catch externo anunciado (resumo
> parcial preservado, cancelamento e resumo vazio falados);
> publicar.bat em staging com rollback/prova (publicar-local.ps1
> testável + fixture com dotnet/taskkill falsos e exe falso compilado
> no CI e no publicar.yml; falha não apaga o pacote anterior, .bat virou
> casca ASCII sem BOM); BtnPlay com nome contextual do jogo e anúncio
> de início/parada; checklist de energia com catch anunciado; revisão
> final pré-publicação aplicada aos documentos (README avisa que ainda
> não há release, ritual com tag prévia e conferência pós-publicação,
> LEIA-ME com hash do zip e Out-Host, PRIVACY com inventário completo
> fora da pasta, .gitignore de artefatos locais).
> Próximas frentes: nenhuma frente segura conhecida além de manutenção;
> restam as pendências de Gabriel não bloqueantes (checks no PC —
> Narrador/teclado/foco, DPI, overlay, OC travado, relatório
> anonimizado, publicar.bat local — e a decisão/formato da primeira
> publicação manual).
> Produto 77–79 (PRs #408, #410–#411): sessão de sensores v2 — clocks
> CPU/GPU, ventoinha da GPU (rpm/comando), ventoinhas da placa-mãe sem
> rótulo inventado e RAM no CSV/diário com leitura de arquivos v1;
> assinatura do episódio com indícios sustentados de ventoinha parada
> e RAM cheia, sem afirmar causa. Qualidade 19–20 (PRs #409, #412):
> bateria plausível, reserva do bench RT, recomendação da sessão
> interrompida para o Histórico e privacidade MAC/e-mail. Distribuição
> 47 (PR #413): SBOM/origem fail-closed (licença órfã, driver duplicado,
> runtime exato, LEIA-ME obrigatório, SHA completo). Acessibilidade 39
> (PR #414): foco após SDK Corsair e nomes de arquivo invariantes.
> Produto 42–43 (PRs #344–#345): diagnóstico guiado de desligamentos e
> travamentos na página de OC (Kernel-Power 41/6008, WER 1001, WHEA,
> driver de vídeo; indícios ordenados, sem causa afirmada).
> Produto 44–45 (PRs #346–#347): alertas de recurso — RAM acima de 92%
> por 60 s e disco fixo quase cheio (até 5% ou 2 GB livres), sem spam,
> com interruptor próprio, aviso visual, evento no histórico e campo
> nas preferências transferíveis (arquivo antigo usa o padrão ligado).
> Produto 46–47 (PRs #348–#349): gravação de sessão de sensores com
> marcadores na página de Histórico (1 amostra/s até 2 horas, resumo
> mínimo/média/máximo, CSV sem dados pessoais, para sozinho ao encher).
> Produto 48–49 (PRs #350–#351): tendência de saúde comparando
> avisos/erros de diagnóstico das duas últimas semanas, sem afirmar
> tendência sem base anterior.
> Produto 50 (PR #352): `--resumo-historico <arquivo>` grava resumo de
> suporte em texto a partir só do histórico local, sem janela, rede ou
> administrador; falha de gravação sai com código 2.
> Qualidade 10 (PR #353): warnings do CI zerados nos corrigíveis
> (inventário de 12 no build-test) e catraca de analyzers lote H
> (CA1861/1838/1708/1859 e CS8604/CS8625 como erro); restam CA1720
> (Single/Signed são nomes gravados/exibidos) e o aviso de Node das
> actions, fora do código.
> Produto 51 (PR #355): checkpoint e novidades da v0.17.
> Qualidade 12 (PR #356): saneamento de configurações não derruba a
> abertura (chaves que colidem após truncamento) nem aceita backup de
> ajuste inválido (power só GUID, DWORD/mouse inteiros).
> Segurança 06 (PR #357): CSV neutraliza fórmula com dígito (=1+1) e
> marcador de sessão, via CsvCell único.
> Acessibilidade 35 (PR #358): 22 itens da navegação principal com nome
> acessível sem glifo; CORRIGIR, filtros e checkboxes com contexto.
> Produto 52 (PR #359): documentos pré-publicação alinhados (diagnóstico
> guiado nas notas, PRIVACY completo, CORRIGIR pelos três casos).
> Produto 53 (PR #360): alerta de ventoinha da GPU parada sob carga
> (0 rpm com comando/carga, sem alertar repouso semi-passivo).
> Produto 54 (PR #361): assinatura do episódio ao parar a sessão
> (salto de carga/potência sem aquecimento x aquecimento prolongado).
> Segurança 07 (PR #362): XML externo sempre via SafeXml (pnputil
> incluído) e catraca J de analyzers.
> Qualidade 13 (PR #363): guarda de catch com retorno silencioso;
> código de saída ilegível nunca vira sucesso.
> Qualidade 14 (PR #364): overlay/painel tratam não finito como ausência.
> Produto 55–56 (PRs #365–#366): caixa-preta da sessão de sensores —
> diário local durante a gravação; sessão interrompida por desligamento
> é recuperada no Histórico com assinatura do episódio e CSV.
> Distribuição 41 (PR #367): publicar (inclusive por tag) roda as
> fixtures de distribuição do CI antes de empacotar.
> Produto 57 (PR #368): padrão temporal dos desligamentos no
> diagnóstico guiado (rajada em 24 h, aceleração, corte após ligar).
> Produto 58 (PR #369): importar/comparar CSV de sessão antes/depois,
> sem mesclar no histórico.
> Produto 59 (PR #370): checkpoint anterior.
> Segurança 08 (PR #371): fronteira de busca do Windows — ferramenta do
> sistema por caminho absoluto (lista fechada) e P/Invoke só em System32;
> executável/DLL plantados ao lado do app não rodam, inclusive elevado.
> Segurança 09 (PR #372): pasta de benchmark única por execução (Guid),
> sem seguir junção/symlink e só apagando a pasta que gerou.
> Segurança 10 (PR #373): relatório anonimizado omite caminho local
> (C:\Users\<nome>, UNC) e IPv6 em todas as seções.
> Segurança 11 (PR #374): nome de pacote (oem<número>.inf) e versão do
> XML do pnputil validados antes de virar argumento/pasta de backup.
> Acessibilidade 36 (PR #375): aviso de dispositivo anunciado pela
> região ao vivo da janela principal, com tempo de leitura pelo tamanho
> do texto (5–15 s).
> Produto 60–61 (PRs #376–#377): checklist experimental de energia —
> catálogo fechado em ordem de menor risco (backup, conectores trocando
> o cabo inteiro, outra tomada sem filtro, ventoinhas/poeira, outro cabo
> PCIe inteiro da própria fonte, cargas curtas com gravação, fonte
> conhecida boa), tela na página de OC, persistência saneada, registro
> de desfecho no histórico e busca Ctrl+K achando o tema. Carga só após
> passos sem carga; bloqueio de segurança trava a carga.
> Produto 62 (PR #378): veredito pós-intervenção (corte depois = não
> resolveu; janela curta = inconclusivo; acima do mínimo/ritmo =
> indício de melhora) e diagnóstico guiado gravando no histórico com
> dedupe de mesmo quadro em 24 h.
> Produto 63 (PR #379): rajada de desligamentos sem experimento
> registrado vira recomendação urgente do checklist.
> Distribuição 42 (PR #380): SECURITY.md viaja nos zips e no pacote
> local; publicar.bat recusa argumento extra e avisa antes de fechar o
> app à força. Publicação não executada.
> Produto 64 (PR #381): guia de qual arquivo baixar nas notas e no
> README, descrição honesta do modo simular e template de bug pedindo
> arquitetura, Windows, origem/hash e PawnIO/administrador.
> Produto 65 (PR #382): resumo do episódio exportável em um clique
> (diagnóstico, padrão, checklist e assinatura da sessão, anonimizado).
> Produto 66 (PR #383): checkpoint anterior.
> Produto 67–70 (PRs #384–#387): marcadores tipados da sessão de
> sensores (início de carga, travamento, tela apagou, clique/barulho,
> geral) com codec retrocompatível no CSV e no diário da caixa-preta,
> correlação de cada marcador com as amostras de 30 s antes/depois,
> radios na tela com anúncio e correlação ao parar/recuperar/comparar
> CSV/no histórico, e seção de marcadores no pacote de suporte
> anonimizado (só tipo e tempo relativo, sem rótulo livre).
> Qualidade 12–14 e Segurança 12 (PRs #388–#391): Restore da sessão
> saneia como a gravação e CsvCell cobre fórmula após quebras; disco
> sem falso alarme de sentinela (255 °C/255%) nem modelo vazio casando
> com sensor alheio; comparação extrema não transborda para Infinity
> nem derruba o relatório e logo só entra se for base64 válido; texto
> sensível (caminho local/MAC/UUID/IP) fora do histórico na gravação,
> leitura e importação, e caminho local redigido no log.
> Acessibilidade 37 (PR #392): Ctrl+K exato (Ctrl+Shift+K e AltGr+K
> ficam para o campo) e Esc devolve o foco à página atual.
> Distribuição 43 (PR #393): job release reconfere hashes e pacotes
> antes de atestar (como a simulação), notas da release validadas
> (versão+commit+seção) e documentos do ritual/marcadores alinhados.
Produto 71 (PR #394): checkpoint anterior.
> Produto 72 (PR #395): código da tela azul traduzido e agrupado no
> diagnóstico guiado (catálogo curto, área provável, hex honesto fora
> do catálogo; WER sem código não inventa; código não prova causa).
> Qualidade 15 (PR #396): registro do Windows ilegível não vira zero
> episódio nem veredito estável (inconclusivo); checklist grava
> episódios desconhecidos em vez de zero.
> Qualidade 16 (PR #397): caminho local com barra normal, %VAR% e ~/
> não vaza no histórico/log; sobrenome com espaço redigido; carimbo
> do log em cultura invariante.
> Produto 73 (PR #398): linha do tempo unificada do episódio no pacote
> de suporte (ligou, passo, marcador só pelo tipo, corte com delta,
> tela azul com código; tempo relativo, sem instante absoluto).
> Distribuição 44 (PR #399): JSON do gh ilegível/sem campos falha
> fechado antes de qualquer ramo; erro de parse não apaga release.
> Qualidade 17 (PR #400): score de benchmark sempre finito/gravável
> (SafeScore), sem envenenar configurações e histórico.
> Distribuição 45 (PR #401): publicar.bat prova o binário com --versao
> exato do csproj antes dos hashes, confere a outra arquitetura já na
> pasta e recusa subpasta em ResetExplode-dist.
> Qualidade 18 (PR #402): checklist sem clique duplo, salvamento falho
> honesto (reverte, mantém nota, sem histórico de sucesso), foco
> preservado nos botões e exportação do pacote sem reentrância.
> Acessibilidade 38 (PR #403): nome acessível único com grupo nas
> caixas dinâmicas do overlay.
> Produto 74 (PR #404): janela de observação do checklist avisa na
> central de recomendações (vencida pede desfecho sem afirmar
> resolvido; bloqueio suprime) e falha do diário da sessão avisa na
> tela em vez de degradar em silêncio.
> Distribuição 46 (PR #405): versão estrita maior.menor.patch única,
> Ref amarrado ao RefName, títulos exatos de README/LEIA-ME (LEIA-ME
> versionado) e Curta derivada da Versao.
> Produto 75 (PR #406): documentos alinhados às entregas acima.
> Produto 76: este checkpoint.
> **Pendências:** checks secundários no PC de Gabriel (código de tela azul
> e linha do tempo no diagnóstico/pacote, observação vencida nas
> recomendações, aviso de falha do diário, marcadores tipados e
> correlação na sessão, checklist experimental de
> energia e resumo do episódio, caixa-preta e recuperação de sessão,
> comparar CSV, padrão temporal, alerta de
> ventoinha, assinatura do episódio, alertas de recurso, tendência de
> saúde, resumo
> headless, diagnóstico guiado, histórico/recomendações e comparação de
> relatório, relatório anonimizado e gráfico, OC travado, overlay,
> Narrador/teclado/foco, DPI, publicar.bat local, alto contraste,
> movimento reduzido, busca Ctrl+K, amostras de cor, cancelamentos),
> consentimento de escrita no Linear, configurações de segurança do
> repositório (inclusive ativar o relato privado de vulnerabilidade),
> termos de redistribuição dos drivers embutidos, destino do .NET 8 e a
> primeira publicação manual (decisão dele, inclusive número/texto
> da release e ritual latest x tag).
> **Próxima frente:** simulação de publicação verde na main atual,
> revisão final pré-publicação e integrações maiores validadas, sempre
> verificando branches, PRs, CI e
> tarefas. Decisões só de Gabriel: exe avulso sem documentos ao lado,
> tag canônica (v0.17 x v0.17.0), relato privado, .NET 8, drivers
> embutidos e primeira publicação manual.

Base limpa: main do fork, sem reaproveitar branches ou decisões anteriores.
Regras do proprietário: executar autonomamente, parar só quando pertinente e
não utilizar nem envolver nada pago no projeto.

Ordem: reconhecimento, fundação/testes/CI, contenção de riscos, fronteira de
privilégio, modularização gradual, histórico/recomendações/relatórios e expansão.

Checkpoint: Fundação 01-06 integrada (PR #24), Privilégio 01 asInvoker (PR #25), Histórico 01-02 e Privilégio 02 (HAGS/HKLM eleva sob demanda). Privilégio 03 / Modularização 01: fronteira de privilégio extraída para `Privilege.cs`, com ações administrativas tipadas em lista fechada, relançamento elevado carregando só o contexto da ação (sem executar nada automaticamente) e testes da decisão/parse. Modularização 02: cálculo puro de FPS/frametime/1% low extraído do FrameMonitor (coleta ETW) para `FrameStatistics.cs`, com testes de ritmo estável, janela de 1 s, percentil 99, limite de recentes e divisão por zero; comportamento preservado.
Modularização 03: regras puras do gargalo (classificação, textos, equilíbrio e sessão) extraídas da coleta
de sensores para `BottleneckRules.cs`, com limiares nomeados e testes de cada limiar/prioridade; o
`BottleneckAnalyzer` ficou só com a coleta e delega. Modularização 04: testes do parser VDF da Steam
(`libraryfolders.vdf` realista, escapes, ida e volta, edição e entradas malformadas). Modularização 05:
integridade dos catálogos (overlay e banco de GPUs) e `GpuSpecDb.Find` tolerante a nome ausente.
Modularização 06: testes de formatação/ordem/categorias do `SensorRow`. Distribuição 01: publicação
continua manual (`workflow_dispatch`), agora com trava de testes antes de empacotar e `SHA256SUMS.txt`
com hash dos exes e dos zips. Documentação de privilégio alinhada ao asInvoker (SECURITY.md e LEIA-ME.txt).
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas frentes: seguir a
modularização gradual nos módulos restantes com lógica pura, histórico/recomendações e produto.

Modularização 07: testes do relatório (filtro de privacidade, CSV/JSON, escape HTML, selos).
Modularização 08: testes das configurações (padrões, JSON ida e volta, chave de API só protegida).
Modularização 09: `DriveMap` sob teste (ocupação limitada a 0–1, tipo por barramento — fixo em USB é
externo — e parse das referências WMI); o CI passou a anotar nome/mensagem de cada teste que falhar.
Modularização 10: `GameCatalog` aprofundado (índices de GPU/CPU com chave mais longa, fatores de
resolução/preset/upscaling, estimativa por teto) e nomes de hardware ausentes tolerados.
Modularização 11: recomendações aprofundadas (janelas de 7/14/30 dias, página por categoria) e
tolerância a campos nulos do histórico. Modularização 12: leitura do histórico saneada com as
mesmas regras da escrita (nulos, categoria/severidade, métricas, Id repetido mantém o mais recente).
Modularização 13: `GameRow`/`InfoNode` sob teste; FPS não finito vira "sem medição".
Distribuição 02: publicação manual verifica pacotes e recalcula o `SHA256SUMS.txt` antes da release.
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas frentes: seguir a
modularização gradual nos módulos restantes com lógica pura (ex.: temas, bateria, rede), produto e
distribuição manual verificável. Sem release automática.

Modularização 14: regras puras de bateria/energia extraídas da leitura WMI (desgaste, veredito,
química/estado, autonomia, plano de energia) com testes de limiar. Modularização 15: veredito do
diagnóstico de rede extraído para `NetworkTest.Analyze` (sem rede) com cenários de teste.
Modularização 16: paleta de temas sob teste (chaves únicas, hex, contraste WCAG AA nos dois modos).
Modularização 17: veredito de saúde de disco extraído para `DiskHealth.Classify`, parse de referência
WMI deduplicado (usa o do `DriveMap`) e testes de limiar.
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas frentes: seguir a
modularização gradual nos módulos restantes com lógica pura, produto e distribuição manual
verificável. Sem release automática.


Modularização 18: catálogo do overlay e `HardwareErrors` sob teste. Modularização 19: regras puras da
inicialização do Windows (`ApprovedState`/`ApprovedData` do StartupApproved, extração do executável
tolerante a nulo). Modularização 20: regras puras do otimizador (`IsProtected`/`SuggestedDetail`).
Modularização 21: `AppLog.FormatLine` puro, uma entrada por linha (quebras viram espaço).
Modularização 22: consultas puras da verificação de OC (WHEA/GPU) e resumo do erro mais recente.
Modularização 23: ajustes do Windows sob teste (catálogo, selos, restauração em lote com falha parcial
preservando o backup). Modularização 24: chips seriais e diagnóstico do RESET MAKER por código de
problema. Modularização 25: limpeza USB pura (parse de COM, fabricante por VID, codificação do ComDB).
Modularização 26: argumentos por engine e escolha do executável do lançador de jogos.
Modularização 27: regras puras do cliente HowManyFPS (chave/validade do cache, mensagens de erro).
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas frentes: seguir a
modularização gradual nos módulos restantes com lógica pura (ex.: biblioteca de jogos, drivers,
sensores), produto e distribuição manual verificável. Sem release automática.

Modularização 28: regras puras da biblioteca de jogos (flags/filtro Steam, URIs Epic/Ubisoft,
ordenação). Modularização 29: seleção/diagnóstico dos sensores da CPU. Modularização 30:
instalador de apps via winget (argumentos, códigos de saída, já instalado). Modularização 31:
drivers (comparação de versões por partes, inventário, detecção de GPU, páginas AMD/NVIDIA/
placa-mãe, Windows Update). Modularização 32: benchmark de disco (nota, elegibilidade,
métricas sem infinito, validações). Modularização 33: teste de estresse (threads/RAM/padrão;
início vazio não roda). Modularização 34: formatadores e estimativas de RAM tolerantes a
valores ruins do WMI (tipo com fallback legado, EXPO/XMP, canais). Modularização 35:
informações da GPU (PerfCap, PNP, VRAM nominal, banda, DirectX, guardas de nulo).
Modularização 36: instalador do SDK Corsair (release, escolha da DLL, cabeçalho, assinante;
zip corrompido tenta o próximo candidato). Modularização 37: protocolo OpenRGB e regras
Razer Chroma sob teste. Modularização 38: benchmark de memória (cadeia de latência,
partição entre threads, métricas de carregamento).
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas frentes:
seguir a modularização gradual nos módulos restantes com lógica pura, produto e distribuição
manual verificável. Sem release automática.

Modularização 39: planejamento da verificação de superfície (segmentos, blocos,
progresso, faixas defeituosas). Modularização 40: regras puras da simulação de
jogo (resumo, grade, partição, pontuação, campo de visão). Modularização 41:
renderizador do RESET BENCH (blocos, sorteio determinístico, tone mapping;
sem threads não roda, semente zero não trava). Modularização 42: stress de GPU
(adaptador, MSAA, mensagens da janela, malha/layouts; contador de exibidos
zera a cada início). Modularização 43: estatística compartilhada dos benchmarks
de GPU e resultado de ray tracing confiável só com FPS positivo.
Modularização 44: NVML/DXGI (versões, DLL ausente, feature level, layouts).
Modularização 45: ponte iCUE (texto da estrutura, posições dos LEDs, cores).
Modularização 46: matemática dos efeitos de luz fora da interface (HSV,
matiz por carga/temperatura, respiração, suavização). Modularização 47: clock
da CPU fora da interface (média dos núcleos trabalhando, Intel híbrido).
Modularização 48: regras de segurança do stress fora da interface (limites,
parada automática; NaN não passa). Modularização 49: leitura de tags da
interface com padrão seguro e casamento de nome do adaptador. Modularização 50:
apresentação da verificação de disco (selo/veredito/linhas). Modularização 51:
cena da cena de jogo (terreno, árvore, 40 mil árvores, câmera).
Modularização 52: cena de ray tracing (malhas, 4 mil objetos, paleta, layouts DXR).
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas
frentes: seguir a modularização gradual (histórico de benchmarks/catálogo na
interface, overlay, integração), produto e distribuição manual verificável.
Sem release automática.

Modularização 53: apresentação do histórico fora da janela (filtro, resumo,
linhas, navegação das recomendações com guarda). Modularização 54: linhas do
overlay como função pura a partir de um snapshot de leituras, com
predefinições e seleção ordenada. Modularização 55: histórico de benchmarks
(CPU, por teste e ray tracing comparável só no mesmo preset+resolução) e
corte de 10 registros por teste; fração da barra sem NaN. Modularização 56:
diff de dispositivos USB (entrou/saiu, composto, supressão por evento de
volume) com correções de caixa do InstanceId e relógio. Modularização 57:
regras de falha do verificador de estabilidade OC na ordem de prioridade.
Modularização 58: quadro de iluminação (cor por efeito, sensor ao vivo) e
política de reenvio. Modularização 59: matemática do gráfico e dos anéis do
painel, sem coordenadas NaN. Modularização 60: eventos recentes do painel
(salvos + sessão). Modularização 61: geometria dos gráficos de temperatura e
de frametime. Modularização 62: apresentação do gargalo (equilíbrio
logarítmico, medidores, sessão) e filtro de busca ordinal. Modularização 63:
argumentos extras do launcher por tokens e regras de seleção de apps.
Modularização 64: benchmarks do relatório e textos da inicialização.
Pendente: validação visual/UAC no PC de Gabriel quando conveniente. Próximas
frentes: produto (guia de OC, páginas restantes), distribuição manual
verificável e validação no PC. Sem release automática.

Modularização 65: roteamento de páginas e textos da casca. Modularização 66:
guia de OC como módulo puro. Modularização 67–86: apresentação pura das
páginas restantes (Maker, Drivers, Energia/Rede, Disco, Ray Tracing,
overlay, benchmarks, otimização, gargalo ao vivo, USB, estresse, casca,
varredura, OC, lançador, integração, painel e inicialização/apps), sempre
com testes e comportamento preservado; a interface só coleta e atribui.
Produto 08: README alinhado ao privilégio sob demanda, publicação manual,
requisitos, SmartScreen e conferência SHA256. Distribuição 03: publicação
manual com confirmação digitada, trava de branch/tag × versão, licença nos
pacotes e verificação de conteúdo/arquitetura antes da release.
Pendente: validação visual/UAC no PC de Gabriel quando conveniente e a
primeira publicação manual com as travas novas. Sem release automática.

Modularização 87–101: geometria/mensagens da janela, exclusão mútua dos
testes pesados (9 pontos), histórico circular do stress, seleção de sensores
da GPU principal, classificação do WM_DEVICECHANGE, plano do render de CPU,
seleção conectados/fantasmas USB, vista da simulação, cabeçalho/rótulos do
gráfico do painel, candidatos do OpenRGB/temperatura/seleção da integração,
filtro e chips do launcher, histórico/cadência da verificação de OC, portões
de Drivers/Maker, pedido de benchmark de disco e despacho do relatório, e
mapa de navegação das 22 páginas — sempre lógica pura com testes e
comportamento preservado (endurecimentos declarados nos PRs: tag de chip
nula e tamanho de arquivo de teste malformado). Produto 11: CI também em
push na main (como o README afirma), com limite de tempo e TRX em falha.
Produto 12: LEIA-ME com o escopo atual, hash antes do SmartScreen e canal de
segurança do fork separado do projeto original. Distribuição 04: identidade
de versão nos executáveis, trava NOVIDADES/README × versão, notas só da
versão atual e conferência de FileVersion. Distribuição 05: `publicar.bat`
em paridade com a release (x86 nomeado, LICENSE, SHA256SUMS).
Pendente: validação visual/UAC no PC de Gabriel quando conveniente e a
primeira publicação manual com as travas novas. Sem release automática.

Acessibilidade 01–03: nomes acessíveis, regiões ao vivo, foco de teclado
visível, contraste AA do texto apagado, nomes por linha/contexto, idioma
pt-BR da janela e nomes dinâmicos de tema/maximizar. Histórico 03–05:
comparação antes/depois com alerta de regressão (mediana anterior),
produtores de otimização/stress, métricas visíveis, filtros completos,
limpar/exportar com confirmação e retenção de cópias corrompidas.
Segurança 01–02: allowlist de host, teto de tamanho e assinante por palavra
nos downloads executáveis; confirmação para OpenRGB fora de pasta padrão,
fonte winget fixa e pasta temporária com GUID. Distribuição 06–07:
THIRD-PARTY-NOTICES nos pacotes com guarda contra deriva, Actions fixadas
por SHA, Dependabot agrupado e timeouts. Produto 14: inventário de
privacidade (PRIVACY.md) e filtro de valor sensível no relatório.
Alertas 01–02: temperatura sustentada com histerese/cooldown/histórico e
disco crítico no histórico com deduplicação de 24 h. Entregas nos PRs
#148–#160, sempre com CI verde antes da integração.
Pendente: validação visual/UAC, Narrador/teclado e alertas em hardware
real no PC de Gabriel quando conveniente, e a primeira publicação manual
com as travas novas. Sem release automática.

Produto 15: README/SECURITY precisos sobre AMD e correções em releases de
tag. Distribuição 10–13: workflow manual de lockfile, lockfile NuGet
versionado com restore travado no CI, SBOM SPDX gerado do lockfile e
attestation de proveniência no job de release (build somente leitura).
Acessibilidade 04: nomes/ajuda de listas e tabela de sensores. Entregas
nos PRs #164–#169, CI verde antes da integração, sem release publicada.
Pendente: validação no PC de Gabriel e primeira publicação manual.

Acessibilidade 05–07: as 10 barras de progresso viraram ProgressBar
consultável (nome + percentual), nome do botão acompanha o estado
(INICIAR/PARAR/CANCELAR), gráficos restantes nomeados, foco visível em
listas/tabela e nomes dos botões dinâmicos. Produto 16: docs sincronizados
e inventário de hosts exato no PRIVACY.md com trava endurecida.
Distribuição 14–17: restore travado também na publicação, fonte NuGet
única, auditoria fail-closed, modo simular (dry-run) do publicar e
lockfile cobrindo RIDs/arquivo único. A simulação foi executada e ficou
verde (build, pacotes, hashes, SBOM; release pulado), depois de revelar e
corrigir dois NU1004. Qualidade 01: ByteSize único e código morto fora.
Produto 17: programa não fecha sem administrador nem por falha inesperada
(contenção global, tick contido, elevação opt-in dos sensores da CPU e
espera do mutex no relançamento), após validação no PC de Gabriel.
Entregas nos PRs #171–#180, CI verde antes da integração, sem release.
Pendente: revalidação no PC de Gabriel (abertura sem admin, elevação dos
sensores, Narrador/teclado) e a primeira publicação manual, decisão dele.

Qualidade 06–11: falhas que eram engolidas em silêncio passaram a deixar
registro no log local (salvamento de configuração/tema/perfil com aviso
único por sessão, perfil de jogo e plano de energia, S.M.A.R.T./letras de
unidade, adaptadores/DNS, certificado ilegível distinguido de assinante
errado, clique sem efeito, fontes de inicialização/apps e cache de FPS);
o teto de catch silencioso caiu de 90 para 68, sempre baixando no mesmo
PR. Acessibilidade 10–11: nome acessível segue a tarefa (benchmark de CPU
não se chama mais GPU; barras de disco/drivers por operação; OTIMIZANDO,
PARANDO e contagem no restaurar removidos) e o desfecho de tarefa longa
(conclusão, cancelamento, falha) é anunciado na região ao vivo, com marcos
também no teste de rede. Distribuição 19–22: SBOM sem duplicados das
seções por RID (41 pacotes, pacote-raiz e relações DEPENDS_ON, validado
no modo simular verde), manifesto SHA-256 dos 41 drivers embutidos
conferido no CI com os 4 chips visíveis ao Bundled, release conferida e
reparável (erro não vira ausência, tag órfã fora, mesmo commit é no-op,
pós-publicação confere alvo e assets, tag parcial reparada com --clobber)
e publicar.bat honesto (argumento validado, outra arquitetura intacta,
DLL iCUE só no x64). Entregas nos PRs #191–#202, CI verde antes de cada
integração, sem release publicada.
Pendente: checks secundários no PC de Gabriel (histórico/recomendações,
relatório anonimizado, OC travado com monitoramento vivo, overlay,
Narrador/teclado, publicar.bat local) e a primeira publicação manual,
decisão dele. Sem release automática.

Acessibilidade 12–16: marcos e desfecho anunciados em todas as tarefas
longas (benchmarks, OC/RT, drivers GPU/WU/backup, drivers seriais e IDE,
gargalo com fração real do tempo, USB/COM e jogos), com guardas estáticas
por arquivo. Qualidade 12: falhas reais restantes deixam registro (GPU,
bateria WMI, jogo ignorado por loja, ponto de restauração, licença do
Windows Update, inicialização removida, COM preso); instalador rejeitado só
é dado como descartado se foi apagado de fato; limpeza de cache da Arduino
IDE conta itens não apagados. Teto de catch silencioso: 55. Entregas nos
PRs #203–#210, CI verde antes da integração, sem release publicada.

Distribuição 24–27 e Produto 19–20: release `latest` do mesmo commit é
reparada (asset estranho removido, --clobber, título/notas) em vez de
no-op, tag conferida contra o commit do job; SBOM inclui os runtime packs
.NET embutidos com versão do deps.json por RID (simulação verde, runs
49141157500 e 49142548804, sem publicar); Dependabot enxerga os pacotes de
teste; PRIVACY.md cobre os hosts de redirecionamento e viaja nos zips e no
publicar.bat. Qualidade 13–14: coletores e ações degradadas deixam
registro; teto de catch silencioso caiu para 34. Entregas nos PRs
#211–#218, CI verde antes da integração, sem release publicada.

Qualidade 15–18: Steam, iluminação e janela deixam registro; falha real
mascarada (cache de FPS, JSON da release do SDK, fluxo de rede, sessão
OpenRGB/Razer, winget órfão após cancelamento) e limpeza com resíduo ou
sessão presa (arquivos de teste, temporários, iCUE/Razer, fila da GPU,
fechamento da iluminação) passaram a registrar no log local. A guarda de
catch silencioso conta toda grafia de silêncio (nu, tipado vazio, só
comentário; teto 21) e o restante é sonda/dispose/cancelamento legítimo
documentado; WmiDate virou helper único. Acessibilidade 17–20: início,
cancelamento e recusa de tarefas longas anunciados na hora (sem silêncio
até o marco de 25%), benchmark de disco e drivers com marcos, iluminação,
ajustes, inicialização, seleção de aplicativos, drivers e Maker anunciam
resultado; atualização automática ao abrir a página segue silenciosa e
botões desabilitados preservam/devolvem o foco. Produto 21–22: PRIVACY e
SECURITY sincronizados; LEIA-ME explica que o SHA256SUMS.txt é download
separado da mesma release e traz o comando da atestação. Distribuição
28–29: SBOM inclui os 41 drivers embutidos (CONTAINS + SHA-256 do
manifesto) e a validação confere unicidade de IDs de pacotes e arquivos,
formato de checksums, purl/campos mínimos e documentNamespace (simulação
verde, run 49147641702, build success e release pulado, sem publicar).
Entregas
nos PRs #219–#230, CI verde antes de cada integração, sem release
publicada. Pendente: checks secundários no PC de Gabriel
(histórico/recomendações, relatório anonimizado, OC travado com
monitoramento vivo, overlay, Narrador/teclado/foco, publicar.bat local),
consentimento de escrita no Linear e a primeira publicação manual,
decisão dele. Sem release automática.

Atualização automática no app (decisão de Gabriel em 2026-12-14, Linear
GAB-7: usuário não roda script para atualizar), PRs #471–#473, CI verde
antes de cada integração, sem release publicada. Núcleo puro
(`AppUpdate.cs`): só a release oficial do fork, rascunho/pré-release
recusados, versão concordando entre tag/título/notas, conjunto exato de
assets e do `SHA256SUMS.txt`, nunca downgrade. Download verificado
(`AppUpdateService.cs`): executável direto da arquitetura do processo,
redirect manual conferido salto a salto, tamanho exato, SHA-256 contra
sums e digest da API, PE/FileVersion conferidos; 404 é estado dormente
honesto enquanto não houver primeira publicação. Troca com rollback
(`AppUpdateSwap.cs`): cópia do executável atual como ajudante com token
tipado e journal com fases, backup `.anterior` e de
configurações/histórico, marcador de confirmação só após a janela
aberta, reversão automática sem confirmação em 90 s, backup mantido até
a próxima abertura e resgate manual documentado. Nunca atualiza elevado
nem pede administrador só para atualizar. Interface: verificação ao
abrir no máximo uma vez por dia (desligável na página de Histórico),
dois consentimentos (baixar; instalar/reiniciar), versão recusada ou
que falhou não volta no automático, anti-rollback pela maior versão já
vista. Limite declarado: SHA-256 + HTTPS + allowlist não são assinatura
do mantenedor; assinatura destacada do `SHA256SUMS.txt` é decisão
pendente de Gabriel antes da primeira publicação manual. Validação real
da troca no PC só depois da primeira publicação (publicar uma versão,
instalar a anterior e deixar ela se atualizar).

Rodinha do mouse (Linear GAB-6, defeito real de validação em
2026-12-14): para cima rolava, para baixo não descia nenhuma página,
mesmo após a interceptação da PR #470. A PR #475 (versão 0.17.1, lateral
mostrando a versão completa) cobre as causas restantes: resíduo
fracionário de rodinha de alta resolução acumulado
(`WheelScrollRules.AccumulateStep`; passo de 0,4 px era truncado
descendo e movia subindo), evento só marcado tratado se o offset mudou
de fato (alvo interno que absorve sem mover devolve para o ancestral),
fallback para o menor ScrollViewer visível sob o ponteiro e diagnóstico
no log local uma vez por sentido (delta, alvo, offset antes/depois),
além de abertura registrando versão/processo/elevação e segunda
abertura registrando que só focou a instância antiga. O script completo
de validação de Gabriel fecha a instância antiga antes de compilar,
baixa a main sem cache, para se a compilação falhar e mostra
versão/hora do executável e o processo novo. GAB-6 segue aberto até a
revalidação no PC; se ainda não descer, o log local diz se o evento
chegou, com que delta e se o offset moveu.

Assistente DDU guiado (Linear GAB-8, decisão de Gabriel em 2026-12-14)
e rodinha (GAB-6), PRs #477-#479, versão 0.17.2: o DDU
(Display Driver Uninstaller, da Wagnardsoft) não é embutido, baixado
nem redistribuído pelo programa, porque a licença restringe a
distribuição ao site oficial. Núcleo puro `DduGuide.cs` (página/guia
oficiais exatos, quando usar/não usar, checklist de preparo em 5
itens, validação de caminho, fabricantes da assinatura em lista
fechada) e cartão na página Drivers: localização assistida sob clique
ou manual, conferência de nome/disco local sem rede nem link,
metadados, assinatura Authenticode com falha fechada mostrando o
assinante, SHA-256 e assinatura reconferidos imediatamente antes de
abrir, confirmação padrão Não, passos de modo de segurança/marca/
Clean and restart (shutdown só ao trocar a placa), reinstalação antes
de reconectar, conferência do driver depois e histórico sem caminho
pessoal. PRIVACY cobre `www.wagnardsoft.com` (clique abre o navegador;
nada é enviado nem baixado pelo programa). GAB-6: o log real da
v0.17.1 mostrou delta 240 para cima e rajadas de OverflowException
contidas ao descer; a PR #478 prende delta/linhas a faixa sã, contém
a exceção por alvo com diagnóstico e fallback de passo de linha, e o
log passa a incluir o primeiro método da pilha sem caminho. GAB-6,
GAB-7 e GAB-8 seguem abertos até validação no PC de Gabriel (rodinha
nos dois sentidos conferindo v0.17.2 na lateral; cartão DDU visual e,
se ele quiser, localizar um DDU baixado da página oficial para
confirmar o assinante real; atualização automática só após a primeira
publicação manual, decisão dele).

GAB-6 causa raiz (PR #481, versão 0.17.3): o log real pós-#478
localizou a OverflowException em `MainWindow.HotkeyHook`. O hook de
mensagens da janela convertia `wParam.ToInt32()` para testar o atalho
global em TODAS as mensagens; na rodinha para baixo o delta assinado
(-120) vai no HIWORD, o wParam vira 0xFF880000 (maior que
int.MaxValue) e a conversão estourava, matando a mensagem antes de a
página rolar — subir (delta 240, wParam 0x00F00000) cabia num int e
funcionava, o que explica a assimetria desde o início. Correção: o
hook só converte o wParam em WM_HOTKEY/WM_DEVICECHANGE e
`WindowGeometry.WParamLow32` trunca os 32 bits baixos sem estourar
(id do atalho do overlay e código de dispositivo preservados);
`WindowGeometry.WheelDelta` lê o delta assinado via short. Teste com
os valores reais dos dois sentidos e da forma com sinal estendido de
32 bits. GAB-6 segue aberto até Gabriel revalidar no PC com o script
completo conferindo v0.17.3 na lateral (rodinha baixo/cima no meio de
página longa e Ctrl+Shift+O do overlay).

GAB-6 resolvido e revalidado no PC (v0.17.3, Gabriel confirmou a
rodinha nos dois sentidos) e fechado no Linear. Na sequência, GAB-9
(banco de GPUs antigas e variantes) e os polimentos da validação
(PRs #483–#486, versão 0.17.4): AMD RX 400/500/Vega/5000/6000 e
7600 XT, NVIDIA Maxwell/Pascal/Turing/Ampere restante e Intel Arc,
com desempate de variantes pelo modelo em tokens inteiros e fallback
honesto sem nome confirmado; unidades corrigidas por arquitetura
(SM Turing 64, Xe-core 128). Polimentos: zeros de sensor sem leitura
viram "—", bool do WMI vira Sim/Não, linha de VRAM do WMI (teto de
4 GB) fora da página Sistema, RESTAURAR/slider de OC contidos nascem
desabilitados, selo de ajuste em coluna própria, apps sem
pré-seleção, gargalo sem jogo aguarda em vez de diagnosticar e driver
AMD legado (RX 400/500/Vega) reconhecido na página oficial do modelo.
Pendente: revalidação no PC com o script completo conferindo v0.17.4
na lateral (RX 570 reconhecida com 8 GB, driver AMD, polimentos) e a
decisão da primeira publicação manual de Gabriel. Sem release
automática.

## Lote PRs #488–#493 (2026-12-14, pós-revalidação v0.17.4)

- #488 Distribuição 56: release por tag compatível com a atualização
  automática (título oficial, latest do GitHub, tag curta concorda em
  maior.menor com o patch do título/notas) — achado alto da revisão
  final: antes o updater nunca veria uma release só por tag.
- #489 Qualidade 35: falha de rede/timeout do download com retorno em
  português, progresso sem inundar o Narrador, botão cancelar com
  nome acessível certo.
- #490–#491 Interface 08–09: contraste dos painéis de cena (AA no
  modo claro), item da busca Ctrl+K no padrão, painel inteiro em
  vidro, barrinha de navegação selecionada, raios overlay/toast,
  Faint na guarda de contraste.
- #492 Qualidade 36: banco de GPUs sem duplicata e sem 2048SP errada,
  cortes sem partir emoji, categorias de sensor traduzidas, NVML 0
  sem valor cru, DDU com checklist de fonte única e anúncio.
  (CI falhou 2x por escape/classe no teste novo, corrigido no PR.)
- #493 Produto 114: documentos pré-publicação honestos (README rede
  ao abrir, PRIVACY inventário completo, drivers sem afirmação de
  redistribuição sem base, Vortice.Dxc.Native NOASSERTION).
- Pendências de Gabriel (não bloqueiam): revalidar v0.17.5 no PC com o
  script completo (vidro do painel, barrinha de navegação, busca
  Ctrl+K, modo claro nos benches), decisão da primeira publicação
  manual e da assinatura destacada do SHA256SUMS.txt. Sem frente
  segura conhecida além de manutenção, defeitos novos de validação e
  vidro das páginas internas em lotes com validação visual.


## Lote PRs #495–#501 (2026-12-14, primeiro ciclo com complemento de qualidade)

- Método novo aplicado: estado real verificado antes do lote (main
  d4e3e81, sem PR aberta, só main, nenhuma release, CI e simulação
  verdes), três análises paralelas somente leitura (GAB-2, qualidade,
  interface/1% low) e entregas pequenas com teste que falharia sem a
  correção. Qualidade medida por defeito que não volta, não por PR.
- #495 Segurança 20 (achado ALTO do GAB-2): journal da atualização
  validado em formato fechado (caminhos derivados do executável,
  versões estritas, hash/nonce exatos); journal inválido descartado
  sem tocar em caminho citado; limpeza só ao lado deste executável;
  ajudante recusa elevação; URL final exige porta padrão.
- #496 Qualidade 37: supervisão do stress (sensor que some aborta
  após carência de 5 s, supervisão independente do Refresh), RAM sem
  alocação aborta/inconclui OC, parcial avisa, Stop retorna bool e
  "Parado" só após encerrar de verdade. CI inicial falhou na guarda
  antiga do Join, corrigida no PR.
- #497 Interface 10: vidro em 31 cartões das páginas internas com
  rolagem + CardTemplate Energia/Rede, com guarda por página.
  Aguardando revalidação visual de Gabriel; não declarar pronta.
- #498 Produto 116: 1% low único (média dos piores 1%) na cena de
  jogo, RT, overlay/gargalo e simulação; aquecimento de 2 s fora em
  passada longa. CI inicial falhou em expectativa do teste novo
  (20 FPS, não 10), corrigida no PR.
- #499 Produto 117: sessão de gargalo só diagnostica amostras com
  jogo; sem jogo, sem métrica inventada; "1% low 0" vira sem leitura.
- #500 Qualidade 38: Apps com finally, PawnIO sem cmd /k, winget
  recusado elevado, confirmação para jogo/auxiliares/OpenRGB
  elevados, auxiliar fecha pela árvore e handles descartados.
- #501 Qualidade 39: fechar apps só nos processos listados
  (PID+início+sessão+nome), sem reconsulta por nome.
- Gabriel revalidou a v0.17.5 no PC em 2026-12-14 ~18:05 -03
  (Ctrl+K visível, sensores normais, rodinha perfeita em página
  longa). Pendências de Gabriel (não bloqueiam): revalidar v0.17.6 no PC com
  o script completo baixar-e-abrir-reset-explode.ps1 (vidro das
  páginas internas em escuro/claro/alto contraste, Tab, rodinha,
  Ctrl+K; diálogos de elevação só se abrir como administrador; sem
  carga pesada enquanto backup/chave do BitLocker não confirmados),
  decisão da primeira publicação manual e da assinatura destacada
  do SHA256SUMS.txt. Próxima frente: vidro restante
  (Benchmark/OC/Gargalo/Stress e páginas Grid) em lote com
  revalidação visual, manutenção e defeitos novos de validação.
  Sem release automática.

- Gabriel revalidou a v0.17.6 no PC em 2026-12-14 ~18:38 -03
  (cartões legíveis, Ctrl+K visível, gargalo aguardando jogo,
  benchmark 2.618, rolagem em página longa perfeita) e mandou
  continuar. Revisão final pré-publicação (GAB-2) sem achado alto
  restante; médios residuais já decididos por Gabriel (assinatura
  destacada do SHA256SUMS pendente dele, drivers embutidos).
- #503 Qualidade 40: stress não começa sobre benchmark/OC/rede;
  leitura de sensor velha (refresh falhou) conta como ausência na
  supervisão e aborta vencida a carência.
- #504 Qualidade 41: powercfg fail-closed nos dois chamadores
  (`PowerCfgRules`); sem plano conhecido não ativa alto desempenho
  temporário nem grava backup nulo; restauração falha preserva backup.
- #505 Interface 11: vidro nos 4 cartões do Gargalo + `ClearValue`
  no cartão de alerta; aguardando revalidação visual.
- #506 Qualidade 42: fechar detentores COM por identidade
  (PID+início+nome+sessão, espera saída), `IdeRunning` sem vazar
  Process, driver serial ilegível distinto de "sem driver".
- #507 Qualidade 43: espera pós-kill do processo externo com teto
  de 5 s, timeout validado antes de iniciar, callback de linha contido.
- Pendências de Gabriel (não bloqueiam): revalidar v0.17.7 no PC com
  o script completo baixar-e-abrir-reset-explode.ps1 (vidro do
  Gargalo em escuro/claro/alto contraste, Tab, rodinha, Ctrl+K;
  sem carga pesada enquanto backup/chave do BitLocker não
  confirmados), decisão da primeira publicação manual e da
  assinatura destacada do SHA256SUMS.txt. Próxima frente: vidro
  restante (OC/Stress/Benchmark e páginas Grid) em lotes com
  revalidação visual, qualidade restante (sucesso pnputil, logs que
  faltam, async void residual) e defeitos novos de validação.
  Sem release automática.

