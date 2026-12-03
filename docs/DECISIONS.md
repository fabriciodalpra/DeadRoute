# Dead Route — Decisões e perguntas em aberto

## Decisões tomadas

| # | Data | Decisão | Motivo |
| --- | --- | --- | --- |
| D1 | 2026-11-29 | Construir tudo em greybox e comprar o pacote Synty só no M3 (decisão no fim do M2) | Mecânicas não dependem dos modelos; evita gastar antes de provar que é divertido |
| D2 | 2026-11-29 | Plataforma alvo: Android (celular e tablet), 30 fps em aparelho intermediário | Pedido do dono do projeto |
| D3 | 2026-11-29 | Unity 6 LTS + URP | Mesmo setup já usado; Synty suporta URP |
| D4 | 2026-11-29 | NGO host-cliente + Multiplayer Services (Sessions + Relay) | 4 jogadores, entrar por código, sem servidor dedicado, funciona em 4G |
| D5 | 2026-11-29 | Movimento do jogador com autoridade do dono; todo o resto no host | Resposta imediata no toque sem abrir brecha para dano/itens |
| D6 | 2026-11-29 | Pacotes instalados por script (`PackageInstaller`) na versão mais recente compatível; código do jogo condicionado por `versionDefines` | O projeto foi criado fora do editor; evita versões fixas erradas no `manifest.json` |
| D7 | 2026-11-29 | Lobby de teste em IMGUI no M0; UI final em UI Toolkit no M3 | Rapidez agora, qualidade depois |
| D9 | 2026-11-29 | Unity 6000.3.11f1 (Unity 6.3 LTS) | Versão instalada no Mac; resolve Q3 |
| D10 | 2026-11-29 | Números que o GDD não define (velocidades, dano de zumbi, cadência, pentes, fogo amigo por dificuldade, escala por jogadores) foram chutados para playtest no `DataAssetsBuilder` | Precisa de valores para testar; ajustar nos assets de `Data/`, o gerador não sobrescreve |
| D11 | 2026-11-29 | Rede manda ids `byte` de arma/inimigo/item; `DataRegistry` traduz id → asset | Pacotes pequenos (CONVENTIONS) |
| D12 | 2026-11-29 | No M1 cada zumbi é um NetworkObject com NetworkTransform do host (posição + giro Y) vindo de pool; `ZombieSyncManager` só se o custo de rede pesar no teste com 50+ | Mais simples para começar; medir antes de otimizar |
| D20 | 2026-12-03 | Pacote Synty POLYGON Apocalypse comprado (fora do git). Cenário da Fase 1 e personagens vêm dele quando a pasta existe; sem ela o gerador volta para Kenney/Quaternius. Animações: Quaternius Universal Animation Library Pro (CC0, US$ 9,99) em Humanoid; os clipes usados são extraídos para `Art/Animations/UAL` (no git), o FBX de 68 MB fica fora. Peças presas nos ossos (cabelo, barba) são juntadas ao corpo (1 draw call por zumbi); a malha gerada fica fora do git por ser derivada do Synty. Carros = carcaças leves (`SM_Prop_Car_Wrecked_*`) | Synty não tem animações e os clipes da Quaternius não encaixam em Humanoid; carros inteiros do Synty têm 12–19 mil triângulos |
| D22 | 2026-12-03 | Novos especiais com nomes e visual próprios: **Chorona** (parada chorando, raiva por proximidade e tiro, golpe que derruba, rasga 6 s e foge) e **Saltador** (pulo de até 12 m que prende; reaproveita `PlayerRestraint` do Agarrador). Brutamontes ganha arremesso de entulho (12–25 m) e Inchado ganha vômito em cone (cegueira verde + horda), em campos `Secondary*` do `EnemyData`. Chorona nasce à frente do grupo e não entra nas ondas do alarme. "Iluminar" a Chorona fica fora (não há lanterna). Pose agachada gerada por músculos humanoides (`Art/Animations/Zombie_Crouch.anim`, nossa); modelos continuam os zumbis Synty com ossos deformados (Blender fica para quando a silhueta não bastar) | Pedido do Fabricio (inspirado em L4D, com nomes originais); números iniciais para playtest |
| D21 | 2026-12-03 | HUD no visual da referência do Fabricio (`docs/HUD de jogo zumbi com botão Dar.png`): sprites recortados/gerados em `UI/HUD/` (no git, arte do próprio projeto), vida no canto superior direito, objetivo e alerta em faixas no esquerdo, itens sob a vida | Pedido: "as posições não precisa seguir, mas o visual sim" |
| D19 | 2026-11-30 | HUD continua em uGUI (mesmo canvas dos joysticks de toque, já testado); só o estilo segue o menu (Roboto). Menus/sala/opções/amigos ficam em UI Toolkit | Reescrever o HUD custaria muito e não muda o jogo; rever se o HUD crescer |
| D18 | 2026-11-30 | Repositório sem Git LFS: `.fbx/.png/.wav/...` como binário normal no git (`.gitattributes`) | O push falhou com "exceeded its LFS budget" (cota da conta no GitHub); a arte gratuita tem poucos MB. Se o projeto crescer, rever (aumentar orçamento de LFS) |
| D17 | 2026-11-30 | Arte provisória gratuita em vez de comprar o Synty agora: Kenney City Kits + Modular Buildings (CC0) em `Assets/ThirdParty/`, vestindo os blocos do greybox (colisor e NavMesh continuam do bloco; modelo esticado para a pegada do colisor). Personagens/zumbis/carros: Quaternius Zombie Apocalypse Kit (CC0) quando o download liberar | Aprovado pelo Fabricio; custo zero e mantém o caminho para o Synty |
| D16 | 2026-11-30 | Amigos com Unity Friends (`Net/FriendsManager`): nome `Nome#1234` do login anônimo, adicionar pelo nome, pedidos, status com código da sala só quando o amigo está no lobby de uma sala online com vaga, convite por mensagem do serviço. Entrar no meio da partida fica fora (só sala esperando) | Pedido do Fabricio; reaproveita Sessions + Relay e não precisa de servidor próprio |
| D15 | 2026-11-30 | Áudio com canais em código (`GameAudio` + `Data/Audio.asset`) em vez de `AudioMixer`: volume = opção × canal, ducking por código, 24 vozes 3D reaproveitadas, ouvinte a 1,6 m do personagem. Sons e música provisórios gerados em código; `WeaponData.FireClip` aceita clip real. Música em 4 camadas (calma, tensão, ação, chefe) pela intensidade local (zumbis a 18 m, aviso de horda, chefe vivo), sem rede | A Unity não cria mixer por script; tudo é apresentação local, então não precisa replicar a fase do diretor |
| D14 | 2026-11-30 | Menu, sala e opções em UI Toolkit (`UI/Menu/Menu.uxml` + `MenuController` no Boot). O host espera na cena Lobby e começa pelo botão (pronto é informativo: "Começar mesmo assim"); dificuldade escolhida na sala pelo host. Fonte Roboto (Apache 2.0) no projeto. Mira assistida opcional só no analógico (cone 12°, 16 m) | Suposição para o teste autônomo; lobby final com nomes/aparência fica para o M4 |
| D13 | 2026-11-29 | Ponto fraco em top-down = acerto pelas costas (cone por inimigo em `EnemyData.BackWeakPointAngle`, padrão 120°) + partes marcadas com `WeakPoint` na altura do tiro (especiais e bosses). Sem tiro na cabeça | Bala sai na horizontal a 1,2 m, o jogador não controla altura; costas reforçam o flanco co-op e servem ao Carrasco |
| D8 | 2026-11-29 | Câmera própria (`TopDownCamera`) em vez de Cinemachine no M0 | Menos dependências; Cinemachine pode entrar depois se precisar de shake/zoom avançado |

## Perguntas em aberto

| # | Pergunta | Suposição atual | Quem decide |
| --- | --- | --- | --- |
| Q1 | Mínimo de 2 jogadores ou bots para jogar solo desde o início? | Mínimo 2; bots opcionais no M5 | Fabricio |
| Q2 | O pacote Synty inclui animações? | Provavelmente não; usar Mixamo | Conferir *Package Content* antes de comprar |
| Q4 | Application ID / empresa | `com.dalpra.deadroute`, empresa "Dalpra" | Fabricio |
| Q6 | Conta permanente (Google Play Games / Unity Player Accounts) para não perder amigos ao trocar de celular ou reinstalar | Login anônimo por aparelho (perde a lista ao reinstalar) | Fabricio |
| Q5 | Nome final do jogo | "Dead Route" provisório | Fabricio |
| Q6 | Monetização (pago, grátis com anúncios, compras) | Não definido; não afeta M0–M2 | Fabricio |
