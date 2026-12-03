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
