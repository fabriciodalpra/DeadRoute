# Dead Route — Arquitetura técnica

## Stack

| Camada | Escolha | Observação |
| --- | --- | --- |
| Engine | Unity 6 LTS (sugerido 6000.3.x) + URP | `ProjectSettings/ProjectVersion.txt` |
| Rede | Netcode for GameObjects (NGO) 2.x | Host-cliente, até 4 jogadores |
| Sala / conexão | Unity Multiplayer Services (Sessions + Relay) | Entrar por código, sem servidor dedicado |
| Voz (opcional) | Vivox | M5 |
| Navegação | AI Navigation (NavMesh) | NavMesh Links para pulos |
| Input | Input System | Toque (OnScreenStick emula gamepad), controle Bluetooth, teclado+mouse no editor |
| Câmera | `TopDownCamera` próprio (Cinemachine opcional depois) | ~55°, ajusta zoom pela proporção da tela |
| Animação | Mecanim humanoide + Animation Rigging | Troca de modelo sem refazer animações |
| Áudio | Audio Mixer da Unity | FMOD só se precisar |
| UI | UI Toolkit (menus, M3) + uGUI (joysticks, world-space) | Menu/sala/opções em UI Toolkit (`MenuController`) |
| Dados | ScriptableObjects | Armas, inimigos, itens, fases, dificuldade |
| Teste multiplayer | Multiplayer Play Mode | Até 4 jogadores no mesmo editor |
| Greybox | ProBuilder | Mesmo grid dos módulos Synty |

Pacotes obrigatórios ficam em `PackageInstaller.Required`
(`Assets/_Project/Scripts/Editor/Bootstrap/PackageInstaller.cs`), instalados na versão mais recente compatível.

## Autoridade de rede

| O quê | Quem decide |
| --- | --- |
| Movimento e rotação do jogador | **Dono** (`OwnerNetworkTransform`), para resposta imediata no toque |
| Tiro: acerto e dano | **Host**. Cliente envia `FireServerRpc(origem, direção, tick)`; host faz o raycast e aplica dano |
| Vida, caído, reviver, morte | Host (`NetworkVariable`) |
| IA de zumbis, especiais, bosses, diretor | Host |
| Spawn e coleta de itens | Host (cada jogador tem seu próprio drop, sem disputa) |
| Obstáculos co-op (`CoopInteractable`) | Host conta jogadores e tempo |
| Efeitos visuais e sons | Cada cliente, a partir de estado/eventos replicados |

Regras:
- Clientes nunca alteram estado de jogo diretamente; pedem via `ServerRpc`/`Rpc(SendTo.Server)` e o host valida.
- `NetworkVariable` para estado contínuo (HP, estado); RPC para eventos (tiro, explosão, ping).
- Presentation (animação, VFX, áudio, UI) **só lê** estado, nunca decide.

### Muitos zumbis

- Zumbis comuns **não** usam `NetworkTransform` padrão nem um `NetworkObject` cada, se o custo ficar alto.
  Plano: um `ZombieSyncManager` no host envia posição/estado compactados de todos a 10–15 Hz; clientes interpolam.
- Meta: **50–70** zumbis ativos em celular intermediário (até 100 em aparelho forte).
- Object pooling para zumbis, projéteis, VFX e drops. Nada de `Instantiate`/`Destroy` em combate.
- Animação simplificada e `Animator.cullingMode = CullCompletely` fora da câmera.

## Módulos de código (pastas em `Assets/_Project/Scripts/Runtime/`)

| Pasta | Responsabilidade | Status |
| --- | --- | --- |
| `Core/` | Bootstrap, carregamento de cenas, save de configurações, qualidade gráfica | M1 |
| `Net/` | Sessão, lobby, spawn de jogadores, reconexão | **M0 feito** (`SessionManager`, `OwnerNetworkTransform`) |
| `Player/` | Movimento, mira, inventário, vida, estado caído | **M0 parcial** (`PlayerController`, `PlayerInputReader`) |
| `Combat/` | Armas, hitscan, projéteis, dano, fogo amigo | M1 |
| `AI/` | Zumbis, especiais, bosses, diretor | M1–M2 |
| `Interaction/` | Itens, portas, obstáculos co-op, reviver | M1–M2 |
| `Level/` | Safe rooms, checkpoints, eventos, spawn points | **M0 parcial** (`SpawnPoints`) |
| `CameraRig/` | Câmera top-down, cutaway de telhados | **M0 parcial** (`TopDownCamera`) |
| `UI/` | HUD, menus, controles de toque | menu em UI Toolkit (`MenuController`), HUD uGUI, `MobileControls` |
| `Data/` | ScriptableObjects (WeaponData, EnemyData, ItemData, LevelData, DifficultyData) | M1 |
| `Presentation/` | Animação, VFX, áudio | M1+ |

Namespaces: `DeadRoute.<Pasta>` (ex.: `DeadRoute.Net`, `DeadRoute.Player`).

## Assemblies

| Assembly | Plataforma | Dependências | Compila quando |
| --- | --- | --- | --- |
| `DeadRoute.Editor.Bootstrap` | Editor | nenhuma | sempre (instala os pacotes) |
| `DeadRoute.Runtime` | todas | NGO, Input System, Services Core/Auth/Multiplayer | `DR_NGO && DR_INPUT && DR_MPS` |
| `DeadRoute.Editor.Tools` | Editor | Runtime, NGO, Input, URP | acima + `DR_URP` |

Os símbolos vêm de `versionDefines` nos `.asmdef`. Ao adicionar um pacote obrigatório novo:
1. Adicionar em `PackageInstaller.Required`;
2. Adicionar a referência e um `versionDefine` + `defineConstraint` no `.asmdef` que usa.

## Fluxo de cenas (alvo)

`Boot` (serviços, qualidade) → `MainMenu` (UI Toolkit) → `Lobby` (sessão aberta, escolha de personagem/fase)
→ `Level_0X` (carregada pelo NGO SceneManager no host) → `Results` → próxima fase.
Hoje existe só `Greybox_Test`, gerada pelo menu **Dead Route > 3**.

## Android (celular e tablet)

### Build

- Android 10+ (API 29), ARM64, IL2CPP, Vulkan com fallback OpenGL ES 3 (configurado por **Dead Route > 2**).
- Application ID provisório: `com.dalpra.deadroute`.
- Publicação em AAB na Google Play com a target API exigida pela loja na data de envio; Play Asset Delivery se
  o pacote base passar do limite.
- Aparelhos de teste mínimos: celular fraco (3 GB RAM), intermediário (4–6 GB) e um tablet.

### Orçamento de desempenho (aparelho intermediário)

| Item | Meta |
| --- | --- |
| Taxa de quadros | 30 fps travados (`Application.targetFrameRate = 30`); 60 opcional em aparelhos fortes |
| Zumbis ativos | 50–70 (até 100 em aparelhos fortes) |
| Draw calls / batches | até 150 |
| Triângulos na tela | até 150 mil |
| Resolução de render | 75–100%, com escala dinâmica |
| Memória | até 1,5 GB |
| Texturas | ASTC, atlas da Synty |
| GC | zero alocação por frame em gameplay |

- URP com perfis Baixo/Médio/Alto escolhidos pelo aparelho e ajustáveis nas opções.
- Uma luz direcional; sombras curtas só para jogadores e bosses; sombra blob nos zumbis; sem SSAO; bloom leve só no Alto.
- SRP Batcher + GPU instancing para zumbis.
- Ragdoll só no Alto.
- Adaptive Performance (M5) para reduzir qualidade antes do aquecimento.

### Controles por toque

- Joystick esquerdo anda; joystick direito mira e atira enquanto arrasta, com mira automática leve e ajustável.
- Botões grandes: recarregar, trocar arma, arremessar, pílula/atadura, interagir/reviver, esquiva, ping.
- Layout reposicionável, padrões diferentes para celular e tablet; vibração em tiro, dano e queda.
- Joysticks na tela usam `OnScreenStick` com `controlPath` `<Gamepad>/leftStick` e `<Gamepad>/rightStick`;
  todo o código lê o gamepad, então controle Bluetooth funciona igual.

### Tela

- 16:9 a 21:9 no celular, 4:3 a 16:10 no tablet; UI respeita a safe area.
- Câmera ajusta a distância pela proporção para todos verem área parecida (`TopDownCamera.AspectFactor`).
- UI escala por resolução/DPI; área mínima de toque de 48 dp.

### Rede em celular

- O host é um dos celulares; recomendar o aparelho mais forte como host.
- Relay funciona em 4G/5G e Wi-Fi; tolerar até 150 ms.
- Cliente que minimiza ou cai tem 60 s para voltar ao mesmo lugar (M1/M2).
- Se o host sair, a sessão acaba; progresso salvo na última safe room (NGO não migra host).
