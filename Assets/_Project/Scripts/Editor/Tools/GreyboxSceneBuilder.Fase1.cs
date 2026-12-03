using DeadRoute.AI;
using DeadRoute.CameraRig;
using DeadRoute.Interaction;
using DeadRoute.Level;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Fase 1 — Bairro Perdido (GDD seção 11) em greybox, ~300 m de percurso:
    /// safe room → Trecho A (rua residencial, casas, becos e quintais; horda) → muro alto co-op →
    /// Trecho B (estacionamento; horda) → crescendo no posto (ligar o alarme, aguentar 2 min, portao abre) →
    /// Trecho C (rua com rota pelo beco) → arena do Carrasco (saida abre quando ele cai) → safe room final.
    /// O eixo Z é o avanco; X é lateral. Escala: grid de 1 m, jogador 1,8 m.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string Fase1ScenePath = Root + "/Scenes/Fase1_BairroPerdido.unity";
        private const string Fase1NavMeshPath = Root + "/Scenes/Fase1_BairroPerdido_NavMesh.asset";
        // Rio canalizado que cruza o comeco do Trecho B (canal de 15 m, ponte da rua no centro).
        private const float RiverZ0 = 97f;
        private const float RiverZ1 = 112f;
        private const float BridgeHalfWidth = 5.4f;

        private static void BuildFase1Scene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupAtmosphere();
            var level = new GameObject("Level").transform;

            // Chao em duas partes: o rio corta o mapa; a ponte (deck) liga as margens.
            Block("Ground", level, new Vector3(0f, -0.25f, (RiverZ0 - 10f) * 0.5f), new Vector3(60f, 0.5f, RiverZ0 + 10f), _ground, true);
            Block("Ground_North", level, new Vector3(0f, -0.25f, (RiverZ1 + 310f) * 0.5f), new Vector3(60f, 0.5f, 310f - RiverZ1), _ground, true);
            BuildFase1River(level);

            BuildFase1StartAndTrechoA(level);
            BuildFase1TrechoB(level);
            BuildFase1Station(level);
            BuildFase1TrechoC(level);
            BuildFase1Arena(level);

            // Safe room final (porta em z = 294) e corredor desde a saida da arena.
            Wall(level, "Corridor_W", -4f, 290f, -4f, 294f);
            Wall(level, "Corridor_E", 4f, 290f, 4f, 294f);
            SafeRoom("SafeRoom_End", level, new Vector3(0f, 0f, 298f), _safeEnd, openTowardsPositiveZ: false);

            BuildSafeRoomSpawns(Vector3.zero);
            SetupCamera();
            var cam = Camera.main;
            if (cam != null) cam.transform.SetPositionAndRotation(new Vector3(0f, 16f, -12f), Quaternion.Euler(55f, 0f, 0f));

            BakeNavMesh(level, Fase1NavMeshPath);
            DressFase1(level); // arte por cima depois da NavMesh (ela usa só colisores)
            var walker = SetupPool();
            BuildDirector(walker, new[]
            {
                new Vector3(-11f, 0f, 21f), new Vector3(11f, 0f, 49f), new Vector3(-19f, 0f, 35f), new Vector3(19f, 0f, 63f),
                new Vector3(-19f, 0f, 80f), new Vector3(-15f, 0f, 117f), new Vector3(15f, 0f, 124f), new Vector3(-15f, 0f, 150f),
                new Vector3(9f, 0f, 134f), new Vector3(-20f, 0f, 170f), new Vector3(20f, 0f, 196f), new Vector3(-15f, 0f, 214f),
                new Vector3(-15f, 0f, 244f),
            });

            HordeTriggerAt("Horde_TrechoA", walker, new Vector3(0f, 1.5f, 50f), new Vector3(10f, 3f, 4f), 14, new[]
            {
                new Vector3(-19f, 0f, 33f), new Vector3(19f, 0f, 33f), new Vector3(-19f, 0f, 61f),
                new Vector3(19f, 0f, 61f), new Vector3(-19f, 0f, 88f), new Vector3(19f, 0f, 88f),
            });
            HordeTriggerAt("Horde_TrechoB", walker, new Vector3(0f, 1.5f, 130f), new Vector3(36f, 3f, 4f), 14, new[]
            {
                new Vector3(-16f, 0f, 116f), new Vector3(16f, 0f, 116f), new Vector3(-16f, 0f, 157f), new Vector3(16f, 0f, 157f),
            });

            var coop = new GameObject("CoopObstacles").transform;
            BuildBoostWall(coop, 92f);
            BuildFase1Crescendo(walker);
            BuildFase1BossArena();
            DressFase1Gates();

            Closet("RescueCloset_A", new Vector3(-4.6f, 0f, 35f), 90f);
            Closet("RescueCloset_B", new Vector3(-16.9f, 0f, 140f), 90f);
            Closet("RescueCloset_C", new Vector3(-16.9f, 0f, 232f), 90f);
            new GameObject("RescueManager").AddComponent<RescueManager>();
            var attempt = new GameObject("AttemptManager");
            attempt.AddComponent<NetworkObject>();
            attempt.AddComponent<AttemptManager>();

            var items = new GameObject("ItemPickups").transform;
            // Mesa da safe room inicial.
            Pickup(items, "Item_Pills", new Vector3(-2.8f, 0f, 1.5f), new Color(0.45f, 0.85f, 0.35f));
            Pickup(items, "Item_Bandage", new Vector3(-2.8f, 0f, 0.3f), new Color(0.95f, 0.95f, 0.95f));
            Pickup(items, "Item_Molotov", new Vector3(2.8f, 0f, 1.5f), new Color(0.95f, 0.45f, 0.15f));
            Pickup(items, "Item_AmmoPile", new Vector3(2.8f, 0f, 0.3f), new Color(0.75f, 0.65f, 0.15f));
            // Municao no posto e antes do boss (GDD seção 6).
            Pickup(items, "Item_AmmoPile", new Vector3(-10f, 0f, 170f), new Color(0.75f, 0.65f, 0.15f));
            Pickup(items, "Item_AmmoPile", new Vector3(-15f, 0f, 247f), new Color(0.75f, 0.65f, 0.15f));
            Pickup(items, "Item_Pills", new Vector3(-13f, 0f, 247f), new Color(0.45f, 0.85f, 0.35f));
            Pickup(items, "Item_Bandage", new Vector3(18f, 0f, 198f), new Color(0.95f, 0.95f, 0.95f));

            SetupLevelFlow("Bairro Perdido", new Vector3(0f, 0f, 298f), "");
            SetupTracers();
            SetupThrowFx();
            SetupMobileControls();

            UseOpaqueSynty();
            EditorSceneManager.SaveScene(scene, Fase1ScenePath);
            RefreshInSceneNetworkObjects(scene, Fase1ScenePath);
        }

        // Safe room inicial + rua residencial com casas dos dois lados, becos para os quintais.
        private static void BuildFase1StartAndTrechoA(Transform level)
        {
            SafeRoom("SafeRoom_Start", level, Vector3.zero, _safeStart, openTowardsPositiveZ: true);
            Wall(level, "Back_W", -22f, -4f, -4f, -4f);
            Wall(level, "Back_E", 4f, -4f, 22f, -4f);
            Wall(level, "A_Outer_W", -22f, -4f, -22f, 92f);
            Wall(level, "A_Outer_E", 22f, -4f, 22f, 92f);

            float[] houseZ = { 14f, 28f, 42f, 56f, 70f, 84f };
            foreach (var z in houseZ)
            {
                Block($"House_L_{z}", level, new Vector3(-11f, 2f, z), new Vector3(10f, 4f, 9f), _building, true).AddComponent<CutawayTarget>();
                Block($"House_R_{z}", level, new Vector3(11f, 2f, z), new Vector3(10f, 4f, 9f), _building, true).AddComponent<CutawayTarget>();
            }

            Block("Car_A1", level, new Vector3(-2.5f, 0.75f, 22f), new Vector3(2f, 1.5f, 4.5f), _car, true, 10f);
            Block("Car_A2", level, new Vector3(2.8f, 0.75f, 48f), new Vector3(2f, 1.5f, 4.5f), _car, true, -15f);
            Block("Car_A3", level, new Vector3(-1.5f, 0.75f, 66f), new Vector3(2f, 1.5f, 4.5f), _car, true, 5f);
            Block("Car_A4", level, new Vector3(3f, 0.75f, 80f), new Vector3(2f, 1.5f, 4.5f), _car, true);

            // Muro alto (fecha a largura toda; a parte da rua é o muro co-op).
            Wall(level, "A_End_W", -22f, 92f, -5.1f, 92f);
            Wall(level, "A_End_E", 5.1f, 92f, 22f, 92f);
            // Colisor com a espessura da arte (sucata ~1,6 m, conteineres 2,5 m): ninguem entra no muro.
            foreach (var n in new[] { "A_End_W", "A_End_E" })
            {
                var w = level.Find(n);
                w.localScale = new Vector3(w.localScale.x, w.localScale.y, 1.6f);
            }
            Block("BoostWall_Wall", level, new Vector3(0f, 1.6f, 92f), new Vector3(10.2f, 3.2f, 2.4f), _wall, true).AddComponent<CutawayTarget>();
        }

        // Rio: buraco no chao entre RiverZ0 e RiverZ1, ponte da rua (deck com colisor) e muretas nas margens para
        // ninguem cair. A agua e os taludes sao só visuais (no Synty, o canal pluvial com agua).
        private static void BuildFase1River(Transform level)
        {
            var mid = (RiverZ0 + RiverZ1) * 0.5f;
            var width = RiverZ1 - RiverZ0;
            Block("River_BridgeDeck", level, new Vector3(0f, -0.25f, mid), new Vector3(BridgeHalfWidth * 2f, 0.5f, width), _ground, true);
            foreach (var (z, side) in new[] { (RiverZ0 - 0.2f, "S"), (RiverZ1 + 0.2f, "N") })
            {
                Block($"River_Rail_{side}_W", level, new Vector3((-30f - BridgeHalfWidth) * 0.5f, 0.6f, z), new Vector3(30f - BridgeHalfWidth, 1.2f, 0.3f), _wall, true);
                Block($"River_Rail_{side}_E", level, new Vector3((30f + BridgeHalfWidth) * 0.5f, 0.6f, z), new Vector3(30f - BridgeHalfWidth, 1.2f, 0.3f), _wall, true);
            }
            Block("River_Rail_Bridge_W", level, new Vector3(-BridgeHalfWidth, 0.6f, mid), new Vector3(0.3f, 1.2f, width), _wall, true);
            Block("River_Rail_Bridge_E", level, new Vector3(BridgeHalfWidth, 0.6f, mid), new Vector3(0.3f, 1.2f, width), _wall, true);
            // Greybox: agua e paredes do canal (sem colisor).
            Block("River_Water", level, new Vector3(0f, -1.4f, mid), new Vector3(60f, 0.1f, width), _water, false);
            Block("River_Bank_S", level, new Vector3(0f, -1.25f, RiverZ0), new Vector3(60f, 2.5f, 0.3f), _wall, false);
            Block("River_Bank_N", level, new Vector3(0f, -1.25f, RiverZ1), new Vector3(60f, 2.5f, 0.3f), _wall, false);
        }

        // Estacionamento largo com carros de cobertura e dois quiosques, depois do rio.
        private static void BuildFase1TrechoB(Transform level)
        {
            Wall(level, "B_Outer_W", -18f, 92f, -18f, RiverZ0);
            Wall(level, "B_Outer_E", 18f, 92f, 18f, RiverZ0);
            Wall(level, "B_Outer_W2", -18f, RiverZ1, -18f, 160f);
            Wall(level, "B_Outer_E2", 18f, RiverZ1, 18f, 160f);

            float[] carX = { -12f, -6f, 6f, 12f };
            float[] carZ = { 118f, 132f, 146f, 156f };
            var n = 0;
            foreach (var z in carZ)
            {
                foreach (var x in carX)
                {
                    if ((n++ % 3) == 1) continue; // vagas vazias: rotas e esconderijos
                    Block($"Car_B{n}", level, new Vector3(x, 0.75f, z), new Vector3(2.2f, 1.5f, 4.5f), _car, true, (n % 2) * 8f);
                }
            }
            Block("Kiosk_B1", level, new Vector3(-12f, 1.75f, 125f), new Vector3(6f, 3.5f, 6f), _building, true).AddComponent<CutawayTarget>();
            Block("Kiosk_B2", level, new Vector3(12f, 1.75f, 139f), new Vector3(6f, 3.5f, 6f), _building, true).AddComponent<CutawayTarget>();

            Wall(level, "B_To_Station_W", -24f, 160f, -18f, 160f);
            Wall(level, "B_To_Station_E", 18f, 160f, 24f, 160f);
        }

        // Posto de gasolina: patio aberto, loja, bombas; saida norte fechada ate o fim do crescendo.
        private static void BuildFase1Station(Transform level)
        {
            Wall(level, "S_Outer_W", -24f, 160f, -24f, 202f);
            Wall(level, "S_Outer_E", 24f, 160f, 24f, 202f);
            Block("Station_Store", level, new Vector3(14f, 2.5f, 188f), new Vector3(12f, 5f, 10f), _building, true).AddComponent<CutawayTarget>();
            Block("Pump_1", level, new Vector3(-6f, 0.5f, 182f), new Vector3(1.5f, 1f, 6f), _wall, true);
            Block("Pump_2", level, new Vector3(0f, 0.5f, 182f), new Vector3(1.5f, 1f, 6f), _wall, true);
            Block("Car_S1", level, new Vector3(-14f, 0.75f, 176f), new Vector3(2f, 1.5f, 4.5f), _car, true, 30f);
            Block("Car_S2", level, new Vector3(-3f, 0.75f, 194f), new Vector3(2f, 1.5f, 4.5f), _car, true, -80f);
            Wall(level, "S_Exit_W", -24f, 202f, -4.1f, 202f);
            Wall(level, "S_Exit_E", 4.1f, 202f, 24f, 202f);
        }

        // Rua estreita com predios; vao em z 221-228 leva ao beco paralelo (rota alternativa).
        private static void BuildFase1TrechoC(Transform level)
        {
            Wall(level, "C_Outer_W", -18f, 202f, -18f, 250f);
            Wall(level, "C_Outer_E", 8f, 202f, 8f, 250f);
            Block("C_Building_L1", level, new Vector3(-8f, 2.5f, 212.5f), new Vector3(8f, 5f, 17f), _building, true).AddComponent<CutawayTarget>();
            Block("C_Building_L2", level, new Vector3(-8f, 2.5f, 238.5f), new Vector3(8f, 5f, 21f), _building, true).AddComponent<CutawayTarget>();
            Block("C_Building_R", level, new Vector3(6f, 2.5f, 226f), new Vector3(4f, 5f, 44f), _building, true).AddComponent<CutawayTarget>();
            Block("Car_C1", level, new Vector3(1.5f, 0.75f, 215f), new Vector3(2f, 1.5f, 4.5f), _car, true, 6f);
            Block("Car_C2", level, new Vector3(-2f, 0.75f, 236f), new Vector3(2f, 1.5f, 4.5f), _car, true, -4f);
            Wall(level, "C_End_W", -18f, 250f, -4.1f, 250f);
            Wall(level, "C_End_E", 4.1f, 250f, 16f, 250f);
        }

        // Arena aberta com cobertura para flanquear (nunca corredor; GDD seção 11).
        private static void BuildFase1Arena(Transform level)
        {
            Wall(level, "Arena_W", -16f, 250f, -16f, 290f);
            Wall(level, "Arena_E", 16f, 250f, 16f, 290f);
            Wall(level, "Arena_Exit_W", -16f, 290f, -2.1f, 290f);
            Wall(level, "Arena_Exit_E", 2.1f, 290f, 16f, 290f);
            Block("Arena_Pillar_1", level, new Vector3(-8f, 1.25f, 262f), new Vector3(2f, 2.5f, 2f), _wall, true);
            Block("Arena_Pillar_2", level, new Vector3(8f, 1.25f, 262f), new Vector3(2f, 2.5f, 2f), _wall, true);
            Block("Arena_Pillar_3", level, new Vector3(-8f, 1.25f, 278f), new Vector3(2f, 2.5f, 2f), _wall, true);
            Block("Arena_Pillar_4", level, new Vector3(8f, 1.25f, 278f), new Vector3(2f, 2.5f, 2f), _wall, true);
            Block("Arena_LowWall", level, new Vector3(0f, 0.6f, 270f), new Vector3(6f, 1.2f, 0.5f), _wall, true);
        }

        private static void BuildFase1Crescendo(GameObject walker)
        {
            var trigger = CoopPoint(new GameObject("Crescendo").transform, "Crescendo_AlarmSwitch", new Vector3(6.6f, 0f, 186f),
                "Ligando o alarme do posto", 1, 1.5f, 1.8f, speedPerExtra: 0f, decay: 1f, repeatable: false, startActive: true);

            var go = new GameObject("Crescendo_Alarm");
            go.transform.position = new Vector3(14f, 3f, 188f);
            go.AddComponent<NetworkObject>();
            var crescendo = go.AddComponent<CrescendoEvent>();
            var so = new SerializedObject(crescendo);
            so.FindProperty("trigger").objectReferenceValue = trigger;
            so.FindProperty("walkerPrefab").objectReferenceValue = walker;
            so.FindProperty("runnerPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath("Runner"));
            // Alarme: especiais que cacam (a Chorona fica parada no caminho, nao entra em onda).
            var waveSpecials = System.Array.FindAll(SpecialNames, n => n != "Weeper");
            var specials = so.FindProperty("specialPrefabs");
            specials.arraySize = waveSpecials.Length;
            for (var i = 0; i < waveSpecials.Length; i++)
            {
                specials.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath(waveSpecials[i]));
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            Barrier(go.transform, "Station_ExitGate", new Vector3(0f, 0f, 202f), new Vector3(8.2f, 3f, 0.4f), crescendo);
        }

        private static void BuildFase1BossArena()
        {
            var go = new GameObject("BossArena");
            go.transform.position = new Vector3(0f, 2f, 270f);
            go.AddComponent<NetworkObject>();
            var arena = go.AddComponent<BossArena>();
            var point = new GameObject("BossPoint").transform;
            point.SetParent(go.transform, false);
            point.SetPositionAndRotation(new Vector3(0f, 0f, 282f), Quaternion.Euler(0f, 180f, 0f));
            var so = new SerializedObject(arena);
            so.FindProperty("bossPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath(BossName));
            so.FindProperty("bossPoint").objectReferenceValue = point;
            so.FindProperty("size").vector3Value = new Vector3(30f, 4f, 34f);
            so.ApplyModifiedPropertiesWithoutUndo();

            Barrier(go.transform, "Arena_ExitGate", new Vector3(0f, 0f, 290f), new Vector3(4.2f, 3f, 0.4f), arena);
        }

        /// <summary>Parede reta de (x0,z0) a (x1,z1), 0,5 m de espessura; some no cutaway.</summary>
        private static void Wall(Transform parent, string name, float x0, float z0, float x1, float z1, float height = 3.2f)
        {
            var alongX = Mathf.Abs(x1 - x0) >= Mathf.Abs(z1 - z0);
            var center = new Vector3((x0 + x1) * 0.5f, height * 0.5f, (z0 + z1) * 0.5f);
            var size = alongX
                ? new Vector3(Mathf.Abs(x1 - x0) + 0.5f, height, 0.5f)
                : new Vector3(0.5f, height, Mathf.Abs(z1 - z0) + 0.5f);
            Block(name, parent, center, size, _wall, true).AddComponent<CutawayTarget>();
        }
    }
}
