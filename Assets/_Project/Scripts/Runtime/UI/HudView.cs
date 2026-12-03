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

        [Header("Visual (referencia de HUD do Fabricio)")]
        [SerializeField] private Sprite panelSprite;
        [SerializeField] private Sprite barBackSprite;
        [SerializeField] private Sprite barFillSprite;
        [SerializeField] private Sprite heartIcon;
        [SerializeField] private Sprite bannerDark;
        [SerializeField] private Sprite bannerRed;
        [SerializeField] private Sprite targetIcon;
        [SerializeField] private Sprite zombieHandIcon;
        [Tooltip("Tela verde e borrada do vomito do Inchado (tela cheia).")]
        [SerializeField] private Sprite bileOverlay;
        [SerializeField] private Sprite arrowSprite;

        private Text _objectiveText;
        private GameObject _alertBanner;
        private Text _alertText;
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
        private PlayerBile _bile;
        private PlayerRestraint _restraint;
        private Image _bileOverlay;
        private RectTransform _closetMarker;
        private RectTransform _closetArrow;
        private Text _closetText;
        private int _closetShownMeters = -1;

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

            // Vomito do Inchado: primeiro filho (fica atras do resto do HUD), tela cheia.
            var bile = new GameObject("BileOverlay", typeof(RectTransform), typeof(Image));
            var bileRect = (RectTransform)bile.transform;
            bileRect.SetParent(root, false);
            bileRect.anchorMin = Vector2.zero;
            bileRect.anchorMax = Vector2.one;
            bileRect.offsetMin = new Vector2(-80f, -80f);
            bileRect.offsetMax = new Vector2(80f, 80f);
            _bileOverlay = bile.GetComponent<Image>();
            _bileOverlay.sprite = bileOverlay;
            _bileOverlay.color = new Color(0.55f, 0.75f, 0.15f, 0f);
            _bileOverlay.raycastTarget = false;
            _bileOverlay.enabled = false;

            // Canto superior direito: painel de vida (coracao, barra, numero).
            var healthPanel = MakeSprite(root, "HealthPanel", new Vector2(1, 1), new Vector2(-30, -26), new Vector2(560, 84), panelSprite, true);
            MakeSprite(healthPanel, "Heart", new Vector2(0, 0.5f), new Vector2(18, 27), new Vector2(60, 53), heartIcon, false);
            _health = MakeBar(healthPanel, "HealthBar", new Vector2(0, 0.5f), new Vector2(90, 15), new Vector2(290, 30));
            _healthText = MakeText(healthPanel, "Health", new Vector2(1, 0.5f), new Vector2(-18, 22), new Vector2(130, 44), 34, TextAnchor.MiddleRight);

            // Canto superior esquerdo: objetivo (faixa escura) e aviso do momento (faixa vermelha), aliados abaixo.
            var objective = MakeSprite(root, "Objective", new Vector2(0, 1), new Vector2(30, -26), new Vector2(420, 78), bannerDark, false);
            MakeSprite(objective, "Icon", new Vector2(0, 0.5f), new Vector2(26, 26), new Vector2(54, 46), targetIcon, false);
            _objectiveText = MakeText(objective, "Text", new Vector2(0, 0.5f), new Vector2(92, 22), new Vector2(320, 44), 30, TextAnchor.MiddleLeft);
            _objectiveText.text = "CHEGUE À SAFE ROOM";
            var alert = MakeSprite(root, "Alert", new Vector2(0, 1), new Vector2(30, -112), new Vector2(420, 78), bannerRed, false);
            _alertBanner = alert.gameObject;
            MakeSprite(alert, "Icon", new Vector2(0, 0.5f), new Vector2(26, 30), new Vector2(46, 58), zombieHandIcon, false);
            _alertText = MakeText(alert, "Text", new Vector2(0, 0.5f), new Vector2(86, 22), new Vector2(330, 44), 28, TextAnchor.MiddleLeft);
            _alertText.fontStyle = FontStyle.BoldAndItalic;
            _alertBanner.SetActive(false);
            _stateText = _alertText; // estado do jogador (caido, preso) vai na faixa vermelha

            // Marcador do armario com aliado preso: sobre o armario, ou na borda da tela com seta apontando.
            _closetMarker = MakeSprite(root, "ClosetMarker", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 64), bannerRed, false);
            _closetMarker.pivot = new Vector2(0.5f, 0.5f);
            _closetText = MakeText(_closetMarker, "Text", new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(280, 40), 26, TextAnchor.MiddleCenter);
            _closetText.fontStyle = FontStyle.Bold;
            _closetArrow = MakeSprite(_closetMarker, "Arrow", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44), arrowSprite, false);
            _closetArrow.pivot = new Vector2(0.5f, 0.5f);
            _closetMarker.gameObject.SetActive(false);
            for (var i = 0; i < MaxAllies; i++)
            {
                var y = -210 - i * 52;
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

            // Abaixo da vida (computador; no celular a barra de toque mostra arma e itens): arma e slots.
            _weaponText = MakeText(root, "Weapon", new Vector2(1, 1), new Vector2(-30, -120), new Vector2(600, 44), 30, TextAnchor.UpperRight);
            _pillsSlot = MakeSlot(root, "Pills", new Vector2(-230, -170), "Pilula");
            _bandageSlot = MakeSlot(root, "Bandage", new Vector2(-130, -170), "Atadura");
            _throwSlot = MakeSlot(root, "Throw", new Vector2(-30, -170), "Arremesso");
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
            Core.GameModes.ShowcaseAnnounced += OnShowcase;
            Level.AttemptManager.AttemptFailed += OnAttemptFailed;
            Level.AttemptManager.AttemptRestarted += OnAttemptRestarted;
        }

        private void OnDisable()
        {
            Level.LevelFlow.ResultsShown -= OnResults;
            HordeTrigger.HordeIncoming -= OnHorde;
            Core.GameModes.ShowcaseAnnounced -= OnShowcase;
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
                sb.Append("<size=26>").Append(r.ClientId >= Player.PlayerHealth.CompanionActorBase ? "Bot" : "Jogador ").Append(r.ClientId >= Player.PlayerHealth.CompanionActorBase ? "" : (r.ClientId + 1).ToString()).Append("        ")
                  .Append(r.Kills).Append("            ").Append(r.Damage).Append("          ")
                  .Append(r.Revives).Append("                ").Append(r.FriendlyFire).Append("</size>\n");
            }
            sb.Append("\n<size=24>Proxima fase em instantes...</size>");
            _resultsText.text = sb.ToString();
            _resultsUntil = Time.time + 10f;
        }

        private void OnShowcase(string name) => ShowBanner(name.ToUpperInvariant(), new Color(1f, 0.82f, 0.3f), 4f);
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
            UpdateClosetMarker();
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
                _bile = local.GetComponent<PlayerBile>();
                _restraint = local.GetComponent<PlayerRestraint>();
            }
            return _localHealth != null && _localHealth.IsSpawned;
        }

        private void UpdateOwnHealth()
        {
            var max = Mathf.Max(1f, _localHealth.MaxHealth);
            var hp = Mathf.CeilToInt(_localHealth.Health);
            var temp = Mathf.CeilToInt(_localHealth.TemporaryHealth);
            SetBar(_health, _localHealth.Health / max, _localHealth.TemporaryHealth / max,
                BarColor(_localHealth.State == LifeState.Downed));

            if (hp != _shownHealth || temp != _shownTemp)
            {
                _shownHealth = hp;
                _shownTemp = temp;
                _healthText.text = temp > 0 ? $"{hp}+{temp}/{Mathf.CeilToInt(max)}" : $"{hp}/{Mathf.CeilToInt(max)}";
            }

            // Só monta o texto quando o que ele mostra muda.
            UpdateBile();
            var trapped = RescueCloset.IsTrapped(_localHealth);
            var pinned = _restraint != null && _restraint.IsGrabbed;
            var covered = _bile != null && _bile.IsCovered;
            var key = (int)_localHealth.State * 100000 + (trapped ? 50000 : 0) + (pinned ? 20000 : 0) + (covered ? 10000 : 0)
                      + _localHealth.Downs * 1000 + Mathf.CeilToInt(_localHealth.BleedOutRemaining);
            if (key == _shownStateKey) return;
            _shownStateKey = key;
            var line = StateLine(trapped, pinned, covered);
            _stateText.text = line.ToUpperInvariant();
            _alertBanner.SetActive(!string.IsNullOrEmpty(line));
        }

        private void UpdateClosetMarker()
        {
            RescueCloset target = null;
            var best = float.MaxValue;
            var me = _localHealth.transform.position;
            var closets = RescueCloset.All;
            for (var i = 0; i < closets.Count; i++)
            {
                var c = closets[i];
                if (c == null || !c.HasTrappedPlayer || RescueCloset.FindTrapping(_localHealth) == c) continue;
                var d = (c.DoorPosition - me).sqrMagnitude;
                if (d < best) { best = d; target = c; }
            }
            var cam = Camera.main;
            var show = target != null && cam != null && _localHealth.IsAlive;
            if (_closetMarker.gameObject.activeSelf != show) _closetMarker.gameObject.SetActive(show);
            if (!show) return;

            var meters = Mathf.RoundToInt(Mathf.Sqrt(best));
            if (meters != _closetShownMeters)
            {
                _closetShownMeters = meters;
                _closetText.text = "ALIADO PRESO  " + meters + " m";
            }

            var root = (RectTransform)transform;
            var screen = cam.WorldToScreenPoint(target.DoorPosition + Vector3.up * 3f);
            var behind = screen.z < 0f;
            if (behind) screen = new Vector3(Screen.width - screen.x, Screen.height - screen.y, 0f);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
            var half = root.rect.size * 0.5f - new Vector2(170f, 90f);
            var clamped = new Vector2(Mathf.Clamp(local.x, -half.x, half.x), Mathf.Clamp(local.y, -half.y, half.y));
            var offscreen = behind || clamped != local;
            _closetMarker.anchoredPosition = clamped;
            // Seta: aponta para o armario quando fora da tela; dentro, aponta para baixo (sobre ele).
            var dir = offscreen ? (local - clamped).normalized : Vector2.down;
            if (dir.sqrMagnitude < 0.01f) dir = Vector2.down;
            _closetArrow.anchoredPosition = dir * 52f;
            _closetArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        }

        private void UpdateBile()
        {
            var remaining = _bile != null ? _bile.Remaining : 0f;
            var show = remaining > 0f && bileOverlay != null;
            if (_bileOverlay.enabled != show) _bileOverlay.enabled = show;
            if (!show) return;
            // Forte no comeco, some nos ultimos 3 s; pulsa de leve.
            var alpha = Mathf.Clamp01(remaining / 3f) * (0.82f + 0.08f * Mathf.Sin(Time.time * 3f));
            _bileOverlay.color = new Color(0.55f, 0.75f, 0.15f, alpha);
        }

        private string StateLine(bool trapped, bool pinned, bool covered)
        {
            switch (_localHealth.State)
            {
                case LifeState.Downed:
                    return $"CAIDO - sangrando {Mathf.CeilToInt(_localHealth.BleedOutRemaining)} s";
                case LifeState.Dead:
                    return "MORTO - voce volta num armario de resgate";
            }
            if (trapped) return "PRESO no armario - um aliado abre";
            if (pinned) return "Agarrado! Um aliado precisa te soltar";
            if (covered) return "Coberto de vômito - a horda vem!";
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
                    BarColor(ally.State == LifeState.Downed));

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
                    _allyTexts[slot].text = ally.IsCompanion ? $"Bot ajudante{state}" : $"Jogador {ally.OwnerClientId + 1}{state}";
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
            text.verticalOverflow = VerticalWrapMode.Overflow; // nunca some a linha por altura (celular)
            return text;
        }

        private Bar MakeBar(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var back = MakeImage(parent, name, anchor, position, size, barBackSprite != null ? Color.white : new Color(0f, 0f, 0f, 0.5f));
            var temp = MakeImage(back, "Temp", new Vector2(0, 0.5f), Vector2.zero, size, TemporaryColor);
            var perm = MakeImage(back, "Perm", new Vector2(0, 0.5f), Vector2.zero, size, PermanentColor);
            if (barBackSprite != null) SetSliced(back.GetComponent<Image>(), barBackSprite);
            if (barFillSprite != null)
            {
                SetSliced(temp.GetComponent<Image>(), barFillSprite);
                SetSliced(perm.GetComponent<Image>(), barFillSprite);
            }
            temp.pivot = perm.pivot = new Vector2(0, 0.5f);
            return new Bar { Permanent = perm, Temporary = temp, PermanentImage = perm.GetComponent<Image>() };
        }

        // Com a barra vermelha da referencia, a cor so tinge: branco = vermelho cheio, caido = vermelho escuro pulsando.
        private Color BarColor(bool downed)
        {
            if (barFillSprite == null) return downed ? DownedColor : PermanentColor;
            return downed ? Color.Lerp(new Color(0.45f, 0.1f, 0.1f), Color.white, Mathf.PingPong(Time.time * 2f, 1f)) : Color.white;
        }

        private static void SetSliced(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
        }

        private static RectTransform MakeSprite(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Sprite sprite, bool sliced)
        {
            var rect = MakeImage(parent, name, anchor, position, size, sprite != null ? Color.white : new Color(0f, 0f, 0f, 0.55f));
            var image = rect.GetComponent<Image>();
            if (sprite != null)
            {
                image.sprite = sprite;
                image.type = sliced && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
                image.preserveAspect = !sliced;
            }
            return rect;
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
