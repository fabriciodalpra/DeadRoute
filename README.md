# Dead Route

Co-op de zumbi top-down para Android (celular e tablet), 2 a 4 jogadores, estilo Left 4 Dead.
Plano completo: https://claude.ai/artifact/R1AXavc2Stx3xtEnD2UXNf

Estado atual: **M0 Fundação** em greybox (sem o pacote Synty ainda).

Documentação: [`docs/STATUS.md`](docs/STATUS.md) · [`docs/ROADMAP.md`](docs/ROADMAP.md) · [`docs/GDD.md`](docs/GDD.md) ·
[`docs/TECH.md`](docs/TECH.md) · [`docs/CONVENTIONS.md`](docs/CONVENTIONS.md) · [`docs/ASSET_PIPELINE.md`](docs/ASSET_PIPELINE.md) ·
[`docs/DECISIONS.md`](docs/DECISIONS.md). Para continuar com o Claude Code: abra esta pasta e rode `/status`.

## Primeira abertura

1. Unity Hub > **Add > Add project from disk** > escolha esta pasta.
   - Versão sugerida: Unity 6.3 LTS (`6000.3.x`) com o módulo **Android Build Support**. Se o Hub pedir outra versão, escolha qualquer Unity 6 instalada.
2. Ao abrir, aparece a janela **"Faltam pacotes"**: clique em **Instalar**.
   - Se o Input System pedir para ativar o novo backend e reiniciar, aceite.
3. Menu **Dead Route > 2. Configurar projeto (URP + Android)**.
4. Menu **Dead Route > 3. Gerar cena de teste (greybox)**.
5. Aperte **Play** e clique em **Host local**. Ande com WASD, mire com o mouse, Shift corre.

## Testar com 4 jogadores no editor

Window > Multiplayer > **Multiplayer Play Mode**: ative até 3 jogadores virtuais.
No editor principal use **Host local**; nos virtuais, **Entrar local** com `127.0.0.1`.

## Testar online (4G/Wi-Fi, por código)

1. Edit > Project Settings > **Services**: vincule a um projeto do Unity Cloud (grátis).
2. No dashboard do Unity Cloud, ative **Relay** (e Multiplayer/Sessions se pedir).
3. Em jogo: **Criar sala** mostra um código; os outros usam **Entrar com código**.

## Testar no celular

File > Build Profiles > Android > Switch Platform; conecte o aparelho com depuração USB e use **Build and Run**.
Os joysticks de toque só aparecem no celular (ou no editor marcando *Show In Editor* no objeto `MobileControls`).

## Estrutura

```
Assets/_Project/
  Scripts/Runtime/     DeadRoute.Runtime (só compila com NGO, Input System e Multiplayer Services instalados)
    Net/               SessionManager (Sessions+Relay e IP local), OwnerNetworkTransform
    Player/            PlayerController, PlayerInputReader
    CameraRig/         TopDownCamera
    Level/             SpawnPoints
    UI/                MenuController (UI Toolkit), HudView, MobileControls
  Scripts/Editor/
    Bootstrap/         PackageInstaller (sem dependências, roda primeiro)
    Tools/             ProjectSetup, GreyboxSceneBuilder, DeadRouteBatch
  Scenes/ Prefabs/ Greybox/ Settings/   (gerados pelos menus)
```
