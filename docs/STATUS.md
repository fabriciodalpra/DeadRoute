# Dead Route — Status atual

> Atualize este arquivo ao fim de cada sessão de trabalho (o que mudou, o que falta, problemas conhecidos).

**Última atualização:** 2026-12-03
**Marco:** M2 — Co-op e IA (M0/M1 com código pronto; faltam playtest humano e celular)
**Estado:** projeto aberto no Unity 6000.3.11f1, compila sem erros; menus 2 e 3 rodados; Play com **Host local** funcionando (jogador nasce na safe room, câmera segue, lobby 1/4).

## 2026-12-03 — HUD da referência e novos especiais

- **HUD** no visual da imagem de referência (D21): painel de vida com coração e barra vermelha (canto superior direito),
  faixa de objetivo e faixa vermelha de alerta (caído, agarrado, coberto de vômito), botões Pílula/Atadura/Dar/Empurrar/
  Usar/Atirar e analógicos com a arte da referência, cartões de arma numerados com o selecionado em amarelo. Conferido
  por render no editor; **falta ver no celular** (APK gerado, aparelho desconectado no momento).
- **Especiais novos** (D22), testados no editor com host: Chorona enfurece por proximidade e derruba com um golpe;
  Saltador pula, prende e solta com dano de aliado; entulho do Brutamontes acerta (−20) a 18 m; vômito do Inchado cobre
  o jogador, chama 10 zumbis e mostra a tela verde. Fuga da Chorona depois de rasgar não foi vista (solo: cair encerra
  a tentativa) — testar com 2 jogadores.

- **Cenário da Fase 1** (D23): rio canalizado com água e ponte, ruas com calçada, postes, hidrantes, quintais com
  objetos, cercas e alambrados no lugar dos muros cinza, estacionamento com vagas, posto com cobertura das bombas,
  centro com semáforos e barricadas, arena como posto de quarentena (barracas, caminhão do exército, holofotes) e safe
  rooms como abrigos. NavMesh conferida (rio só pela ponte) e mureta testada em Play. **Falta medir fps no celular**
  com a cena nova (~1 M triângulos no total, 1,8 mil renderers estáticos).

- **Celular (Moto G8 Plus), 2026-12-03:** Fase 1 nova a 30 fps no Baixo depois de trocar os materiais Synty por cópias
  opacas (GPU 40 → 26 ms). Chão piscando (z-fighting) corrigido: camadas do chão afastadas e plano próximo da câmera em
  2 m. Número da vida voltou a aparecer. Botão Atirar removido: tiro só no analógico de mira (inclinar mira e atira;
  dedo parado 2 s atira — conferido por toque simulado no aparelho).
- **Vitrine "Ver especiais"** (menu principal, ou `-dr-showcase`): Fase 1 sem horda, especiais um por vez perto do
  jogador com o nome na tela, sem dano no jogador; o próximo vem quando o atual morre ou após 25 s.
- **Ataques de zumbi**: 4 variações geradas nos músculos humanoides (garra direita, garra esquerda, agarrar e morder,
  pancada dupla), sorteadas a cada ataque; o UAL1 só tem socos. A pose agachada (Chorona/Saltador) também foi refeita.
  Obs.: neste avatar os músculos frente/trás saem invertidos (tratado no gerador).

- **Bot ajudante (solo)**: jogando sozinho numa fase, o host ganha um jogador controlado pela IA (`BotDriver`, agora
  também fora do build de desenvolvimento) que segue, atira, empurra, revive, usa cura e ajuda nos pontos co-op (o
  que você segura e falta gente, a outra alavanca do par, o passo seguinte como a corda). Identidade própria
  (`PlayerHealth.ActorId` = 60+) para dano, coleta, cor e estatísticas. Opção "Bot ajudante (solo)" em Opções, ligada
  por padrão; sai quando entra outro humano. Testado no editor: impulso no muro, bot jogou a corda, jogador subiu.
  Corrigido junto: outro jogador parado no ponto co-op não bloqueia mais a linha de visão.
- Inventário empilha até 3 de cada item (`PlayerData.MaxPerItem`), com contador nos botões. Itens e drops brilham
  (anel de luz e faíscas). Clima de anoitecer com neblina. Tiro segurando em 0,7 s.

- **Armário de resgate e ações** (2026-12-03): armário vira barraco de chapa com porta tapada (Synty); preso fica sem
  controle e anima batendo na porta; outros jogadores veem marcador "ALIADO PRESO" com distância (seta na borda da tela);
  bot ajudante vai abrir. Animações de ação replicadas (`PlayerRevive.Action`): ajudar aliado ajoelhado (reviver/curar),
  ativar (pontos co-op), subir pela corda, preso; gesto de pegar item. Corda do muro com o modelo do pacote. Cobertura
  do posto some quando o jogador passa por baixo (`RoofFade`). Testado no editor: preso → ação 4 → bot abriu.

- **Noite** (2026-12-04, D26): lua, postes e holofotes acesos (24 luzes na Fase 1), neblina só longe. Render no editor
  conferido; **falta medir fps no Moto G8 Plus** (celular desconectado; APK gerado).

## Testado em 2026-11-29

- Pacotes instalados (versões em `Packages/packages-lock.json`). Removido `com.unity.modules.vibration` (não existe no 6.3).
- URP mobile ativo (`Settings/DR_Mobile_URP.asset`), cena `Scenes/Greybox_Test.unity` e `Prefabs/Player.prefab` gerados.
- Host local na porta 7777 OK. **4 jogadores com Multiplayer Play Mode** (host + 3 virtuais via Entrar local 127.0.0.1):
  todos aparecem e se movem em todas as janelas.
- **Online por código** (Sessions + Relay) OK no editor: projeto vinculado ao Unity Cloud ("Dead Route (3)", org Fabricio Dalpra);
  Relay funcionou sem ativação manual no painel. Host cria sala, jogador virtual entra com o código.
- Console só com avisos inofensivos (Leak Detected de 1 alocação persistente, depth memoryless do URP).
- **Unity MCP** (pacote `com.coplaydev.unity-mcp` v10.0.0) instalado: o Claude Code lê o Console, roda menus e entra em Play
  com o editor aberto. Servidor HTTP em `127.0.0.1:8765` (a 8080 está ocupada por outro app nesta máquina).
- Módulo Android Build Support instalado; plataforma trocada para Android (menu 2). APK de desenvolvimento gerado com sucesso
  (`Builds/Android/DeadRoute-dev.apk`, ~57 MB). Falta instalar e testar em celular.

## M2 em andamento

- Obstáculos co-op: `Interaction/CoopInteractable` (mín. jogadores, tempo, mais gente = mais rápido, decai sem
  gente, repetível, linha de visão, ativo/inativo; host valida; quem segura não atira) + `IHoldInteractable`
  (Interagir genérico via `PlayerRevive`: aliado caído > interativo mais perto; armário também usa) +
  `IOpenSignal`/`OpenableBarrier` (porta sobe, colisor e NavMeshObstacle somem), `LeverPair` (2 alavancas em 2 s),
  `PushVehicle` (posição = progresso replicado), `BoostWall` (impulso 2 juntos → corda do outro lado → subir).
  `Level/IAttemptReset` reseta tudo no recomeço. HUD mostra "Precisa de mais N jogadores" / progresso.
- Qualidade e opções: `Core/GameSettings` (Boot, persistente; PlayerPrefs): perfil Automático/Baixo/Médio/Alto
  troca `QualitySettings.renderPipeline` (`Settings/DR_URP_Baixo` 75% sem sombra sem MSAA, `Medio` 90% sombra 20 m
  MSAA 2x, `Alto` 100% sombra 35 m MSAA 4x); automático por memória/núcleos/memória de vídeo; 30 fps no celular
  (60 só no Alto); guarda volumes e mira assistida para o menu de opções.
- Menu em UI Toolkit (`UI/Menu/Menu.uxml/.uss`, `MenuController`, Boot, persistente): criar sala online, entrar
  por código, jogo local (host/IP), opções (qualidade, música, efeitos, mira assistida) e pausa com sair da sala.
  A sala (cena Lobby + `Net/LobbyRoom`) mostra código, jogadores e prontos (`PlayerProfile`), dificuldade (host
  muda) e o botão Começar do host. `-dr-host` continua começando a fase direto (`SessionManager.AutoStartLevel`).
  Testado no editor: menu → sala local → dificuldade/pronto → Começar → fase → pausa → sair → menu; opções.
- Mira assistida (opção, padrão ligada): com o analógico, puxa a mira para o zumbi mais alinhado num cone de 12°
  até 16 m (`PlayerData`). Mouse sem assistência.
- Som (`Audio/GameAudio`, Boot, persistente; números em `Data/Audio.asset`): canais Armas/Zumbis/Ambiente/UI/Voz
  multiplicados pela opção de efeitos, ducking de música e ambiente em explosões e avisos de horda, 24 vozes 3D
  reaproveitadas, ouvinte na altura do personagem (os das câmeras são desligados). Sons provisórios gerados em
  código (`ProceduralSfx`: 6 armas, recarga, golpe, empurrão, morte e gemido de zumbi, explosão, dor, queda,
  reviver, clique, vento) e música em 4 camadas (`ProceduralMusic`, 96 BPM em Lá menor) que segue os zumbis
  perto do jogador local, o aviso de horda e o chefe vivo. Testado no editor: camadas sobem com 12 zumbis perto,
  tiros/recarga/empurrão/morte/explosão/dor/queda tocam, ducking 0,30 → 0,17, horda puxa a ação.
- Amigos (`Net/FriendsManager`, Boot; pacote `com.unity.services.friends` 1.4.1): login anônimo ao abrir o jogo,
  nome `Nome#1234` (mudar na tela Amigos), adicionar pelo nome completo, aceitar/recusar/cancelar pedidos, remover,
  lista com status (no menu / na sala 2/4 / jogando / offline). Na sala online, "Convidar amigos" manda convite;
  quem recebe vê o aviso "X te convidou" com Entrar/Recusar. Amigo esperando numa sala online com vaga mostra
  "Entrar". Testado editor + build Mac (`-dr-profile bob`, conta separada): pedido aceito, status atualiza,
  convite → Bob entrou na sala; Bob criou sala → editor entrou pela lista; aviso de convite → Entrar funcionou.
  Argumentos de teste: `-dr-profile`, `-dr-name`, `-dr-add-friend`, `-dr-friend-bot`, `-dr-online-host`.
  Sem conta permanente ainda (Q6): reinstalar o app perde a lista.
- Arte provisória (D17): Fase 1 vestida com Kenney (CC0) — casas na rua A, lojas/quiosques/posto, prédios no
  trecho C, casas/árvores/prédios de fundo fora dos muros. ~40 batches, ≤ 56 mil triângulos (Alto). Personagens,
  zumbis e carros continuam greybox até baixar o kit da Quaternius (Drive bloqueado por cota hoje).
- Personagens animados (Quaternius, CC0): jogadores (4 aparências, arma equipada na mão), zumbis e especiais
  tingidos, boss, carros da Fase 1. Testado em Play: correr com a SMG (MoveGun), 60 zumbis correndo, animação de
  ataque ao encostar. Falta conferir de perto golpe corpo a corpo, caído e reviver.
- Clima visual (`GreyboxSceneBuilder.Atmosphere`): sol de fim de tarde com sombra suave, ambiente em 3 cores,
  neblina linear 35–95 m, fundo sólido (sem skybox), Volume global `Art/PostFX/DR_Volume` (saturação −18,
  contraste +12, vinheta, tonemapping neutro). `CameraRig/CameraQuality` desliga o pós no perfil Baixo.
- Mesh LOD automático (Unity 6) nos personagens; limite por perfil em `GameSettings` (Baixo 10, Médio 6, Alto 3).
  40 zumbis na tela: 411 mil → 163 mil triângulos (limite 10), ~95 draw calls.
- Animações conferidas em Play: golpe (Swing com taco), caído (Downed) e voltar a andar ao reviver.
- APK de desenvolvimento gerado em 2026-11-30 (`Builds/Android/DeadRoute-dev.apk`, 84 MB, 0 erros) com toda a
  arte nova. Ainda não rodou num celular (nenhum aparelho conectado).
- Bateria com host (editor) + 3 clientes-bot do build Mac em 2026-11-30: todas as 7 armas causam dano/abates
  pelos clientes; Corredor, horda por gatilho, especiais e drops funcionam com clientes; rede ~7 KB/s por cliente
  com 30–46 zumbis (ZombieSyncManager dispensado). Bug corrigido: carregar a fase dentro do `OnServerStarted`
  derrubava o host (NullReference no NetworkSceneManager) — agora espera um quadro.
- Fase 1 com host + 3 clientes-bot: armário de resgate, crescendo, chefe e fim da fase funcionam com clientes.
  Bug intermitente: o jogador do host sumia quando clientes entravam durante o carregamento da fase (2 de 5
  tentativas, sem causa confirmada). Rede de segurança no `SessionManager`: depois de cada troca de cena e a cada
  2 s o host recria o jogador de quem estiver sem (aviso no log). Testado removendo o jogador de propósito.
  Bots não passam mais pílula em vai e volta.
- **Synty integrado (2026-12-03, D20):** cenário da Fase 1 e personagens Synty animados com a UAL Pro; armas Synty na
  mão; 1 draw call por zumbi. Testado em Play: correr em diagonal para trás atirando para frente, horda de 42 zumbis
  (~105 draw calls). Pendente: muros ainda cinza; Greybox_Test continua com a Kenney; refazer build Mac/APK com o Synty.
- **Primeiro teste em celular (2026-12-03, Moto G8 Plus: Snapdragon 665, Adreno 610, 4 GB, 2280x1080):**
  gargalo é a GPU. Médio = 21–29 fps (GPU 31–48 ms); Baixo = 30 fps estáveis (GPU 23 ms). Detecção passou a
  escolher Baixo abaixo de 5 GB; no modo Automático o jogo desce um perfil se a GPU passar de 30 ms por 6 s e
  lembra disso. Ajustes pedidos pelo Fabricio no teste: personagens Synty estavam virados (corrigido), traçante
  sai reto do cano, botão "Atirar" (mira travada, dá para recuar atirando), analógicos flutuantes em cada metade
  da tela, velocidades −25% (jogador 4 m/s, comum 1,9, corredor 4,2), botões com retorno visual, botões de teste
  escondidos no celular (`-dr-devhud`). Argumentos de teste no Android: `adb shell am start ... -e unity '-dr-host -dr-perf -dr-quality 0'`.
- **Segunda rodada no celular (2026-12-03):** zumbis ≥15% mais lentos que o jogador (máx. 3,4 m/s); tronco gira na
  hora para a mira e pernas acompanham (giro no lugar parado; yaw da mira sincronizado em 1 byte); traçante vira
  projétil animado (risco de 2,5 m a 90 m/s); interface de toque nova (`TouchActionBar`: armas + arremessável
  embaixo no centro com ícones renderizados do Synty, tocar troca/recarrega/joga; itens junto ao HP;
  Atirar/Usar/Empurrar à direita acima do polegar); segurar o dedo 2 s no analógico de mira atira; mira assistida
  30°/18 m só com arma de fogo; prédios Synty não somem mais — silhueta azul do jogador atrás deles (RenderObjects
  com stencil, camada `Silhouette`); brilho da janela fixo (sensor de luz não escurece); console de erros do build
  de desenvolvimento desligado no celular; controles de toque somem com menu aberto.
- **Fase 1 — Bairro Perdido** (`Scenes/Fase1_BairroPerdido.unity`, gerada pelo menu 3 junto com o parque de testes;
  código em `Editor/Tools/GreyboxSceneBuilder.Fase1.cs`): ~300 m em Z. Safe room (z 0) → Trecho A rua residencial com
  casas, becos e quintais, horda em z 50 (z 4–92) → muro alto co-op fecha a largura toda (z 92) → Trecho B
  estacionamento com carros e quiosques, horda em z 130 (z 92–160) → posto: `Level/CrescendoEvent` (interruptor do
  alarme; 2 min de ondas de todos os lados a cada 12 s, diretor pausado, contador "ALARME! Aguentem m:ss" no HUD;
  portão norte abre no fim) (z 160–202) → Trecho C rua estreita com rota alternativa pelo beco (z 202–250) →
  `Level/BossArena` (Carrasco nasce quando alguém entra; saída abre quando ele cai; pilares e mureta de cobertura)
  (z 250–290) → safe room final (z 298). 3 armários, 13 pontos de loot, munição no posto e antes do boss.
  **É a primeira fase da sala** (`SessionManager.firstLevelScene`); `-dr-level Greybox_Test` abre o parque de testes.
- Spawns só em pontos com caminho completo até o grupo (não nascem atrás de muro/portão fechado).
- Testado no host com 2 jogadores (imunes): NavMesh fechado pelos obstáculos; muro → crescendo (ondas, portão abre,
  diretor volta) → arena (boss nasce, saída fechada até ele cair) → safe room final → resultados.
- Cutaway: `CameraRig/CutawayController` (câmera; a cada 0,1 s esferas da câmera até cabeça e pés do jogador
  local) esconde `CameraRig/CutawayTarget` no caminho (malha some, sombra fica; volta após 6 frames fora).
  Prédios, paredes de safe room e muro marcados. Testado: jogador no beco atrás do prédio fica visível.
- **Fluxo de cenas** (TECH.md): `Scenes/Boot.unity` (índice 0: NetworkManager, Session com lobby/HUD de teste,
  `GameRules` — tudo DontDestroyOnLoad; `Core/BootLoader` vai para o Lobby) → `Scenes/Lobby.unity` (espera sem
  rede) → host abre a sala e o `SessionManager` carrega a fase pelo NGO (clientes acompanham) → sair volta ao
  Lobby. **Play no editor sempre começa no Boot** (`EditorSceneManager.playModeStartScene`), mesmo com a fase aberta.
  Builds usam as cenas do Build Settings (Boot, Lobby, Greybox_Test).
- Fim de fase: `Level/EndSafeRoom` (todos os vivos dentro por 3 s → porta fecha; caídos/mortos/presos ficam para
  trás; contagem no HUD) → `Level/LevelFlow.ServerComplete` (para o diretor, some com os zumbis, resultados por
  jogador: abates, dano, revividos, fogo amigo — `Level/MatchStats`) → em 10 s carrega a próxima fase (vazio =
  repete). Na nova fase o grupo nasce na safe room; vida e itens carregam (jogadores atravessam a troca de cena);
  mortos voltam com 50 de vida.
- Testado no host: lobby → fase → safe room final → resultados → fase recarregada com a vida mantida, 1
  NetworkManager e 1 GameRules, pool funcionando.
- Boss: `AI/ExecutionerAbility` + prefab `Zombie_Executioner` (3000 de vida × `BossHealthMultiplier`; frente
  recebe 15% do dano, lados 60%, costas/placa laranja 100% × multiplicador da arma; gira devagar (100°/s);
  pancada em cone de 120° na frente, 35 de dano, aviso de 1,1 s; fúria < 30%: velocidade × 1,4 e ataques mais
  rápidos; imune a empurrão/atordoamento; 3 drops ao morrer; evento `Defeated` em todos). Barra de vida no topo do
  HUD. Ainda sem arena/gatilho: entra com o layout da Fase 1.
- Diretor: `AI/AIDirector` (NetworkObject de cena; espera o grupo andar 12 m; intensidade 0–100 por jogador por
  dano, queda e zumbis a < 5 m, decai sem estresse; BuildUp = zumbis aos poucos (até 7 por jogador, 20% Corredor)
  + especiais (25–45 s ÷ frequência da dificuldade, máx. 2, tipos variados) → Peak quando intensidade ≥ 70 ou 90 s
  (horda 16 × dificuldade) → Relax 30–45 s até intensidade < 25). Spawns via `ZombieSpawnService` fora da tela e
  **atrás do grupo** (direção de avanço medida a cada 2 s). Loot: `Interaction/LootSpot` (6 na cena) preenchido
  quando alguém chega a 25 m, com cura privilegiada se a vida média < 55. Números em `Data/Director.asset`.
  Prefab `Zombie_Runner` criado. Spawner de ambiente do M1 desligado. Recomeço apaga drops e reseta o diretor.
- Especiais: `AI/SpecialAbility` (base: telegraph replicado faz o Visual pulsar; habilidade assume o zumbi
  enquanto age) + `BruteCharge` (para, avisa, investe; parede encerra e atordoa), `SpitterAbility` (meia
  distância, cospe poça `Area_Acid`; poça menor ao morrer), `GrabberAbility` (meia distância até poder agarrar;
  puxa e fere; preso não anda/atira/usa nada — `Player/PlayerRestraint`; só dano/empurrão de ALIADO solta e
  atordoa; língua desenhada em todos), `ScreamerAbility` (grita 1,8 s; chama 12 × dificuldade fora da tela via
  `AI/ZombieSpawnService`), `BloaterAbility` (explode ao morrer e atrai). Números em `EnemyData.Ability*`
  (o gerador preenche quando zerados). Sons de aviso gerados em código (`Audio/ProceduralSfx`,
  `Audio/SpecialWarningAudio`). Especiais sempre dropam (`Interaction/LootDrop` + prefab `Item_Drop`, some em 60 s).
  Prefabs `Zombie_Brute/Spitter/Grabber/Screamer/Bloater` (silhueta por escala e cor própria).
- Corrigido: alcance de ataque corpo a corpo dos especiais estava com o alcance da habilidade (8–18 m).
- Corrigido: morte do Inchado entrava em recursão (a explosão o atingia antes de constar morto) e **derrubou o
  editor** (StackOverflow); agora marca morto antes da habilidade de morte.
- Parque de testes na cena: portão (z -10), alavancas nos becos x ±10 + grade (z 10), contêiner (z 18, empurra
  para o beco da direita a partir da ponta esquerda), muro alto (z 24). Armário 2 foi para z 31.
- Testado no host com 2 jogadores (segundo jogador de teste): portão só abre com 2; alavanca sozinha não abre e
  as duas juntas abrem; contêiner anda proporcional e guarda progresso; muro: impulso passa 1, corda não dá para
  segurar através da parede, corda jogada libera a subida.

## M1 (código pronto)

- Dados: `Scripts/Runtime/Data/` + assets em `Assets/_Project/Data/` (menu **Dead Route > 4**, não sobrescreve ajustes).
- Vida: `Player/HealthModel` (regras puras), `Player/PlayerHealth` (rede, host decide), `Combat/DamageRules`,
  `Combat/DamageVolume` (área de dano; na cena há `TestHazard_Fire` laranja perto da safe room), `Core/GameRules`
  (registro + dificuldade), `Presentation/PlayerLifeVisual` (caído deitado, morto some), `UI/DevHealthHUD`
  (vida + botões de teste no editor/dev build).
- Testes: `Assets/_Project/Tests/EditMode` (Window > General > Test Runner, ou `run_tests` pelo MCP). 24 passando.
- Armas: `Player/PlayerWeapons` (primária + secundária; dono desenha o traçante e pede o tiro, host valida cadência
  com orçamento de 2 tiros, munição e posição, e faz o raycast), `Combat/HitscanResolver` (penetração, ponto fraco),
  `Combat/SpreadPattern` (dispersão determinística por semente), `Presentation/TracerPool`, `Combat/TrainingDummy`
  (3 alvos vermelhos na rua). Controles: mouse/gatilho ou joystick direito > 60% atira; R/Oeste recarrega; Q/Norte troca.
  Arma inicial vem do `PlayerData` (pistola + submetralhadora, provisório até a mesa da safe room).
- Zumbis: `AI/ZombieAgent` (IA no host: alvo mais perto entre vivos e caídos, persegue pelo NavMesh, ataca por
  intervalo, morre, volta ao pool após 2,5 s; vida escala por dificuldade e nº de jogadores), `AI/ZombieSpawner`
  (teste: mantém 12 vivos, nasce longe dos jogadores), `Net/NetworkObjectPool` (handler de prefab do NGO em todos
  os aparelhos, 20 pré-criados), `Presentation/ZombieVisual`. Prefab `Prefabs/Zombie_Walker.prefab` com NetworkTransform
  do host (só posição + giro Y). NavMesh assado pelo menu 3 (`Scenes/Greybox_Test_NavMesh.asset`); prefabs de rede em
  `Settings/DR_NetworkPrefabs.asset`.
- Reviver: `Interaction/PlayerRevive` (segurar E / botão Sul / "Usar" perto de aliado caído por 4 s; host valida
  distância e estados, quem revive fica parado sem atirar, dano ≥ 15 num golpe interrompe). HUD mostra o progresso.
- Hordas: `AI/HordeTrigger` (NetworkObject de cena; jogador vivo entra na caixa → solta `baseCount` × dificuldade
  em lotes de 3, em pontos a 14 m+ dos jogadores, teto de 60 vivos; zumbis "alertados" perseguem sem limite de
  distância; aviso "HORDA!" no HUD via RPC). Na cena: faixa no meio da rua (z ≈ -2), saída pelos 6 becos.
  O spawner de teste agora mantém só 6 zumbis de ambiente.
- Empurrão: `Player/PlayerShove` (F / botão direito / RB / "Empurra"; cone de 110° e 2 m na frente; atordoa
  0,7 s e empurra 1,8 m pelo NavMesh; recarga 0,8 s; números em `PlayerData`). Balas com `Knockback` (espingarda)
  também empurram e atordoam (`ZombieAgent.Stagger`).
- Ponto fraco (D13): `Combat/WeakPointRules` (costas), `Combat/IBackWeakPoint` (zumbis e alvos de treino),
  `Combat/WeakPoint` (partes marcadas na altura do tiro; os alvos de treino têm uma placa laranja do lado direito).
- Itens: `Interaction/PlayerInventory` (slots pílula, atadura, arremessável; [1]/↑ pílula, [2]/↓ atadura,
  G/→ "Dar": passa pílula ao aliado mais perto sem pílula ou aplica atadura no aliado ferido; atadura deixa parado
  4 s e cura 60 em 8 s, zera as quedas; não atira usando item) e `Interaction/ItemPickup` (coleta automática com
  slot livre, cada jogador pega o seu, some só para quem pegou; pilha de munição não acaba). Mesa na safe room
  inicial (pílula, atadura, molotov, munição) + pílula e atadura na rua.
- Recomeço: `Level/AttemptManager` (NetworkObject de cena): ninguém de pé (caídos, mortos ou trancados) →
  "TENTATIVA FALHOU" e em 5 s zumbis e áreas voltam ao pool, hordas/armários/itens voltam ao início, jogadores
  renascem na safe room com vida cheia, equipamento inicial e slots vazios. Testado no host.
- HUD: `UI/HudView` (uGUI montado em código, canvas `HUD` com `UI/SafeAreaFitter`): vida própria com barra
  permanente/temporária e estado (caído, preso, última chance), aliados com barra e estado, arma e munição,
  slots de itens, barra de progresso (reviver, usar item, abrir armário) e aviso de horda. Textos só mudam quando o
  valor muda. `DevHealthHUD` ficou só com os botões de teste; o lobby de teste vira faixa no topo depois de conectar.
- Armário de resgate: `Interaction/RescueCloset` (NetworkObject de cena, uso único; porta some ao abrir;
  NavMeshObstacle) + `Interaction/RescueManager` (morto aparece em 8 s no armário livre mais perto do grupo e a 12 m+
  dos vivos, com 50 de vida e sem quedas; `PlayerController.TeleportRpc` pede ao dono para teleportar). Aliado abre
  segurando Interagir 1,5 s na porta (via `PlayerRevive`). Zumbis ignoram jogador trancado. 2 armários na rua.
- Testado no host (segundo jogador de teste): morre → aparece trancado com 50 → porta segura → aliado abre.
- Preferência do editor `ScriptCompilationDuringPlay` = 1 (recompila só ao sair do Play): recompilar no meio do
  Play derrubava o NGO.
- Corpo a corpo: 3º slot do `PlayerWeapons` (Q troca primária → secundária → taco). Golpe em cone
  (`SpreadDegrees` = abertura, `Range` = alcance, `Penetration` = alvos), costas contam como ponto fraco, 3º golpe
  do combo empurra e atordoa, durabilidade cai a cada golpe que acerta e a arma quebra. Taco inicial via
  `PlayerData.StartingMeleeWeaponId`.
- Arremessáveis: `Player/PlayerThrowing` (T / LB / "Joga"; host tira do slot, para na parede, espera o voo e
  aplica): molotov = `Area_Fire` (dano/s por 8 s), granada = explosão (`Combat/AreaEffects`, dano + empurrão + atrai),
  bomba de barulho = `Area_Noise` (atrai zumbis por 6 s). `Combat/TimedArea` de pool; `Presentation/ThrowFx` (arco e
  clarão). Granada e bomba de barulho na rua para pegar.
- **Desempenho (30/11, Mac M-series, build de desenvolvimento):** `Dev/PerfProbe` (`-dr-perf` loga fps, tempo
  de frame, GC por frame, batches e draw calls a cada 5 s; `-dr-stress N` faz o host manter N zumbis perseguindo).
  Host em build com janela + 3 clientes-bot + 60 zumbis: 120 fps (vsync), **45 batches / ~62 draw calls**,
  clientes 0,21 ms/frame e ~0 B/frame. Antes da correção, 70+ zumbis davam ~240 draw calls: o zumbi greybox
  agora é **uma malha só e sem sombra** (`Greybox/Meshes/Zombie_Greybox.asset`); alvos e itens também sem sombra.
  O host aloca ~3,7 KB/frame **só por causa do IMGUI** dos painéis de teste (`DevHealthHUD`; o lobby IMGUI já saiu):
  confirmado no editor (desligar os dois tira ~3,6 KB) e nos clientes sem tela (0 B). Código do jogo: 0 B/frame.
  Rodar: `"Builds/Mac/DeadRoute.app/Contents/MacOS/Dead Route" -dr-host -dr-stress 60 -screen-fullscreen 0 -logFile host.log`
  e os bots com `-dr-join 127.0.0.1 -dr-bot -dr-perf`.
- Fila de recepção do transporte ainda encheu (512) uma vez, no instante em que 50 zumbis nasceram juntos no host do
  editor; não repetiu com o host em build. Observar no celular.
- **Teste multiplayer automático** (`Dev/DevAutoConnect` + `Dev/BotDriver`, só editor/dev build): build Mac de
  desenvolvimento (`DeadRouteBatch.BuildMacDevClient`, volta para Android no fim) e clientes sem janela:
  `"Builds/Mac/DeadRoute.app/Contents/MacOS/Dead Route" -batchmode -nographics -dr-join 127.0.0.1 -dr-bot -logFile bot1.log`.
  O bot dirige o jogador só pela entrada (mesmo caminho de rede): segue o host pelo NavMesh, atira, empurra,
  revive, usa cura, passa pílula e arremessa; loga estado a cada 5 s.
- Testado com host no editor + 3 clientes-bot: 4 jogadores conectados; tiros, traçantes e vida sincronizam (~500
  traçantes iguais nos 3 clientes); clientes revivem uns aos outros; coleta e passar pílula entre clientes funcionam;
  sem exceções. O host avisou fila de recepção cheia (128) com 3 clientes atirando → `MaxPacketQueueSize` = 512.
- Testado em Play: granada mata no raio, bomba de barulho atrai 6, molotov no mesmo ponto mata os 6.
- Testado em Play: coleta, pílula (+40 temporária), atadura (cura até 100), pilha de munição, passar pílula.
- Testado em Play (pistola 20 de dano): frente 20, costas 40, placa marcada 40, lado sem placa 20.
- Testado em Play (host local): empurrão atordoa 10 zumbis da horda e afasta o da frente.
- Testado em Play (host local): horda de 16 nasce nos becos e cerca o jogador.
- Testado em Play (host + segundo jogador de teste): reviver completa e interrompe com dano.
- Testado em Play (host local): zumbis perseguem e atacam, tiro mata, pool reaproveita sem avisos.
- Tiro sai do centro do corpo (traçante sai da arma): zumbi colado no jogador também é atingido.
- Testado em Play (host local): cadência limitada, recarga automática e manual, troca de arma, dano nos alvos.
- Testado em Play (host local): fogo derruba, dano em caído mata, reviver volta com 1 + 29 temporária.

## O que existe

| Arquivo | O que faz |
| --- | --- |
| `Packages/manifest.json` | Só módulos base + uGUI; o resto é instalado pelo `PackageInstaller` |
| `Scripts/Editor/Bootstrap/PackageInstaller.cs` | Na primeira abertura, pergunta e instala URP, Input System, NGO, Multiplayer Services, Multiplayer Play Mode, AI Navigation, Animation Rigging, ProBuilder. Menu **Dead Route > 1** |
| `Scripts/Editor/Tools/ProjectSetup.cs` | Menu **Dead Route > 2**: cria e ativa URP mobile; configura Player e Android |
| `Scripts/Editor/Tools/GreyboxSceneBuilder.cs` | Menu **Dead Route > 3**: gera `Scenes/Greybox_Test.unity`, `Prefabs/Player.prefab`, materiais greybox |
| `Scripts/Editor/Tools/DeadRouteBatch.cs` | Entradas para `-executeMethod` (setup e cena sem abrir o editor) |
| `Scripts/Runtime/Net/SessionManager.cs` | Criar/entrar em sala online (código) e local (IP); sair; 30 fps no celular |
| `Scripts/Runtime/Net/OwnerNetworkTransform.cs` | NetworkTransform com autoridade do dono |
| `Scripts/Runtime/Player/PlayerController.cs` | Movimento relativo à câmera, corrida, rotação para a mira, cor por jogador, spawn |
| `Scripts/Runtime/Player/PlayerInputReader.cs` | Input twin-stick (gamepad/joysticks de toque, teclado+mouse) |
| `Scripts/Runtime/CameraRig/TopDownCamera.cs` | Câmera 55° que segue o jogador local e ajusta à proporção da tela |
| `Scripts/Runtime/Level/SpawnPoints.cs` | 4 pontos de nascimento na safe room |
| `Scripts/Runtime/UI/MenuController.cs` + `UI/Menu/` | Menu, sala, opções e pausa (UI Toolkit) |
| `Scripts/Runtime/UI/MobileControls.cs` | Mostra joysticks só no celular |
| `tools/unity-batch.sh` | Roda o Unity em batchmode: checa compilação ou executa métodos do `DeadRouteBatch` (editor fechado) |

## Próximos passos (em ordem)

0. **M2 com código pronto.** Faltam: playtest de 20 min da Fase 1 (portão do M2), refazer o build Mac e rodar
   clientes-bot nos sistemas novos, teste em celular, e decidir a compra do pacote Synty (início do M3).

1. ~~Abrir no Unity, instalar pacotes, rodar menus 2 e 3, zerar erros, Play com Host local.~~ Feito.
3. ~~Testar 4 jogadores com Multiplayer Play Mode.~~ Feito.
4. ~~Vincular ao Unity Cloud e testar **Criar sala / Entrar com código**.~~ Feito no editor.
5. Build Android em 2 celulares — **adiado pelo Fabricio para depois**; APK atual é anterior ao vínculo com o Unity Cloud, gerar de novo.
6. ~~Git LFS~~ ativo (`git lfs install --local`).
7. Começar M1 (ver `docs/ROADMAP.md`).

## Pontos em aberto do M1

- `EditorApplication.delayCall` parou de executar no editor aberto desde a última reabertura (fila com dezenas de
  callbacks do próprio Unity). Para agendar build pelo MCP use `EditorApplication.update` de uma vez. Reiniciar o
  Unity deve normalizar.
- Os 2 primeiros "rebuilds" do Mac de 29/11 não aconteceram (o laço de espera leu a linha antiga do log): a 2ª
  rodada de bots de 29/11 usou o build anterior. Conferir sempre a data de `Builds/Mac/.../DeadRoute.Runtime.dll`.
- Depois de revivido o jogador fica na pistola até trocar (Q); revisar se deve voltar sozinho para a primária.
- Balanceamento: 4 Andarilhos derrubam e matam um jogador parado em ~10 s no Normal; revisar no playtest.
- Tiros "semi-automáticos" disparam segurando, limitados pela cadência (melhor para toque); rever no playtest.
- Gerador de cena recalcula `GlobalObjectIdHash` dos NetworkObjects de cena (senão ficam 0 e não spawnam).

## Riscos e pontos a verificar na primeira compilação

- APIs que podem ter mudado entre versões de pacote (verificar primeiro se der erro):
  - `SessionOptions.WithRelayNetwork()`, `MultiplayerService.Instance.CreateSessionAsync/JoinSessionByCodeAsync`,
    `ISession.LeaveAsync()` (Multiplayer Services);
  - `NetworkTransform.OnIsServerAuthoritative()` (NGO 2.x; alternativa: propriedade `AuthorityMode = Owner`);
  - `UniversalRenderPipelineAsset.Create(...)` e setters do asset (URP 17);
  - `OnScreenStick.controlPath` / `movementRange` (Input System).
- Se o Input System pedir para trocar *Active Input Handling*, aceitar (ou usar "Both").
- Se o prefab do jogador não estiver na lista de Network Prefabs, o `SessionManager` registra em runtime;
  conferir aviso no Console.
- `ProjectVersion.txt` aponta 6000.3.11f1; o Hub pode pedir para escolher outra versão instalada.
