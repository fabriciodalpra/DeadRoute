using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Silhueta dos jogadores atras de predios (pedido do Fabricio: em vez de sumir a casa inteira). Camada
    /// "Silhouette" nos personagens dos jogadores + RenderObjects no renderer do URP que desenha essa camada com
    /// ZTest Greater (só a parte escondida), cor solida. Custo: 4 desenhos extras.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        internal const string SilhouetteLayerName = "Silhouette";
        private const string SilhouetteMaterialPath = "Assets/_Project/Art/Materials/Silhouette.mat";

        internal static int EnsureSilhouetteLayer()
        {
            var existing = LayerMask.NameToLayer(SilhouetteLayerName);
            if (existing >= 0) return existing;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (var i = 8; i < layers.arraySize; i++)
            {
                var layer = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(layer.stringValue)) continue;
                layer.stringValue = SilhouetteLayerName;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            Debug.LogWarning("[Dead Route] Sem camada livre para a silhueta.");
            return -1;
        }

        internal const string EnemySilhouetteLayerName = "SilhouetteEnemy";

        internal static void EnsureSilhouetteFeature()
        {
            var playerLayer = EnsureLayer(SilhouetteLayerName);
            var enemyLayer = EnsureLayer(EnemySilhouetteLayerName);
            if (playerLayer < 0 || enemyLayer < 0) return;
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ProjectSetup.RendererPath);
            if (rendererData == null) return;

            RemoveSilhouetteFeatures(rendererData);
            var both = (1 << playerLayer) | (1 << enemyLayer);
            // 1) Mascara (sem cor) das duas camadas; 2) silhuetas por camada, com a cor de cada uma.
            AddSilhouette(rendererData, "PlayerSilhouetteMask", both, MaskMaterial());
            AddSilhouette(rendererData, "PlayerSilhouette", 1 << playerLayer, SilhouetteMaterial(SilhouetteMaterialPath, new Color(0.35f, 0.85f, 1f, 1f)));
            AddSilhouette(rendererData, "PlayerSilhouetteEnemy", 1 << enemyLayer,
                SilhouetteMaterial("Assets/_Project/Art/Materials/SilhouetteEnemy.mat", new Color(0.95f, 0.15f, 0.12f, 1f)));
            SyncFeatureMap(rendererData);
            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();
        }

        private static Material MaskMaterial()
        {
            const string path = "Assets/_Project/Art/Materials/SilhouetteMask.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("DeadRoute/SilhouetteMask"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = Shader.Find("DeadRoute/SilhouetteMask");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material SilhouetteMaterial(string path, Color color)
        {
            var shader = Shader.Find("DeadRoute/Silhouette");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                ProjectSetup.EnsureFolder("Assets/_Project/Art/Materials");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Uma passada por camada: o shader faz ZTest Greater com Offset (sem mascara).</summary>
        private static void AddSilhouette(UniversalRendererData rendererData, string name, int layerMask, Material material)
        {
            var feature = Feature(rendererData, name);
            var s = feature.settings;
            s.Event = RenderPassEvent.AfterRenderingOpaques;
            s.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            s.filterSettings.LayerMask = layerMask;
            s.overrideMaterial = material;
            s.overrideMaterialPassIndex = 0;
            s.overrideDepthState = false; // o shader define ZTest Greater/ZWrite Off/Offset
            s.stencilSettings.overrideStencilState = false;
            EditorUtility.SetDirty(feature);
        }

        internal static int EnsureLayer(string name)
        {
            var existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            for (var i = 8; i < layers.arraySize; i++)
            {
                var layer = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(layer.stringValue)) continue;
                layer.stringValue = name;
                tagManager.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            Debug.LogWarning("[Dead Route] Sem camada livre para " + name);
            return -1;
        }

        private static void RemoveSilhouetteFeatures(UniversalRendererData rendererData)
        {
            var features = rendererData.rendererFeatures;
            for (var i = features.Count - 1; i >= 0; i--)
            {
                var f = features[i];
                if (f == null || f.name.StartsWith("PlayerSilhouette"))
                {
                    features.RemoveAt(i);
                    if (f != null) AssetDatabase.RemoveObjectFromAsset(f);
                }
            }
            SyncFeatureMap(rendererData);
        }

        /// <summary>m_RendererFeatureMap guarda o id local de cada efeito, na mesma ordem da lista.</summary>
        private static void SyncFeatureMap(UniversalRendererData rendererData)
        {
            var so = new SerializedObject(rendererData);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = list.arraySize;
            for (var i = 0; i < list.arraySize; i++)
            {
                var obj = list.GetArrayElementAtIndex(i).objectReferenceValue;
                long id = 0;
                if (obj != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj, out _, out id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RenderObjects Feature(UniversalRendererData rendererData, string name)
        {
            var feature = ScriptableObject.CreateInstance<RenderObjects>();
            feature.name = name;
            AssetDatabase.AddObjectToAsset(feature, rendererData);
            rendererData.rendererFeatures.Add(feature);
            feature.SetActive(true);
            return feature;
        }

        private static void SetLayerRecursive(GameObject root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
