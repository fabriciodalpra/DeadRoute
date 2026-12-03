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

        internal static void EnsureSilhouetteFeature()
        {
            var layer = EnsureSilhouetteLayer();
            if (layer < 0) return;
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(ProjectSetup.RendererPath);
            if (rendererData == null) return;

            var material = AssetDatabase.LoadAssetAtPath<Material>(SilhouetteMaterialPath);
            if (material == null)
            {
                ProjectSetup.EnsureFolder("Assets/_Project/Art/Materials");
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(material, SilhouetteMaterialPath);
            }
            material.SetColor("_BaseColor", new Color(0.35f, 0.85f, 1f, 1f));
            EditorUtility.SetDirty(material);

            // Recria os efeitos do zero (lista e mapa de ids do renderer precisam ficar consistentes).
            RemoveSilhouetteFeatures(rendererData);

            // 1) Marca no stencil os pixels onde o jogador está visivel (desenho normal, profundidade normal).
            var mask = Feature(rendererData, "PlayerSilhouetteMask");
            var m = mask.settings;
            m.Event = RenderPassEvent.AfterRenderingOpaques;
            m.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            m.filterSettings.LayerMask = 1 << layer;
            m.overrideMaterial = null;
            m.overrideDepthState = true;
            m.depthCompareFunction = CompareFunction.LessEqual;
            m.enableWrite = false;
            m.stencilSettings.overrideStencilState = true;
            m.stencilSettings.stencilReference = 1;
            m.stencilSettings.stencilCompareFunction = CompareFunction.Always;
            m.stencilSettings.passOperation = StencilOp.Replace;
            m.stencilSettings.failOperation = StencilOp.Keep;
            m.stencilSettings.zFailOperation = StencilOp.Keep;

            // 2) Silhueta só onde está atras de algo E nao foi marcado como visivel (evita aparecer no proprio corpo).
            var feature = Feature(rendererData, "PlayerSilhouette");
            var s = feature.settings;
            s.Event = RenderPassEvent.AfterRenderingOpaques;
            s.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            s.filterSettings.LayerMask = 1 << layer;
            s.overrideMaterial = material;
            s.overrideMaterialPassIndex = 0;
            s.overrideDepthState = true;
            s.depthCompareFunction = CompareFunction.Greater;
            s.enableWrite = false;
            s.stencilSettings.overrideStencilState = true;
            s.stencilSettings.stencilReference = 1;
            s.stencilSettings.stencilCompareFunction = CompareFunction.NotEqual;
            s.stencilSettings.passOperation = StencilOp.Keep;
            s.stencilSettings.failOperation = StencilOp.Keep;
            s.stencilSettings.zFailOperation = StencilOp.Keep;

            SyncFeatureMap(rendererData);
            EditorUtility.SetDirty(mask);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();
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
