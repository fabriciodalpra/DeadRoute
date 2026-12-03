# Dead Route — Pipeline de assets (greybox → Synty)

Pacote alvo: **POLYGON Apocalypse Pack (Synty)** —
https://assetstore.unity.com/packages/3d/environments/urban/polygon-apocalypse-pack-art-by-synty-154193
Compra planejada no início do M3. Até lá, tudo é greybox.

## Synty POLYGON Apocalypse (D20) — em uso

- Pasta `Assets/Synty/` (comprado; **fora do git**, `.gitignore`). Quem clonar o repositório precisa importar o pacote
  pela Unity e rodar **Dead Route > 3** para gerar cenas e prefabs. Sem o Synty, o gerador usa Kenney + Quaternius.
- Animações: Quaternius **Universal Animation Library Pro** (CC0). O `UAL1.fbx` (68 MB) vai em
  `Assets/ThirdParty/Quaternius/UAL/` (fora do git); os 21 clipes usados ficam em `Assets/_Project/Art/Animations/UAL`
  (no git) e bastam para gerar os controllers.
- `GreyboxSceneBuilder.Synty.cs`: casas (House_01–03), lojas pequenas nos quiosques, lanchonete (Diner) como loja do
  posto, bombas, prédios da cidade no trecho C, carcaças de carro, asfalto nas ruas, casas/árvores/prédios fora dos muros.
  Instâncias desempacotadas e **sem colisores** (a colisão é do greybox); o pacote não é alterado.
- `GreyboxSceneBuilder.Humanoid.cs`: jogadores = Soldier Male, Mechanic Female, Biker Male, Scout Female (um por id);
  zumbis = os 4 zumbis do Synty, especiais tingidos (`Art/Materials/Synty_Zombie_*`). Controller do jogador com
  pernas em 8 direções (`MoveX/MoveZ` locais) e camada do tronco (mira, tiro, recarga, golpe, dano); zumbi com
  andar/correr/atacar/morrer. Armas Synty por categoria num `WeaponSocket` na mão direita.
- `GreyboxSceneBuilder.CombineSkin.cs`: junta cabelo/barba/acessórios ao corpo e remove as 29 malhas desligadas que
  o prefab Synty carrega. Medido: 42 zumbis na tela = ~105 draw calls, ~214 mil triângulos (perfil Alto).

## Arte gratuita provisória (D17)

- `Assets/ThirdParty/Kenney/` (CC0): City Kit Suburban, City Kit Commercial, Modular Buildings — só FBX + `colormap.png`.
  Créditos em `Assets/ThirdParty/CREDITS.md`. Importam direto com URP Lit e um único material (bom para batching).
- O gerador da Fase 1 (`GreyboxSceneBuilder.Dressing.cs`) esconde a malha cinza de casas/prédios e põe um filho
  `Visual` com o modelo, esticado para a pegada do colisor (sem parede invisível). Fora dos muros: casas, árvores e
  prédios de fundo sem colisão. Sem a pasta da Kenney, a fase fica no greybox.
- Medido no editor (perfil Alto): ~40 batches e até 56 mil triângulos na Fase 1.
- `Assets/ThirdParty/Quaternius/ZombieApocalypse/` (CC0): personagens, zumbis, veículos, armas e cenário (FBX + atlas).
  `GreyboxSceneBuilder.Characters.cs` liga loop nos clipes de ciclo, gera um Animator Controller por modelo em
  `Assets/_Project/Art/Animators/` (Move/MoveGun por `Speed`, `Armed`, `Swing`, `Attacking`, `Downed`, `Dead`),
  tinge especiais com materiais em `Assets/_Project/Art/Materials/` e põe o modelo no `Visual` a 1,8 m (escala do
  Visual dá a silhueta). Jogador tem 4 aparências (Matt, Lis, Sam, Shaun) escolhidas pelo id do dono.
  Mapa: Comum = Zombie_Basic; Corredor/Gritador = Zombie_Ribcage; Brutamontes/Inchado/Carrasco = Zombie_Chubby;
  Agarrador = Zombie_Arm. Carros da Fase 1 = Vehicle_Pickup/Sports/Truck.
- `Presentation/CharacterAnimator` só lê estado (velocidade pelo deslocamento, vida, arma, golpe; zumbi "ataca"
  quando está a 1,7 m de um jogador vivo) — sem tráfego de rede extra. Mostra só a arma equipada na mão.
- Medido: ~1,7 draw call por zumbi animado (pálpebra desligada); 60 na tela ≈ 135 no total.

## Regras do greybox (valem desde já)

- **Visual separado da lógica.** Todo prefab (jogador, zumbi, arma, porta, item) tem um filho `Visual`.
  Trocar o modelo = trocar só esse filho. Scripts nunca referenciam meshes ou materiais do visual por nome.
- **Colisores próprios.** Colisão e NavMesh usam formas simples (`CharacterController`, Box/Capsule), nunca MeshCollider da arte.
- **Personagens humanoides.** Quando o M1 precisar de animação, o boneco cinza passa a ser um modelo humanoide
  (ex.: o padrão do Mixamo) com Avatar humanoide; os personagens Synty entram com o mesmo Animator Controller.
- **Pontos de encaixe nas armas.** `Muzzle`, `Grip`, `SupportHand` são transforms no prefab da arma.
- **Escala real.** Jogador 1,8 m; rua ≥ 6 m (a cena de teste usa 8 m); portas ≥ 2,4 m; grid de 1 m.
- **Cenário por módulos.** Greybox com ProBuilder; cada bloco cinza corresponde a um módulo Synty equivalente.
- **Materiais, luz e VFX finais só no M3.**

## Checklist de import (M3)

1. Antes de comprar: conferir a aba *Package Content* (animações incluídas? URP?). A página não informa.
2. Importar em `Assets/Synty/...` (pasta ignorada no git público; ver `.gitignore`). Nunca editar arquivos do pacote:
   criar variantes de prefab em `Assets/_Project/Art/`.
3. Converter materiais para URP (pacotes Synty recentes trazem conversão/shaders URP; senão, Render Pipeline Converter).
4. Medir o grid dos módulos de prédio e ajustar o greybox se for diferente de 1 m.
5. Texturas: compressão ASTC no perfil Android; atlas único da Synty preserva o batching.
6. Personagens: Rig = Humanoid; conferir mapeamento do Avatar; reaproveitar Animator Controller do greybox.
7. Zumbis: variar materiais/cores para silhueta e leitura dos especiais.
8. Armas: criar prefab variante por arma com `WeaponData` e transforms de encaixe.
9. Rodar o teste de desempenho no celular intermediário após cada lote importado.

## Animações

- Fonte principal: **Mixamo** (grátis). Baixar "Without Skin" para clipes, "With Skin" só para o boneco base.
- Conjunto mínimo do jogador: idle, andar/correr em 8 direções (strafe), sprint, esquiva, recarga por arma,
  arremesso, corpo a corpo (combo 3), caído (idle + atirando), reviver (dar e receber), impulso/escalar, empurrar, morte.
- Zumbis: 2–3 andar, 2 correr, 2 ataques, 2 reações a tiro, 2 mortes, levantar do chão.
- Especiais e bosses: clipes próprios com telegraph claro (≥ 0,5 s antes do golpe).
- Import: Rig Humanoid, *Root Transform* travado em Y, *Loop Time* nos ciclos; nomes `DR_<Personagem>_<Ação>`.

## Som

- Sonniss GDC Game Audio Bundle (uso comercial grátis), Freesound (apenas CC0), packs pagos se faltar algo.
- Guardar a licença/fonte de cada arquivo em `Assets/_Project/Audio/CREDITS.md`.
- Formato: WAV no projeto; import Vorbis, mono para SFX 3D, *Load Type* conforme tamanho (Decompress On Load para curtos).
