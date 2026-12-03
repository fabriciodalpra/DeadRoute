# Dead Route — Roadmap

Total estimado: 28–30 semanas em meio período. Cada marco termina com um **portão**: só avança quando o portão passa.
Desde o M0, todo marco é testado em **build Android num celular de verdade**, não só no editor.
Ponto de decisão de compra do pacote Synty: fim do M2.

Legenda: `[x]` feito · `[~]` código escrito, falta testar no Unity · `[ ]` a fazer

---

## M0 — Fundação (2 semanas) — falta só o teste em celulares

Portão: **4 celulares na mesma sala online, andando sem lag perceptível.**

- [x] Projeto Unity 6 + estrutura `Assets/_Project`, `.gitignore`, `.gitattributes` (LFS)
- [x] Instalador automático de pacotes (`PackageInstaller`)
- [x] Configuração URP mobile + Android (menu **Dead Route > 2**)
- [x] Sessões online por código (Sessions + Relay) e conexão local por IP (`SessionManager`)
- [x] Lobby provisório (`DevLobbyUI`, substituído pelo menu em UI Toolkit no M3)
- [x] Jogador: movimento twin-stick, corrida, rotação para a mira (`PlayerController`, `PlayerInputReader`)
- [x] Câmera top-down que se ajusta à proporção da tela (`TopDownCamera`)
- [~] Joysticks de toque (`MobileControls` + `OnScreenStick`)
- [x] Cena greybox de teste gerada por script (menu **Dead Route > 3**)
- [x] Abrir no Unity e zerar erros de compilação
- [x] Testar 4 jogadores com Multiplayer Play Mode
- [x] Vincular projeto ao Unity Cloud e testar Relay
- [ ] Build Android e teste em 2+ celulares na mesma sala por 4G/Wi-Fi
- [x] `git init` + primeiro commit; remoto `github.com/fabriciodalpra/DeadRoute` e Git LFS ativo

## M1 — Combate (4 semanas) — código pronto; falta playtest humano e celular

Portão: **15 minutos divertidos no greybox com 2 ou mais jogadores.**

- [x] `Data/`: `WeaponData`, `EnemyData`, `ItemData`, `DifficultyData`, `PlayerData`, `DataRegistry` + menu **Dead Route > 4**
- [x] Vida do jogador em `NetworkVariable`; dano validado no host (`PlayerHealth`, `HealthModel`, `DamageRules`, 18 testes EditMode)
- [x] Armas: hitscan com traçante, recarga, munição, troca de arma; uma de cada categoria — testado com host + 3 clientes-bot (pistola, revólver, submetralhadora, espingarda, fuzil de assalto, fuzil de precisão e taco: dano e abates contados no host, recarga e durabilidade sincronizadas)
- [x] Corpo a corpo com empurrão; arremessáveis (molotov, granada, bomba de barulho) — testado no host: empurrão, espingarda empurra, 3 arremessáveis, taco com combo e durabilidade
- [x] Zumbi comum (Andarilho, Corredor) com NavMesh, ataque e morte; pool — testado com 3 clientes (contagem igual em todos, Corredores abatidos por cliente)
- [x] `ZombieSyncManager`: não necessário (D12) — medido host → 3 clientes com 30–46 zumbis: ~22 KB/s no total, ~7 KB/s (58 kbps) por cliente
- [x] Hordas simples por gatilho de área — testado com 3 clientes (46 zumbis vistos igual em todos)
- [~] Inventário com 6 slots; drops por jogador (pílula, atadura e arremessável em `PlayerInventory`; armas em `PlayerWeapons`; `ItemPickup` por jogador; slot corpo a corpo no `PlayerWeapons`; falta drop de especiais, que entram no M2)
- [x] Pílula e atadura (inclusive em aliado, passar pílula) — testado no host
- [x] Caído → sangramento 30 s → reviver 4 s → 3ª queda = morte → armário de resgate — testado no host, inclusive recomeço da tentativa quando ninguém fica de pé
- [x] HUD provisório (vida, aliados, munição, slots) e botões de toque de combate (`HudView` uGUI com área segura; botões Recarregar, Troca, Usar, Empurra, Joga, Pílula, Atadura, Dar)
- [~] Teste de desempenho: 50 zumbis a 30 fps no celular intermediário (Moto G8 Plus, 2026-12-03: 30 fps no Baixo; Médio 21–29 fps; falta medir horda de 50 no Baixo) (feito no Mac com host em build + 3 clientes-bot e 60 zumbis: ~62 draw calls, 0 alocação no código do jogo; falta medir no celular)

## M2 — Co-op e IA (4 semanas) ← ATUAL — código pronto; portão (20 min divertidos) depende de playtest

Testado com clientes-bot (2026-11-30): especiais (Agarrador prende cliente, Cuspidor avisa, Gritador chama horda, Brutamontes), abatidos por clientes, drops pegos e curas usadas pelos clientes, reviver entre jogadores, tentativa falha → reinício sincronizado. Também com clientes: armário de resgate (morto reaparece preso à frente e um aliado abre; sai com 50 de vida), crescendo do posto (ondas, cronômetro, saída abre no fim), chefe Carrasco (nasce ao entrar na arena, blindagem frontal segura bots atirando de frente, saída abre ao morrer) e fim da fase (resultados e recarga da cena para todos).

Portão: **Fase 1 completa em cinza, 20 minutos do início ao fim.** → decidir compra do pacote.

- [x] `CoopInteractable` genérico (mín. jogadores, tempo, cancelamento) validado no host
- [x] Muro com impulso + corda; portão pesado; alavancas duplas; empurrar veículo — testados no host com 2 jogadores
- [x] Especiais: Brutamontes, Cuspidor, Agarrador, Gritador, Inchado (com sons de aviso) — testados no host um a um
- [x] Especiais novos: Chorona (parada chorando, enfurece e derruba) e Saltador (pulo que prende); Brutamontes arremessa entulho; Inchado vomita (tela verde + horda) — testados no host um a um (2026-12-03); falta a fuga da Chorona com 2 jogadores
- [x] Diretor de IA: intensidade por jogador, ciclo tensão/pico/calmaria, spawn fora da câmera, loot dinâmico — testado no host (eventos de pânico e música entram com a fase/M3)
- [x] Boss 1: Carrasco (frente blindada, costas fracas) — testado no host
- [x] Escalonamento por número de jogadores e por dificuldade (vida de inimigos e boss por nº de jogadores; dano, horda, especiais e fogo amigo por dificuldade)
- [x] Safe rooms: porta que fecha com todos os vivos dentro, transição de fase — testado no host (Boot → Lobby → fase → resultados → próxima fase)
- [x] Layout completo da Fase 1 (Bairro Perdido) em greybox (blocos gerados por script), com crescendo do alarme do posto — percurso testado no host (falta playtest de 20 min)
- [x] Cutaway de telhados/paredes (`CutawayController` na câmera + `CutawayTarget` nos prédios e paredes)

## M3 — Fatia vertical (4 semanas)

Portão: **Fase 1 com cara de jogo pronto, aprovada em playtest.**

- [ ] Comprar Polygon Apocalypse; importar e converter materiais para URP (ver `docs/ASSET_PIPELINE.md`)
- [ ] Medir o grid dos módulos e ajustar greybox
- [x] `Visual` de jogadores, zumbis, especiais e boss com personagens Synty animados (UAL Pro, Humanoid), armas Synty na mão; fallback Quaternius sem o Synty — testado em Play (corrida 8 direções com mira, tiro, horda de 42 zumbis). Antes: modelos Quaternius (CC0) animados (`CharacterAnimator`, controllers gerados); armas na mão pela arma equipada — testado no editor
- [ ] Animações (Mixamo): locomoção 8 direções, camadas de arma, caído, reviver, escalada; Animation Rigging
- [~] Cenário da Fase 1 com Synty (casas, lojas, lanchonete do posto, carcaças, asfalto, fundo); muros ainda cinza. Antes: arte gratuita da Kenney (CC0) por cima do greybox (`GreyboxSceneBuilder.Dressing`); iluminação (sol, ambiente em 3 cores, neblina) e pós mobile (cor, vinheta; desligado no Baixo) — testado no editor
- [~] Som: canais em código (no lugar do mixer), armas, zumbis, ambiente e música adaptativa procedurais (`Audio/GameAudio`) — testado no editor; sons reais (pacote/gravações) pendentes
- [~] Cenário da Fase 1 com o Synty: rio com ponte, ruas, cercas, posto, quarentena, abrigos (render conferido no editor; falta fps no celular)
- [~] UI final: menu principal, sala, opções e pausa em UI Toolkit testados no editor (`MenuController`); HUD no visual da referência (uGUI, sprites em `UI/HUD`, render conferido; falta celular); resultados ainda provisórios
- [x] Perfis de qualidade Baixo/Médio/Alto (`Core/GameSettings` + `Settings/DR_URP_Baixo/Medio/Alto`; automático pelo aparelho)

## M4 — Fases 2 a 4 (10–12 semanas)

Portão: **Campanha completa jogável, do lobby ao resgate.**

- [ ] Fase 2 Centro em Chamas + Colosso + crescendo da ponte
- [ ] Fase 3 Estação Escura + Mãe da Horda + crescendo do gerador + lanterna
- [ ] Fase 4 Última Barricada + Abominação + defesa do heliponto
- [ ] Progresso entre fases (vida/itens carregam) e salvamento na safe room
- [ ] Balanceamento por dificuldade

## M5 — Polimento (4 semanas)

Portão: **Build pronta para lançar, testada em celular médio e tablet.**

- [ ] Otimização Android, Adaptive Performance, escala dinâmica de resolução
- [ ] Reconexão em 60 s; tratamento de app em segundo plano
- [ ] Playtests externos; correção de bugs de rede
- [ ] Opcional: bots para jogar solo, chat de voz (Vivox)
- [ ] Ficha da Google Play, classificação etária, política de privacidade
