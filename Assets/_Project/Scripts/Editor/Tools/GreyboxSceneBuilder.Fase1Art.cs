using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Vestimenta detalhada da Fase 1 com o Synty POLYGON Apocalypse, no padrao da cena demo do pacote
    /// (Demo_City_Universal_RenderPipeline): ruas com calcada, manchas de terra e grama, cercas e alambrados no lugar
    /// dos muros cinza, postes, lixo e entulho, rio canalizado com ponte e posto de quarentena na arena do chefe.
    /// Tudo é visual sem colisor: a jogabilidade continua nos blocos do greybox (NavMesh já assada antes).
    /// Peças posicionadas pelo centro dos limites (independe do pivô de cada prefab).
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string SyntyGenericRoot = "Assets/Synty/PolygonGeneric/Prefabs";
        private static readonly Dictionary<string, GameObject> ArtCache = new();
        private static System.Random _artRng;

        private static GameObject Art(string folder, string name)
        {
            var key = folder + "/" + name;
            if (ArtCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SyntyRoot}/{folder}/{name}.prefab")
                         ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{SyntyGenericRoot}/{folder}/{name}.prefab");
            if (prefab == null) Debug.LogWarning($"[Dead Route] Synty: prefab nao encontrado {key}");
            ArtCache[key] = prefab;
            return prefab;
        }

        private static GameObject[] Arts(string folder, params string[] names)
        {
            var list = new List<GameObject>();
            foreach (var n in names)
            {
                var p = Art(folder, n);
                if (p != null) list.Add(p);
            }
            return list.ToArray();
        }

        private static T Pick<T>(T[] items) => items[_artRng.Next(items.Length)];
        private static float Rand(float min, float max) => min + (float)_artRng.NextDouble() * (max - min);

        /// <summary>Peça com o centro dos limites (XZ) no ponto e o pivô na altura pedida.</summary>
        private static GameObject Place(Transform parent, GameObject prefab, Vector3 center, float yaw, Vector3? scale = null)
        {
            if (prefab == null) return null;
            var k = scale ?? Vector3.one;
            var bounds = ModelBounds(prefab);
            var rotation = Quaternion.Euler(0f, yaw, 0f);
            var instance = InstantiateArt(prefab, parent);
            instance.transform.localScale = k;
            var offset = rotation * Vector3.Scale(new Vector3(bounds.center.x, 0f, bounds.center.z), k);
            instance.transform.SetPositionAndRotation(new Vector3(center.x - offset.x, center.y, center.z - offset.z), rotation);
            SetStatic(instance);
            return instance;
        }

        /// <summary>Fileira de peças compridas (cerca, muro, mureta) de a até b, esticadas para fechar certinho.</summary>
        private static void Line(Transform parent, GameObject[] pieces, Vector3 a, Vector3 b, float yawOffset = 0f, float skipChance = 0f)
        {
            if (pieces == null || pieces.Length == 0) return;
            var d = b - a;
            d.y = 0f;
            var dist = d.magnitude;
            if (dist < 0.5f) return;
            var dir = d / dist;
            var bounds = ModelBounds(pieces[0]);
            var longX = bounds.size.x >= bounds.size.z;
            var length = Mathf.Max(0.3f, longX ? bounds.size.x : bounds.size.z);
            var count = Mathf.Max(1, Mathf.RoundToInt(dist / length));
            var step = dist / count;
            var stretch = step / length;
            var yaw = (longX ? Mathf.Atan2(-dir.z, dir.x) : Mathf.Atan2(dir.x, dir.z)) * Mathf.Rad2Deg + yawOffset;
            var scale = longX ? new Vector3(stretch, 1f, 1f) : new Vector3(1f, 1f, stretch);
            for (var i = 0; i < count; i++)
            {
                if (skipChance > 0f && _artRng.NextDouble() < skipChance) continue;
                Place(parent, Pick(pieces), a + dir * (step * (i + 0.5f)), yaw, scale);
            }
        }

        /// <summary>Esconde a malha cinza do bloco (colisor fica).</summary>
        private static void HideGreybox(Transform level, string prefix)
        {
            foreach (Transform child in level)
            {
                if (!child.name.StartsWith(prefix)) continue;
                if (child.TryGetComponent<MeshRenderer>(out var r)) r.enabled = false;
                if (child.TryGetComponent<DeadRoute.CameraRig.CutawayTarget>(out var cut)) Object.DestroyImmediate(cut);
            }
        }

        private static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name).transform;
            go.SetParent(parent, false);
            return go;
        }

        private static void DressFase1Detail(Transform level)
        {
            _artRng = new System.Random(20261203);
            var art = Group(level, "Art");

            DressFase1Ground(level, art);
            DressFase1Walls(level, Group(art, "Walls"));
            DressFase1Streets(Group(art, "Streets"));
            DressFase1Yards(Group(art, "Yards"));
            DressFase1River(level, Group(art, "River"));
            DressFase1Parking(Group(art, "Parking"));
            DressFase1Station(level, Group(art, "Station"));
            DressFase1Downtown(Group(art, "Downtown"));
            DressFase1Checkpoint(level, Group(art, "Checkpoint"));
            DressFase1Outskirts(Group(art, "Outskirts"));
            DressSafeRoom(level.Find("SafeRoom_Start"), art, true);
            DressSafeRoom(level.Find("SafeRoom_End"), art, false);
        }

        /// <summary>Safe room vira abrigo fortificado: chapas de aço nas paredes, piso de concreto, suprimentos.</summary>
        private static void DressSafeRoom(Transform room, Transform art, bool start)
        {
            if (room == null) return;
            var plates = Arts("Props", "SM_Prop_Barricade_DiamondPlate_01", "SM_Prop_Barricade_Metal_01");
            foreach (Transform wall in room)
            {
                if (!wall.name.StartsWith("Wall_")) continue;
                wall.GetComponent<MeshRenderer>().enabled = false;
                if (wall.TryGetComponent<DeadRoute.CameraRig.CutawayTarget>(out var cut)) Object.DestroyImmediate(cut);
                var p = wall.position;
                var sc = wall.localScale;
                var alongX = sc.x >= sc.z;
                var half = (alongX ? sc.x : sc.z) * 0.5f;
                var a = alongX ? new Vector3(p.x - half, 0f, p.z) : new Vector3(p.x, 0f, p.z - half);
                var b = alongX ? new Vector3(p.x + half, 0f, p.z) : new Vector3(p.x, 0f, p.z + half);
                Line(art, plates, a, b);
            }
            var floor = room.Find("Floor");
            if (floor != null)
            {
                // Piso de concreto com uma faixa da cor da safe room (azul inicio, verde fim) para reconhecer de longe.
                var c = floor.position;
                for (var x = -2f; x <= 2f; x += 4f)
                for (var z = -2f; z <= 2f; z += 4f)
                {
                    Place(art, Art("Environment", "SM_Env_Sidewalk_Panel_01"), new Vector3(c.x + x, 0.02f, c.z + z), 0f, new Vector3(0.8f, 1f, 0.8f));
                }
                // Sem placa colorida: um brilho suave da cor da safe room no centro.
                var tint = floor.GetComponent<Renderer>().sharedMaterial.color;
                floor.GetComponent<Renderer>().enabled = false;
                GlowMark(art, room.name + "_Glow", c, 5f, new Color(tint.r, tint.g, tint.b, 0.6f));
            }
            var supplies = Arts("Props", "SM_Prop_SupplyPile_01", "SM_Prop_SupplyPile_03", "SM_Prop_Sleeping_Bag_01", "SM_Prop_Radio_01",
                "SM_Prop_Crate_Open_01", "SM_Prop_Table_01");
            var cz = room.position.z + (start ? -2.8f : 2.8f);
            Place(art, Pick(supplies), new Vector3(room.position.x - 2.6f, 0f, cz), start ? 0f : 180f);
            Place(art, Pick(supplies), new Vector3(room.position.x + 2.6f, 0f, cz), start ? 0f : 180f);
        }

        // ---------- Chao ----------

        private static void DressFase1Ground(Transform level, Transform art)
        {
            // Terra batida esverdeada (como a demo) no lugar do cinza; plano visual largo fora da area jogavel.
            var ground = Mat("Fase1_Ground", new Color(0.42f, 0.42f, 0.32f));
            foreach (var name in new[] { "Ground", "Ground_North", "River_BridgeDeck" })
            {
                var block = level.Find(name);
                if (block != null) block.GetComponent<Renderer>().sharedMaterial = ground;
            }
            var south = Block("Ground_Visual_S", art, new Vector3(0f, -0.4f, (RiverZ0 - 160f) * 0.5f), new Vector3(400f, 0.5f, RiverZ0 + 160f), ground, false);
            var north = Block("Ground_Visual_N", art, new Vector3(0f, -0.4f, (RiverZ1 + 460f) * 0.5f), new Vector3(400f, 0.5f, 460f - RiverZ1), ground, false);
            south.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            north.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Manchas de terra, folhas e grama por todo lado (quebra a cor lisa).
            var patches = Arts("Environment", "SM_Env_Dirt_Flat_01", "SM_Env_Dirt_Flat_02", "SM_Env_GroundLeaves_01", "SM_Env_GroundLeaves_02",
                "SM_Env_GroundLeaves_03", "SM_Env_GrassBlob_01", "SM_Env_GrassBlob_03", "SM_Env_GrassBlob_05", "SM_Env_GrassBlob_07",
                "SM_Env_GrassBlob_11", "SM_Env_GrassBlob_13");
            var tufts = Arts("Environment", "SM_Env_Grass_01", "SM_Env_Grass_02", "SM_Env_Grass_Tuft_01", "SM_Env_Grass_Tuft_02", "SM_Env_Grass_Tuft_03",
                "SM_Env_Flowers_01", "SM_Env_Flowers_02");
            var g = Group(art, "GroundPatches");
            for (var i = 0; i < 140; i++)
            {
                var z = Rand(-8f, 300f);
                if (z > RiverZ0 - 1f && z < RiverZ1 + 1f) continue;
                var x = Rand(-40f, 40f);
                if (IsPaved(x, z)) continue; // manchas só na terra e na grama
                Place(g, Pick(patches), new Vector3(x, 0.04f + (i % 4) * 0.01f, z), Rand(0f, 360f), Vector3.one * Rand(0.6f, 1.1f));
            }
            for (var i = 0; i < 70; i++)
            {
                var z = Rand(-8f, 300f);
                if (z > RiverZ0 - 1f && z < RiverZ1 + 1f) continue;
                var side = _artRng.Next(2) == 0 ? -1f : 1f;
                var x = side * Rand(8f, 40f);
                Place(g, Pick(tufts), new Vector3(x, 0f, z), Rand(0f, 360f));
            }
        }

        private static readonly Color LampColor = new(1f, 0.78f, 0.48f);
        private static readonly Color FloodColor = new(0.85f, 0.92f, 1f);

        /// <summary>Acende um poste/holofote: luz pontual na cabeca (sem sombra) + mancha de luz no chao.</summary>
        private static void Lit(GameObject prop, Color? color = null, float range = 10f, float intensity = 3f)
        {
            if (prop == null) return;
            var bounds = new Bounds(prop.transform.position, Vector3.zero);
            var first = true;
            foreach (var r in prop.GetComponentsInChildren<Renderer>())
            {
                if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
            }
            var head = new Vector3(bounds.center.x, bounds.max.y - 0.3f, bounds.center.z);
            LightAt(prop.transform, head, color ?? LampColor, range, intensity, range * 0.85f);
        }

        private static void LightAt(Transform parent, Vector3 position, Color color, float range, float intensity, float poolSize)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, true);
            go.transform.position = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            // Mancha de luz no chao (barata; tambem marca o caminho iluminado no celular).
            GlowMark(parent, "LightPool", new Vector3(position.x, -0.04f, position.z), poolSize, new Color(color.r, color.g * 0.9f, color.b * 0.7f, 0.3f), soft: true);
        }

        /// <summary>Areas com asfalto ou piso (ruas, estacionamento, posto, arena): sem manchas de terra.</summary>
        private static bool IsPaved(float x, float z)
        {
            if (Mathf.Abs(x) < 10.8f && (z < 92f || (z > 202f && z < 250f))) return true; // rua + calcadas
            if (z > RiverZ1 && z < 160f && Mathf.Abs(x) < 18.5f) return true;
            if (z >= 160f && z < 202f && Mathf.Abs(x) < 24.5f) return true;
            if (z >= 250f && z < 300f && Mathf.Abs(x) < 16.5f) return true;
            return false;
        }

        // ---------- Muros cinza viram cercas, alambrados, barricadas ----------

        private static void DressFase1Walls(Transform level, Transform art)
        {
            var wood = Arts("Props", "SM_Prop_Fence_Wood_Straight_01", "SM_Prop_Fence_Wood_Straight_02", "SM_Prop_Fence_Wood_Straight_03");
            var wire = Arts("Props", "SM_Prop_Wall_Wire_Preset_01", "SM_Prop_Wall_Wire_Preset_02");
            var metal = Arts("Props", "SM_Prop_Fence_01", "SM_Prop_Fence_02");
            var junk = Arts("Props", "SM_Prop_Wall_Junk_01", "SM_Prop_Wall_Junk_02", "SM_Prop_Wall_Junk_04", "SM_Prop_Wall_Junk_05");
            var quarantine = Arts("Props", "SM_Prop_Wall_Quarantine_Top_01", "SM_Prop_Wall_Quarantine_Top_02");
            var concrete = Arts("Props", "SM_Prop_Barrier_Concrete_01", "SM_Prop_Barrier_Concrete_02", "SM_Prop_Barrier_Concrete_Broken_01");
            var longBarrier = Arts("Props", "SM_Prop_Barrier_Long_01");
            var railing = Arts("Props", "SM_Prop_Railing_01");

            void Dress(string name, GameObject[] pieces, float yawOffset = 0f)
            {
                var block = level.Find(name);
                if (block == null) return;
                if (block.TryGetComponent<MeshRenderer>(out var r)) r.enabled = false;
                if (block.TryGetComponent<DeadRoute.CameraRig.CutawayTarget>(out var cut)) Object.DestroyImmediate(cut);
                var p = block.position;
                var s = block.localScale;
                var alongX = s.x >= s.z;
                var half = (alongX ? s.x : s.z) * 0.5f - 0.25f;
                var a = alongX ? new Vector3(p.x - half, 0f, p.z) : new Vector3(p.x, 0f, p.z - half);
                var b = alongX ? new Vector3(p.x + half, 0f, p.z) : new Vector3(p.x, 0f, p.z + half);
                Line(art, pieces, a, b, yawOffset);
            }

            // Bairro: cercas de madeira nos fundos dos quintais.
            foreach (var n in new[] { "Back_W", "Back_E", "A_Outer_W", "A_Outer_E" }) Dress(n, wood);
            // Barreira improvisada de sucata no fim do bairro; o muro co-op vira barricada de conteineres.
            Dress("A_End_W", junk);
            Dress("A_End_E", junk);
            Dress("BoostWall_Wall", Arts("Props", "SM_Prop_Shipping_Container_01", "SM_Prop_Shipping_Container_02"));
            // Estacionamento e posto: alambrado.
            foreach (var n in new[] { "B_Outer_W", "B_Outer_E", "B_Outer_W2", "B_Outer_E2", "B_To_Station_W", "B_To_Station_E", "S_Outer_W", "S_Outer_E" }) Dress(n, wire);
            Dress("S_Exit_W", concrete);
            Dress("S_Exit_E", concrete);
            // Centro: grade metalica alta.
            foreach (var n in new[] { "C_Outer_W", "C_Outer_E" }) Dress(n, metal);
            // Posto de quarentena (arena do Carrasco).
            foreach (var n in new[] { "C_End_W", "C_End_E", "Arena_W", "Arena_E", "Arena_Exit_W", "Arena_Exit_E" }) Dress(n, quarantine);
            Dress("Corridor_W", longBarrier);
            Dress("Corridor_E", longBarrier);
            // Muretas do rio (o colisor segura o jogador; a arte é o guarda-corpo).
            foreach (var n in new[] { "River_Rail_S_W", "River_Rail_S_E", "River_Rail_N_W", "River_Rail_N_E" }) Dress(n, railing);
            HideGreybox(level, "River_Rail_Bridge"); // a ponte Synty já tem mureta
        }

        // ---------- Ruas ----------

        private static void DressFase1Streets(Transform art)
        {
            var road = Art("Environment", "SM_Env_Road_01");
            var sidewalk = Arts("Environment", "SM_Env_Sidewalk_Straight_01", "SM_Env_Sidewalk_Straight_02", "SM_Env_Sidewalk_Straight_03");
            var lamp = Art("Props", "SM_Prop_LightPole_01");
            var hydrant = Art("Props", "SM_Prop_Hydrant_01");
            var mailbox = Art("Props", "SM_Prop_Mailbox_01");
            var clutter = Arts("Props", "SM_Prop_TrashBag_01", "SM_Prop_TrashBag_02", "SM_Prop_TrashBag_03", "SM_Prop_TrashBag_05", "SM_Prop_Papers_01",
                "SM_Prop_Papers_02", "SM_Prop_Cone_01", "SM_Prop_Car_Wrecked_Wheel_01", "SM_Prop_Car_Wrecked_Wheel_03", "SM_Prop_Luggage_01",
                "SM_Prop_Luggage_Open_01", "SM_Prop_ShoppingCart_Broken_01", "SM_Prop_CardboardBox_01", "SM_Prop_CardboardBox_03", "SM_Prop_Tire_01",
                "SM_Prop_Bike_Broken_01", "SM_Prop_Brick_01", "SM_Prop_Glass_Shard_01");
            var gore = Arts("Props", "SM_Prop_BloodPool_01", "SM_Prop_BloodPool_02", "SM_Prop_BloodPool_03", "SM_Prop_BloodSplat_01");
            var bodies = Arts("DeadBodies", "SM_Prop_DeadBody_Laying_Female_01", "SM_Prop_DeadBody_Laying_Male_01", "SM_Prop_BodyBag_01");

            // Calcadas dos dois lados da rua do bairro e do centro; asfalto sobre a ponte.
            foreach (var (z0, z1) in new[] { (-4f, 92f), (202f, 250f) })
            {
                for (var z = z0 + 2.5f; z < z1; z += 5f)
                {
                    Place(art, Pick(sidewalk), new Vector3(7.5f, 0.03f, z), 270f);
                    if (z0 < 100f) Place(art, Pick(sidewalk), new Vector3(-7.5f, 0.03f, z), 90f);
                }
            }
            for (var z = RiverZ0 + 2.5f; z < RiverZ1; z += 5f)
            {
                Place(art, road, new Vector3(-2.5f, 0.05f, z), 0f);
                Place(art, road, new Vector3(2.5f, 0.05f, z), 0f);
            }

            // Postes alternados, hidrantes e caixas de correio na frente das casas.
            for (var z = 6f; z < 92f; z += 20f)
            {
                Lit(Place(art, lamp, new Vector3(5.7f, 0f, z), 180f));
                Lit(Place(art, lamp, new Vector3(-5.7f, 0f, z + 10f), 0f));
            }
            for (var z = 210f; z < 250f; z += 18f) Lit(Place(art, lamp, new Vector3(3.6f, 0f, z), 180f));
            foreach (var z in new[] { 9f, 47f, 83f }) Place(art, hydrant, new Vector3(5.8f, 0f, z), 0f);
            foreach (var z in new[] { 31f, 69f }) Place(art, hydrant, new Vector3(-5.8f, 0f, z), 0f);
            foreach (var z in new[] { 14f, 28f, 42f, 56f, 70f, 84f })
            {
                Place(art, mailbox, new Vector3(5.6f, 0f, z + 3.2f), 270f);
                Place(art, mailbox, new Vector3(-5.6f, 0f, z - 3.2f), 90f);
            }

            // Lixo, sangue e corpos pela rua (sem bloquear o meio).
            for (var i = 0; i < 70; i++)
            {
                var z = Rand(4f, 248f);
                if ((z > 90f && z < 205f)) continue;
                var x = Rand(-6.5f, 6.5f);
                Place(art, Pick(clutter), new Vector3(x, 0f, z), Rand(0f, 360f));
            }
            for (var i = 0; i < 18; i++)
            {
                var z = Rand(4f, 290f);
                if (z > RiverZ0 - 1f && z < RiverZ1 + 1f) continue;
                Place(art, Pick(gore), new Vector3(Rand(-10f, 10f), 0.09f, z), Rand(0f, 360f));
            }
            foreach (var (x, z) in new[] { (-3.8f, 36f), (4.2f, 61f), (-6.2f, 88f), (2.6f, 212f), (-9f, 132f), (6f, 186f), (-6f, 268f), (9f, 281f) })
            {
                Place(art, Pick(bodies), new Vector3(x, 0f, z), Rand(0f, 360f));
            }
        }

        // ---------- Quintais do bairro ----------

        private static void DressFase1Yards(Transform art)
        {
            var yardProps = Arts("Props", "SM_Prop_Barbeque_01", "SM_Prop_Outdoor_Table_01", "SM_Prop_Flamingo_01", "SM_Prop_Flamingo_02",
                "SM_Prop_WashingLine_01", "SM_Prop_WashingLine_02", "SM_Prop_Dog_House_01", "SM_Prop_Deckchair_01", "SM_Prop_Chair_Plastic_01",
                "SM_Prop_TrashCan_01", "SM_Prop_Wheelbarrow_01", "SM_Prop_Hoop_Child_01", "SM_Prop_Tire_Pile_01", "SM_Prop_Grill_01",
                "SM_Prop_FlowerPot_01", "SM_Prop_FlowerPot_03", "SM_Prop_Toy_Bear_01", "SM_Prop_Umbrella_01");
            var bushes = Arts("Environment", "SM_Env_Bushes_01", "SM_Env_Bushes_02", "SM_Env_Bushes_03", "SM_Env_Overgrowth_01", "SM_Env_Overgrowth_03");
            var picket = Arts("Props", "SM_Prop_Fence_White_Straight_01", "SM_Prop_Fence_White_Straight_02");
            foreach (var z in new[] { 14f, 28f, 42f, 56f, 70f, 84f })
            {
                foreach (var side in new[] { -1f, 1f })
                {
                    // Quintal de tras (x 16..22): 2 objetos e um arbusto encostado na cerca.
                    for (var i = 0; i < 2; i++)
                    {
                        Place(art, Pick(yardProps), new Vector3(side * Rand(17f, 20.5f), 0f, z + Rand(-4f, 4f)), Rand(0f, 360f));
                    }
                    Place(art, Pick(bushes), new Vector3(side * 21f, 0f, z + Rand(-5f, 5f)), Rand(0f, 360f));
                    // Cerquinha branca baixa na frente, com o portao aberto no meio.
                    Line(art, picket, new Vector3(side * 5.9f, 0f, z - 4.4f), new Vector3(side * 5.9f, 0f, z - 1.2f));
                    Line(art, picket, new Vector3(side * 5.9f, 0f, z + 1.2f), new Vector3(side * 5.9f, 0f, z + 4.4f));
                }
            }
        }

        // ---------- Rio canalizado e ponte ----------

        private static void DressFase1River(Transform level, Transform art)
        {
            HideGreybox(level, "River_Water");
            HideGreybox(level, "River_Bank");
            var slope = Art("Environment", "SM_Env_StormCanal_Straight_01");
            var dipped = Art("Environment", "SM_Env_StormCanal_Straight_Dipped_01");
            var floor = Art("Environment", "SM_Env_StormCanal_Floor_01");
            var bridge = Art("Environment", "SM_Env_StormCanal_Bridge_01");
            var water = Art("Environment", "SM_Gen_Env_Water_Plane_01");
            var mid = (RiverZ0 + RiverZ1) * 0.5f;

            // Mesmo corte da demo: talude sul (giro 0), fundo (giro 90), talude norte (giro 180), modulos de 5 m.
            for (var x = -77.5f; x <= 77.5f; x += 5f)
            {
                var underBridge = Mathf.Abs(x) < BridgeHalfWidth;
                Place(art, underBridge && dipped != null ? dipped : slope, new Vector3(x, 0f, RiverZ0 + 2.55f), 0f);
                Place(art, floor, new Vector3(x, 0f, mid), 90f);
                Place(art, underBridge && dipped != null ? dipped : slope, new Vector3(x, 0f, RiverZ1 - 2.55f), 180f);
            }
            // Agua escura parada (o rio que dá nome à travessia).
            if (water != null)
            {
                var w = Place(art, water, new Vector3(0f, -1.55f, mid), 0f, new Vector3(160f / 50f, 1f, (RiverZ1 - RiverZ0 - 1f) / 50f));
                var waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Synty/PolygonApocalypse/Materials/Misc/PolygonApocalypse_Water_01.mat")
                               ?? FindMaterial("PolygonApocalypse_Water_01");
                if (w != null && waterMat != null) foreach (var r in w.GetComponentsInChildren<Renderer>()) r.sharedMaterial = waterMat;
            }
            // Ponte da rua: metades com mureta dos dois lados, 3 modulos ao longo do canal.
            for (var z = RiverZ0 + 2.5f; z < RiverZ1; z += 5f)
            {
                Place(art, bridge, new Vector3(-2.7f, 0f, z), 270f);
                Place(art, bridge, new Vector3(2.7f, 0f, z), 90f);
            }
            // Sujeira na agua.
            var floating = Arts("Props", "SM_Prop_Barrel_Old_01", "SM_Prop_Tire_01", "SM_Prop_Pallet_01", "SM_Prop_TrashBag_02");
            for (var i = 0; i < 12; i++)
            {
                var x = Rand(-40f, 40f);
                if (Mathf.Abs(x) < 7f) continue;
                Place(art, Pick(floating), new Vector3(x, -1.75f, mid + Rand(-3f, 3f)), Rand(0f, 360f));
            }
            Place(art, Art("Props", "SM_Prop_Car_Wrecked_Rusted_01"), new Vector3(-24f, -2.2f, mid + 1f), 75f);
            // Placas de aviso na entrada da ponte.
            Place(art, Art("Props", "SM_Prop_Sign_Danger_01"), new Vector3(-6.2f, 0f, RiverZ0 - 1.2f), 180f);
            Place(art, Art("Props", "SM_Prop_Road_Barrier_01"), new Vector3(3.2f, 0f, RiverZ1 + 2f), 15f);
        }

        private static Material FindMaterial(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Material", new[] { "Assets/Synty" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<Material>(path);
            }
            return null;
        }

        // ---------- Estacionamento (Trecho B) ----------

        private static void DressFase1Parking(Transform art)
        {
            var lot = Arts("Environment", "SM_Env_Road_Parking_01", "SM_Env_Road_Parking_02");
            var lane = Art("Environment", "SM_Env_Road_01");
            for (var z = RiverZ1 + 2.5f; z < 160f; z += 5f)
            {
                for (var x = -15f; x <= 15f; x += 5f)
                {
                    var center = Mathf.Abs(x) < 3f;
                    Place(art, center ? lane : Pick(lot), new Vector3(x, 0.05f, z), center ? 0f : (x < 0f ? 90f : 270f));
                }
            }
            var lamp = Art("Props", "SM_Prop_LightPole_01");
            foreach (var z in new[] { 125f, 150f })
            {
                Lit(Place(art, lamp, new Vector3(-2.8f, 0f, z), 0f));
                Lit(Place(art, lamp, new Vector3(2.8f, 0f, z + 6f), 180f));
            }
            var props = Arts("Props", "SM_Prop_ShoppingCart_01", "SM_Prop_ShoppingCart_Broken_01", "SM_Prop_Cone_01", "SM_Prop_Barrier_Plastic_01",
                "SM_Prop_TrashBag_01", "SM_Prop_TrashBag_04", "SM_Prop_CardboardBox_02", "SM_Prop_Pallet_02", "SM_Prop_Tire_01");
            for (var i = 0; i < 26; i++)
            {
                Place(art, Pick(props), new Vector3(Rand(-16f, 16f), 0f, Rand(RiverZ1 + 3f, 158f)), Rand(0f, 360f));
            }
            // Quiosques: maquina de bebida, carrinho de cachorro-quente, placas.
            Place(art, Art("Props", "SM_Prop_VendingMachine_01"), new Vector3(-8.6f, 0f, 125f), 90f);
            Place(art, Art("Props", "SM_Prop_HotdogStand_01"), new Vector3(8f, 0f, 135f), 200f);
            Place(art, Art("Props", "SM_Prop_Dumpster_01"), new Vector3(-16f, 0f, 129.5f), 90f);
            Place(art, Art("Props", "SM_Prop_Dumpster_02"), new Vector3(16f, 0f, 143f), 270f);
        }

        // ---------- Posto de gasolina ----------

        private static void DressFase1Station(Transform level, Transform art)
        {
            var lot = Arts("Environment", "SM_Env_Road_Bare_01");
            for (var z = 162.5f; z < 202f; z += 5f)
            {
                for (var x = -22.5f; x <= 22.5f; x += 5f)
                {
                    if (x > 7f && z > 182f && z < 194f) continue; // loja
                    Place(art, Pick(lot), new Vector3(x, 0.05f, z), 0f);
                }
            }
            // Cobertura das bombas: some quando o jogador passa por baixo (camera de cima ve o personagem).
            var canopy = Place(art, Art("Props", "SM_Prop_Gaspump_Cover_01"), new Vector3(-3f, 0f, 182f), 0f);
            if (canopy != null)
            {
                foreach (var t in canopy.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                canopy.AddComponent<DeadRoute.Presentation.RoofFade>();
            }
            Place(art, Art("Props", "SM_Prop_LargeSign_Burger_01"), new Vector3(-20f, 0f, 165f), 45f);
            Place(art, Art("Props", "SM_Prop_Billboard_Sign_01"), new Vector3(22.5f, 0f, 168f), 270f);
            var props = Arts("Props", "SM_Prop_Propane_01", "SM_Prop_BarrelStack_01", "SM_Prop_Barrel_01", "SM_Prop_Barrel_Old_01", "SM_Prop_Tire_Pile_01",
                "SM_Prop_GasCan_01", "SM_Prop_Pallet_01", "SM_Prop_Crate_01", "SM_Prop_TrashBag_03", "SM_Prop_Cone_01");
            foreach (var (x, z) in new[] { (19f, 180f), (20.5f, 196f), (7.5f, 198f), (-21f, 190f), (-21f, 196f), (-12f, 199f), (10f, 176f) })
            {
                Place(art, Pick(props), new Vector3(x, 0f, z), Rand(0f, 360f));
            }
            Place(art, Art("Props", "SM_Prop_Dumpster_01"), new Vector3(21.5f, 0f, 189f), 90f);
            Place(art, Art("Props", "SM_Prop_Sign_Diner_01"), new Vector3(7.6f, 0f, 194.5f), 270f);
            Lit(Place(art, Art("Props", "SM_Prop_Floodlights_01"), new Vector3(-22f, 0f, 162f), 45f), FloodColor, 14f, 4f);
            // Luz da loja do posto (letreiro aceso) e no meio das bombas.
            LightAt(art, new Vector3(-3f, 4.6f, 182f), LampColor, 11f, 3f, 9f);
            LightAt(art, new Vector3(9f, 3.5f, 186f), new Color(1f, 0.45f, 0.35f), 8f, 2f, 6f);

        }

        /// <summary>Portoes que abrem (criados depois da vestimenta): posto (fim do alarme) e arena (chefe caiu).</summary>
        private static void DressFase1Gates()
        {
            if (!HasSynty()) return;
            _artRng ??= new System.Random(7);
            var station = GameObject.Find("Station_ExitGate");
            if (station != null) DressGate(station.transform, Arts("Props", "SM_Prop_Barricade_Corrugated_01", "SM_Prop_Barricade_Metal_01"));
            var arena = GameObject.Find("Arena_ExitGate");
            if (arena != null) DressGate(arena.transform, Arts("Props", "SM_Prop_Wall_Quarantine_Gate_01"));
        }

        /// <summary>Arte de um portao que abre: filha da porta (move junto), malha cinza escondida.</summary>
        private static void DressGate(Transform gateRoot, GameObject[] pieces)
        {
            var door = gateRoot.Find("Door");
            if (door == null || pieces.Length == 0) return;
            door.GetComponent<MeshRenderer>().enabled = false;
            var holder = new GameObject("Visual").transform;
            holder.SetParent(door, true);
            holder.position = door.position;
            var temp = Group(gateRoot, "GateArtTemp");
            var s = door.lossyScale;
            var p = door.position;
            Line(temp, pieces, new Vector3(p.x - s.x * 0.5f, 0f, p.z), new Vector3(p.x + s.x * 0.5f, 0f, p.z));
            while (temp.childCount > 0)
            {
                var child = temp.GetChild(0);
                foreach (var t in child.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                child.SetParent(holder, true);
            }
            Object.DestroyImmediate(temp.gameObject);
        }

        // ---------- Centro (Trecho C) ----------

        private static void DressFase1Downtown(Transform art)
        {
            Place(art, Art("Props", "SM_Prop_TrafficLight_01"), new Vector3(-4.6f, 0f, 205f), 90f);
            Place(art, Art("Props", "SM_Prop_TrafficLight_02"), new Vector3(3.6f, 0f, 247f), 270f);
            var alley = Arts("Props", "SM_Prop_Dumpster_01", "SM_Prop_Dumpster_02", "SM_Prop_TrashPile_02", "SM_Prop_TrashBag_01", "SM_Prop_TrashBag_06",
                "SM_Prop_Pallet_01", "SM_Prop_CardboardBox_04", "SM_Prop_Barrel_Old_01", "SM_Prop_Aircon_01", "SM_Prop_Skip_Large_01");
            foreach (var z in new[] { 206f, 214f, 232f, 241f, 248f })
            {
                Place(art, Pick(alley), new Vector3(Rand(-17f, -13.5f), 0f, z), _artRng.Next(2) * 180f + 90f);
            }
            var barricades = Arts("Props", "SM_Prop_Barricade_01", "SM_Prop_Barricade_03", "SM_Prop_Barricade_05", "SM_Prop_Barricade_Pallet_01",
                "SM_Prop_Barrier_Plastic_01", "SM_Prop_Road_Barrier_01");
            foreach (var (x, z) in new[] { (-2.5f, 222f), (3f, 229f), (-3f, 244f) }) Place(art, Pick(barricades), new Vector3(x, 0f, z), Rand(-25f, 25f));
            Place(art, Art("Props", "SM_Prop_Billboard_Sign_03"), new Vector3(7.4f, 0f, 238f), 270f);
            Place(art, Art("Props", "SM_Prop_Sign_MissingPapers_01"), new Vector3(-3.9f, 0f, 218f), 90f);
            Place(art, Art("Props", "SM_Prop_Sign_NotSafe_01"), new Vector3(-3.9f, 0f, 233f), 90f);
        }

        // ---------- Posto de quarentena (arena do Carrasco) e fim ----------

        private static void DressFase1Checkpoint(Transform level, Transform art)
        {
            var floor = Arts("Environment", "SM_Env_Road_Bare_01");
            for (var z = 252.5f; z < 290f; z += 5f)
            {
                for (var x = -12.5f; x <= 12.5f; x += 5f) Place(art, Pick(floor), new Vector3(x, 0.05f, z), 0f);
            }
            // Pilares de cobertura viram pilhas de caixas militares; mureta baixa vira sacos de areia.
            var covers = Arts("Props", "SM_Prop_Crate_Large_01", "SM_Prop_BarrelStack_01", "SM_Prop_Generator_01", "SM_Prop_Crate_Large_02");
            var seed = 3;
            foreach (Transform child in level)
            {
                if (child.name.StartsWith("Arena_Pillar_")) DressBlock(child.gameObject, covers, 0f, ref seed, 1, 1.2f);
            }
            var low = level.Find("Arena_LowWall");
            if (low != null)
            {
                low.GetComponent<MeshRenderer>().enabled = false;
                Line(art, Arts("Props", "SM_Prop_Sandbag_Wall_01", "SM_Prop_Sandbag_Wall_02"), low.position + Vector3.left * 3f - Vector3.up * low.position.y,
                    low.position + Vector3.right * 3f - Vector3.up * low.position.y);
            }
            // Dentro: macas, sacos de corpos, placas; fora (atras do muro): barracas, caminhao do exercito, holofotes.
            var inside = Arts("Props", "SM_Prop_Bed_Gurney_01", "SM_Prop_Bed_Gurney_BodySheet_01", "SM_Prop_Medical_IVStand_01", "SM_Prop_Sign_Quarantine_01",
                "SM_Prop_Medical_Container_Broken_01", "SM_Prop_Papers_03", "SM_Prop_Chair_Folding_01");
            foreach (var (x, z) in new[] { (-13f, 256f), (12.5f, 257f), (-12.5f, 285f), (13f, 286f), (-4f, 258f), (5f, 284f), (13.5f, 270f) })
            {
                Place(art, Pick(inside), new Vector3(x, 0f, z), Rand(0f, 360f));
            }
            Place(art, Art("DeadBodies", "SM_Prop_BodyBag_Pile_01"), new Vector3(-13.2f, 0f, 270f), 90f);
            Place(art, Art("Props", "SM_Prop_Decontamination_Shower_01"), new Vector3(-6f, 0f, 288f), 0f);
            Lit(Place(art, Art("Props", "SM_Prop_Floodlights_01"), new Vector3(14.5f, 0f, 251.5f), 225f), FloodColor, 16f, 4f);
            Lit(Place(art, Art("Props", "SM_Prop_Floodlights_01"), new Vector3(-14.5f, 0f, 288.5f), 45f), FloodColor, 16f, 4f);
            LightAt(art, new Vector3(0f, 5f, 270f), FloodColor, 13f, 2.5f, 12f); // centro da arena: luta legivel
            var tents = Arts("Buildings", "SM_Bld_Military_Tent_01", "SM_Bld_Military_Tent_02", "SM_Bld_Quarantine_Tent_01");
            foreach (var (x, z, yaw) in new[] { (-24f, 258f, 90f), (-24f, 276f, 90f), (24f, 262f, 270f), (24f, 282f, 270f) })
            {
                Place(art, Pick(tents), new Vector3(x, 0f, z), yaw);
            }
            Place(art, Art("Vehicles", "SM_Veh_Army_Truck_01"), new Vector3(-21f, 0f, 296f), 160f);
            Place(art, Art("Props", "SM_Prop_SearchLight_01"), new Vector3(19f, 0f, 292f), 200f);
            Place(art, Art("Props", "SM_Prop_TankTrap_01"), new Vector3(-18.5f, 0f, 252f), 20f);
            Place(art, Art("Props", "SM_Prop_TankTrap_01"), new Vector3(18.5f, 0f, 254f), -15f);

            // Placas das safe rooms.
            Place(art, Art("Props", "SM_Prop_Sign_SafeHouse_01"), new Vector3(4.9f, 0f, 3.5f), 270f);
            Place(art, Art("Props", "SM_Prop_Sign_SafeHouse_01"), new Vector3(4.9f, 0f, 294.5f), 270f);
            Place(art, Art("Props", "SM_Prop_Sign_Safe_01"), new Vector3(-4.9f, 0f, 290.5f), 90f);
        }

        // ---------- Fora da area jogavel ----------

        private static void DressFase1Outskirts(Transform art)
        {
            var trees = Arts("Environment", "SM_Env_Tree_01", "SM_Env_Tree_02", "SM_Env_Tree_03", "SM_Env_Tree_04", "SM_Env_Tree_Large_01",
                "SM_Env_Tree_Dead_01", "SM_Env_Tree_Dead_02", "SM_Env_Tree_Pine_Tall_01");
            var bushes = Arts("Environment", "SM_Env_Bushes_01", "SM_Env_Bushes_02", "SM_Env_Bushes_03", "SM_Env_Bushes_04", "SM_Env_Overgrowth_02",
                "SM_Env_Overgrowth_04", "SM_Env_Overgrowth_Edge_01");
            var poles = Art("Props", "SM_Prop_Powerpole_Preset_01");
            // Linha de forca nos fundos do bairro e ao longo do estacionamento (fora dos muros).
            if (poles != null)
            {
                for (var z = 0f; z < 300f; z += 31f)
                {
                    if (z > RiverZ0 - 16f && z < RiverZ1 + 2f) continue;
                    Place(art, poles, new Vector3(-26.5f, 0f, z + 15.4f), 0f);
                }
            }
            for (var i = 0; i < 70; i++)
            {
                var z = Rand(-10f, 300f);
                if (z > RiverZ0 - 3f && z < RiverZ1 + 3f) continue;
                var side = _artRng.Next(2) == 0 ? -1f : 1f;
                var x = side * Rand(26f, 48f);
                Place(art, Pick(trees), new Vector3(x, 0f, z), Rand(0f, 360f), Vector3.one * Rand(0.85f, 1.2f));
            }
            for (var i = 0; i < 80; i++)
            {
                var z = Rand(-6f, 296f);
                if (z > RiverZ0 - 2f && z < RiverZ1 + 2f) continue;
                var side = _artRng.Next(2) == 0 ? -1f : 1f;
                var wall = z < 92f ? 22f : z < 160f ? 18f : z < 202f ? 24f : 18f;
                Place(art, Pick(bushes), new Vector3(side * (wall + Rand(0.8f, 3f)), 0f, z), Rand(0f, 360f));
            }
            // Marcos visiveis de longe: caixa d'agua e torre de radio perto do posto.
            Place(art, Art("Buildings", "SM_Bld_WaterTower_01"), new Vector3(36f, 0f, 176f), 30f);
            Place(art, Art("Buildings", "SM_Bld_Pylon_01"), new Vector3(-44f, 0f, 120f), 0f);
            Place(art, Art("Buildings", "SM_Bld_Pylon_01"), new Vector3(-44f, 0f, 200f), 0f);
        }
    }
}
