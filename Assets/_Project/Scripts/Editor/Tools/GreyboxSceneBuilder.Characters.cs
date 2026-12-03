using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Personagens e zumbis da Quaternius (CC0) no filho Visual dos prefabs: loop nos clipes, um Animator Controller
    /// por modelo (andar/correr pela velocidade, armado, golpe, ataque, caido, morte) e materiais tingidos por especial.
    /// Sem a pasta, os prefabs ficam no greybox.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string QuaterniusRoot = "Assets/ThirdParty/Quaternius/ZombieApocalypse";
        private const string AnimatorFolder = "Assets/_Project/Art/Animators";
        private const string ArtMaterialFolder = "Assets/_Project/Art/Materials";
        private static readonly string[] PlayerCharacters = { "Characters_Matt", "Characters_Lis", "Characters_Sam", "Characters_Shaun" };

        private static bool HasQuaternius() => AssetDatabase.IsValidFolder(QuaterniusRoot);

        private static string CharacterPath(string model) => $"{QuaterniusRoot}/Characters/{model}.fbx";

        /// <summary>Clipes de ciclo em loop; sem cameras/luzes. Reimporta só se mudou.</summary>
        private static void ConfigureCharacterImport(string model)
        {
            var path = CharacterPath(model);
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer) return;
            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            var changed = importer.importCameras || importer.importLights || importer.animationType != ModelImporterAnimationType.Generic
                          || !importer.generateMeshLods;
            // Niveis de detalhe automaticos (Unity 6 Mesh LOD): na camera de cima o zumbi é pequeno e usa menos triangulos.
            importer.generateMeshLods = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            foreach (var clip in clips)
            {
                var action = ClipAction(clip.name);
                var loop = action.StartsWith("Idle") || action.StartsWith("Walk") || action.StartsWith("Run") || action == "Crawl" || action == "Duck";
                if (clip.loopTime != loop) { clip.loopTime = loop; changed = true; }
            }
            if (!changed && importer.clipAnimations.Length > 0) return;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        private static string ClipAction(string clipName)
        {
            var bar = clipName.LastIndexOf('|');
            return bar >= 0 ? clipName.Substring(bar + 1) : clipName;
        }

        private static Dictionary<string, AnimationClip> Clips(string model)
        {
            var map = new Dictionary<string, AnimationClip>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(CharacterPath(model)))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview") && c.name.StartsWith("CharacterArmature|")) map[ClipAction(c.name)] = c;
            }
            return map;
        }

        private static AnimationClip Pick(Dictionary<string, AnimationClip> clips, params string[] names)
        {
            foreach (var n in names) if (clips.TryGetValue(n, out var c)) return c;
            return null;
        }

        /// <summary>Controller do modelo: Move (Idle/Walk/Run), MoveGun, Swing, Attack, Downed, Death.</summary>
        private static RuntimeAnimatorController BuildCharacterController(string model, bool player)
        {
            ProjectSetup.EnsureFolder(AnimatorFolder);
            var path = $"{AnimatorFolder}/{model}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Downed", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Armed", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attacking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Swing", AnimatorControllerParameterType.Trigger);

            var clips = Clips(model);
            var sm = controller.layers[0].stateMachine;

            var move = Locomotion(controller, sm, "Move", Pick(clips, "Idle"), Pick(clips, "Walk"), Pick(clips, "Run", "Run_Arms"));
            sm.defaultState = move;

            var death = sm.AddState("Death");
            death.motion = Pick(clips, "Death");
            var toDeath = sm.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.canTransitionToSelf = false;
            toDeath.duration = 0.1f;
            var revive = death.AddTransition(move);
            revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            revive.duration = 0f;

            if (player)
            {
                var moveGun = Locomotion(controller, sm, "MoveGun", Pick(clips, "Idle_Gun", "Idle"), Pick(clips, "Walk_Gun", "Walk"), Pick(clips, "Run_Gun", "Run"));
                Link(move, moveGun, "Armed", true);
                Link(moveGun, move, "Armed", false);
                sm.defaultState = moveGun;

                var swing = sm.AddState("Swing");
                swing.motion = Pick(clips, "Slash", "Punch");
                foreach (var from in new[] { move, moveGun })
                {
                    var t = from.AddTransition(swing);
                    t.AddCondition(AnimatorConditionMode.If, 0f, "Swing");
                    t.duration = 0.05f;
                    t.hasExitTime = false;
                }
                var back = swing.AddTransition(move);
                back.hasExitTime = true;
                back.exitTime = 0.85f;
                back.duration = 0.1f;

                var downed = sm.AddState("Downed");
                downed.motion = Pick(clips, "Duck", "Idle");
                var toDowned = sm.AddAnyStateTransition(downed);
                toDowned.AddCondition(AnimatorConditionMode.If, 0f, "Downed");
                toDowned.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                toDowned.canTransitionToSelf = false;
                toDowned.duration = 0.15f;
                var up = downed.AddTransition(moveGun);
                up.AddCondition(AnimatorConditionMode.IfNot, 0f, "Downed");
                up.duration = 0.2f;
            }
            else
            {
                var attack = sm.AddState("Attack");
                attack.motion = Pick(clips, "Idle_Attack", "Run_Arms_Attack", "Run_Attack", "Punch", "Idle");
                Link(move, attack, "Attacking", true);
                Link(attack, move, "Attacking", false);
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static AnimatorState Locomotion(AnimatorController controller, AnimatorStateMachine sm, string name, AnimationClip idle, AnimationClip walk, AnimationClip run)
        {
            var state = controller.CreateBlendTreeInController(name, out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            if (idle != null) tree.AddChild(idle, 0f);
            if (walk != null) tree.AddChild(walk, 1.4f);
            if (run != null) tree.AddChild(run, 4f);
            // CreateBlendTreeInController adiciona na camada; garante que esta na maquina pedida.
            return state;
        }

        private static void Link(AnimatorState from, AnimatorState to, string parameter, bool value)
        {
            var t = from.AddTransition(to);
            t.AddCondition(value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, parameter);
            t.hasExitTime = false;
            t.duration = 0.15f;
        }

        /// <summary>Material do atlas da Quaternius com tinta (silhueta e leitura dos especiais).</summary>
        private static Material AtlasMaterial(string name, Color tint)
        {
            ProjectSetup.EnsureFolder(ArtMaterialFolder);
            var path = $"{ArtMaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{QuaterniusRoot}/Textures/Zombie_Atlas.png"));
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Instancia o modelo no Visual, com Animator e controller, escalado para a altura pedida (em pe, no Idle).
        /// </summary>
        private static Animator AddCharacterModel(Transform visual, string model, float height, Material material, bool shadows, bool active = true)
        {
            ConfigureCharacterImport(model);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPath(model));
            if (prefab == null) return null;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = model;
            instance.transform.SetParent(visual, false);

            var idle = Pick(Clips(model), "Idle");
            var standing = 1.4f;
            if (idle != null)
            {
                idle.SampleAnimation(instance, 0f);
                standing = StandingHeight(instance, model);
            }
            var k = height / Mathf.Max(0.3f, standing);
            instance.transform.localScale = Vector3.one * k;
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = BuildOrGetController(model, model.StartsWith("Characters"));
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (material != null) r.sharedMaterial = material;
                r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.quality = SkinQuality.Bone2;
            }
            instance.SetActive(active);
            return animator;
        }

        private static readonly Dictionary<string, RuntimeAnimatorController> ControllerCache = new();

        private static RuntimeAnimatorController BuildOrGetController(string model, bool player)
        {
            if (ControllerCache.TryGetValue(model, out var c) && c != null) return c;
            c = BuildCharacterController(model, player);
            ControllerCache[model] = c;
            return c;
        }

        private static float StandingHeight(GameObject instance, string model)
        {
            var max = 0f;
            foreach (var r in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // Personagens trazem armas na mao: mede só o corpo (nome do personagem).
                if (model.StartsWith("Characters") && !model.EndsWith(r.name)) continue;
                var mesh = new Mesh();
                r.BakeMesh(mesh, true);
                var b = GeometryUtility.CalculateBounds(mesh.vertices, r.transform.localToWorldMatrix);
                max = Mathf.Max(max, b.max.y - instance.transform.position.y);
                Object.DestroyImmediate(mesh);
            }
            return max;
        }

        private static void SetVariants(GameObject root, Animator[] variants)
        {
            var anim = root.GetComponent<DeadRoute.Presentation.CharacterAnimator>();
            if (anim == null) anim = root.AddComponent<DeadRoute.Presentation.CharacterAnimator>();
            var so = new SerializedObject(anim);
            var prop = so.FindProperty("variants");
            prop.arraySize = variants.Length;
            for (var i = 0; i < variants.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = variants[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Jogador: 4 aparencias (uma por id), capsula do greybox escondida.</summary>
        private static void ApplyPlayerModels(GameObject root)
        {
            if (HasSyntyCharacters())
            {
                if (_humanoidPlayer == null) PrepareHumanoid();
                ApplySyntyPlayerModels(root);
                return;
            }
            if (!HasQuaternius()) return;
            var visual = root.transform.Find("Visual");
            foreach (Transform child in visual)
            {
                if (child.TryGetComponent<Renderer>(out var r)) r.enabled = false;
            }
            var variants = new List<Animator>();
            for (var i = 0; i < PlayerCharacters.Length; i++)
            {
                var a = AddCharacterModel(visual, PlayerCharacters[i], 1.8f, null, true, i == 0);
                if (a != null) variants.Add(a);
            }
            SetVariants(root, variants.ToArray());
        }

        /// <summary>Zumbi/especial: troca a malha cinza pelo modelo (escala do Visual dá a silhueta).</summary>
        private static void ApplyEnemyModel(GameObject root, string model, Color tint, string materialName)
        {
            if (HasSyntyCharacters())
            {
                if (_humanoidZombie == null) PrepareHumanoid();
                ApplySyntyEnemyModel(root, materialName.Replace("Zombie_", ""));
                return;
            }
            if (!HasQuaternius()) return;
            var visual = root.transform.Find("Visual");
            var body = visual.Find("Body");
            if (body != null && body.TryGetComponent<Renderer>(out var r)) r.enabled = false;
            var animator = AddCharacterModel(visual, model, 1.8f, AtlasMaterial(materialName, tint), false);
            if (animator == null) return;
            // Palpebra é uma malha separada: -1 draw call por zumbi comum (o mais numeroso na horda).
            foreach (var part in animator.GetComponentsInChildren<Renderer>(true))
            {
                if (part.name == "Eyelid") part.enabled = false;
            }
            SetVariants(root, new[] { animator });
        }

        private static string EnemyModel(string name) => name switch
        {
            "Runner" => "Zombie_Ribcage",
            "Brute" or "Bloater" or BossName => "Zombie_Chubby",
            "Grabber" => "Zombie_Arm",
            "Screamer" => "Zombie_Ribcage",
            _ => "Zombie_Basic",
        };

        private static Color EnemyTint(string name) => name switch
        {
            "Brute" => new Color(1f, 0.75f, 0.7f),
            "Spitter" => new Color(0.7f, 1f, 0.55f),
            "Grabber" => new Color(0.85f, 0.8f, 1f),
            "Screamer" => new Color(0.85f, 0.55f, 1f),
            "Bloater" => new Color(1f, 1f, 0.6f),
            "Weeper" => new Color(0.92f, 0.92f, 1f),
            "Pouncer" => new Color(0.55f, 0.6f, 0.8f),
            BossName => new Color(0.6f, 0.5f, 0.5f),
            _ => Color.white,
        };
    }
}
