# Dead Route — Game Design Document

> Fonte original: https://claude.ai/artifact/R1AXavc2Stx3xtEnD2UXNf (plano de 29/11/2026).
> Este arquivo é a cópia de trabalho dentro do repositório. Mudanças de design entram aqui e em `docs/DECISIONS.md`.
> Todos os números são valores iniciais para playtest e devem viver em ScriptableObjects, não no código.

## 1. Visão

**Dead Route** (nome provisório) é um co-op de **2 a 4 jogadores** para **Android (celular e tablet)**, câmera
top-down, em que o grupo atravessa uma cidade infestada de safe room em safe room, no estilo Left 4 Dead.
Cada fase dura em média **20 minutos** (15 min para um time bom, 25 para um time que explora ou morre muito).

### Pilares

1. **Ninguém passa sozinho.** Muros, portões, bosses e resgates exigem pelo menos dois jogadores.
2. **Tensão de travessia.** Um diretor de IA alterna calmaria, construção de tensão e pico; cada partida é diferente.
3. **Leitura clara de cima.** Silhuetas, cores de inimigos especiais e áudio direcional informam tudo sem poluir a tela.
4. **Recursos escassos.** Munição, pílulas e ataduras forçam decisões em grupo.

### Loop de uma partida

1. **Lobby:** até 4 jogadores entram na sala por código ou lista, escolhem personagem, fase e dificuldade.
2. **Safe room inicial:** pegam armas e itens da mesa e saem quando todos estão prontos.
3. **Travessia (~20 min):** exploração, hordas, especiais, obstáculos co-op, um evento de crescendo e o boss.
4. **Safe room final:** a porta fecha quando todos os vivos estão dentro; tela de resultados.
5. **Próxima fase** com o mesmo grupo; vida e itens carregam, mortos voltam com HP reduzido.

### Dificuldades

Fácil, Normal, Difícil, Pesadelo. Mudam dano recebido, tamanho das hordas, frequência de especiais e fogo amigo
(desligado no Fácil).

### Jogadores

- Mínimo **2** (suposição atual: os obstáculos co-op exigem dois). Bots para jogar solo são extra opcional (M5).
- HP, dano de inimigos e bosses escalam com o número de jogadores (2, 3 ou 4).

## 2. Jogador e inventário

- 100 HP, corrida com stamina, rolamento curto (esquiva, recarga de 3 s), lanterna.
- Controles twin-stick por toque: joystick esquerdo anda, joystick direito mira e atira enquanto arrasta
  (detalhes em `docs/TECH.md` → Android).
- Ping de contexto ("inimigo aqui", "item aqui", "vamos por aqui").
- **Slots:** primária, secundária, corpo a corpo, arremessável, pílula, atadura.

## 3. Armas

Todas as armas do pacote Synty entram, cada uma mapeada para uma categoria abaixo; a lista final sai do import.

| Categoria | Slot | Comportamento | Munição |
| --- | --- | --- | --- |
| Pistolas | Secundária | Precisa, sempre disponível | Infinita (pistola básica) |
| Revólver / pistola pesada | Secundária | Lenta, atravessa 2 alvos | Limitada |
| Submetralhadoras | Primária | Cadência alta, dispersão | Comum |
| Espingardas | Primária | Cone curto, empurra zumbis | Rara |
| Fuzis de assalto | Primária | Equilíbrio distância/dano | Comum |
| Fuzis de precisão / caça | Primária | Atravessa fila (até 5 alvos), dano alto | Rara |
| Corpo a corpo (taco, machado, facão etc.) | Corpo a corpo | Combo de 3 golpes, empurrão | Durabilidade |
| Arremessáveis (molotov, granada, bomba de barulho) | Arremessável | Área, controle de horda | 1 por slot |

- Tiro: **hitscan** com traçante para balas; projétil físico só para arremessáveis.
- **Ponto fraco** (multiplicador por arma em `WeaponData`), pensado para câmera de cima (decisão D13):
  - **Costas:** acertar qualquer inimigo por trás (cone de 120° por padrão, ajustável por inimigo) conta como ponto
    fraco. Ensina a flanquear: um segura a atenção, os outros dão a volta.
  - **Partes marcadas:** especiais e bosses têm partes com cor própria na altura do tiro (costas blindadas do Carrasco,
    tanques do Colosso, saco de ácido do Cuspidor) que contam sempre.
  - Não existe tiro na cabeça: o jogador escolhe só a direção, não a altura.
- Mira com linha laser curta e mira automática leve (ajustável) no toque e no controle.
- Fogo amigo conforme a dificuldade.

## 4. Cura

| Item | Uso | Efeito | Limite |
| --- | --- | --- | --- |
| Pílula (cura rápida) | 0,5 s, pode andar | +40 HP **temporário**, que decai 1 HP/s até sumir | 1 no slot |
| Atadura (cura lenta) | 4 s parado; pode aplicar em aliado | +60 HP **permanente**, aplicado em 8 s | 1 no slot |

Pílulas podem ser passadas para um aliado. A pílula salva no meio da horda; a atadura cura de verdade nos momentos calmos.

## 5. Caído e reviver

1. HP chega a 0: o jogador cai, só atira com a pistola, e tem **30 s** de sangramento.
2. Um aliado segura Interagir por **4 s** ao lado dele; tomar dano forte interrompe.
3. O revivido volta com **30 HP temporário**; depois da 2ª queda a tela fica em preto e branco.
4. 3ª queda sem curar com atadura = morte. O morto reaparece trancado num **armário de resgate** mais à frente;
   um aliado abre.
5. Todos caídos ou mortos ao mesmo tempo = fim da tentativa; recomeça da safe room.

## 6. Drops

- Pontos de loot fixos no mapa, com conteúdo sorteado pelo diretor conforme o estado do grupo (vida baixa = mais cura).
- Especiais e bosses sempre dropam algo; zumbis comuns raramente (munição).
- Itens no chão com contorno colorido por tipo, visíveis a todos; **cada jogador pega o seu** (sem disputa de munição).
- Pilhas de munição fixas perto de safe rooms e antes de bosses.

## 7. Obstáculos co-op (mínimo 2 jogadores)

| Obstáculo | Como funciona |
| --- | --- |
| Muro alto | Um dá impulso (mãos juntas), o outro sobe e joga uma corda/escada para os demais |
| Portão pesado | Dois seguram Interagir ao mesmo tempo para levantar; quem segura não atira |
| Alavancas duplas | Duas alavancas distantes acionadas em até 2 s, cada uma vigiada por zumbis |
| Veículo bloqueando | 2+ jogadores empurram um carro/container; mais gente = mais rápido |
| Ponte improvisada | Um segura a tábua do outro lado enquanto o grupo atravessa |
| Vão / buraco | Um pula, fica pendurado e puxa o próximo |

Implementação: componente `CoopInteractable` com número mínimo de jogadores, tempo e regra de cancelamento,
**validado no host**.

## 8. Inimigos

| Inimigo | HP | Papel | Resposta do grupo |
| --- | --- | --- | --- |
| Andarilho | 50 | Massa, vem em grupo | Qualquer arma |
| Corredor | 40 | Pressiona quem fica para trás | Ficar junto |
| Brutamontes | 600 | Investida que derruba; de longe arremessa entulho no ponto onde o jogador está | Desviar e atirar nas costas; sair do ponto ou se esconder da pedra |
| Cuspidor | 150 | Poça de ácido de área | Sair da área, matar de longe |
| Agarrador | 200 | Prende e arrasta um jogador | Só um aliado solta (tiro ou empurrão) |
| Gritador | 120 | Grita e chama horda | Matar antes do grito |
| Inchado | 80 | Vomita de perto (tela verde e borrada por 12 s, a horda vem atrás de quem foi atingido); explode e atrai zumbis | Matar longe do grupo, antes que encoste |
| Chorona | 700 | Fica parada chorando no caminho; chegar perto (ou atirar) enfurece; corre mais que o jogador e derruba com um golpe | Contornar em silêncio ou juntar o grupo e matar de uma vez |
| Saltador | 160 | Rodeia a meia distância, agacha e salta até 12 m; prende no chão e rasga | Ficar junto: só um aliado solta (tiro ou empurrão) |

Cada especial tem silhueta, cor e **som de aviso** próprios: o jogador ouve antes de ver.

## 9. Bosses

Boss não é só HP alto: cada um tem uma mecânica que um jogador sozinho não resolve.

- **Carrasco (fase 1):** frente blindada, ponto fraco nas costas. Um segura a atenção, os outros flanqueiam.
- **Colosso (fase 2):** dois tanques de gás nos ombros. Só cai quando os dois são destruídos em até 3 s um do outro;
  se não, regeneram.
- **Mãe da Horda (fase 3):** invoca ondas e se cura nelas. Metade do grupo segura as ondas, a outra metade bate no boss.
- **Abominação (final):** fases que combinam as três mecânicas, mais um agarrão que só outro jogador interrompe.

HP e dano escalam com o número de jogadores.

## 10. Diretor de IA

- Mede a intensidade de cada jogador (dano recebido, inimigos perto, vida).
- Ciclo: construção de tensão → pico → calmaria de 30–45 s.
- Spawna hordas **fora da visão da câmera** e atrás do grupo, nunca na frente do jogador.
- Escolhe quais especiais aparecem, onde cai o loot e quando disparar eventos de pânico (alarme de carro, porta barulhenta).
- Controla as camadas da música adaptativa.

## 11. Fases

Campanha de 4 fases usando o cenário urbano pós-apocalíptico do pacote Synty. Os temas se ajustam ao que vier no import.

| Fase | Cenário | Novidade que ensina | Crescendo | Boss |
| --- | --- | --- | --- | --- |
| 1. Bairro Perdido | Ruas residenciais até um posto de gasolina | Muro com impulso, cura, reviver | Alarme do posto: segurar horda 2 min | Carrasco |
| 2. Centro em Chamas | Avenidas, lojas, engarrafamento | Portão pesado, empurrar veículo, Agarrador | Alavancas duplas para baixar uma ponte sob horda | Colosso |
| 3. Estação Escura | Interiores e túneis sem luz | Lanterna, ponte improvisada, Gritador | Gerador: religar 3 disjuntores pelo prédio | Mãe da Horda |
| 4. Última Barricada | Acampamento militar e heliponto | Tudo combinado | Defender o heliponto até o resgate | Abominação |

### Estrutura de cada fase (orçamento de tempo)

| Trecho | Duração alvo |
| --- | --- |
| Safe room inicial | 1 min |
| Trecho A: exploração e hordas leves | 5 min |
| Obstáculo co-op 1 | 1 min |
| Trecho B: especiais e loot | 4 min |
| Crescendo | 3 min |
| Trecho C: rota alternativa ou atalho | 3 min |
| Boss | 3 min |
| Safe room final | fim |

### Regras de level design para top-down

- Telhados e paredes da frente somem (fade/cutaway) quando o jogador está atrás ou dentro de um prédio.
- Ruas com 6 m ou mais e portas largas (≥ 2,4 m): combate precisa de espaço visível na tela.
- Um marco visual grande por trecho (torre, outdoor, fumaça) para o grupo saber para onde ir.
- Caminho principal claro, com bolsões laterais de loot que valem o risco.
- Arenas de boss com cobertura e espaço para flanquear, nunca corredores.
- Cada obstáculo co-op tem um ponto de espera seguro ao redor, para o grupo se reunir.
- Pontos de spawn de horda escondidos (bueiros, janelas, becos) espalhados por todo o trajeto.
- Escala: personagem de 1,8 m, grid de 1 m no greybox (ajustar ao grid dos módulos Synty no import).

## 12. Animação

- **Jogadores:** blend tree de locomoção em 8 direções (anda para um lado, mira para outro), camada de tronco por tipo
  de arma (pistola, fuzil, espingarda, corpo a corpo), recarga, arremesso, caído, reviver, impulso/escalada, empurrar.
- **Zumbis:** 2–3 variações de andar e correr, ataques, reações a tiro; morte por animação (ragdoll só na qualidade Alta),
  com pool e limite de corpos.
- **Especiais e bosses:** animações próprias com aviso claro antes de cada ataque (telegraph).
- **Fonte:** Mixamo para a base; pack pago só se faltar algo. Tudo humanoide: o mesmo set serve para o boneco cinza
  e para os personagens Synty.
- **Animation Rigging:** mãos presas na arma e mira apontando para o alvo.

## 13. Som

- Grupos no Audio Mixer: Música, Armas, Zumbis, Ambiente, UI, Voz. Armas e gritos abaixam a música (ducking).
- Música adaptativa em camadas, controlada pelo diretor: calmaria, tensão, horda, boss.
- Sons de aviso únicos para cada especial e para a chegada de horda.
- Áudio 3D no mundo; ouvinte na altura do personagem, não da câmera.
- Fontes: Sonniss GDC Bundle (grátis, uso comercial), Freesound CC0; falas curtas gravadas ou geradas depois.
- Voz entre jogadores (opcional): Vivox.

## 14. UI

- **Menus:** principal, criar/entrar em sala (código), lobby com personagens e "pronto", opções
  (áudio, qualidade gráfica, layout dos botões de toque).
- **HUD:** vida própria, barras dos aliados com estado (caído, preso, morto), munição, slots de itens.
- **No mundo:** contorno dos aliados através de paredes, ícone de reviver, pings, setas para aliados fora da tela.
- **Fim de fase:** tempo, abates, dano causado, aliados revividos, fogo amigo.
