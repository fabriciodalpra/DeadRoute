# CLAUDE.md — Dead Route

Jogo co-op de zumbi top-down em **Unity 6 + URP** para **Android (celular e tablet)**, 2–4 jogadores online,
estilo Left 4 Dead: o grupo sai de uma safe room e precisa chegar à próxima, enfrentando hordas, especiais,
obstáculos que exigem 2+ jogadores e bosses que só caem com ataque em grupo. Fases de ~20 min.
Hoje tudo é **greybox**; o pacote Synty POLYGON Apocalypse entra no M3.

## Leia antes de trabalhar

| Arquivo | Quando ler |
| --- | --- |
| `docs/STATUS.md` | **Sempre primeiro.** Estado atual, o que não foi testado, próximos passos |
| `docs/ROADMAP.md` | Marcos M0–M5 com checklist de tarefas e portões |
| `docs/GDD.md` | Regras de jogo: armas, cura, caído/reviver, drops, co-op, inimigos, bosses, diretor, fases |
| `docs/TECH.md` | Arquitetura, autoridade de rede, módulos, assemblies, orçamento de desempenho Android |
| `docs/CONVENTIONS.md` | Estilo de código, regras de NGO, dados em ScriptableObjects, desempenho mobile |
| `docs/ASSET_PIPELINE.md` | Regras do greybox e checklist de import Synty, animações, som |
| `docs/DECISIONS.md` | Decisões tomadas e perguntas em aberto (não decida sozinho o que está em aberto) |

Plano original (doc online): https://claude.ai/artifact/R1AXavc2Stx3xtEnD2UXNf — `docs/GDD.md` é a cópia de trabalho.

## Regras essenciais

- Comentários, logs e UI em português; identificadores em inglês. Logs com prefixo `[Dead Route]`.
- Código do jogo só em `Assets/_Project/`. Nunca editar pacotes comprados (`Assets/Synty/`).
- **Host decide tudo** (dano, IA, drops, vida, reviver, obstáculos co-op). Exceção: movimento do próprio jogador
  (`OwnerNetworkTransform`). Cliente pede via RPC, host valida.
- Números de design em ScriptableObjects (`Assets/_Project/Data/`), nunca fixos no código.
- Prefab = raiz com lógica/colisores + filho `Visual`. Presentation só lê estado.
- Mobile primeiro: 30 fps em celular intermediário, 50–70 zumbis, zero alocação por frame, pooling.
- Input lê o **gamepad** (`<Gamepad>/leftStick`, `rightStick`); joysticks de toque emulam o gamepad.
- Pacote obrigatório novo → `PackageInstaller.Required` + referência e `versionDefine`/`defineConstraint` no `.asmdef`.
- Não mexer em `ProjectSettings/*.asset` à mão quando houver API de editor; preferir scripts em `Editor/Tools`.

## Como verificar o trabalho

- **Compilar sem abrir o editor** (editor fechado): `tools/unity-batch.sh` → lista `error CS...` se houver.
- **Setup + cena de teste headless:** `tools/unity-batch.sh DeadRoute.EditorTools.DeadRouteBatch.SetupAndBuildScene`
- **APK de desenvolvimento:** `tools/unity-batch.sh DeadRoute.EditorTools.DeadRouteBatch.BuildAndroidDev -buildTarget Android`
- Com o editor aberto, `unity-batch.sh` falha (projeto travado): peça ao usuário o Console ou use o Unity MCP se configurado.
- Teste manual: Play → **Host local**; Multiplayer Play Mode para 2–4 jogadores; build Android a cada marco.
- Ainda não há testes automatizados (Unity Test Framework entra no M1 para regras puras: dano, cura, reviver).

Atenção: antes da primeira abertura no editor, os pacotes ainda não existem (são instalados pelo `PackageInstaller`
com diálogo), então `DeadRoute.Runtime` não compila em batchmode até o usuário abrir o projeto uma vez.

## Fluxo de trabalho esperado

1. Ler `docs/STATUS.md` e a tarefa no `docs/ROADMAP.md`.
2. Implementar seguindo `docs/CONVENTIONS.md`.
3. Compilar (`tools/unity-batch.sh`) e corrigir.
4. Marcar no ROADMAP (`[~]` escrito, `[x]` testado no Unity), atualizar `docs/STATUS.md`, registrar decisões em `docs/DECISIONS.md`.
5. Commits pequenos em português no imperativo.

Comandos prontos: `/status`, `/proximo [tarefa]`, `/compilar`. Os arquivos estão em `docs/claude-commands/`;
se `.claude/commands/` ainda não existir, rode uma vez: `mkdir -p .claude/commands && cp docs/claude-commands/*.md .claude/commands/`.

## Marco atual

**M0 — Fundação**: rede (Sessions + Relay e IP local), lobby provisório, movimento twin-stick, câmera, joysticks de
toque, cena greybox. Código escrito fora do Unity; falta compilar e testar (ver `docs/STATUS.md`).
