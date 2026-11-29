# CLAUDE.md — Dead Route

Jogo co-op de zumbi top-down em Unity 6 + URP para **Android (celular e tablet)**, 2–4 jogadores online.
Plano de design completo (fonte da verdade): https://claude.ai/artifact/R1AXavc2Stx3xtEnD2UXNf

## Regras do projeto

- Idioma: comentários, logs e textos de UI em português; identificadores em inglês.
- Todo código do jogo fica em `Assets/_Project/`. Nunca editar pastas de pacotes comprados (Synty).
- Rede: Netcode for GameObjects, host-cliente. O **host decide** dano, IA, drops, spawn, reviver e obstáculos co-op.
  Exceção: movimento do jogador é do dono (`OwnerNetworkTransform`) para responder rápido no toque.
- Salas: Unity Multiplayer Services (Sessions + Relay), máximo 4 jogadores. IP local só para testes.
- Dados de balanceamento (armas, inimigos, itens, fases) em ScriptableObjects, nunca números fixos no código.
- Visual separado da lógica: todo prefab tem um filho `Visual`; colisores próprios e simples. Isso permite trocar
  greybox por modelos Synty sem mexer em código.
- Celular primeiro: meta 30 fps num aparelho intermediário, 50–70 zumbis ativos, até 150 draw calls.
  Evitar alocação por frame (`GetComponent`, LINQ, `new` em Update), usar object pooling.
- Input: Input System. Joysticks de toque emulam gamepad (`<Gamepad>/leftStick`, `<Gamepad>/rightStick`);
  teclado+mouse só para teste no editor.
- Assemblies: `DeadRoute.Runtime` e `DeadRoute.Editor.Tools` só compilam quando os pacotes existem
  (defineConstraints + versionDefines). Novos pacotes obrigatórios entram em `PackageInstaller.Required`.

## Marcos

M0 Fundação (atual) → M1 Combate → M2 Co-op e IA → M3 Fatia vertical (compra do pacote Synty) → M4 Fases 2–4 → M5 Polimento.

## Como verificar

Não há CLI de testes ainda. Após mudanças: abrir no Unity, checar o Console sem erros, Play com **Host local**
e Multiplayer Play Mode com 2–4 jogadores; build Android a cada marco.
