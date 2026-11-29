# Dead Route — Convenções de código

## Geral

- C# do Unity 6 (C# 9). Identificadores em inglês; comentários, logs e textos de UI em português.
- Um tipo por arquivo, nome do arquivo = nome do tipo. Namespace `DeadRoute.<Pasta>`.
- Campos privados `_camelCase`; campos serializados `[SerializeField] private` em `camelCase`; propriedades `PascalCase`.
- Logs com prefixo `[Dead Route]`.
- Nada de `FindObjectOfType`, `GameObject.Find` ou `SendMessage` em gameplay. Referências por Inspector,
  singletons explícitos (`Instance`) só para gerenciadores únicos de cena.

## Pastas

```
Assets/_Project/
  Scripts/Runtime/<Módulo>/    código do jogo (ver docs/TECH.md)
  Scripts/Editor/Bootstrap/    só PackageInstaller (sem dependências)
  Scripts/Editor/Tools/        ferramentas de editor (menus "Dead Route/...")
  Data/                        assets de ScriptableObject (WeaponData etc.)
  Prefabs/  Scenes/  Settings/  Greybox/  Art/  Audio/  UI/
```

## Rede (NGO)

- Toda regra de jogo roda no host. Antes de mudar estado: `if (!IsServer) return;`.
- Pedidos do cliente: `[Rpc(SendTo.Server)] void XxxServerRpc(...)` (ou `[ServerRpc]`). Sempre validar parâmetros
  (distância, cooldown, munição) no host.
- Eventos para todos: `[Rpc(SendTo.ClientsAndHost)] void XxxClientRpc(...)`; só para efeitos visuais/sonoros.
- Estado contínuo em `NetworkVariable<T>` com permissão de escrita do servidor.
- Nunca mandar `string`/arrays grandes por RPC em loop; preferir ids (`byte`/`ushort`) para armas, itens, inimigos.
- Lógica de dono (`IsOwner`) só para input local e movimento do próprio jogador.

## Dados e balanceamento

- Números de design (HP, dano, tempos, quantidades) em ScriptableObjects em `Assets/_Project/Data/`.
- Classes de dados terminam em `Data` (`WeaponData`, `EnemyData`) com `[CreateAssetMenu(menuName = "Dead Route/...")]`.
- O código lê os dados; não duplicar valores em constantes.

## Desempenho (mobile)

- Zero alocação por frame em gameplay: sem LINQ, `GetComponent`, closures ou `new` em `Update`.
  Cachear em `Awake`; usar `TryGetComponent` fora do loop quente.
- Pooling para zumbis, projéteis, VFX, decals e drops.
- `Physics.RaycastNonAlloc` / `OverlapSphereNonAlloc` com buffers fixos.
- Evitar `Update` em centenas de objetos: gerenciadores que iteram listas (ex.: `ZombieSyncManager`).
- Materiais compartilhados; `renderer.material` só quando inevitável (ex.: cor do jogador, uma vez no spawn).

## Visual x lógica

- Prefabs: raiz com lógica e colisores; filho `Visual` com malhas, Animator e efeitos.
- Scripts de apresentação ficam em `Presentation/` e só leem estado (eventos, `NetworkVariable.OnValueChanged`).

## Ferramentas de editor

- Toda automação de editor vira item no menu `Dead Route/` e, se útil sem editor aberto, um método público
  em `DeadRouteBatch` chamado por `-executeMethod`.
- Geradores devem ser idempotentes (rodar de novo sobrescreve sem duplicar).

## Git

- Commits pequenos, mensagem em português no imperativo: `Adiciona reviver com 4 s de interação`.
- Arquivos binários grandes via Git LFS (`.gitattributes`).
- Nunca commitar pastas de pacotes comprados (`Assets/Synty/`).
