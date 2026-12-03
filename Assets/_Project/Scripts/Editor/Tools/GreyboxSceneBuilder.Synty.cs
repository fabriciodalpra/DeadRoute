using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Arte final do POLYGON Apocalypse (Synty) por cima do greybox da Fase 1. Mesma regra da Kenney: o bloco cinza
    /// continua com colisor e NavMesh; o modelo entra como filho "Visual" sem colisores (copia desempacotada, o
    /// pacote nao é alterado). O Synty fica fora do git: sem a pasta, a fase usa a Kenney.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string SyntyRoot = "Assets/Synty/PolygonApocalypse/Prefabs";

        private static bool HasSynty() => AssetDatabase.IsValidFolder(SyntyRoot);

        private static GameObject[] Synty(string folder, params string[] names)
        {
            var list = new List<GameObject>();
            foreach (var n in names)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SyntyRoot}/{folder}/{n}.prefab");
                if (prefab != null) list.Add(prefab);
                else Debug.LogWarning($"[Dead Route] Synty: prefab nao encontrado {folder}/{n}");
            }
            return list.ToArray();
        }

        /// <summary>Copia o prefab, desempacota e tira colisores (a colisao é do greybox).</summary>
        private static GameObject InstantiateArt(GameObject prefab, Transform parent)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (PrefabUtility.IsPartOfPrefabInstance(instance))
            {
                PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }
            foreach (var col in instance.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            return instance;
        }

        private static void DressFase1Synty(Transform level)
        {
            var houses = Synty("Buildings", "SM_Bld_House_01", "SM_Bld_House_02", "SM_Bld_House_03");
            var smallShops = Synty("Buildings", "SM_Bld_Shop_Small_01", "SM_Bld_Shop_Small_02", "SM_Bld_Shop_Small_03");
            var cityBlocks = Synty("Buildings", "SM_Bld_Apartment_01", "SM_Bld_Shop_Large_01", "SM_Bld_Shop_Medium_01", "SM_Bld_Shop_Large_02", "SM_Bld_Shop_Medium_02");
            var stationStore = Synty("Buildings", "SM_Bld_Diner_01");
            var pumps = Synty("Props", "SM_Prop_Gaspump_01", "SM_Prop_Gaspump_02");
            var wrecks = Synty("Props", "SM_Prop_Car_Wrecked_01", "SM_Prop_Car_Wrecked_Rusted_01", "SM_Prop_Car_Wrecked_OpenBoot_01",
                "SM_Prop_Car_Wrecked_SUV_01", "SM_Prop_Car_Wrecked_Van_01", "SM_Prop_Car_Wrecked_Squished_01");
            var backdrop = Synty("Buildings", "SM_Bld_Warehouse_Brick_01", "SM_Bld_Church_01", "SM_Bld_Apartment_01", "SM_Bld_AutoRepair_01", "SM_Bld_Motel_01");
            var trees = Synty("Environment", "SM_Env_Tree_01", "SM_Env_Tree_02", "SM_Env_Tree_03", "SM_Env_Tree_Dead_01", "SM_Env_Tree_Dead_02");
            var road = Synty("Environment", "SM_Env_Road_01");
            var seed = 5;

            foreach (Transform child in level)
            {
                var name = child.name;
                if (name.StartsWith("House_L_")) DressBlock(child.gameObject, houses, FaceStreetFromLeft, ref seed);
                else if (name.StartsWith("House_R_")) DressBlock(child.gameObject, houses, FaceStreetFromRight, ref seed);
                else if (name.StartsWith("Kiosk_")) DressBlock(child.gameObject, smallShops, child.position.x < 0 ? FaceStreetFromLeft : FaceStreetFromRight, ref seed, 1, 2.4f);
                else if (name == "Station_Store") DressBlock(child.gameObject, stationStore, FaceStreetFromRight, ref seed);
                else if (name.StartsWith("Pump_")) DressBlock(child.gameObject, pumps, 0f, ref seed, 2, 2.2f);
                else if (name.StartsWith("C_Building_L")) DressBlock(child.gameObject, cityBlocks, FaceStreetFromLeft, ref seed, Mathf.Max(1, Mathf.RoundToInt(child.localScale.z / 9f)), 3f);
                else if (name == "C_Building_R") DressBlock(child.gameObject, smallShops, FaceStreetFromRight, ref seed, Mathf.Max(1, Mathf.RoundToInt(child.localScale.z / 6f)), 2.4f);
                else if (name.StartsWith("Car_")) DressBlock(child.gameObject, wrecks, seed % 2 == 0 ? 0f : 180f, ref seed, 1, 1.4f);

                // Predios Synty nao somem mais (o jogador atras deles aparece como silhueta); muros baixos continuam.
                if (!name.StartsWith("Car_") && child.TryGetComponent<DeadRoute.CameraRig.CutawayTarget>(out var cutaway)
                    && child.Find("Visual") != null) Object.DestroyImmediate(cutaway);
            }

            var scenery = new GameObject("Scenery").transform;
            scenery.SetParent(level, false);

            // Asfalto: faixa de 10 m no centro da rua, do comeco ate o posto e na rua estreita.
            if (road.Length > 0)
            {
                foreach (var (z0, z1) in new[] { (-4f, 92f), (202f, 250f) })
                {
                    for (var z = z0 + 2.5f; z < z1; z += 5f)
                    {
                        SceneryAt(scenery, road[0], new Vector3(-2.5f, 0.025f, z), 0f);
                        SceneryAt(scenery, road[0], new Vector3(2.5f, 0.025f, z), 0f);
                    }
                }
            }

            // Fora dos muros: casas, arvores e predios ao fundo (sem colisao, fora da area jogavel).
            for (var z = 4f; z < 160f; z += 15f)
            {
                if (z > RiverZ0 - 8f && z < RiverZ1 + 8f) continue; // rio passa aqui
                var outer = z < 92f ? 22f : 18f;
                Scenery(scenery, houses[seed++ % houses.Length], new Vector3(-outer - 9f, 0f, z), 13f, FaceStreetFromLeft);
                Scenery(scenery, houses[seed++ % houses.Length], new Vector3(outer + 9f, 0f, z), 13f, FaceStreetFromRight);
                if (trees.Length > 0)
                {
                    Scenery(scenery, trees[seed++ % trees.Length], new Vector3(-outer - 2f, 0f, z + 7f), 0f, seed * 37f % 360f, 7f);
                    Scenery(scenery, trees[seed++ % trees.Length], new Vector3(outer + 2f, 0f, z + 7f), 0f, seed * 53f % 360f, 7f);
                }
            }
            for (var z = 165f; z < 300f; z += 22f)
            {
                Scenery(scenery, backdrop[seed++ % backdrop.Length], new Vector3(-38f, 0f, z), 0f, 90f, 12f);
                Scenery(scenery, backdrop[seed++ % backdrop.Length], new Vector3(38f, 0f, z), 0f, -90f, 12f);
            }

            DressFase1Detail(level);
        }

        /// <summary>Peca no lugar exato pelo centro dos limites, escala 1 (asfalto, calcada).</summary>
        private static void SceneryAt(Transform parent, GameObject prefab, Vector3 center, float yaw)
        {
            var bounds = ModelBounds(prefab);
            var instance = InstantiateArt(prefab, parent);
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.SetPositionAndRotation(center - rotation * new Vector3(bounds.center.x, 0f, bounds.center.z), rotation);
            SetStatic(instance);
        }
    }
}
