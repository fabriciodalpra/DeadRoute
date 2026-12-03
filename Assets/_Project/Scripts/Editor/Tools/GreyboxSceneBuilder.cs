using System.Linq;
using DeadRoute.AI;
using DeadRoute.CameraRig;
using DeadRoute.Combat;
using DeadRoute.Core;
using DeadRoute.Data;
using DeadRoute.Interaction;
using DeadRoute.Level;
using DeadRoute.Net;
using DeadRoute.Player;
using DeadRoute.Presentation;
using DeadRoute.UI;
using Unity.AI.Navigation;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Passo 3: gera a cena de teste do M0 em greybox (escala real: jogador 1,8 m, rua de 8 m),
    /// com safe room inicial, rua com predios e carros, safe room final, rede, camera e joysticks de toque.
    /// Pode rodar de novo a qualquer momento: sobrescreve a cena e o prefab do jogador.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string Root = "Assets/_Project";
        private const string ScenePath = Root + "/Scenes/Greybox_Test.unity";
        private const string PlayerPrefabPath = Root + "/Prefabs/Player.prefab";
        private const string ZombiePrefabPath = Root + "/Prefabs/Zombie_Walker.prefab";
        private const string NetworkPrefabsPath = Root + "/Settings/DR_NetworkPrefabs.asset";
        private const string NavMeshPath = Root + "/Scenes/Greybox_Test_NavMesh.asset";
        private const string FireAreaPrefabPath = Root + "/Prefabs/Area_Fire.prefab";
        private const string NoiseAreaPrefabPath = Root + "/Prefabs/Area_Noise.prefab";
        private const string WalkerDataPath = "Assets/_Project/Data/Enemies/Enemy_Walker.asset";
        private const string AcidAreaPrefabPath = Root + "/Prefabs/Area_Acid.prefab";
        private const string DropPrefabPath = Root + "/Prefabs/Item_Drop.prefab";
        private static readonly string[] SpecialNames = { "Brute", "Spitter", "Grabber", "Screamer", "Bloater", "Weeper", "Pouncer" };
        private const string BossName = "Executioner";
        private static string EnemyPrefabPath(string name) => $"{Root}/Prefabs/Zombie_{name}.prefab";
        private const string MaterialFolder = Root + "/Greybox/Materials";
        private const string BootScenePath = Root + "/Scenes/Boot.unity";
        private const string LobbyScenePath = Root + "/Scenes/Lobby.unity";

        private const string RegistryPath = "Assets/_Project/Data/DataRegistry.asset";

        private static Material _ground, _wall, _building, _car, _safeStart, _safeEnd, _player, _hazard, _tracer, _dummy, _zombie, _noise, _explosion, _acid, _drop, _tongue, _bile, _rock, _water;
        private static readonly System.Collections.Generic.Dictionary<string, Material> SpecialMats = new();

        [MenuItem("Dead Route/3. Gerar cena de teste (greybox)", priority = 3)]
        internal static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            ProjectSetup.EnsureFolder(Root + "/Scenes");
            ProjectSetup.EnsureFolder(Root + "/Prefabs");
            ProjectSetup.EnsureFolder(MaterialFolder);
            CreateMaterials();

            if (AssetDatabase.LoadAssetAtPath<DataRegistry>(RegistryPath) == null) DataAssetsBuilder.Build();

            // Areas antes do jogador: o prefab do jogador referencia elas.
            BuildAreaPrefab("Area_Fire", FireAreaPrefabPath, _hazard);
            BuildAreaPrefab("Area_Noise", NoiseAreaPrefabPath, _noise);
            var playerPrefab = BuildPlayerPrefab();
            var zombiePrefab = BuildZombiePrefab();
            BuildAreaPrefab("Area_Acid", AcidAreaPrefabPath, _acid);
            BuildDropPrefab();
            BuildEnemyPrefab("Runner", Data("Runner"), Mat("Zombie_Runner", new Color(0.55f, 0.70f, 0.40f)), new Vector3(0.9f, 0.97f, 0.9f), null);
            BuildSpecialPrefabs();
            BuildBossPrefab();
            var networked = new System.Collections.Generic.List<GameObject>
            {
                zombiePrefab,
                AssetDatabase.LoadAssetAtPath<GameObject>(FireAreaPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(NoiseAreaPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(AcidAreaPrefabPath),
                AssetDatabase.LoadAssetAtPath<GameObject>(DropPrefabPath),
            };
            foreach (var special in SpecialNames) networked.Add(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath(special)));
            networked.Add(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath("Runner")));
            networked.Add(AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath(BossName)));
            BuildNetworkPrefabsList(networked.ToArray());

            // Boot (rede, sessao, regras: vivem a partida inteira) e Lobby (espera sem rede).
            BuildBootScene(playerPrefab);
            BuildLobbyScene();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupAtmosphere();
            var level = BuildLevel();
            var spawns = BuildSafeRoomSpawns();
            SetupCamera();
            BakeNavMesh(level);
            SetupZombies();
            SetupLevelFlow();
            BuildTestHazard();
            BuildTrainingDummies();
            BuildItemPickups();
            BuildRescueClosets();
            BuildCoopObstacles();
            SetupTracers();
            SetupThrowFx();
            SetupMobileControls();

            UseOpaqueSynty();
            EditorSceneManager.SaveScene(scene, ScenePath);
            RefreshInSceneNetworkObjects(scene);

            // Fase 1 (Bairro Perdido): primeira fase da campanha. A cena de teste continua como parque de testes.
            BuildFase1Scene();
            SetBuildScenes(BootScenePath, LobbyScenePath, Fase1ScenePath, ScenePath);
            // Play no editor sempre comeca pelo Boot (a rede mora la), mesmo com a fase aberta.
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(BootScenePath);
            Selection.activeObject = spawns;
            Debug.Log("[Dead Route] Cena gerada em " + ScenePath + ". Aperte Play e use 'Host local'.");
        }

        // ---------- Materiais ----------

        private static void CreateMaterials()
        {
            _ground = Mat("Ground", new Color(0.32f, 0.33f, 0.35f));
            _wall = Mat("Wall", new Color(0.55f, 0.55f, 0.58f));
            _building = Mat("Building", new Color(0.62f, 0.60f, 0.56f));
            _car = Mat("Car", new Color(0.80f, 0.45f, 0.15f));
            _safeStart = Mat("SafeRoom_Start", new Color(0.25f, 0.45f, 0.70f));
            _safeEnd = Mat("SafeRoom_End", new Color(0.25f, 0.65f, 0.35f));
            _player = Mat("Player", new Color(0.20f, 0.55f, 0.95f));
            _hazard = Mat("Hazard_Fire", new Color(0.95f, 0.35f, 0.05f));
            _dummy = Mat("TrainingDummy", new Color(0.75f, 0.20f, 0.20f));
            _zombie = Mat("Zombie", new Color(0.40f, 0.58f, 0.30f));
            _noise = Mat("Area_Noise", new Color(0.30f, 0.55f, 0.95f));
            _explosion = Mat("Explosion", new Color(1f, 0.75f, 0.30f), "Universal Render Pipeline/Particles/Unlit");
            _acid = Mat("Area_Acid", new Color(0.55f, 0.85f, 0.15f));
            _drop = Mat("Item_Drop", Color.white);
            _tongue = Mat("Grabber_Tongue", new Color(0.65f, 0.25f, 0.75f), "Universal Render Pipeline/Particles/Unlit");
            SpecialMats["Brute"] = Mat("Zombie_Brute", new Color(0.55f, 0.12f, 0.10f));
            SpecialMats["Spitter"] = Mat("Zombie_Spitter", new Color(0.70f, 0.85f, 0.20f));
            SpecialMats["Grabber"] = Mat("Zombie_Grabber", new Color(0.50f, 0.25f, 0.65f));
            SpecialMats["Screamer"] = Mat("Zombie_Screamer", new Color(0.92f, 0.90f, 0.85f));
            SpecialMats["Bloater"] = Mat("Zombie_Bloater", new Color(0.90f, 0.70f, 0.25f));
            SpecialMats["Weeper"] = Mat("Zombie_Weeper", new Color(0.85f, 0.85f, 0.95f));
            SpecialMats["Pouncer"] = Mat("Zombie_Pouncer", new Color(0.25f, 0.30f, 0.45f));
            _bile = Mat("Bile", new Color(0.55f, 0.8f, 0.15f));
            _rock = Mat("Rock", new Color(0.35f, 0.33f, 0.3f));
            _water = Mat("Water", new Color(0.22f, 0.36f, 0.40f));
            _tracer = Mat("Tracer", new Color(1f, 0.85f, 0.35f), "Universal Render Pipeline/Particles/Unlit");
            // Traçante: transparente aditivo (brilha e a cauda some pelo degradê do LineRenderer).
            _tracer.SetFloat("_Surface", 1f);
            _tracer.SetFloat("_Blend", 2f);
            _tracer.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _tracer.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            _tracer.SetFloat("_ZWrite", 0f);
            _tracer.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _tracer.SetOverrideTag("RenderType", "Transparent");
            _tracer.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            _tracer.color = Color.white;
            EditorUtility.SetDirty(_tracer);
        }

        private static Material Mat(string name, Color color, string shaderName = "Universal Render Pipeline/Lit")
        {
            var path = $"{MaterialFolder}/GB_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------- Jogador ----------

        private static GameObject BuildPlayerPrefab()
        {
            var root = new GameObject("Player");

            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;

            // Visual separado da logica: no M3 este filho vira o personagem Synty.
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(visual.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            body.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
            body.GetComponent<Renderer>().sharedMaterial = _player;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            nose.name = "Facing";
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.transform.SetParent(visual.transform, false);
            nose.transform.localPosition = new Vector3(0f, 1.35f, 0.4f);
            nose.transform.localScale = new Vector3(0.25f, 0.15f, 0.3f);
            nose.GetComponent<Renderer>().sharedMaterial = _wall;

            root.AddComponent<NetworkObject>();
            root.AddComponent<OwnerNetworkTransform>();
            root.AddComponent<PlayerInputReader>();
            var controller = root.AddComponent<PlayerController>();
            root.AddComponent<PlayerHealth>();
            root.AddComponent<PlayerWeapons>();
            root.AddComponent<PlayerRevive>();
            root.AddComponent<PlayerShove>();
            root.AddComponent<PlayerInventory>();
            root.AddComponent<PlayerRestraint>();
            root.AddComponent<PlayerBile>();
            root.AddComponent<PlayerProfile>();
            var throwing = root.AddComponent<PlayerThrowing>();
            var throwSo = new SerializedObject(throwing);
            throwSo.FindProperty("fireAreaPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(FireAreaPrefabPath);
            throwSo.FindProperty("noiseAreaPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(NoiseAreaPrefabPath);
            throwSo.ApplyModifiedPropertiesWithoutUndo();
            var lifeVisual = root.AddComponent<PlayerLifeVisual>();
            var lifeSo = new SerializedObject(lifeVisual);
            lifeSo.FindProperty("visual").objectReferenceValue = visual.transform;
            lifeSo.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(controller);
            so.FindProperty("bodyRenderer").objectReferenceValue = body.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();

            ApplyPlayerModels(root);
            UseOpaqueSynty(root);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ---------- Zumbi ----------

        private static GameObject BuildZombiePrefab() =>
            BuildEnemyPrefab("Walker", WalkerDataPath, _zombie, Vector3.one, null);

        // Especiais: mesma base do zumbi, silhueta (escala) e cor proprias, habilidade e som de aviso.
        private static void BuildSpecialPrefabs()
        {
            var walker = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath("Walker"));
            var acid = AssetDatabase.LoadAssetAtPath<GameObject>(AcidAreaPrefabPath);
            BuildEnemyPrefab("Brute", Data("Brute"), SpecialMats["Brute"], new Vector3(1.5f, 1.3f, 1.5f), root =>
            {
                root.AddComponent<BruteCharge>();
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Brute);
            });
            BuildEnemyPrefab("Spitter", Data("Spitter"), SpecialMats["Spitter"], new Vector3(0.85f, 1.05f, 0.85f), root =>
            {
                var ability = root.AddComponent<SpitterAbility>();
                SetRef(ability, "acidAreaPrefab", acid);
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Spitter);
            });
            BuildEnemyPrefab("Grabber", Data("Grabber"), SpecialMats["Grabber"], new Vector3(0.85f, 1.15f, 0.85f), root =>
            {
                var ability = root.AddComponent<GrabberAbility>();
                var line = new GameObject("Tongue", typeof(LineRenderer)).GetComponent<LineRenderer>();
                line.transform.SetParent(root.transform, false);
                line.positionCount = 2;
                line.startWidth = 0.08f;
                line.endWidth = 0.05f;
                line.sharedMaterial = _tongue;
                line.enabled = false;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SetRef(ability, "tongue", line);
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Grabber);
            });
            BuildEnemyPrefab("Screamer", Data("Screamer"), SpecialMats["Screamer"], new Vector3(0.9f, 1f, 0.9f), root =>
            {
                var ability = root.AddComponent<ScreamerAbility>();
                SetRef(ability, "zombiePrefab", walker);
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Screamer);
            });
            BuildEnemyPrefab("Bloater", Data("Bloater"), SpecialMats["Bloater"], new Vector3(1.6f, 1.05f, 1.6f), root =>
            {
                var ability = root.AddComponent<BloaterAbility>();
                SetRef(ability, "zombiePrefab", walker);
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Bloater);
            });
            // Chorona: magra, sentada chorando; som de choro constante (ouve bem antes de ver).
            BuildEnemyPrefab("Weeper", Data("Weeper"), SpecialMats["Weeper"], new Vector3(0.8f, 1f, 0.8f), root =>
            {
                root.AddComponent<WeeperAbility>();
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Weeper, new Vector2(2.2f, 3.2f), 26f);
                root.GetComponent<NavMeshAgent>().acceleration = 30f; // dispara na corrida
            });
            BuildEnemyPrefab("Pouncer", Data("Pouncer"), SpecialMats["Pouncer"], new Vector3(0.85f, 0.95f, 0.85f), root =>
            {
                root.AddComponent<PouncerAbility>();
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Pouncer);
            });
        }

        // Boss Carrasco: grande, frente com placa cinza (blindada), placa laranja de ponto fraco nas costas na altura do tiro.
        private static void BuildBossPrefab()
        {
            var bossMat = Mat("Boss_Executioner", new Color(0.25f, 0.24f, 0.26f));
            BuildEnemyPrefab(BossName, Data(BossName), bossMat, new Vector3(1.9f, 1.55f, 1.9f), root =>
            {
                root.AddComponent<ExecutionerAbility>();
                Warning(root, DeadRoute.Audio.ProceduralSfx.Kind.Brute);
                var agent = root.GetComponent<NavMeshAgent>();
                agent.angularSpeed = 100f; // gira devagar: da para flanquear

                var weak = new GameObject("BackWeakSpot", typeof(BoxCollider), typeof(WeakPoint));
                weak.transform.SetParent(root.transform, false);
                weak.transform.localPosition = new Vector3(0f, 1.2f, -0.72f);
                weak.GetComponent<BoxCollider>().size = new Vector3(0.9f, 0.6f, 0.2f);
                var weakMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(weakMesh.GetComponent<Collider>());
                weakMesh.transform.SetParent(weak.transform, false);
                weakMesh.transform.localScale = new Vector3(0.9f, 0.6f, 0.2f);
                weakMesh.GetComponent<Renderer>().sharedMaterial = _hazard;
                weakMesh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var armor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(armor.GetComponent<Collider>());
                armor.name = "FrontArmor";
                armor.transform.SetParent(root.transform.Find("Visual"), false);
                armor.transform.localPosition = new Vector3(0f, 1.0f, 0.36f);
                armor.transform.localScale = new Vector3(0.75f, 0.9f, 0.12f);
                armor.GetComponent<Renderer>().sharedMaterial = _wall;
                armor.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            });
        }

        private static string Data(string name) => $"Assets/_Project/Data/Enemies/Enemy_{name}.asset";

        private static void Warning(GameObject root, DeadRoute.Audio.ProceduralSfx.Kind kind, Vector2? interval = null, float maxDistance = 0f)
        {
            var audio = root.AddComponent<DeadRoute.Audio.SpecialWarningAudio>();
            var so = new SerializedObject(audio);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            if (interval.HasValue) so.FindProperty("intervalSeconds").vector2Value = interval.Value;
            if (maxDistance > 0f) so.FindProperty("maxDistance").floatValue = maxDistance;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetRef(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildDropPrefab()
        {
            var root = new GameObject("Item_Drop");
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var models = 0;
            if (HasSynty()) foreach (var (item, _, _, _) in ItemModels) if (AddItemModel(visual.transform, item)) models++;
            AddPickupGlow(visual.transform);
            if (models == 0)
            {
                var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(mesh.GetComponent<Collider>());
                mesh.transform.SetParent(visual.transform, false);
                mesh.transform.localPosition = new Vector3(0f, 0.3f, 0f);
                mesh.transform.localScale = new Vector3(0.4f, 0.3f, 0.4f);
                mesh.GetComponent<Renderer>().sharedMaterial = _drop;
                mesh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            root.AddComponent<NetworkObject>();
            var pickup = root.AddComponent<ItemPickup>();
            var so = new SerializedObject(pickup);
            so.FindProperty("visual").objectReferenceValue = visual;
            so.FindProperty("lifetime").floatValue = 60f;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, DropPrefabPath);
            Object.DestroyImmediate(root);
        }

        private static GameObject BuildEnemyPrefab(string name, string dataPath, Material material, Vector3 scale,
            System.Action<GameObject> addAbility)
        {
            var root = new GameObject("Zombie_" + name);

            var radius = 0.35f * Mathf.Max(scale.x, scale.z);
            var height = 1.8f * scale.y;
            var body = root.AddComponent<CapsuleCollider>();
            body.height = height;
            body.radius = radius;
            body.center = new Vector3(0f, height * 0.5f, 0f);

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = radius;
            agent.height = height;
            agent.acceleration = 20f;
            agent.angularSpeed = 540f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.enabled = false;

            // Uma malha so (corpo + bracos) e sem sombra: 1 draw call por zumbi (orcamento de 150 com 50-70 zumbis).
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            visual.transform.localScale = scale;
            var bodyMesh = new GameObject("Body", typeof(MeshFilter), typeof(MeshRenderer));
            bodyMesh.transform.SetParent(visual.transform, false);
            bodyMesh.GetComponent<MeshFilter>().sharedMesh = ZombieGreyboxMesh();
            var bodyRenderer = bodyMesh.GetComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = material;
            bodyRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<NetworkTransform>();
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            nt.PositionThreshold = 0.05f;
            nt.RotAngleThreshold = 3f;
            nt.Interpolate = true;

            var zombie = root.AddComponent<ZombieAgent>();
            var so = new SerializedObject(zombie);
            so.FindProperty("data").objectReferenceValue = AssetDatabase.LoadAssetAtPath<EnemyData>(dataPath);
            so.FindProperty("bodyCollider").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();

            var zombieVisual = root.AddComponent<ZombieVisual>();
            var visualSo = new SerializedObject(zombieVisual);
            visualSo.FindProperty("visual").objectReferenceValue = visual.transform;
            visualSo.ApplyModifiedPropertiesWithoutUndo();

            addAbility?.Invoke(root);
            if (root.TryGetComponent<SpecialAbility>(out var special)) SetRef(zombie, "ability", special);

            ApplyEnemyModel(root, EnemyModel(name), EnemyTint(name), "Zombie_" + name);
            UseOpaqueSynty(root);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath(name));
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildAreaPrefab(string name, string path, Material material)
        {
            var root = new GameObject(name);
            var visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.transform.SetParent(visual.transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            disc.transform.localScale = new Vector3(1f, 0.02f, 1f);
            disc.GetComponent<Renderer>().sharedMaterial = material;
            disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (HasSynty())
            {
                // Efeito do pacote na raiz (fora do disco que o TimedArea escala pelo raio).
                if (name == "Area_Fire") { AddLoopFx(root.transform, "FX_Fire_01", Vector3.zero, 1.2f); AddLoopFx(root.transform, "FX_Fire_02", new Vector3(0.8f, 0f, 0.5f), 1f); AddLoopFx(root.transform, "FX_Fire_03", new Vector3(-0.7f, 0f, -0.6f), 1f); }
                else if (name == "Area_Noise") AddLoopFx(root.transform, "Fx_Road_Flare_01", Vector3.zero, 1.2f);
                // Fogo e sinalizador já mostram a area; o disco liso some (o acido mantém a poça).
                disc.GetComponent<Renderer>().enabled = false;
                if (name == "Area_Acid")
                {
                    // Poça tóxica: circulo de luz verde suave (escala pelo raio junto com o Visual).
                    var pool = GlowMark(visual.transform, "AcidPool", Vector3.zero, 1.1f, new Color(0.45f, 1f, 0.2f, 0.85f));
                    pool.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                }
            }

            root.AddComponent<NetworkObject>();
            root.AddComponent<DamageVolume>().Configure(0f, new Vector3(2f, 2f, 2f), DamageSource.Player);
            var area = root.AddComponent<TimedArea>();
            var so = new SerializedObject(area);
            so.FindProperty("visual").objectReferenceValue = visual.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private const string ZombieMeshPath = Root + "/Greybox/Meshes/Zombie_Greybox.asset";

        /// <summary>Capsula + bracos combinados num unico Mesh salvo como asset (regerado sempre).</summary>
        private static Mesh ZombieGreyboxMesh()
        {
            ProjectSetup.EnsureFolder(Root + "/Greybox/Meshes");
            var capsule = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var combine = new[]
            {
                new CombineInstance
                {
                    mesh = capsule.GetComponent<MeshFilter>().sharedMesh,
                    transform = Matrix4x4.TRS(new Vector3(0f, 0.9f, 0f), Quaternion.identity, new Vector3(0.7f, 0.9f, 0.7f)),
                },
                new CombineInstance
                {
                    mesh = cube.GetComponent<MeshFilter>().sharedMesh,
                    transform = Matrix4x4.TRS(new Vector3(0f, 1.3f, 0.35f), Quaternion.identity, new Vector3(0.7f, 0.12f, 0.5f)),
                },
            };

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ZombieMeshPath);
            var isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "Zombie_Greybox" };
            mesh.Clear();
            mesh.CombineMeshes(combine, true, true);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(capsule);
            Object.DestroyImmediate(cube);
            if (isNew) AssetDatabase.CreateAsset(mesh, ZombieMeshPath);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void BuildNetworkPrefabsList(params GameObject[] prefabs)
        {
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsPath);
            }

            foreach (var prefab in prefabs)
            {
                var found = false;
                foreach (var entry in list.PrefabList)
                {
                    if (entry.Prefab == prefab) found = true;
                }
                if (!found) list.Add(new NetworkPrefab { Prefab = prefab });
            }
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssets();
        }

        private static void BakeNavMesh(Transform level, string path = null)
        {
            path ??= NavMeshPath;
            var surface = level.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
        }

        private static void SetupZombies()
        {
            var zombiePrefab = SetupPool();
            BuildDirector(zombiePrefab);
            BuildTestSpawners(zombiePrefab);
        }

        private static GameObject SetupPool()
        {
            var zombiePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZombiePrefabPath);
            var poolGo = new GameObject("NetworkObjectPool");
            var pool = poolGo.AddComponent<NetworkObjectPool>();
            var poolSo = new SerializedObject(pool);
            var entries = poolSo.FindProperty("entries");
            var poolPrefabs = new System.Collections.Generic.List<(string path, int prewarm)>
            {
                (ZombiePrefabPath, 20), (FireAreaPrefabPath, 4), (NoiseAreaPrefabPath, 4), (AcidAreaPrefabPath, 6), (DropPrefabPath, 8),
            };
            foreach (var special in SpecialNames) poolPrefabs.Add((EnemyPrefabPath(special), 2));
            poolPrefabs.Add((EnemyPrefabPath("Runner"), 6));
            poolPrefabs.Add((EnemyPrefabPath(BossName), 1));
            entries.arraySize = poolPrefabs.Count;
            for (var i = 0; i < poolPrefabs.Count; i++)
            {
                entries.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(poolPrefabs[i].path);
                entries.GetArrayElementAtIndex(i).FindPropertyRelative("prewarm").intValue = poolPrefabs[i].prewarm;
            }
            poolSo.ApplyModifiedPropertiesWithoutUndo();
            return zombiePrefab;
        }

        private static void BuildTestSpawners(GameObject zombiePrefab)
        {
            // Spawner de ambiente do M1 desligado: o diretor de IA cuida dos zumbis. Fica na cena para testes.
            var spawnerGo = new GameObject("ZombieSpawner_Test");
            spawnerGo.SetActive(false);
            var spawner = spawnerGo.AddComponent<ZombieSpawner>();
            var points = new[]
            {
                new Vector3(-3f, 0f, 6f), new Vector3(3f, 0f, 10f), new Vector3(-2.5f, 0f, 30f),
                new Vector3(2.5f, 0f, 32f), new Vector3(-3.5f, 0f, -4f), new Vector3(3.5f, 0f, -6f),
            };
            var spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("zombiePrefab").objectReferenceValue = zombiePrefab;
            var arr = spawnerSo.FindProperty("spawnPoints");
            arr.arraySize = points.Length;
            for (var i = 0; i < points.Length; i++)
            {
                var p = new GameObject($"ZombieSpawn_{i + 1}").transform;
                p.SetParent(spawnerGo.transform, false);
                p.position = points[i];
                p.rotation = Quaternion.Euler(0f, 180f, 0f);
                arr.GetArrayElementAtIndex(i).objectReferenceValue = p;
            }
            spawnerSo.FindProperty("maxAlive").intValue = 6;
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();

            BuildHordeTrigger(zombiePrefab);
        }

        private static void BuildDirector(GameObject walker, Vector3[] lootSpots = null)
        {
            var go = new GameObject("AIDirector");
            go.AddComponent<NetworkObject>();
            var director = go.AddComponent<AIDirector>();
            var so = new SerializedObject(director);
            so.FindProperty("walkerPrefab").objectReferenceValue = walker;
            so.FindProperty("runnerPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath("Runner"));
            var specials = so.FindProperty("specialPrefabs");
            specials.arraySize = SpecialNames.Length;
            for (var i = 0; i < SpecialNames.Length; i++)
            {
                specials.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath(SpecialNames[i]));
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // Pontos de loot (conteudo sorteado pelo diretor): becos e cantos da rua.
            var loot = new GameObject("LootSpots").transform;
            var spots = lootSpots ?? new[]
            {
                new Vector3(-11f, 0f, -18f), new Vector3(11f, 0f, -6f), new Vector3(-12f, 0f, 6f),
                new Vector3(12f, 0f, 18f), new Vector3(-3.8f, 0f, 2f), new Vector3(3.8f, 0f, 28f),
            };
            for (var i = 0; i < spots.Length; i++)
            {
                var spot = new GameObject($"LootSpot_{i + 1}");
                spot.transform.SetParent(loot, false);
                spot.transform.position = spots[i];
                spot.AddComponent<LootSpot>();
            }
        }

        // Horda de teste: entrar na faixa do meio da rua solta zumbis pelos becos entre os predios.
        private static void BuildHordeTrigger(GameObject zombiePrefab)
        {
            HordeTriggerAt("HordeTrigger_Test", zombiePrefab, new Vector3(0f, 1.5f, -2f), new Vector3(8f, 3f, 4f), 16, new[]
            {
                new Vector3(-11f, 0f, 6f), new Vector3(11f, 0f, 6f), new Vector3(-11f, 0f, 18f),
                new Vector3(11f, 0f, 18f), new Vector3(-11f, 0f, -18f), new Vector3(11f, 0f, -18f),
            });
        }

        private static void HordeTriggerAt(string name, GameObject zombiePrefab, Vector3 center, Vector3 size, int baseCount, Vector3[] alleys)
        {
            var go = new GameObject(name);
            go.transform.position = center;
            go.AddComponent<NetworkObject>();
            var horde = go.AddComponent<HordeTrigger>();
            var so = new SerializedObject(horde);
            so.FindProperty("size").vector3Value = size;
            so.FindProperty("baseCount").intValue = baseCount;
            so.FindProperty("zombiePrefab").objectReferenceValue = zombiePrefab;
            var arr = so.FindProperty("spawnPoints");
            arr.arraySize = alleys.Length;
            for (var i = 0; i < alleys.Length; i++)
            {
                var p = new GameObject($"HordeSpawn_Alley_{i + 1}").transform;
                p.SetParent(go.transform, false);
                p.position = alleys[i];
                arr.GetArrayElementAtIndex(i).objectReferenceValue = p;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Cenario ----------

        private static Transform BuildLevel()
        {
            var level = new GameObject("Level").transform;

            // Chao 30 x 90 m
            Block("Ground", level, new Vector3(0f, -0.25f, 0f), new Vector3(30f, 0.5f, 90f), _ground, true);

            // Predios dos dois lados de uma rua de 8 m
            for (var i = 0; i < 5; i++)
            {
                var z = -24f + i * 12f;
                Block($"Building_L{i}", level, new Vector3(-9.5f, 3f, z), new Vector3(10f, 6f, 9f), _building, true).AddComponent<CutawayTarget>();
                Block($"Building_R{i}", level, new Vector3(9.5f, 3f, z), new Vector3(10f, 6f, 9f), _building, true).AddComponent<CutawayTarget>();
            }

            // Carros abandonados (obstaculos de cobertura)
            Block("Car_1", level, new Vector3(-1.8f, 0.75f, -12f), new Vector3(2f, 1.5f, 4.5f), _car, true);
            Block("Car_2", level, new Vector3(2.2f, 0.75f, 2f), new Vector3(2f, 1.5f, 4.5f), _car, true, 20f);
            Block("Car_3", level, new Vector3(-1.2f, 0.75f, 14f), new Vector3(2f, 1.5f, 4.5f), _car, true, -12f);

            // Muro alto co-op (faz parte do NavMesh assado: zumbis nao passam).
            Block("BoostWall_Wall", level, new Vector3(0f, 1.6f, 24f), new Vector3(9.2f, 3.2f, 0.5f), _wall, true).AddComponent<CutawayTarget>();

            // Paredes de contorno
            Block("Bound_W", level, new Vector3(-15f, 2f, 0f), new Vector3(0.5f, 4f, 90f), _wall, true);
            Block("Bound_E", level, new Vector3(15f, 2f, 0f), new Vector3(0.5f, 4f, 90f), _wall, true);

            // Safe rooms
            SafeRoom("SafeRoom_Start", level, new Vector3(0f, 0f, -38f), _safeStart, openTowardsPositiveZ: true);
            SafeRoom("SafeRoom_End", level, new Vector3(0f, 0f, 38f), _safeEnd, openTowardsPositiveZ: false);
            return level;
        }

        private static void SafeRoom(string name, Transform parent, Vector3 center, Material mat, bool openTowardsPositiveZ)
        {
            var room = new GameObject(name).transform;
            room.SetParent(parent, false);
            room.position = center;

            Block("Floor", room, center + new Vector3(0f, 0.01f, 0f), new Vector3(8f, 0.04f, 8f), mat, false);
            Block("Wall_W", room, center + new Vector3(-4f, 1.5f, 0f), new Vector3(0.3f, 3f, 8f), _wall, true);
            Block("Wall_E", room, center + new Vector3(4f, 1.5f, 0f), new Vector3(0.3f, 3f, 8f), _wall, true);
            var backZ = openTowardsPositiveZ ? -4f : 4f;
            Block("Wall_Back", room, center + new Vector3(0f, 1.5f, backZ), new Vector3(8f, 3f, 0.3f), _wall, true).AddComponent<CutawayTarget>();

            // Porta: duas metades com um vao de 2,4 m (largo para top-down)
            var doorZ = openTowardsPositiveZ ? 4f : -4f;
            Block("Wall_Door_L", room, center + new Vector3(-2.6f, 1.5f, doorZ), new Vector3(2.8f, 3f, 0.3f), _wall, true).AddComponent<CutawayTarget>();
            Block("Wall_Door_R", room, center + new Vector3(2.6f, 1.5f, doorZ), new Vector3(2.8f, 3f, 0.3f), _wall, true).AddComponent<CutawayTarget>();
        }

        private static GameObject Block(string name, Transform parent, Vector3 position, Vector3 size, Material mat,
            bool collider, float yaw = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static GameObject BuildSafeRoomSpawns() => BuildSafeRoomSpawns(new Vector3(0f, 0f, -38f));

        private static GameObject BuildSafeRoomSpawns(Vector3 center)
        {
            var go = new GameObject("SpawnPoints");
            var spawns = go.AddComponent<SpawnPoints>();
            var offsets = new[]
            {
                center + new Vector3(-1.5f, 0f, -1.5f), center + new Vector3(1.5f, 0f, -1.5f),
                center + new Vector3(-1.5f, 0f, 1.5f), center + new Vector3(1.5f, 0f, 1.5f),
            };

            var so = new SerializedObject(spawns);
            var arr = so.FindProperty("points");
            arr.arraySize = offsets.Length;
            for (var i = 0; i < offsets.Length; i++)
            {
                var p = new GameObject($"Spawn_{i + 1}").transform;
                p.SetParent(go.transform, false);
                p.position = offsets[i];
                arr.GetArrayElementAtIndex(i).objectReferenceValue = p;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        // ---------- Camera ----------

        private static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                cam.tag = "MainCamera";
            }

            cam.fieldOfView = 40f;
            cam.nearClipPlane = 2f; // câmera a ~20 m: plano próximo longe = mais precisão de profundidade (sem piscar no celular)
            cam.farClipPlane = 80f;
            cam.transform.SetPositionAndRotation(new Vector3(0f, 16f, -50f), Quaternion.Euler(55f, 0f, 0f));
            if (cam.GetComponent<TopDownCamera>() == null) cam.gameObject.AddComponent<TopDownCamera>();
            if (cam.GetComponent<CutawayController>() == null) cam.gameObject.AddComponent<CutawayController>();

            var light = Object.FindFirstObjectByType<Light>();
            if (light != null)
            {
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                light.shadows = LightShadows.Soft;
            }
        }

        // ---------- Rede ----------

        private static void SetupNetwork(GameObject playerPrefab)
        {
            // Carregado depois do NewScene (ver SetupGameRules).
            var networkPrefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
            var go = new GameObject("NetworkManager");
            var nm = go.AddComponent<NetworkManager>();
            var utp = go.AddComponent<UnityTransport>();
            // Fila maior: com 4 jogadores atirando e host lento (celular), a padrao (128) chegou a descartar pacotes no teste.
            utp.MaxPacketQueueSize = 512;
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                PlayerPrefab = playerPrefab,
                TickRate = 30,
                ConnectionApproval = false,
                EnableSceneManagement = true,
            };
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(networkPrefabs);

            var services = new GameObject("Session");
            services.AddComponent<SessionManager>();
            // Menu/lobby/opcoes em UI Toolkit e o EventSystem unico (vivem com a sessao, DontDestroyOnLoad).
            var document = services.AddComponent<UnityEngine.UIElements.UIDocument>();
            document.panelSettings = MenuPanelSettings();
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>(Root + "/UI/Menu/Menu.uxml");
            document.sortingOrder = 20;
            services.AddComponent<MenuController>();
            services.AddComponent<FriendsManager>();
            services.AddComponent<EventSystem>();
            services.AddComponent<InputSystemUIInputModule>();
            services.AddComponent<DevHealthHUD>();
            services.AddComponent<DeadRoute.Dev.DevAutoConnect>();
            services.AddComponent<DeadRoute.Dev.PerfProbe>().enabled = false;
        }

        private static void SetupGameRules()
        {
            // Carrega depois do NewScene: abrir cena nova descarrega assets sem referencia e invalidaria a instancia.
            var registry = AssetDatabase.LoadAssetAtPath<DataRegistry>(RegistryPath);
            var go = new GameObject("GameRules");
            var rules = go.AddComponent<GameRules>();
            var so = new SerializedObject(rules);
            so.FindProperty("registry").objectReferenceValue = registry;
            so.FindProperty("dropPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(DropPrefabPath);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Armarios de resgate encostados nos predios, porta virada para a rua.
        private static void BuildRescueClosets()
        {
            new GameObject("RescueManager").AddComponent<RescueManager>();
            var attempt = new GameObject("AttemptManager");
            attempt.AddComponent<NetworkObject>();
            attempt.AddComponent<AttemptManager>();
            Closet("RescueCloset_1", new Vector3(-3.6f, 0f, 6f), 90f);
            Closet("RescueCloset_2", new Vector3(3.6f, 0f, 31f), -90f);
        }

        private static void Closet(string name, Vector3 position, float yaw)
        {
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

            // Caixa 1,4 x 2,4 x 1,4 m: fundo e laterais fixos, porta na frente (+Z local).
            ClosetPart(root.transform, "Back", new Vector3(0f, 1.2f, -0.7f), new Vector3(1.4f, 2.4f, 0.1f), _wall);
            ClosetPart(root.transform, "Left", new Vector3(-0.7f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 1.4f), _wall);
            ClosetPart(root.transform, "Right", new Vector3(0.7f, 1.2f, 0f), new Vector3(0.1f, 2.4f, 1.4f), _wall);
            ClosetPart(root.transform, "Roof", new Vector3(0f, 2.45f, 0f), new Vector3(1.5f, 0.1f, 1.5f), _wall);
            var door = ClosetPart(root.transform, "Door", new Vector3(0f, 1.2f, 0.7f), new Vector3(1.4f, 2.4f, 0.1f), _safeEnd);
            if (HasSynty())
            {
                // Abrigo improvisado: chapas de metal nas paredes e no teto, porta tapada com tabuas (some ao abrir).
                var sheet = Art("Props", "SM_Prop_MetalSheet_01");
                FitInto(root.transform.Find("Back"), sheet);
                FitInto(root.transform.Find("Left"), sheet, turn: true);
                FitInto(root.transform.Find("Right"), sheet, turn: true);
                FitInto(root.transform.Find("Roof"), Art("Props", "SM_Prop_Iron_Sheet_01"));
                FitInto(door.transform, Art("Buildings", "SM_Bld_Door_Barricaded_01"));
            }

            var inside = new GameObject("Inside").transform;
            inside.SetParent(root.transform, false);
            inside.localPosition = new Vector3(0f, 0.1f, 0f);
            inside.localRotation = Quaternion.identity;

            // Zumbis contornam o armario (ele nao faz parte do NavMesh assado).
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, 1.2f, 0f);
            obstacle.size = new Vector3(1.5f, 2.4f, 1.5f);
            obstacle.carving = true;

            root.AddComponent<NetworkObject>();
            var closet = root.AddComponent<RescueCloset>();
            var so = new SerializedObject(closet);
            so.FindProperty("inside").objectReferenceValue = inside;
            so.FindProperty("door").objectReferenceValue = door;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject ClosetPart(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        // ---------- Obstaculos co-op (M2): parque de testes na rua ----------

        private static void BuildCoopObstacles()
        {
            var parent = new GameObject("CoopObstacles").transform;

            // Portao pesado: 2 jogadores seguram 3 s.
            var gateSignal = CoopPoint(parent, "HeavyGate", new Vector3(0f, 0f, -11.6f), "Levantando o portao", 2, 3f, 2.5f,
                speedPerExtra: 0.5f, decay: 0.6f, repeatable: false, startActive: true);
            Barrier(parent, "HeavyGate_Barrier", new Vector3(0f, 0f, -10f), new Vector3(9.2f, 3f, 0.4f), gateSignal);

            // Alavancas duplas nos becos (20 m uma da outra), abrem a grade em z = 10.
            var pairGo = new GameObject("LeverPair");
            pairGo.transform.SetParent(parent, false);
            pairGo.AddComponent<NetworkObject>();
            var pair = pairGo.AddComponent<LeverPair>();
            var leverA = Lever(parent, "Lever_A", new Vector3(-10f, 0f, 6f), out var handleA);
            var leverB = Lever(parent, "Lever_B", new Vector3(10f, 0f, 6f), out var handleB);
            var pairSo = new SerializedObject(pair);
            pairSo.FindProperty("leverA").objectReferenceValue = leverA;
            pairSo.FindProperty("leverB").objectReferenceValue = leverB;
            pairSo.FindProperty("handleA").objectReferenceValue = handleA;
            pairSo.FindProperty("handleB").objectReferenceValue = handleB;
            pairSo.ApplyModifiedPropertiesWithoutUndo();
            Barrier(parent, "LeverGate_Barrier", new Vector3(0f, 0f, 10f), new Vector3(9.2f, 3f, 0.4f), pair);

            // Conteiner na rua em z = 18: empurrado para o beco da direita (2+ jogadores, mais gente = mais rapido).
            BuildPushContainer(parent);

            // Muro alto em z = 24: impulso (2 juntos) -> corda do outro lado -> os outros sobem.
            BuildBoostWall(parent);
        }

        private static CoopInteractable CoopPoint(Transform parent, string name, Vector3 position, string prompt, int required,
            float seconds, float range, float speedPerExtra, float decay, bool repeatable, bool startActive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.AddComponent<NetworkObject>();
            var coop = go.AddComponent<CoopInteractable>();
            var so = new SerializedObject(coop);
            so.FindProperty("prompt").stringValue = prompt;
            so.FindProperty("requiredPlayers").intValue = required;
            so.FindProperty("holdSeconds").floatValue = seconds;
            so.FindProperty("range").floatValue = range;
            so.FindProperty("speedPerExtraPlayer").floatValue = speedPerExtra;
            so.FindProperty("decayPerSecond").floatValue = decay;
            so.FindProperty("repeatable").boolValue = repeatable;
            so.FindProperty("startActive").boolValue = startActive;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Marca no chao para o jogador achar o ponto.
            var mark = GlowMark(go.transform, name + "_Mark", position, 1.8f, new Color(0.35f, 0.7f, 1f, 0.9f));
            return coop;
        }

        private static void Barrier(Transform parent, string name, Vector3 position, Vector3 size, MonoBehaviour signal)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            var door = Block("Door", root.transform, position + new Vector3(0f, size.y * 0.5f, 0f), size, _car, true);
            GameObjectUtility.SetStaticEditorFlags(door, 0);
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, size.y * 0.5f, 0f);
            obstacle.size = size;
            obstacle.carving = true;

            var barrier = root.AddComponent<OpenableBarrier>();
            var so = new SerializedObject(barrier);
            so.FindProperty("signalSource").objectReferenceValue = signal;
            so.FindProperty("door").objectReferenceValue = door.transform;
            so.FindProperty("navObstacle").objectReferenceValue = obstacle;
            var cols = so.FindProperty("blockingColliders");
            cols.arraySize = 1;
            cols.GetArrayElementAtIndex(0).objectReferenceValue = door.GetComponent<Collider>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static CoopInteractable Lever(Transform parent, string name, Vector3 position, out Transform handle)
        {
            var coop = CoopPoint(parent, name, position, "Puxando a alavanca", 1, 0.6f, 1.8f,
                speedPerExtra: 0f, decay: 2f, repeatable: true, startActive: true);
            var post = Block(name + "_Post", coop.transform, position + new Vector3(0f, 0.6f, 0.6f), new Vector3(0.3f, 1.2f, 0.3f), _wall, true);
            GameObjectUtility.SetStaticEditorFlags(post, 0);
            var pivot = new GameObject(name + "_Handle").transform;
            pivot.SetParent(coop.transform, false);
            pivot.position = position + new Vector3(0f, 1.1f, 0.6f);
            var stick = Block("Stick", pivot, pivot.position + new Vector3(0f, 0.35f, 0f), new Vector3(0.1f, 0.7f, 0.1f), _safeEnd, false);
            GameObjectUtility.SetStaticEditorFlags(stick, 0);
            handle = pivot;
            return coop;
        }

        private static void BuildPushContainer(Transform parent)
        {
            var root = new GameObject("PushContainer");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(0f, 0f, 18f);
            root.AddComponent<NetworkObject>();

            var body = Block("Body", root.transform, new Vector3(0f, 1.3f, 18f), new Vector3(9f, 2.6f, 2.4f), _car, true);
            GameObjectUtility.SetStaticEditorFlags(body, 0);
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = new Vector3(0f, 1.3f, 0f);
            obstacle.size = new Vector3(9f, 2.6f, 2.4f);
            obstacle.carving = true;

            var coop = root.AddComponent<CoopInteractable>();
            var point = new GameObject("PushPoint").transform;
            point.SetParent(root.transform, false);
            point.localPosition = new Vector3(-5.2f, 0f, 0f); // empurra da ponta esquerda (beco da esquerda)
            var so = new SerializedObject(coop);
            so.FindProperty("prompt").stringValue = "Empurrando o conteiner";
            so.FindProperty("requiredPlayers").intValue = 2;
            so.FindProperty("holdSeconds").floatValue = 8f;
            so.FindProperty("range").floatValue = 2.2f;
            so.FindProperty("speedPerExtraPlayer").floatValue = 0.5f;
            so.FindProperty("decayPerSecond").floatValue = 0f;
            so.FindProperty("interactPoint").objectReferenceValue = point;
            so.ApplyModifiedPropertiesWithoutUndo();

            var push = root.AddComponent<PushVehicle>();
            var pushSo = new SerializedObject(push);
            pushSo.FindProperty("source").objectReferenceValue = coop;
            pushSo.FindProperty("pushOffset").vector3Value = new Vector3(9.5f, 0f, 0f);
            pushSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBoostWall(Transform parent) => BuildBoostWall(parent, 24f);

        // Pontos do muro alto co-op em z = wallZ (o bloco do muro em si é criado no Level, para o NavMesh).
        private static void BuildBoostWall(Transform parent, float wallZ)
        {
            var root = new GameObject("BoostWall");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(0f, 0f, wallZ);
            root.AddComponent<NetworkObject>();
            var wall = root.AddComponent<BoostWall>();

            var boost = CoopPoint(parent, "BoostWall_Boost", new Vector3(-2f, 0f, wallZ - 2f), "Dando impulso", 2, 1.5f, 1.8f,
                speedPerExtra: 0f, decay: 1f, repeatable: true, startActive: true);
            var ropeTop = CoopPoint(parent, "BoostWall_RopeTop", new Vector3(2f, 0f, wallZ + 2f), "Jogando a corda", 1, 1.5f, 1.6f,
                speedPerExtra: 0f, decay: 1f, repeatable: false, startActive: true);
            var ropeBottom = CoopPoint(parent, "BoostWall_RopeBottom", new Vector3(2f, 0f, wallZ - 2f), "Subindo pela corda", 1, 1f, 1.6f,
                speedPerExtra: 0f, decay: 1f, repeatable: true, startActive: false);

            var landing = new GameObject("FarLanding").transform;
            landing.SetParent(root.transform, false);
            landing.position = new Vector3(0f, 0.1f, wallZ + 2.8f);

            var rope = Block("Rope", root.transform, new Vector3(2f, 1.6f, wallZ - 1.35f), new Vector3(0.12f, 3.2f, 0.12f), _safeEnd, false);
            GameObjectUtility.SetStaticEditorFlags(rope, 0);
            if (HasSynty()) FitInto(rope.transform, Art("Props", "SM_Prop_RopeClimb_01")); // corda de verdade do pacote

            var so = new SerializedObject(wall);
            so.FindProperty("boost").objectReferenceValue = boost;
            so.FindProperty("ropeTop").objectReferenceValue = ropeTop;
            so.FindProperty("ropeBottom").objectReferenceValue = ropeBottom;
            so.FindProperty("farLanding").objectReferenceValue = landing;
            so.FindProperty("ropeVisual").objectReferenceValue = rope;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Mesa da safe room inicial + alguns itens na rua. Cada jogador pega o seu.
        private static void BuildItemPickups()
        {
            var parent = new GameObject("ItemPickups").transform;
            Pickup(parent, "Item_Pills", new Vector3(-2.8f, 0f, -36f), new Color(0.45f, 0.85f, 0.35f));
            Pickup(parent, "Item_Bandage", new Vector3(-2.8f, 0f, -37.2f), new Color(0.95f, 0.95f, 0.95f));
            Pickup(parent, "Item_Molotov", new Vector3(2.8f, 0f, -36f), new Color(0.95f, 0.45f, 0.15f));
            Pickup(parent, "Item_AmmoPile", new Vector3(2.8f, 0f, -37.2f), new Color(0.75f, 0.65f, 0.15f));
            Pickup(parent, "Item_Pills", new Vector3(-3.5f, 0f, -8f), new Color(0.45f, 0.85f, 0.35f));
            Pickup(parent, "Item_Bandage", new Vector3(3.5f, 0f, 12f), new Color(0.95f, 0.95f, 0.95f));
            Pickup(parent, "Item_Grenade", new Vector3(3.5f, 0f, -8f), new Color(0.35f, 0.40f, 0.25f));
            Pickup(parent, "Item_NoiseBomb", new Vector3(-3.5f, 0f, 2f), new Color(0.30f, 0.55f, 0.95f));
        }

        private static void Pickup(Transform parent, string itemAsset, Vector3 position, Color color)
        {
            var item = AssetDatabase.LoadAssetAtPath<ItemData>($"Assets/_Project/Data/Items/{itemAsset}.asset");
            if (item == null) return;

            var go = new GameObject("Pickup_" + item.name.Replace("Item_", ""));
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            var visual = new GameObject("Visual");
            visual.transform.SetParent(go.transform, false);
            AddPickupGlow(visual.transform);
            if (!HasSynty() || !AddItemModel(visual.transform, itemAsset))
            {
                var mesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(mesh.GetComponent<Collider>());
                mesh.transform.SetParent(visual.transform, false);
                mesh.transform.localPosition = new Vector3(0f, 0.35f, 0f);
                mesh.transform.localScale = new Vector3(0.45f, 0.3f, 0.45f);
                mesh.GetComponent<Renderer>().sharedMaterial = Mat("Item_" + item.Kind, color);
                mesh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            go.AddComponent<NetworkObject>();
            var pickup = go.AddComponent<ItemPickup>();
            var so = new SerializedObject(pickup);
            so.FindProperty("item").objectReferenceValue = item;
            so.FindProperty("visual").objectReferenceValue = visual;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetupThrowFx()
        {
            var go = new GameObject("ThrowFx");
            var fx = go.AddComponent<ThrowFx>();
            var so = new SerializedObject(fx);
            so.FindProperty("projectileMaterial").objectReferenceValue = _hazard;
            so.FindProperty("explosionMaterial").objectReferenceValue = _explosion;
            so.FindProperty("sprayMaterial").objectReferenceValue = _bile;
            so.FindProperty("rockFallbackMaterial").objectReferenceValue = _rock;
            so.FindProperty("rockPrefab").objectReferenceValue = Synty("Props", "SM_Prop_Rubble_Concrete_04").FirstOrDefault();
            if (HasSynty())
            {
                var models = so.FindProperty("throwModels");
                var throwNames = new[] { "", "SM_Wep_Molotov_01", "SM_Wep_Grenade_01", "SM_Wep_PipeBomb_01" };
                models.arraySize = throwNames.Length;
                for (var i = 0; i < throwNames.Length; i++)
                {
                    models.GetArrayElementAtIndex(i).objectReferenceValue = i == 0 ? null : Art("Weapons/Misc", throwNames[i]);
                }
                var effects = so.FindProperty("explosionEffects");
                var fxNames = new[] { "Fx_Sparks_01", "FX_Smoke_Small_01", "FX_Fire_01" };
                effects.arraySize = fxNames.Length;
                for (var i = 0; i < fxNames.Length; i++) effects.GetArrayElementAtIndex(i).objectReferenceValue = FxPrefab(fxNames[i]);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetupTracers()
        {
            var go = new GameObject("Tracers");
            var pool = go.AddComponent<TracerPool>();
            var so = new SerializedObject(pool);
            so.FindProperty("material").objectReferenceValue = _tracer;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // Alvos de treino para testar armas antes dos zumbis (M1). Cabeca com WeakPoint.
        private static void BuildTrainingDummies()
        {
            var parent = new GameObject("TrainingDummies").transform;
            var positions = new[] { new Vector3(-2.5f, 0f, -18f), new Vector3(0f, 0f, -16f), new Vector3(2.5f, 0f, -18f) };
            for (var i = 0; i < positions.Length; i++)
            {
                var go = new GameObject($"Dummy_{i + 1}");
                go.transform.SetParent(parent, false);
                go.transform.position = positions[i];

                var body = go.AddComponent<CapsuleCollider>();
                body.height = 1.5f;
                body.radius = 0.4f;
                body.center = new Vector3(0f, 0.75f, 0f);

                // Ponto fraco marcado na altura do tiro (1,2 m), virado para a rua: testa a regra B da decisao D13.
                // O resto do alvo usa a regra A (costas): o alvo olha para a safe room final (+Z).
                var weak = new GameObject("WeakSpot", typeof(BoxCollider), typeof(WeakPoint));
                weak.transform.SetParent(go.transform, false);
                weak.transform.localPosition = new Vector3(0.38f, 1.2f, 0f);
                weak.GetComponent<BoxCollider>().size = new Vector3(0.12f, 0.3f, 0.3f);
                var weakMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(weakMesh.GetComponent<Collider>());
                weakMesh.name = "WeakSpot_Visual";
                weakMesh.transform.SetParent(weak.transform, false);
                weakMesh.transform.localScale = new Vector3(0.12f, 0.3f, 0.3f);
                weakMesh.GetComponent<Renderer>().sharedMaterial = _hazard;

                var visual = new GameObject("Visual");
                visual.transform.SetParent(go.transform, false);
                var mesh = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(mesh.GetComponent<Collider>());
                mesh.transform.SetParent(visual.transform, false);
                mesh.transform.localPosition = new Vector3(0f, 0.9f, 0f);
                mesh.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
                mesh.GetComponent<Renderer>().sharedMaterial = _dummy;
                mesh.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                go.AddComponent<NetworkObject>();
                var dummy = go.AddComponent<TrainingDummy>();
                var so = new SerializedObject(dummy);
                so.FindProperty("visual").objectReferenceValue = visual.transform;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Area de fogo na rua para testar dano, queda e sangramento (M1). Sai quando houver zumbis.
        private static void BuildTestHazard()
        {
            var size = new Vector3(3f, 2f, 3f);
            var center = new Vector3(2.5f, 1f, -30.5f);
            var go = new GameObject("TestHazard_Fire");
            go.transform.position = center;
            go.AddComponent<DamageVolume>().Configure(10f, size, DamageSource.Environment);

            var floor = Block("Visual", go.transform, center + new Vector3(0f, -0.98f, 0f), new Vector3(size.x, 0.04f, size.z), _hazard, false);
            GameObjectUtility.SetStaticEditorFlags(floor, 0);
        }

        // ---------- Controles de toque ----------

        private static void SetupMobileControls()
        {
            // EventSystem unico mora na cena Boot (com a sessao).

            var canvasGo = new GameObject("MobileControls", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            canvasGo.AddComponent<MobileControls>();
            SetupHud();

            // Analogicos flutuantes na parte de baixo de cada metade; botoes acima da area do polegar (teste no celular).
            FloatingStickZone(canvasGo.transform, "LeftStick", new Vector2(0f, 0f), new Vector2(0.5f, 0.62f), new Vector2(260f, 260f), "<Gamepad>/leftStick");
            FloatingStickZone(canvasGo.transform, "RightStick", new Vector2(0.5f, 0f), new Vector2(1f, 0.62f), new Vector2(-260f, 260f), "<Gamepad>/rightStick");
            var right = new Vector2(1f, 0f);
            // Sem botao Atirar (pedido do Fabricio): o tiro é no analogico de mira (inclinar mira e atira; segurar 2 s parado atira).
            // Usar e Empurrar fixos ao lado do analogico direito (descanso em x -260, y 260), à esquerda dele.
            SpriteButton(canvasGo.transform, "Interact", right, new Vector2(-520f, 345f), new Vector2(150f, 150f), "<Gamepad>/buttonSouth", "Btn_Use", "Usar");
            SpriteButton(canvasGo.transform, "Shove", right, new Vector2(-540f, 170f), new Vector2(150f, 150f), "<Gamepad>/rightShoulder", "Btn_Shove", "Empurrar");
            // Armas e arremessavel embaixo no centro (tocar troca/recarrega/joga); itens junto ao HP.
            BuildTouchActionBar(canvasGo.transform);
        }

        // HUD numa canvas propria (sempre visivel; os joysticks so aparecem no celular).
        private static void SetupHud()
        {
            var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            var safe = new GameObject("SafeArea", typeof(RectTransform), typeof(SafeAreaFitter));
            var safeRect = (RectTransform)safe.transform;
            safeRect.SetParent(canvasGo.transform, false);
            safeRect.anchorMin = Vector2.zero;
            safeRect.anchorMax = Vector2.one;
            safeRect.offsetMin = safeRect.offsetMax = Vector2.zero;
            var hud = safe.AddComponent<HudView>();
            SetRef(hud, "font", AssetDatabase.LoadAssetAtPath<Font>(Root + "/UI/Fonts/Roboto-Bold.ttf"));
            SetRef(hud, "panelSprite", HudSprite("Panel_Dark", 24f));
            SetRef(hud, "barBackSprite", HudSprite("Bar_Back", 12f));
            SetRef(hud, "barFillSprite", HudSprite("Bar_Fill", 12f));
            SetRef(hud, "heartIcon", HudSprite("Icon_Heart"));
            SetRef(hud, "bannerDark", HudSprite("Banner_Dark"));
            SetRef(hud, "bannerRed", HudSprite("Banner_Red"));
            SetRef(hud, "targetIcon", HudSprite("Icon_Target"));
            SetRef(hud, "zombieHandIcon", HudSprite("Icon_ZombieHand"));
            SetRef(hud, "bileOverlay", HudSprite("Bile_Overlay"));
            SetRef(hud, "arrowSprite", HudSprite("Arrow_Red"));
        }

        private static void FloatingStickZone(Transform parent, string name, Vector2 zoneMin, Vector2 zoneMax, Vector2 restPosition, string controlPath)
        {
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var zone = new GameObject(name + "_Zone", typeof(RectTransform), typeof(Image));
            zone.transform.SetParent(parent, false);
            var zoneRect = (RectTransform)zone.transform;
            zoneRect.anchorMin = zoneMin;
            zoneRect.anchorMax = zoneMax;
            zoneRect.offsetMin = zoneRect.offsetMax = Vector2.zero;
            zone.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f); // invisivel, só recebe o toque

            var bg = new GameObject(name + "_Area", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(zone.transform, false);
            var bgRect = (RectTransform)bg.transform;
            // Posicao de descanso relativa ao canto de baixo da zona (esquerdo ou direito).
            var corner = new Vector2(restPosition.x < 0f ? 1f : 0f, 0f);
            bgRect.anchorMin = bgRect.anchorMax = corner;
            bgRect.anchoredPosition = restPosition;
            bgRect.sizeDelta = new Vector2(280f, 280f);
            var bgImage = bg.GetComponent<Image>();
            // Os dois analogicos com o mesmo fundo (sem o icone de mira); a bolinha da mira leva o icone de municao.
            var aimStick = controlPath.Contains("rightStick");
            var bgArt = HudSprite("Stick_Move");
            var knobArt = HudSprite(aimStick ? "Stick_Knob_Ammo" : "Stick_Knob");
            bgImage.sprite = bgArt != null ? bgArt : sprite;
            bgImage.color = new Color(1f, 1f, 1f, bgArt != null ? 0.8f : 0.15f);
            bgImage.raycastTarget = false;

            var knob = new GameObject(name, typeof(RectTransform), typeof(Image));
            knob.transform.SetParent(bg.transform, false);
            var knobRect = (RectTransform)knob.transform;
            knobRect.anchorMin = knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.sizeDelta = new Vector2(120f, 120f);
            var knobImage = knob.GetComponent<Image>();
            knobImage.sprite = knobArt != null ? knobArt : sprite;
            knobImage.color = new Color(1f, 1f, 1f, knobArt != null ? 0.9f : 0.45f);
            knobImage.raycastTarget = false;

            var stick = zone.AddComponent<FloatingStick>();
            var so = new SerializedObject(stick);
            so.FindProperty("stickPath").stringValue = controlPath;
            so.FindProperty("background").objectReferenceValue = bgRect;
            so.FindProperty("knob").objectReferenceValue = knobRect;
            so.FindProperty("reportsAimHold").boolValue = controlPath.Contains("rightStick");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Stick(Transform parent, string name, Vector2 anchor, Vector2 position, string controlPath)
        {
            var bgSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            var bg = new GameObject(name + "_Area", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var bgRect = (RectTransform)bg.transform;
            bgRect.anchorMin = bgRect.anchorMax = anchor;
            bgRect.anchoredPosition = position;
            bgRect.sizeDelta = new Vector2(280f, 280f);
            var bgImage = bg.GetComponent<Image>();
            bgImage.sprite = bgSprite;
            bgImage.color = new Color(1f, 1f, 1f, 0.15f);
            bgImage.raycastTarget = false;

            var knob = new GameObject(name, typeof(RectTransform), typeof(Image));
            knob.transform.SetParent(bg.transform, false);
            var knobRect = (RectTransform)knob.transform;
            knobRect.anchorMin = knobRect.anchorMax = new Vector2(0.5f, 0.5f);
            knobRect.anchoredPosition = Vector2.zero;
            knobRect.sizeDelta = new Vector2(130f, 130f);
            var knobImage = knob.GetComponent<Image>();
            knobImage.sprite = bgSprite;
            knobImage.color = new Color(1f, 1f, 1f, 0.45f);

            var stick = knob.AddComponent<OnScreenStick>();
            stick.controlPath = controlPath;
            stick.movementRange = 110f;
        }

        private static void Button(Transform parent, string name, Vector2 anchor, Vector2 position, string controlPath, string label, float size = 150f)
        {
            var sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var go = new GameObject(name + "_Button", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.color = new Color(1f, 1f, 1f, 0.35f);

            var text = new GameObject("Label", typeof(RectTransform), typeof(Text));
            text.transform.SetParent(go.transform, false);
            var textRect = (RectTransform)text.transform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var t = text.GetComponent<Text>();
            t.text = label;
            t.alignment = TextAnchor.MiddleCenter;
            t.fontSize = Mathf.RoundToInt(size * 0.2f);
            t.color = Color.white;
            t.raycastTarget = false;
            t.font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/UI/Fonts/Roboto-Bold.ttf");

            var button = go.AddComponent<OnScreenButton>();
            button.controlPath = controlPath;
            go.AddComponent<TouchButtonFeedback>();
        }

        /// <summary>
        /// NetworkObjects criados numa cena ainda sem caminho ficam com GlobalObjectIdHash = 0 e nao spawnam.
        /// Depois do primeiro save, recalcula (OnValidate do NGO) e salva de novo.
        /// </summary>
        private static void RefreshInSceneNetworkObjects(UnityEngine.SceneManagement.Scene scene) =>
            RefreshInSceneNetworkObjects(scene, ScenePath);

        private static void RefreshInSceneNetworkObjects(UnityEngine.SceneManagement.Scene scene, string path)
        {
            var onValidate = typeof(NetworkObject).GetMethod("OnValidate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            if (onValidate == null)
            {
                Debug.LogWarning("[Dead Route] NetworkObject.OnValidate nao encontrado; confira GlobalObjectIdHash dos objetos de cena.");
                return;
            }

            var any = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var networkObject in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    onValidate.Invoke(networkObject, null);
                    EditorUtility.SetDirty(networkObject);
                    any = true;
                }
            }

            if (!any) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
        }

        private static void BuildBootScene(GameObject playerPrefab)
        {
            var tierPaths = new System.Collections.Generic.List<string>();
            foreach (var created in ProjectSetup.EnsureQualityProfiles()) tierPaths.Add(AssetDatabase.GetAssetPath(created));
            var boot = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Recarrega depois do NewScene (cena nova descarrega instancias sem referencia).
            var tiers = tierPaths.ConvertAll(path => AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(path));
            SetupNetwork(playerPrefab);
            SetupGameRules();

            var audioPath = Root + "/Data/Audio.asset";
            var audioData = AssetDatabase.LoadAssetAtPath<DeadRoute.Data.AudioData>(audioPath);
            if (audioData == null)
            {
                audioData = ScriptableObject.CreateInstance<DeadRoute.Data.AudioData>();
                AssetDatabase.CreateAsset(audioData, audioPath);
                AssetDatabase.SaveAssets();
            }
            var gameAudio = new GameObject("GameAudio").AddComponent<DeadRoute.Audio.GameAudio>();
            var audioSo = new SerializedObject(gameAudio);
            audioSo.FindProperty("data").objectReferenceValue = audioData;
            audioSo.ApplyModifiedPropertiesWithoutUndo();

            var settings = new GameObject("GameSettings").AddComponent<DeadRoute.Core.GameSettings>();
            var settingsSo = new SerializedObject(settings);
            var tierProp = settingsSo.FindProperty("tiers");
            tierProp.arraySize = tiers.Count;
            for (var i = 0; i < tiers.Count; i++) tierProp.GetArrayElementAtIndex(i).objectReferenceValue = tiers[i];
            settingsSo.ApplyModifiedPropertiesWithoutUndo();
            new GameObject("BootLoader").AddComponent<DeadRoute.Core.BootLoader>();
            EditorSceneManager.SaveScene(boot, BootScenePath);
        }

        private static void BuildLobbyScene()
        {
            var lobby = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetupAtmosphere();
            var ground = Block("Ground", null, new Vector3(0f, -0.25f, 0f), new Vector3(30f, 0.5f, 30f), _ground, true);
            GameObjectUtility.SetStaticEditorFlags(ground, 0);
            var cam = Camera.main;
            if (cam != null) cam.transform.SetPositionAndRotation(new Vector3(0f, 12f, -12f), Quaternion.Euler(45f, 0f, 0f));
            // Os jogadores nascem aqui ao entrar na sala (andam enquanto esperam).
            BuildSafeRoomSpawns(Vector3.zero);
            var room = new GameObject("LobbyRoom");
            room.AddComponent<NetworkObject>();
            room.AddComponent<LobbyRoom>();
            EditorSceneManager.SaveScene(lobby, LobbyScenePath);
            RefreshInSceneNetworkObjects(lobby, LobbyScenePath);
        }

        // Fonte do UI Toolkit (o tema proprio nao traz fonte): FontAsset dinamico da Roboto.
        private static void EnsureMenuFont()
        {
            var path = Root + "/UI/Menu/DR_Font.asset";
            var existing = AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>(path);
            if (existing != null && existing.atlasTextures != null && existing.atlasTextures.Length > 0 && existing.atlasTextures[0] != null) return;
            if (existing != null) AssetDatabase.DeleteAsset(path);
            // Roboto (Apache 2.0) dentro do projeto: atlas dinamico funciona no build Android.
            var font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/UI/Fonts/Roboto-Regular.ttf");
            var fontAsset = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(font);
            fontAsset.hideFlags = HideFlags.None;
            fontAsset.name = "DR_Font";
            AssetDatabase.CreateAsset(fontAsset, path);
            if (fontAsset.material != null)
            {
                fontAsset.material.hideFlags = HideFlags.None; // vem como DontSave; precisa salvar junto do asset
                fontAsset.material.name = "DR_Font Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            foreach (var atlas in fontAsset.atlasTextures)
            {
                if (atlas == null) continue;
                atlas.hideFlags = HideFlags.None;
                atlas.name = "DR_Font Atlas";
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
            }
            AssetDatabase.SaveAssets();
            // O USS referencia a fonte pelo caminho: reimporta para resolver a referencia nova.
            AssetDatabase.ImportAsset(Root + "/UI/Menu/Menu.uss", ImportAssetOptions.ForceUpdate);
        }

        private static UnityEngine.UIElements.PanelSettings MenuPanelSettings()
        {
            EnsureMenuFont();
            var path = Root + "/UI/Menu/DR_PanelSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>(Root + "/UI/Menu/DR_Theme.tss");
            settings.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1f;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            return settings;
        }

        // Fluxo da fase: inicio/resultados/proxima fase e safe room final com porta que fecha.
        private static void SetupLevelFlow() => SetupLevelFlow("Fase de teste", new Vector3(0f, 0f, 38f), "");

        // Safe room final em endCenter com a porta virada para -Z (em endCenter.z - 4).
        private static void SetupLevelFlow(string levelName, Vector3 endCenter, string nextScene)
        {
            var flowGo = new GameObject("LevelFlow");
            flowGo.AddComponent<NetworkObject>();
            var flow = flowGo.AddComponent<LevelFlow>();
            var flowSo = new SerializedObject(flow);
            flowSo.FindProperty("levelName").stringValue = levelName;
            flowSo.FindProperty("nextScene").stringValue = nextScene;
            flowSo.ApplyModifiedPropertiesWithoutUndo();

            var endGo = new GameObject("EndSafeRoom");
            endGo.transform.position = endCenter + new Vector3(0f, 1.5f, 0f);
            endGo.AddComponent<NetworkObject>();
            var end = endGo.AddComponent<EndSafeRoom>();
            Barrier(endGo.transform, "EndSafeRoom_Door", endCenter + new Vector3(0f, 0f, -4f), new Vector3(2.4f, 3f, 0.3f), end);
        }

        private static void SetBuildScenes(params string[] paths)
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (var path in paths) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void AddSceneToBuild(string path)
        {
            var scenes = EditorBuildSettings.scenes;
            foreach (var s in scenes)
            {
                if (s.path == path) return;
            }

            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(scenes)
            {
                new EditorBuildSettingsScene(path, true)
            };
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
