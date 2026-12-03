using DeadRoute.AI;
using DeadRoute.Interaction;
using DeadRoute.Player;
using UnityEngine;
using UnityEngine.UI;

namespace DeadRoute.UI
{
    /// <summary>
    /// HUD provisorio do M1 em uGUI (o final, em UI Toolkit, entra no M3). Monta os elementos em codigo no Awake
    /// e só le estado replicado. Textos so mudam quando o valor muda (sem alocacao por frame em regime).
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class HudView : MonoBehaviour
    {
        private const int MaxAllies = 3;
        private static readonly Color PermanentColor = new(0.35f, 0.85f, 0.35f);
        private static readonly Color TemporaryColor = new(1f, 0.82f, 0.30f);
        private static readonly Color DownedColor = new(0.95f, 0.30f, 0.25f);
        private static readonly Color EmptySlot = new(1f, 1f, 1f, 0.15f);

        [Tooltip("Fonte do HUD (a mesma familia do menu). Vazio = fonte embutida do Unity.")]
        [SerializeField] private Font font;
        private Font _font;

        private Bar _health;
        private Text _healthText;
        private Text _stateText;
        private readonly Bar[] _allyBars = new Bar[MaxAllies];
        private readonly Text[] _allyTexts = new Text[MaxAllies];
        private readonly GameObject[] _allyRows = new GameObject[MaxAllies];
        private Text _weaponText;
        private Image _pillsSlot, _bandageSlot, _throwSlot;
        private Text _throwLabel;
        private GameObject _progressRoot;
        private Bar _progress;
        private Text _progressText;
        private Text _banner;
        private GameObject _resultsRoot;
        private Text _resultsText;
        private float _resultsUntil;
        private Text _countdownText;
        private GameObject _bossRoot;
        private Bar _bossBar;
        private Text _bossName;
        private float _bannerUntil;

        private PlayerController _cachedFor;
        private PlayerHealth _localHealth;
        private PlayerWeapons _weapons;
        private PlayerInventory _inventory;
        private PlayerRevive _revive;

        // Ultimos valores mostrados (evita reescrever texto todo frame).
        private int _shownHealth = -1, _shownTemp = -1, _shownMag = -1, _shownReserve = -1;
        private Data.WeaponData _shownWeapon;
        private int _shownStateKey = -1, _shownProgressKey = -1;
        private string _coopPrompt = string.Empty;
        private readonly int[] _shownAlly = { -1, -1, -1 };

        private struct Bar
        {
            public RectTransform Permanent;
            public RectTransform Temporary;
            public Image PermanentImage;
        }

        /// <summary>Celular: a barra de armas de toque mostra arma e itens; esconde a versao do canto.</summary>
        public void HideWeaponInfo()
        {
            if (_weaponText != null) _weaponText.gameObject.SetActive(false);
            if (_pillsSlot != null) _pillsSlot.gameObject.SetActive(false);
            if (_bandageSlot != null) _bandageSlot.gameObject.SetActive(false);
            if (_throwSlot != null) _throwSlot.gameObject.SetActive(false);
        }

        private void Awake()
        {
            _font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root = (RectTransform)transform;

            // Canto superior esquerdo: vida propria e aliados.
            _healthText = MakeText(root, "Health", new Vector2(0, 1), new Vector2(30, -30), new Vector2(520, 44), 34, TextAnchor.UpperLeft);
            _health = MakeBar(root, "HealthBar", new Vector2(0, 1), new Vector2(30, -80), new Vector2(460, 26));
            _stateText = MakeText(root, "State", new Vector2(0, 1), new Vector2(30, -112), new Vector2(900, 40), 28, TextAnchor.UpperLeft);
            for (var i = 0; i < MaxAllies; i++)
            {
                var y = -165 - i * 52;
                _allyRows[i] = new GameObject("Ally" + i, typeof(RectTransform));
                var row = (RectTransform)_allyRows[i].transform;
                row.SetParent(root, false);
                row.anchorMin = row.anchorMax = new Vector2(0, 1);
                row.pivot = new Vector2(0, 1);
                row.anchoredPosition = new Vector2(30, y);
                row.sizeDelta = new Vector2(500, 48);
                _allyTexts[i] = MakeText(row, "Name", new Vector2(0, 1), Vector2.zero, new Vector2(500, 28), 22, TextAnchor.UpperLeft);
                _allyBars[i] = MakeBar(row, "Bar", new Vector2(0, 1), new Vector2(0, -30), new Vector2(300, 14));
            }

            // Canto superior direito: arma e slots (o canto de baixo fica livre para os botoes de toque).
            _weaponText = MakeText(root, "Weapon", new Vector2(1, 1), new Vector2(-30, -30), new Vector2(600, 44), 32, TextAnchor.UpperRight);
            _pillsSlot = MakeSlot(root, "Pills", new Vector2(-230, -90), "Pilula");
            _bandageSlot = MakeSlot(root, "Bandage", new Vector2(-130, -90), "Atadura");
            _throwSlot = MakeSlot(root, "Throw", new Vector2(-30, -90), "Arremesso");
            _throwLabel = _throwSlot.GetComponentInChildren<Text>();

            // Centro: progresso de acoes e aviso de horda.
            _progressRoot = new GameObject("Progress", typeof(RectTransform));
            var progressRect = (RectTransform)_progressRoot.transform;
            progressRect.SetParent(root, false);
            progressRect.anchorMin = progressRect.anchorMax = new Vector2(0.5f, 0.35f);
            progressRect.sizeDelta = new Vector2(520, 70);
            _progressText = MakeText(progressRect, "Label", new Vector2(0.5f, 1), Vector2.zero, new Vector2(520, 36), 28, TextAnchor.UpperCenter);
            _progress = MakeBar(progressRect, "Bar", new Vector2(0.5f, 1), new Vector2(0, -40), new Vector2(460, 20));
            _progressRoot.SetActive(false);

            // Topo central: barra do boss (só com boss vivo).
            _bossRoot = new GameObject("Boss", typeof(RectTransform));
            var bossRect = (RectTransform)_bossRoot.transform;
            bossRect.SetParent(root, false);
            bossRect.anchorMin = bossRect.anchorMax = new Vector2(0.5f, 1f);
            bossRect.pivot = new Vector2(0.5f, 1f);
            bossRect.anchoredPosition = new Vector2(0f, -70f);
            bossRect.sizeDelta = new Vector2(700f, 70f);
            _bossName = MakeText(bossRect, "Name", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(700f, 34f), 28, TextAnchor.UpperCenter);
            _bossBar = MakeBar(bossRect, "Bar", new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(640f, 22f));
            _bossRoot.SetActive(false);

            // Resultados da fase (centro) e contagem da safe room final.
            _resultsRoot = MakeImage(root, "Results", new Vector2(0.5f, 0.5f), new Vector2(0f, 260f), new Vector2(1100f, 520f), new Color(0f, 0f, 0f, 0.75f)).gameObject;
            ((RectTransform)_resultsRoot.transform).pivot = new Vector2(0.5f, 1f);
            _resultsText = MakeText((RectTransform)_resultsRoot.transform, "Text", new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(1000f, 460f), 34, TextAnchor.UpperCenter);
            _resultsText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _resultsText.verticalOverflow = VerticalWrapMode.Overflow;
            _resultsText.supportRichText = true;
            _resultsRoot.SetActive(false);
            _countdownText = MakeText(root, "Countdown", new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(900f, 60f), 40, TextAnchor.MiddleCenter);
            _countdownText.gameObject.SetActive(false);

            _banner = MakeText(root, "Banner", new Vector2(0.5f, 0.78f), Vector2.zero, new Vector2(900, 90), 72, TextAnchor.MiddleCenter);
            _banner.color = new Color(1f, 0.25f, 0.25f);
            _banner.text = "HORDA!";
            _banner.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            Level.LevelFlow.ResultsShown += OnResults;
            HordeTrigger.HordeIncoming += OnHorde;
            Level.AttemptManager.AttemptFailed += OnAttemptFailed;
            Level.AttemptManager.AttemptRestarted += OnAttemptRestarted;
        }

        private void OnDisable()
        {
            Level.LevelFlow.ResultsShown -= OnResults;
            HordeTrigger.HordeIncoming -= OnHorde;
            Level.AttemptManager.AttemptFailed -= OnAttemptFailed;
            Level.AttemptManager.AttemptRestarted -= OnAttemptRestarted;
        }

        // Montado uma vez por fim de fase (nao e caminho quente).
        private void OnResults(string level, float seconds, Level.LevelFlow.PlayerResult[] results)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>").Append(level.ToUpperInvariant()).Append(" COMPLETA</b>\n");
            sb.Append("Tempo ").Append(Mathf.FloorToInt(seconds / 60f)).Append(':').Append(Mathf.FloorToInt(seconds % 60f).ToString("00")).Append("\n\n");
            sb.Append("<size=26>Jogador     Abates     Dano     Revividos     Fogo amigo</size>\n");
            foreach (var r in results)
            {
                sb.Append("<size=26>").Append("Jogador ").Append(r.ClientId + 1).Append("        ")
                  .Append(r.Kills).Append("            ").Append(r.Damage).Append("          ")
                  .Append(r.Revives).Append("                ").Append(r.FriendlyFire).Append("</size>\n");
            }
            sb.Append("\n<size=24>Proxima fase em instantes...</size>");
            _resultsText.text = sb.ToString();
            _resultsUntil = Time.time + 10f;
        }

        private void OnHorde() => ShowBanner("HORDA!", new Color(1f, 0.25f, 0.25f), 3f);
        private void OnAttemptFailed() => ShowBanner("TENTATIVA FALHOU", new Color(0.9f, 0.9f, 0.9f), 5f);
        private void OnAttemptRestarted() => ShowBanner("DE VOLTA A SAFE ROOM", new Color(0.5f, 0.85f, 1f), 2.5f);

        private void ShowBanner(string text, Color color, float seconds)
        {
            _banner.text = text;
            _banner.color = color;
            _bannerUntil = Time.time + seconds;
        }

        private void LateUpdate()
        {
            _banner.gameObject.SetActive(Time.time < _bannerUntil);
            if (!Bind()) return;

            UpdateOwnHealth();
            UpdateAllies();
            UpdateWeapon();
            UpdateSlots();
            UpdateProgress();
            UpdateBoss();
            UpdateEndRoom();
        }

        private int _shownCountdown = -2;

        private void UpdateEndRoom()
        {
            _resultsRoot.SetActive(Time.time < _resultsUntil);
            // Alarme do crescendo tem prioridade (codigo 100000+ segundos); depois a contagem da porta final.
            var crescendo = Level.CrescendoEvent.Instance;
            var room = Level.EndSafeRoom.Instance;
            var code = -1;
            if (crescendo != null && crescendo.Remaining > 0f) code = 100000 + Mathf.CeilToInt(crescendo.Remaining);
            else if (room != null && room.Countdown >= 0f) code = Mathf.CeilToInt(room.Countdown);
            _countdownText.gameObject.SetActive(code >= 0);
            if (code == _shownCountdown) return;
            _shownCountdown = code;
            if (code >= 100000)
            {
                var left = code - 100000;
                _countdownText.text = "ALARME! Aguentem " + left / 60 + ":" + (left % 60).ToString("00");
            }
            else if (code >= 0)
            {
                _countdownText.text = "Fechando a porta em " + code;
            }
        }

        private void UpdateBoss()
        {
            ExecutionerAbility boss = null;
            var bosses = ExecutionerAbility.Active;
            for (var i = 0; i < bosses.Count; i++) if (bosses[i].IsAlive) { boss = bosses[i]; break; }
            _bossRoot.SetActive(boss != null);
            if (boss == null) return;
            if (_bossName.text != boss.DisplayName) _bossName.text = boss.DisplayName;
            SetBar(_bossBar, boss.HealthFraction, 0f, new Color(0.85f, 0.2f, 0.15f));
        }

        private bool Bind()
        {
            var local = PlayerController.Local;
            if (local == null) return false;
            if (_cachedFor != local)
            {
                _cachedFor = local;
                _localHealth = local.GetComponent<PlayerHealth>();
                _weapons = local.GetComponent<PlayerWeapons>();
                _inventory = local.GetComponent<PlayerInventory>();
                _revive = local.GetComponent<PlayerRevive>();
            }
            return _localHealth != null && _localHealth.IsSpawned;
        }

        private void UpdateOwnHealth()
        {
            var max = Mathf.Max(1f, _localHealth.MaxHealth);
            var hp = Mathf.CeilToInt(_localHealth.Health);
            var temp = Mathf.CeilToInt(_localHealth.TemporaryHealth);
            SetBar(_health, _localHealth.Health / max, _localHealth.TemporaryHealth / max,
                _localHealth.State == LifeState.Downed ? DownedColor : PermanentColor);

            if (hp != _shownHealth || temp != _shownTemp)
            {
                _shownHealth = hp;
                _shownTemp = temp;
                _healthText.text = temp > 0 ? $"Vida {hp} +{temp}" : $"Vida {hp}";
            }

            // Só monta o texto quando o que ele mostra muda.
            var trapped = RescueCloset.IsTrapped(_localHealth);
            var key = (int)_localHealth.State * 100000 + (trapped ? 50000 : 0) + _localHealth.Downs * 1000
                      + Mathf.CeilToInt(_localHealth.BleedOutRemaining);
            if (key == _shownStateKey) return;
            _shownStateKey = key;
            _stateText.text = StateLine(trapped);
        }

        private string StateLine(bool trapped)
        {
            switch (_localHealth.State)
            {
                case LifeState.Downed:
                    return $"CAIDO - sangrando {Mathf.CeilToInt(_localHealth.BleedOutRemaining)} s";
                case LifeState.Dead:
                    return "MORTO - voce volta num armario de resgate";
            }
            if (trapped) return "PRESO no armario - um aliado abre";
            if (_localHealth.Downs > 0) return _localHealth.Downs >= 2 ? "Ultima chance! Use uma atadura" : $"Quedas: {_localHealth.Downs}";
            return string.Empty;
        }

        private void UpdateAllies()
        {
            var players = PlayerHealth.All;
            var slot = 0;
            for (var i = 0; i < players.Count && slot < MaxAllies; i++)
            {
                var ally = players[i];
                if (ally == null || ally == _localHealth) continue;
                _allyRows[slot].SetActive(true);
                var max = Mathf.Max(1f, ally.MaxHealth);
                SetBar(_allyBars[slot], ally.Health / max, ally.TemporaryHealth / max,
                    ally.State == LifeState.Downed ? DownedColor : PermanentColor);

                // Codigo compacto do que mostrar: vida + estado.
                var code = Mathf.CeilToInt(ally.Total) * 10 + (int)ally.State + (RescueCloset.IsTrapped(ally) ? 5 : 0);
                if (code != _shownAlly[slot])
                {
                    _shownAlly[slot] = code;
                    var state = ally.State switch
                    {
                        LifeState.Downed => " - CAIDO",
                        LifeState.Dead => " - MORTO",
                        _ => RescueCloset.IsTrapped(ally) ? " - PRESO" : string.Empty,
                    };
                    _allyTexts[slot].text = $"Jogador {ally.OwnerClientId + 1}{state}";
                }
                slot++;
            }
            for (; slot < MaxAllies; slot++) _allyRows[slot].SetActive(false);
        }

        private void UpdateWeapon()
        {
            if (_weapons == null) return;
            var weapon = _weapons.Equipped;
            var mag = _weapons.Magazine;
            var reserve = _weapons.Reserve;
            if (weapon == _shownWeapon && mag == _shownMag && reserve == _shownReserve) return;
            _shownWeapon = weapon;
            _shownMag = mag;
            _shownReserve = reserve;

            if (weapon == null) _weaponText.text = string.Empty;
            else if (weapon.IsMelee) _weaponText.text = $"{weapon.DisplayName}  ({mag} golpes)";
            else if (weapon.InfiniteAmmo) _weaponText.text = $"{weapon.DisplayName}  {mag} / inf";
            else _weaponText.text = $"{weapon.DisplayName}  {mag} / {reserve}";
        }

        private void UpdateSlots()
        {
            if (_inventory == null) return;
            _pillsSlot.color = _inventory.Pills != null ? new Color(0.45f, 0.85f, 0.35f, 0.9f) : EmptySlot;
            _bandageSlot.color = _inventory.Bandage != null ? new Color(0.95f, 0.95f, 0.95f, 0.9f) : EmptySlot;
            var throwable = _inventory.Throwable;
            _throwSlot.color = throwable != null ? new Color(0.95f, 0.5f, 0.2f, 0.9f) : EmptySlot;
            var label = throwable != null ? throwable.DisplayName : "Arremesso";
            if (_throwLabel.text != label) _throwLabel.text = label;
        }

        private void UpdateProgress()
        {
            var key = 0; // 0 = nada; o texto só é montado quando a chave muda
            var value = 0f;

            if (_revive != null && _revive.IsReviving) { key = 1; value = _revive.Progress; }
            else if (_revive != null && _revive.HoldTarget is CoopInteractable coop)
            {
                // 2000+ = falta gente (codifica quantos); 3000 = pronto, mostrando o progresso.
                var missing = Mathf.Max(0, coop.RequiredPlayers - coop.HolderCount);
                key = missing > 0 ? 2000 + missing : 3000;
                value = coop.Progress;
                _coopPrompt = coop.Prompt;
            }
            else if (_inventory != null && _inventory.IsUsing && _inventory.UsingItem != null)
            {
                key = _inventory.UsingOnAlly ? 2 : 1000 + _inventory.UsingItem.Id;
                value = _inventory.UseProgress;
            }
            else if (_localHealth.State == LifeState.Downed)
            {
                var reviver = PlayerRevive.FindReviverOf(_localHealth);
                if (reviver != null) { key = 3; value = reviver.Progress; }
            }
            else
            {
                var closet = RescueCloset.FindTrapping(_localHealth) ?? RescueCloset.FindLockedNear(_localHealth.transform.position);
                if (closet != null && closet.OpenProgress > 0f) { key = 4; value = closet.OpenProgress; }
            }

            _progressRoot.SetActive(key != 0);
            if (key == 0) return;
            SetBar(_progress, value, 0f, new Color(0.5f, 0.8f, 1f));
            if (key == _shownProgressKey && (key != 3000 || _progressText.text == _coopPrompt)) return;
            _shownProgressKey = key;
            _progressText.text = key switch
            {
                1 => "Revivendo aliado",
                2 => "Atadura no aliado",
                3 => "Sendo revivido",
                4 => "Abrindo armario",
                3000 => _coopPrompt,
                > 2000 and < 3000 => key - 2000 == 1 ? "Precisa de mais 1 jogador" : $"Precisa de mais {key - 2000} jogadores",
                _ => "Usando " + _inventory.UsingItem.DisplayName,
            };
        }

        // ---------- Construcao ----------

        private Text MakeText(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(anchor.x, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var text = go.GetComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        private Bar MakeBar(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var back = MakeImage(parent, name, anchor, position, size, new Color(0f, 0f, 0f, 0.5f));
            var temp = MakeImage(back, "Temp", new Vector2(0, 0.5f), Vector2.zero, size, TemporaryColor);
            var perm = MakeImage(back, "Perm", new Vector2(0, 0.5f), Vector2.zero, size, PermanentColor);
            temp.pivot = perm.pivot = new Vector2(0, 0.5f);
            return new Bar { Permanent = perm, Temporary = temp, PermanentImage = perm.GetComponent<Image>() };
        }

        private Image MakeSlot(RectTransform parent, string name, Vector2 position, string label)
        {
            var rect = MakeImage(parent, name, new Vector2(1, 1), position, new Vector2(90, 56), EmptySlot);
            rect.pivot = new Vector2(1, 1);
            var text = MakeText(rect, "Label", new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(90, 28), 18, TextAnchor.MiddleCenter);
            text.text = label;
            text.color = new Color(0.1f, 0.1f, 0.1f);
            return rect.GetComponent<Image>();
        }

        private static RectTransform MakeImage(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(anchor.x, 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static void SetBar(Bar bar, float permanent, float temporary, Color permanentColor)
        {
            var width = ((RectTransform)bar.Permanent.parent).sizeDelta.x;
            var p = Mathf.Clamp01(permanent);
            var t = Mathf.Clamp01(permanent + temporary);
            bar.Permanent.sizeDelta = new Vector2(width * p, bar.Permanent.sizeDelta.y);
            bar.Temporary.sizeDelta = new Vector2(width * t, bar.Temporary.sizeDelta.y);
            if (bar.PermanentImage.color != permanentColor) bar.PermanentImage.color = permanentColor;
        }
    }
}
