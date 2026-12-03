using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Os materiais do Synty vêm com recorte alfa (fila AlphaTest) e mapa de normais ligados até no atlas opaco. Em GPU
    /// de celular (Adreno 610) isso desliga a rejeição antecipada de profundidade e pesa com o cenário cheio. Criamos
    /// cópias opacas sem mapa de normais em Art/Generated/Synty/Materials (derivadas do pacote: fora do git) e trocamos
    /// nos objetos gerados. Folhagem, alambrado, vidro e efeitos mantêm o original (precisam do recorte).
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private static readonly Dictionary<Material, Material> OpaqueCache = new();

        private static bool NeedsCutout(Material m)
        {
            var n = m.name;
            return n.Contains("Overgrowth") || n.Contains("Fence") || n.Contains("Glass") || n.Contains("Billboard")
                   || n.Contains("Particle") || n.StartsWith("FX_") || n.Contains("Cloud") || n.Contains("Water") || n.Contains("Leaves")
                   || n.Contains("Grass") || n.Contains("Foliage") || n.Contains("Tree");
        }

        private static Material OpaqueCopy(Material source)
        {
            if (source == null || source.renderQueue != 2450 || NeedsCutout(source)) return source;
            var sourcePath = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(sourcePath) || !sourcePath.StartsWith("Assets/Synty")) return source;
            if (OpaqueCache.TryGetValue(source, out var cached) && cached != null) return cached;

            var folder = GeneratedSynty + "/Materials";
            ProjectSetup.EnsureFolder(folder);
            var path = $"{folder}/{source.name}_Opaco.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.CopyPropertiesFromMaterial(source);
            MakeOpaque(mat);
            OpaqueCache[source] = mat;
            return mat;
        }

        private static void MakeOpaque(Material mat)
        {
            foreach (var p in new[] { "_AlphaClip", "_BUILTIN_AlphaClip", "_AlphaToMask" })
            {
                if (mat.HasProperty(p)) mat.SetFloat(p, 0f);
            }
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_NORMALMAP");
            mat.SetOverrideTag("RenderType", "Opaque");
            mat.renderQueue = 2000;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        /// <summary>Troca por cópias opacas todos os materiais Synty recortados debaixo da raiz (ou da cena aberta).</summary>
        private static void UseOpaqueSynty(GameObject root = null)
        {
            if (!HasSynty()) return;
            var renderers = root != null
                ? root.GetComponentsInChildren<Renderer>(true)
                : Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                var changed = false;
                for (var i = 0; i < mats.Length; i++)
                {
                    var o = OpaqueCopy(mats[i]);
                    if (o == mats[i]) continue;
                    mats[i] = o;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
