using System.Collections.Generic;
using System.IO;
using DeadRoute.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Interface de toque (pedido do Fabricio no teste do celular): barra de armas embaixo no centro, itens junto
    /// ao HP, Atirar/Usar/Empurrar à direita acima da area do polegar. Icones das armas renderizados dos modelos
    /// Synty (derivados: ficam em Art/Generated/Synty, fora do git); sem o Synty os cartoes mostram só o nome.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private static readonly Color PanelColor = new(0.07f, 0.08f, 0.09f, 0.72f);
        private static readonly Color AccentColor = new(1f, 0.78f, 0.25f, 1f);

        private static Sprite RoundedSprite() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        private static Sprite CircleSprite() => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        private const string HudArt = Root + "/UI/HUD";

        /// <summary>Sprite do HUD da referencia (UI/HUD), importado como Sprite unico; borda > 0 vira 9-slice.</summary>
        private static Sprite HudSprite(string name, float border = 0f)
        {
            var path = $"{HudArt}/{name}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer) return null;
            var wanted = new Vector4(border, border, border, border);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
                || importer.spriteBorder != wanted || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.spriteBorder = wanted;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>Botao com a arte da referencia (icone e texto ja no desenho).</summary>
        private static GameObject SpriteButton(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, string controlPath, string sprite, string fallbackLabel)
        {
            var art = HudSprite(sprite);
            if (art == null) return RoundButton(parent, name, anchor, position, size.x, controlPath, fallbackLabel, PanelColor);
            var go = new GameObject(name + "_Button", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = art;
            image.preserveAspect = true;
            go.AddComponent<OnScreenButton>().controlPath = controlPath;
            go.AddComponent<TouchButtonFeedback>();
            return go;
        }

        private static Font UiFont() => AssetDatabase.LoadAssetAtPath<Font>(Root + "/UI/Fonts/Roboto-Bold.ttf");

        private static Text Label(Transform parent, string text, int size, TextAnchor anchor, Vector2 min, Vector2 max)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = new Vector2(6f, 2f);
            rect.offsetMax = new Vector2(-6f, -2f);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = UiFont();
            t.fontSize = size;
            t.alignment = anchor;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            go.GetComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            return t;
        }

        /// <summary>Botao redondo (emula botao do controle) com visual escuro e retorno ao toque.</summary>
        private static GameObject RoundButton(Transform parent, string name, Vector2 anchor, Vector2 position, float size, string controlPath, string label, Color fill)
        {
            var go = new GameObject(name + "_Button", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = CircleSprite();
            image.color = fill;
            Label(go.transform, label, Mathf.RoundToInt(size * 0.19f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            go.AddComponent<OnScreenButton>().controlPath = controlPath;
            go.AddComponent<TouchButtonFeedback>();
            return go;
        }

        private static TouchActionBar.Card WeaponCard(Transform parent, string name, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            // Moldura amarela atras do cartao: aparece na arma equipada.
            var highlight = new GameObject("Highlight", typeof(RectTransform), typeof(Image));
            highlight.transform.SetParent(go.transform, false);
            var hRect = (RectTransform)highlight.transform;
            hRect.anchorMin = Vector2.zero;
            hRect.anchorMax = Vector2.one;
            hRect.offsetMin = new Vector2(-5f, -5f);
            hRect.offsetMax = new Vector2(5f, 5f);
            var hImage = highlight.GetComponent<Image>();
            var selectedArt = HudSprite("Card_Selected", 22f);
            hImage.sprite = selectedArt != null ? selectedArt : RoundedSprite();
            hImage.type = Image.Type.Sliced;
            hImage.color = selectedArt != null ? Color.white : AccentColor;
            if (selectedArt != null) hRect.offsetMin = hRect.offsetMax = Vector2.zero; // moldura amarela ja no desenho
            hImage.raycastTarget = false;
            highlight.transform.SetAsFirstSibling();

            var panel = go.GetComponent<Image>();
            panel.sprite = RoundedSprite();
            panel.type = Image.Type.Sliced;
            panel.color = PanelColor;
            // A moldura fica atras: desenha o painel por cima com um filho.
            var face = new GameObject("Face", typeof(RectTransform), typeof(Image));
            face.transform.SetParent(go.transform, false);
            var fRect = (RectTransform)face.transform;
            fRect.anchorMin = Vector2.zero;
            fRect.anchorMax = Vector2.one;
            fRect.offsetMin = fRect.offsetMax = Vector2.zero;
            var fImage = face.GetComponent<Image>();
            var cardArt = HudSprite("Card", 22f);
            fImage.sprite = cardArt != null ? cardArt : RoundedSprite();
            fImage.type = Image.Type.Sliced;
            fImage.color = cardArt != null ? Color.white : new Color(0.07f, 0.08f, 0.09f, 0.93f); // quase opaco: o amarelo aparece só na borda
            // Selecionado: o cartao amarelo fica por cima do escuro (TouchActionBar liga/desliga o destaque).
            if (selectedArt != null) highlight.transform.SetSiblingIndex(face.transform.GetSiblingIndex());
            fImage.raycastTarget = false;
            panel.color = new Color(0f, 0f, 0f, 0.01f); // raiz só recebe o toque

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(go.transform, false);
            var iRect = (RectTransform)icon.transform;
            iRect.anchorMin = new Vector2(0.08f, 0.32f);
            iRect.anchorMax = new Vector2(0.92f, 0.95f);
            iRect.offsetMin = iRect.offsetMax = Vector2.zero;
            var iImage = icon.GetComponent<Image>();
            iImage.preserveAspect = true;
            iImage.raycastTarget = false;

            var label = Label(go.transform, "", 15, TextAnchor.UpperLeft, new Vector2(0f, 0.62f), Vector2.one);
            label.color = new Color(1f, 1f, 1f, 0.75f);
            var badgeArt = HudSprite("Badge_Dark");
            if (badgeArt != null)
            {
                // Numero do espaco no canto (como na referencia).
                var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
                badge.transform.SetParent(go.transform, false);
                var bRect = (RectTransform)badge.transform;
                bRect.anchorMin = bRect.anchorMax = new Vector2(0f, 1f);
                bRect.anchoredPosition = new Vector2(4f, -4f);
                bRect.sizeDelta = new Vector2(34f, 34f);
                bRect.pivot = new Vector2(0.5f, 0.5f);
                var bImage = badge.GetComponent<Image>();
                bImage.sprite = badgeArt;
                bImage.raycastTarget = false;
                var number = int.Parse(name.Substring(name.Length - 1)) + 1;
                Label(badge.transform, number.ToString(), 20, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one).rectTransform.offsetMin = Vector2.zero;
                label.rectTransform.offsetMin = new Vector2(26f, 2f);
            }
            var ammo = Label(go.transform, "", 24, TextAnchor.LowerCenter, Vector2.zero, new Vector2(1f, 0.34f));

            var button = go.GetComponent<Button>();
            button.targetGraphic = fImage;
            var colors = button.colors;
            colors.pressedColor = new Color(1f, 0.85f, 0.4f, 1f);
            button.colors = colors;
            return new TouchActionBar.Card { button = button, icon = iImage, label = label, ammo = ammo, highlight = hImage };
        }

        private static void BuildTouchActionBar(Transform canvas)
        {
            var bar = new GameObject("TouchActionBar", typeof(RectTransform));
            bar.transform.SetParent(canvas, false);
            var barRect = (RectTransform)bar.transform;
            barRect.anchorMin = Vector2.zero;
            barRect.anchorMax = Vector2.one;
            barRect.offsetMin = barRect.offsetMax = Vector2.zero;
            var component = bar.AddComponent<TouchActionBar>();

            // Embaixo no centro: primaria, secundaria, corpo a corpo, arremessavel.
            var cardSize = new Vector2(160f, 118f);
            var cards = new TouchActionBar.Card[4];
            for (var i = 0; i < 4; i++)
            {
                var x = (i - 1.5f) * (cardSize.x + 14f);
                cards[i] = WeaponCard(bar.transform, "Card" + i, new Vector2(x, 76f), cardSize);
            }

            // Logo abaixo do painel de vida (canto superior direito): itens, com a arte da referencia.
            var topRight = new Vector2(1f, 1f);
            var itemSize = new Vector2(118f, 113f);
            var pills = SpriteButton(bar.transform, "UsePills", topRight, new Vector2(-380f, -185f), itemSize, "<Gamepad>/dpad/up", "Btn_Pills", "Pílula");
            var bandage = SpriteButton(bar.transform, "UseBandage", topRight, new Vector2(-250f, -185f), itemSize, "<Gamepad>/dpad/down", "Btn_Bandage", "Atadura");
            var give = SpriteButton(bar.transform, "Give", topRight, new Vector2(-120f, -185f), itemSize, "<Gamepad>/dpad/right", "Btn_Give", "Dar");

            var icons = WeaponIcons(out var throwIcon);
            var so = new SerializedObject(component);
            var cardsProp = so.FindProperty("cards");
            cardsProp.arraySize = cards.Length;
            for (var i = 0; i < cards.Length; i++)
            {
                var e = cardsProp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("button").objectReferenceValue = cards[i].button;
                e.FindPropertyRelative("icon").objectReferenceValue = cards[i].icon;
                e.FindPropertyRelative("label").objectReferenceValue = cards[i].label;
                e.FindPropertyRelative("ammo").objectReferenceValue = cards[i].ammo;
                e.FindPropertyRelative("highlight").objectReferenceValue = cards[i].highlight;
            }
            var iconsProp = so.FindProperty("categoryIcons");
            iconsProp.arraySize = icons.Length;
            for (var i = 0; i < icons.Length; i++) iconsProp.GetArrayElementAtIndex(i).objectReferenceValue = icons[i];
            so.FindProperty("throwableIcon").objectReferenceValue = throwIcon;
            so.FindProperty("pills").objectReferenceValue = pills.GetComponent<CanvasGroup>();
            so.FindProperty("bandage").objectReferenceValue = bandage.GetComponent<CanvasGroup>();
            so.FindProperty("give").objectReferenceValue = give.GetComponent<CanvasGroup>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Icones das armas (render dos modelos Synty) ----------

        private static Sprite[] _weaponIcons;
        private static Sprite _throwIcon;

        private static Sprite[] WeaponIcons(out Sprite throwIcon)
        {
            if (_weaponIcons != null) { throwIcon = _throwIcon; return _weaponIcons; }
            var list = new List<Sprite>();
            foreach (var (category, prefab) in SyntyWeaponModels) list.Add(RenderIcon(category, $"{SyntyGuns}/{prefab}.prefab"));
            _throwIcon = RenderIcon("Throwable", $"{SyntyGuns}/Throwables/SM_Wep_Molotov_01.prefab");
            _weaponIcons = list.ToArray();
            throwIcon = _throwIcon;
            return _weaponIcons;
        }

        private static Sprite RenderIcon(string name, string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                foreach (var guid in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(prefabPath) + " t:Prefab", new[] { "Assets/Synty" }))
                {
                    var p = AssetDatabase.GUIDToAssetPath(guid);
                    if (Path.GetFileNameWithoutExtension(p) == Path.GetFileNameWithoutExtension(prefabPath)) { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p); break; }
                }
            }
            if (prefab == null) return null;

            const int width = 256, height = 160;
            var origin = new Vector3(0f, -500f, 0f);
            var instance = (GameObject)Object.Instantiate(prefab, origin, Quaternion.Euler(0f, 90f, 0f)); // cano para a direita
            var bounds = new Bounds(origin, Vector3.zero);
            var first = true;
            foreach (var r in instance.GetComponentsInChildren<Renderer>())
            {
                if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
            }
            var light = new GameObject("IconLight").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(30f, -60f, 0f);
            var cam = new GameObject("IconCamera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.transform.SetPositionAndRotation(bounds.center + new Vector3(0f, 0f, -5f), Quaternion.identity);
            cam.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x * height / width) * 1.1f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 20f;
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(light.gameObject);
            Object.DestroyImmediate(instance);
            rt.Release();

            var folder = $"{GeneratedSynty}/Icons";
            ProjectSetup.EnsureFolder(folder);
            var path = $"{folder}/Icon_{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
