using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Arte provisoria gratuita (Kenney, CC0) por cima do greybox: o bloco continua com colisor e NavMesh, só a malha
    /// cinza some e um filho "Visual" com o modelo entra no lugar (ASSET_PIPELINE: visual separado da logica).
    /// Fora dos muros, cenario sem colisao para o bairro nao terminar no vazio.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string KenneyRoot = "Assets/ThirdParty/Kenney";
        // Frente dos modelos da Kenney aponta para +Z; casas da esquerda olham para +X (rua), da direita para -X.
        private const float FaceStreetFromLeft = 90f;
        private const float FaceStreetFromRight = -90f;

        private static readonly string[] SuburbanHouses =
        {
            "building-type-a", "building-type-b", "building-type-c", "building-type-d", "building-type-e",
            "building-type-f", "building-type-g", "building-type-h", "building-type-i", "building-type-j",
            "building-type-k", "building-type-l", "building-type-m", "building-type-n", "building-type-o",
            "building-type-p", "building-type-q", "building-type-r", "building-type-s", "building-type-t",
            "building-type-u",
        };

        private static readonly string[] CommercialBuildings =
        {
            "building-a", "building-b", "building-c", "building-d", "building-e", "building-f", "building-g",
            "building-h", "building-i", "building-j", "building-k", "building-l", "building-m", "building-n",
        };

        private static readonly string[] BackdropBuildings =
        {
            "low-detail-building-a", "low-detail-building-b", "low-detail-building-c", "low-detail-building-d",
            "low-detail-building-e", "low-detail-building-f", "low-detail-building-g", "low-detail-building-h",
            "low-detail-building-wide-a", "low-detail-building-wide-b",
        };

        private static readonly Dictionary<string, GameObject> KenneyCache = new();

        private static GameObject Kenney(string kit, string model)
        {
            var path = $"{KenneyRoot}/{kit}/{model}.fbx";
            if (KenneyCache.TryGetValue(path, out var cached) && cached != null) return cached;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            KenneyCache[path] = prefab;
            return prefab;
        }

        private static bool HasKenney() => AssetDatabase.IsValidFolder(KenneyRoot);

        private static Bounds ModelBounds(GameObject prefab)
        {
            var renderers = prefab.GetComponentsInChildren<Renderer>();
            var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
            for (var i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        /// <summary>
        /// Troca a malha cinza de um bloco (sem giro) pelo modelo, cabendo na pegada; segmentos > 1 repete o modelo
        /// ao longo do lado maior (predio comprido vira fileira de predios).
        /// </summary>
        private static void DressBlock(GameObject block, GameObject[] models, float yaw, ref int seed, int segments = 1, float heightFactor = 1.6f)
        {
            if (block == null || models.Length == 0) return;
            var renderer = block.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.enabled = false;

            var parent = block.transform;
            var size = parent.localScale;
            var alongZ = size.z >= size.x;
            var length = alongZ ? size.z : size.x;
            var step = length / segments;
            for (var s = 0; s < segments; s++)
            {
                var model = models[seed++ % models.Length];
                if (model == null) continue;
                var footprint = alongZ ? new Vector2(size.x, step) : new Vector2(step, size.z);
                var offset = -length * 0.5f + step * (s + 0.5f);
                var localCenter = alongZ ? new Vector3(0f, 0f, offset) : new Vector3(offset, 0f, 0f);
                PlaceVisual(parent, model, localCenter, footprint, yaw, size.y * heightFactor);
            }
        }

        /// <param name="localCenter">Centro no espaco do bloco, sem escala (o bloco pode estar girado).</param>
        private static void PlaceVisual(Transform parent, GameObject model, Vector3 localCenter, Vector2 footprint, float yaw, float maxHeight)
        {
            var bounds = ModelBounds(model);
            var quarter = Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 90f) % 4;
            var swapped = quarter % 2 == 1;
            var modelX = swapped ? bounds.size.z : bounds.size.x;
            var modelZ = swapped ? bounds.size.x : bounds.size.z;
            // Preenche a pegada do colisor (sem parede invisivel): estica em X/Z; altura pela media, limitada.
            var kx = footprint.x / modelX;
            var kz = footprint.y / modelZ;
            var ky = (kx + kz) * 0.5f;
            if (maxHeight > 0f) ky = Mathf.Min(ky, maxHeight / bounds.size.y);

            var instance = InstantiateArt(model, null);
            instance.name = "Visual";
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            // Escala no espaco do modelo (antes do giro): eixo X do modelo cobre a pegada X ou Z conforme o giro.
            var modelScale = swapped ? new Vector3(kz, ky, kx) : new Vector3(kx, ky, kz);
            var offset = rotation * Vector3.Scale(new Vector3(bounds.center.x, 0f, bounds.center.z), modelScale);
            var groundY = -bounds.min.y * ky - parent.position.y; // pe no chao (y = 0), bloco sem inclinacao
            var local = new Vector3(localCenter.x - offset.x, groundY, localCenter.z - offset.z);

            // Pai com escala nao uniforme (cubo do greybox): compensa por eixo para o modelo ficar com a escala pedida.
            var ps = parent.lossyScale;
            instance.transform.SetParent(parent, false);
            instance.transform.localRotation = rotation;
            instance.transform.localPosition = new Vector3(local.x / ps.x, local.y / ps.y, local.z / ps.z);
            instance.transform.localScale = new Vector3(modelScale.x / (swapped ? ps.z : ps.x), ky / ps.y, modelScale.z / (swapped ? ps.x : ps.z));
            SetStatic(instance);
        }

        /// <summary>Modelo solto no cenario (sem colisao, fora da area jogavel).</summary>
        private static void Scenery(Transform parent, GameObject model, Vector3 center, float width, float yaw, float height = 0f)
        {
            if (model == null) return;
            var bounds = ModelBounds(model);
            var swapped = Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 90f) % 2 == 1;
            var k = height > 0f ? height / bounds.size.y : width / (swapped ? bounds.size.z : bounds.size.x);
            var instance = InstantiateArt(model, parent);
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            instance.transform.SetPositionAndRotation(
                new Vector3(center.x, -bounds.min.y * k, center.z) - rotation * new Vector3(bounds.center.x, 0f, bounds.center.z) * k, rotation);
            instance.transform.localScale = Vector3.one * k;
            SetStatic(instance);
        }

        private static void SetStatic(GameObject root)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        private static GameObject[] Models(string kit, string[] names)
        {
            var list = new List<GameObject>();
            foreach (var n in names)
            {
                var m = Kenney(kit, n);
                if (m != null) list.Add(m);
            }
            return list.ToArray();
        }

        private static void DressFase1(Transform level)
        {
            if (HasSynty())
            {
                DressFase1Synty(level);
                return;
            }
            if (!HasKenney())
            {
                Debug.Log("[Dead Route] Sem Assets/ThirdParty/Kenney: Fase 1 fica no greybox.");
                return;
            }
            var houses = Models("CitySuburban", SuburbanHouses);
            var vehicles = new List<GameObject>();
            foreach (var v in new[] { "Vehicle_Pickup", "Vehicle_Sports", "Vehicle_Truck", "Vehicle_Pickup_Armored" })
            {
                var m = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/ThirdParty/Quaternius/ZombieApocalypse/Vehicles/{v}.fbx");
                if (m != null) vehicles.Add(m);
            }
            var shops = Models("CityCommercial", CommercialBuildings);
            var backdrop = Models("CityCommercial", BackdropBuildings);
            var treeLarge = Kenney("CitySuburban", "tree-large");
            var treeSmall = Kenney("CitySuburban", "tree-small");
            var seed = 3;

            foreach (Transform child in level)
            {
                var name = child.name;
                if (name.StartsWith("House_L_")) DressBlock(child.gameObject, houses, FaceStreetFromLeft, ref seed);
                else if (name.StartsWith("House_R_")) DressBlock(child.gameObject, houses, FaceStreetFromRight, ref seed);
                else if (name.StartsWith("Kiosk_")) DressBlock(child.gameObject, shops, child.position.x < 0 ? FaceStreetFromLeft : FaceStreetFromRight, ref seed);
                else if (name == "Station_Store") DressBlock(child.gameObject, shops, FaceStreetFromRight, ref seed, 2);
                else if (name.StartsWith("C_Building_L")) DressBlock(child.gameObject, shops, FaceStreetFromLeft, ref seed, Mathf.Max(1, Mathf.RoundToInt(child.localScale.z / 8f)));
                else if (name.StartsWith("Car_") && vehicles.Count > 0) DressBlock(child.gameObject, vehicles.ToArray(), seed % 2 == 0 ? 0f : 180f, ref seed, 1, 1.3f);
                else if (name == "C_Building_R") DressBlock(child.gameObject, shops, FaceStreetFromRight, ref seed, Mathf.Max(1, Mathf.RoundToInt(child.localScale.z / 6f)));
            }

            // Fora dos muros: fileiras de casas, arvores e predios ao fundo (sem colisao; nao entram na NavMesh).
            var scenery = new GameObject("Scenery").transform;
            scenery.SetParent(level, false);
            for (var z = 2f; z < 160f; z += 12f)
            {
                var outer = z < 92f ? 22f : 18f;
                Scenery(scenery, houses[seed++ % houses.Length], new Vector3(-outer - 7f, 0f, z), 10f, FaceStreetFromLeft);
                Scenery(scenery, houses[seed++ % houses.Length], new Vector3(outer + 7f, 0f, z), 10f, FaceStreetFromRight);
                Scenery(scenery, (seed % 2 == 0) ? treeLarge : treeSmall, new Vector3(-outer - 1.8f, 0f, z + 6f), 0f, seed * 37f % 360f, 5.5f);
                Scenery(scenery, (seed % 2 == 1) ? treeLarge : treeSmall, new Vector3(outer + 1.8f, 0f, z + 6f), 0f, seed * 53f % 360f, 5.5f);
            }
            for (var z = 160f; z < 300f; z += 14f)
            {
                Scenery(scenery, backdrop[seed++ % backdrop.Length], new Vector3(-32f, 0f, z), 0f, 90f, 14f);
                Scenery(scenery, backdrop[seed++ % backdrop.Length], new Vector3(32f, 0f, z), 0f, -90f, 14f);
            }
            // Arvores no quintal das casas de dentro (atras das casas, perto do muro).
            for (var z = 6f; z < 90f; z += 13f)
            {
                Scenery(scenery, treeLarge, new Vector3(-19.5f, 0f, z), 0f, z * 11f % 360f, 6f);
                Scenery(scenery, treeLarge, new Vector3(19.5f, 0f, z + 5f), 0f, z * 7f % 360f, 6f);
            }
        }
    }
}
