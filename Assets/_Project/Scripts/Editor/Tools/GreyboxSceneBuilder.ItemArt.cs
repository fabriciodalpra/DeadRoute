using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Itens e efeitos com a arte do Synty no lugar das formas primitivas: modelos dos itens no chao (girando), modelos
    /// dos arremessaveis no ar, faiscas e fumaca na explosao, fogo de verdade na area do molotov, poça tóxica no acido e
    /// sinalizador na bomba de barulho. Sem o Synty fica o greybox.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private static readonly (string item, string folder, string prefab, float size)[] ItemModels =
        {
            ("Item_Pills", "Item", "SM_Item_Pills_01", 0.45f),
            ("Item_Bandage", "Props", "SM_Prop_HealthKit_01", 0.6f),
            ("Item_Molotov", "Weapons/Misc", "SM_Wep_Molotov_01", 0.5f),
            ("Item_Grenade", "Weapons/Misc", "SM_Wep_Grenade_01", 0.4f),
            ("Item_NoiseBomb", "Weapons/Misc", "SM_Wep_PipeBomb_01", 0.5f),
            ("Item_AmmoPile", "Item", "SM_Item_Ammo_Crate_01", 0.75f),
        };

        /// <summary>Filho do Visual com o modelo do item (nome = asset do item; o ItemPickup liga o certo).</summary>
        private static bool AddItemModel(Transform visual, string itemAsset)
        {
            foreach (var (item, folder, prefabName, size) in ItemModels)
            {
                if (item != itemAsset) continue;
                var prefab = Art(folder, prefabName);
                if (prefab == null) return false;
                var holder = new GameObject(item).transform;
                holder.SetParent(visual, false);
                var bounds = ModelBounds(prefab);
                var biggest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                var k = biggest > 0.01f ? size / biggest : 1f;
                var model = InstantiateArt(prefab, holder);
                model.transform.localScale = Vector3.one * k;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localPosition = new Vector3(-bounds.center.x * k, -bounds.min.y * k + 0.05f, -bounds.center.z * k);
                foreach (var r in model.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return true;
            }
            return false;
        }

        private static Material _glowMat;

        /// <summary>Material aditivo com o circulo suave do pacote (brilho dos itens).</summary>
        private static Material GlowMaterial()
        {
            if (_glowMat != null) return _glowMat;
            var path = ArtMaterialFolder + "/Item_Glow.mat";
            ProjectSetup.EnsureFolder(ArtMaterialFolder);
            _glowMat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (_glowMat == null)
            {
                _glowMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(_glowMat, path);
            }
            // Textura nossa: anel suave com centro leve (Art/Textures/Glow_Soft.png).
            const string glowTex = "Assets/_Project/Art/Textures/Glow_Soft.png";
            if (AssetImporter.GetAtPath(glowTex) is TextureImporter ti && (!ti.alphaIsTransparency || ti.mipmapEnabled == false))
            {
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            _glowMat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(glowTex));
            _glowMat.SetFloat("_Surface", 1f);
            _glowMat.SetFloat("_Blend", 2f); // aditivo
            _glowMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _glowMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            _glowMat.SetFloat("_ZWrite", 0f);
            _glowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _glowMat.SetOverrideTag("RenderType", "Transparent");
            _glowMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            _glowMat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(_glowMat);
            return _glowMat;
        }

        /// <summary>Brilho de item no chao: anel de luz e faiscas douradas subindo (filho do Visual: some ao coletar).</summary>
        private static void AddPickupGlow(Transform visual)
        {
            var go = new GameObject("Glow", typeof(ParticleSystem));
            go.transform.SetParent(visual, false);
            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = new Color(1f, 0.85f, 0.35f, 1f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 16;
            main.gravityModifier = -0.05f;
            var emission = ps.emission;
            emission.rateOverTime = 7f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.35f;
            shape.rotation = new Vector3(-90f, 0f, 0f);
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.2f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = GlowMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Anel de luz no chao (pulsa pelo ItemPickup).
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad);
            ring.name = "GlowRing";
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(visual, false);
            ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ring.transform.localScale = Vector3.one * 1.3f;
            var rr = ring.GetComponent<Renderer>();
            rr.sharedMaterial = GlowMark(visual, "TmpRing", Vector3.zero, 1f, new Color(1f, 0.75f, 0.3f, 0.55f)).GetComponent<Renderer>().sharedMaterial;
            Object.DestroyImmediate(visual.Find("TmpRing").gameObject);
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Marca suave no chao (circulo de luz aditivo, cor propria) no lugar de placas/discos lisos.</summary>
        private static GameObject GlowMark(Transform parent, string name, Vector3 position, float size, Color color, bool soft = false)
        {
            var key = $"{(soft ? "Pool" : "Mark")}_{Mathf.RoundToInt(color.r * 255)}_{Mathf.RoundToInt(color.g * 255)}_{Mathf.RoundToInt(color.b * 255)}_{Mathf.RoundToInt(color.a * 255)}";
            var path = $"{ArtMaterialFolder}/{key}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(GlowMaterial());
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.CopyPropertiesFromMaterial(GlowMaterial());
            mat.SetColor("_BaseColor", color);
            if (soft)
            {
                // Mancha de luz: degradê suave sem anel (Art/Textures/Glow_Pool.png).
                const string poolTex = "Assets/_Project/Art/Textures/Glow_Pool.png";
                if (AssetImporter.GetAtPath(poolTex) is TextureImporter ti && !ti.alphaIsTransparency)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(poolTex));
            }
            EditorUtility.SetDirty(mat);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, true);
            quad.transform.SetPositionAndRotation(position + new Vector3(0f, 0.14f, 0f), Quaternion.Euler(90f, 0f, 0f)); // acima do asfalto (0,05): sem piscar
            quad.transform.localScale = new Vector3(size, size, 1f);
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return quad;
        }

        /// <summary>
        /// Troca a malha cinza de um bloco (cubo escalado) por um modelo esticado para ocupar exatamente o mesmo
        /// volume; filho do bloco (some/move junto, ex.: porta do armario, corda). turn = gira 90° no Y antes.
        /// </summary>
        private static GameObject FitInto(Transform block, GameObject prefab, bool turn = false)
        {
            if (block == null || prefab == null) return null;
            var b = ModelBounds(prefab);
            var size = turn ? new Vector3(b.size.z, b.size.y, b.size.x) : b.size;
            var center = turn ? new Vector3(-b.center.z, b.center.y, b.center.x) : b.center; // giro de 90° em Y
            var k = new Vector3(1f / Mathf.Max(0.01f, size.x), 1f / Mathf.Max(0.01f, size.y), 1f / Mathf.Max(0.01f, size.z));
            var art = InstantiateArt(prefab, block);
            art.name = "Art";
            art.transform.localRotation = turn ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            art.transform.localScale = turn ? new Vector3(k.z, k.y, k.x) : k;
            art.transform.localPosition = new Vector3(-center.x * k.x, -center.y * k.y, -center.z * k.z);
            foreach (var t in art.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            if (block.TryGetComponent<MeshRenderer>(out var r)) r.enabled = false;
            return art;
        }

        private static GameObject FxPrefab(string name)
        {
            var prefab = Art("FX", name);
            return prefab;
        }

        /// <summary>Efeito de particula do pacote como filho (sem escala do pai), tocando em loop.</summary>
        private static void AddLoopFx(Transform parent, string fxName, Vector3 localPosition, float scale)
        {
            var prefab = FxPrefab(fxName);
            if (prefab == null) return;
            var fx = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            PrefabUtility.UnpackPrefabInstance(fx, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            fx.transform.localPosition = localPosition;
            fx.transform.localScale = Vector3.one * scale;
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            }
        }
    }
}
