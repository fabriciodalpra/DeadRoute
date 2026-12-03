using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Personagens Synty (Humanoid) animados com a Universal Animation Library da Quaternius (CC0).
    /// O FBX da UAL (68 MB) fica fora do git: os clipes usados sao copiados para Assets/_Project/Art/Animations/UAL
    /// (vao para o git), entao outra maquina com o Synty consegue gerar os prefabs sem o FBX.
    /// Jogador: correr em 8 direcoes (pernas) + mirar/atirar/recarregar/golpe (tronco, mascara). Zumbi: andar,
    /// correr, atacar, morrer. Armas Synty presas num encaixe na mao direita, uma por categoria.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string UalFbx = "Assets/ThirdParty/Quaternius/UAL/UAL1.fbx";
        private const string UalFolder = "Assets/_Project/Art/Animations/UAL";
        private const string UpperMaskPath = "Assets/_Project/Art/Animations/UpperBody.mask";
        private const string SyntyCharacters = "Assets/Synty/PolygonApocalypse/Prefabs/Characters";
        private const string SyntyGuns = "Assets/Synty/PolygonApocalypse/Prefabs/Weapons";

        private static readonly string[] SyntyPlayerCharacters =
            { "SM_Chr_Soldier_Male_01", "SM_Chr_Mechanic_Female_01", "SM_Chr_Biker_Male_01", "SM_Chr_Scout_Female_01" };

        private static readonly (string clip, string name, bool loop)[] UalClips =
        {
            ("Idle_Loop", "Idle", true), ("Idle_Tired_Loop", "Idle_Tired", true), ("Walk_Loop", "Walk", true),
            ("Jog_Fwd_Loop", "Jog_Fwd", true), ("Jog_Bwd_Loop", "Jog_Bwd", true), ("Jog_Left_Loop", "Jog_Left", true),
            ("Jog_Right_Loop", "Jog_Right", true), ("Jog_Fwd_L_Loop", "Jog_Fwd_L", true), ("Jog_Fwd_R_Loop", "Jog_Fwd_R", true),
            ("Jog_Bwd_L_Loop", "Jog_Bwd_L", true), ("Jog_Bwd_R_Loop", "Jog_Bwd_R", true), ("Sprint_Loop", "Sprint", true),
            ("Pistol_Aim_Neutral", "Aim", true), ("Pistol_Shoot", "Shoot", false), ("Pistol_Reload", "Reload", false),
            ("Sword_Attack", "Swing", false), ("Punch_Cross", "ZombieAttack", true), ("Hit_Chest", "Hit", false),
            ("Death01", "Death", false), ("Death02", "Death_B", false), ("Crawl_Idle_Loop", "Downed", true),
            ("Turn90_L", "Turn_L", true), ("Turn90_R", "Turn_R", true),
            // Acoes (interagir): ajudar aliado ajoelhado, ativar, subir pela corda, bater na porta do armario, pegar item.
            ("Fixing_Kneeling", "Help", true), ("Interact", "Interact", true), ("Climb_Up_Loop", "Climb", true),
            ("Punch_Jab", "Bang", true), ("PickUp_Table", "PickUp", false),
        };

        private static readonly (string category, string prefab)[] SyntyWeaponModels =
        {
            ("Pistol", "Guns/SM_Wep_Pistol_01"), ("HeavyPistol", "Guns/SM_Wep_Revolver_01"), ("Smg", "Guns/SM_Wep_SubMGun_01"),
            ("Shotgun", "Guns/SM_Wep_Shotgun_01"), ("AssaultRifle", "Guns/SM_Wep_AssaultRifle_01"),
            ("PrecisionRifle", "Guns/SM_Wep_SniperRifle_01"), ("Melee", "Melee/SM_Wep_Bat_Wood_01"),
        };

        private static bool HasSyntyCharacters() => AssetDatabase.IsValidFolder(SyntyCharacters) && UalReady();

        private static bool UalReady() =>
            AssetDatabase.LoadAssetAtPath<AnimationClip>($"{UalFolder}/UAL_Idle.anim") != null
            || AssetDatabase.LoadAssetAtPath<GameObject>(UalFbx) != null;

        /// <summary>Copia os clipes usados do FBX da UAL para .anim (com loop e pose travada).</summary>
        private static void ExtractUalClips()
        {
            var sources = new Dictionary<string, AnimationClip>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(UalFbx))
            {
                if (o is AnimationClip c && !c.name.StartsWith("__preview")) sources[ClipAction(c.name)] = c;
            }
            if (sources.Count == 0) return; // sem o FBX: usa os .anim ja extraidos
            ProjectSetup.EnsureFolder(UalFolder);
            foreach (var (clip, name, loop) in UalClips)
            {
                var path = $"{UalFolder}/UAL_{name}.anim";
                if (AssetDatabase.LoadAssetAtPath<AnimationClip>(path) != null) continue;
                if (!sources.TryGetValue(clip, out var src)) { Debug.LogWarning("[Dead Route] UAL sem o clipe " + clip); continue; }
                var copy = new AnimationClip();
                EditorUtility.CopySerialized(src, copy);
                copy.name = "UAL_" + name;
                var settings = AnimationUtility.GetAnimationClipSettings(copy);
                settings.loopTime = loop;
                settings.loopBlendOrientation = true;
                settings.loopBlendPositionY = true;
                settings.loopBlendPositionXZ = true;
                settings.keepOriginalOrientation = true;
                settings.keepOriginalPositionY = true;
                settings.keepOriginalPositionXZ = true;
                AnimationUtility.SetAnimationClipSettings(copy, settings);
                AssetDatabase.CreateAsset(copy, path);
            }
            AssetDatabase.SaveAssets();
        }

        internal static float CrouchHeight = 0.45f;
        private const string CrouchPosePath = "Assets/_Project/Art/Animations/Zombie_Crouch.anim";

        /// <summary>
        /// Pose agachada e encolhida (cabeca baixa, maos no rosto) feita direto nos musculos humanoides: Chorona
        /// chorando e Saltador preparando o pulo. Clipe nosso (nao deriva de pacote), fica no git.
        /// </summary>
        private static AnimationClip CrouchPose()
        {
            var clip = new AnimationClip { name = "Zombie_Crouch" };
            var muscles = new (string, float)[]
            {
                ("Spine Front-Back", 0.9f), ("Chest Front-Back", 0.7f), ("UpperChest Front-Back", 0.5f),
                ("Neck Nod Down-Up", 0.5f), ("Head Nod Down-Up", 0.5f),
                ("Left Upper Leg Front-Back", 1f), ("Right Upper Leg Front-Back", 1f),
                ("Left Upper Leg In-Out", 0.35f), ("Right Upper Leg In-Out", 0.35f),
                ("Left Lower Leg Stretch", -1f), ("Right Lower Leg Stretch", -1f),
                ("Left Foot Up-Down", 0.3f), ("Right Foot Up-Down", 0.3f),
                ("Left Arm Down-Up", -0.1f), ("Right Arm Down-Up", -0.1f),
                ("Left Arm Front-Back", 0.8f), ("Right Arm Front-Back", 0.8f),
                ("Left Forearm Stretch", -1f), ("Right Forearm Stretch", -1f),
                ("Left Hand Down-Up", 0.4f), ("Right Hand Down-Up", 0.4f),
            };
            void Curve(string property, float value) =>
                clip.SetCurve("", typeof(Animator), property, AnimationCurve.Constant(0f, 1f, value));
            // Frente/tras invertido neste avatar (ver ZombieAttacks).
            foreach (var (muscle, value) in muscles) Curve(muscle, muscle.Contains("Front-Back") || muscle.Contains("Nod") ? -value : value);
            Curve("RootT.x", 0f);
            // Mesma convencao dos clipes UAL extraidos: raiz virada 180° (o Visual compensa) e altura do quadril fixa.
            Curve("RootT.y", CrouchHeight);
            Curve("RootT.z", 0f);
            Curve("RootQ.x", 0f);
            Curve("RootQ.y", 1f);
            Curve("RootQ.z", 0f);
            Curve("RootQ.w", 0f);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalOrientation = true;
            settings.keepOriginalPositionY = true;
            settings.heightFromFeet = false;
            settings.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.DeleteAsset(CrouchPosePath);
            AssetDatabase.CreateAsset(clip, CrouchPosePath);
            return clip;
        }

        private static AnimationClip Ual(string name) => AssetDatabase.LoadAssetAtPath<AnimationClip>($"{UalFolder}/UAL_{name}.anim");

        private static AvatarMask UpperBodyMask()
        {
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(UpperMaskPath);
            if (mask != null) return mask;
            mask = new AvatarMask();
            for (var i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var part = (AvatarMaskBodyPart)i;
                var upper = part is AvatarMaskBodyPart.Body or AvatarMaskBodyPart.Head or AvatarMaskBodyPart.LeftArm
                    or AvatarMaskBodyPart.RightArm or AvatarMaskBodyPart.LeftFingers or AvatarMaskBodyPart.RightFingers
                    or AvatarMaskBodyPart.LeftHandIK or AvatarMaskBodyPart.RightHandIK;
                mask.SetHumanoidBodyPartActive(part, upper);
            }
            AssetDatabase.CreateAsset(mask, UpperMaskPath);
            return mask;
        }

        private static void AddParams(AnimatorController c)
        {
            foreach (var (n, t) in new[] { ("Speed", AnimatorControllerParameterType.Float), ("MoveX", AnimatorControllerParameterType.Float),
                         ("MoveZ", AnimatorControllerParameterType.Float), ("Dead", AnimatorControllerParameterType.Bool),
                         ("Downed", AnimatorControllerParameterType.Bool), ("Armed", AnimatorControllerParameterType.Bool),
                         ("Attacking", AnimatorControllerParameterType.Bool), ("Reloading", AnimatorControllerParameterType.Bool),
                         ("Swing", AnimatorControllerParameterType.Trigger), ("Fire", AnimatorControllerParameterType.Trigger),
                         ("Hit", AnimatorControllerParameterType.Trigger), ("Turn", AnimatorControllerParameterType.Float) })
            {
                c.AddParameter(n, t);
            }
        }

        private static AnimatorStateTransition Trans(AnimatorState from, AnimatorState to, float duration, params (AnimatorConditionMode, string)[] conditions)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            foreach (var (mode, p) in conditions) t.AddCondition(mode, 0f, p);
            return t;
        }

        private static AnimatorStateTransition ExitBack(AnimatorState from, AnimatorState to, float exitTime = 0.9f)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = 0.12f;
            return t;
        }

        private static void DeathAndDowned(AnimatorStateMachine sm, AnimatorState move, bool downed, Motion downedMotion = null)
        {
            var death = sm.AddState("Death");
            death.motion = Ual("Death");
            var toDeath = sm.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.canTransitionToSelf = false;
            toDeath.duration = 0.1f;
            Trans(death, move, 0f, (AnimatorConditionMode.IfNot, "Dead"));
            if (!downed) return;
            var down = sm.AddState("Downed");
            down.motion = downedMotion != null ? downedMotion : Ual("Downed");
            var toDown = sm.AddAnyStateTransition(down);
            toDown.AddCondition(AnimatorConditionMode.If, 0f, "Downed");
            toDown.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            toDown.canTransitionToSelf = false;
            toDown.duration = 0.2f;
            Trans(down, move, 0.25f, (AnimatorConditionMode.IfNot, "Downed"));
        }

        /// <summary>Jogador: pernas em 8 direcoes (MoveX/MoveZ locais) + camada do tronco (mira, tiro, recarga, golpe).</summary>
        private static RuntimeAnimatorController BuildHumanoidPlayerController()
        {
            ProjectSetup.EnsureFolder(AnimatorFolder);
            var path = $"{AnimatorFolder}/Humanoid_Player.controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            AddParams(c);
            var sm = c.layers[0].stateMachine;

            var move = c.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendType = BlendTreeType.FreeformDirectional2D;
            tree.blendParameter = "MoveX";
            tree.blendParameterY = "MoveZ";
            tree.AddChild(Ual("Idle"), Vector2.zero);
            tree.AddChild(Ual("Jog_Fwd"), new Vector2(0f, 1f));
            tree.AddChild(Ual("Jog_Bwd"), new Vector2(0f, -1f));
            tree.AddChild(Ual("Jog_Left"), new Vector2(-1f, 0f));
            tree.AddChild(Ual("Jog_Right"), new Vector2(1f, 0f));
            tree.AddChild(Ual("Jog_Fwd_L"), new Vector2(-0.7f, 0.7f));
            tree.AddChild(Ual("Jog_Fwd_R"), new Vector2(0.7f, 0.7f));
            tree.AddChild(Ual("Jog_Bwd_L"), new Vector2(-0.7f, -0.7f));
            tree.AddChild(Ual("Jog_Bwd_R"), new Vector2(0.7f, -0.7f));
            sm.defaultState = move;
            DeathAndDowned(sm, move, true);
            // Acoes de interacao (Action, int replicado pelo PlayerRevive): 1 ajudar, 2 ativar, 3 subir corda, 4 preso.
            c.AddParameter("Action", AnimatorControllerParameterType.Int);
            c.AddParameter("PickUp", AnimatorControllerParameterType.Trigger);
            foreach (var (value, clipName) in new[] { (1, "Help"), (2, "Interact"), (3, "Climb"), (4, "Bang") })
            {
                var clip = Ual(clipName);
                if (clip == null) continue;
                var state = sm.AddState("Action_" + clipName);
                state.motion = clip;
                var enter = sm.AddAnyStateTransition(state);
                enter.AddCondition(AnimatorConditionMode.Equals, value, "Action");
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Downed");
                enter.canTransitionToSelf = false;
                enter.duration = 0.2f;
                var exit = state.AddTransition(move);
                exit.hasExitTime = false;
                exit.duration = 0.2f;
                exit.AddCondition(AnimatorConditionMode.NotEqual, value, "Action");
            }

            // Giro no lugar (parado): passos girando enquanto as pernas alcancam a mira.
            foreach (var (name, sign) in new[] { ("Turn_L", -1f), ("Turn_R", 1f) })
            {
                var turn = sm.AddState(name);
                turn.motion = Ual(name);
                var into = move.AddTransition(turn);
                into.hasExitTime = false;
                into.duration = 0.1f;
                into.AddCondition(sign < 0 ? AnimatorConditionMode.Less : AnimatorConditionMode.Greater, sign * 0.5f, "Turn");
                var back = turn.AddTransition(move);
                back.hasExitTime = false;
                back.duration = 0.15f;
                back.AddCondition(sign < 0 ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, sign * 0.5f, "Turn");
            }

            // Tronco: mascara de cima, sobrescreve as pernas só nos bracos/coluna/cabeca.
            c.AddLayer("UpperBody");
            var layers = c.layers;
            layers[1].avatarMask = UpperBodyMask();
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            c.layers = layers;
            var up = c.layers[1].stateMachine;
            var empty = up.AddState("Empty");
            up.defaultState = empty;
            var aim = up.AddState("Aim");
            aim.motion = Ual("Aim");
            var shoot = up.AddState("Shoot");
            shoot.motion = Ual("Shoot");
            var reload = up.AddState("Reload");
            reload.motion = Ual("Reload");
            var swing = up.AddState("Swing");
            swing.motion = Ual("Swing");
            swing.speed = 1.6f;
            var hit = up.AddState("Hit");
            hit.motion = Ual("Hit");

            Trans(empty, aim, 0.15f, (AnimatorConditionMode.If, "Armed"), (AnimatorConditionMode.IfNot, "Dead"), (AnimatorConditionMode.IfNot, "Downed"))
                .AddCondition(AnimatorConditionMode.Equals, 0f, "Action");
            Trans(aim, empty, 0.15f, (AnimatorConditionMode.IfNot, "Armed"));
            // Durante uma acao o corpo todo anima (bracos tambem): tronco sai da mira.
            Trans(aim, empty, 0.15f).AddCondition(AnimatorConditionMode.Greater, 0f, "Action");
            var pickUpClip = Ual("PickUp");
            if (pickUpClip != null)
            {
                var pick = up.AddState("PickUp");
                pick.motion = pickUpClip;
                Trans(empty, pick, 0.08f, (AnimatorConditionMode.If, "PickUp"));
                Trans(aim, pick, 0.08f, (AnimatorConditionMode.If, "PickUp"));
                ExitBack(pick, empty, 0.85f);
            }
            Trans(aim, empty, 0.1f, (AnimatorConditionMode.If, "Dead"));
            Trans(aim, empty, 0.1f, (AnimatorConditionMode.If, "Downed"));
            Trans(aim, shoot, 0.03f, (AnimatorConditionMode.If, "Fire"));
            Trans(shoot, shoot, 0.02f, (AnimatorConditionMode.If, "Fire")).canTransitionToSelf = true;
            ExitBack(shoot, aim, 0.6f);
            Trans(aim, reload, 0.1f, (AnimatorConditionMode.If, "Reloading"));
            Trans(reload, aim, 0.15f, (AnimatorConditionMode.IfNot, "Reloading"));
            Trans(empty, swing, 0.05f, (AnimatorConditionMode.If, "Swing"));
            Trans(aim, swing, 0.05f, (AnimatorConditionMode.If, "Swing"));
            ExitBack(swing, empty, 0.85f);
            Trans(empty, hit, 0.05f, (AnimatorConditionMode.If, "Hit"), (AnimatorConditionMode.IfNot, "Dead"));
            Trans(aim, hit, 0.05f, (AnimatorConditionMode.If, "Hit"), (AnimatorConditionMode.IfNot, "Dead"));
            ExitBack(hit, empty, 0.8f);

            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return c;
        }

        /// <summary>Zumbi: parado cansado, andar, correr, atacar (encostado), morte.</summary>
        private static RuntimeAnimatorController BuildHumanoidZombieController()
        {
            ProjectSetup.EnsureFolder(AnimatorFolder);
            var path = $"{AnimatorFolder}/Humanoid_Zombie.controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            AddParams(c);
            var sm = c.layers[0].stateMachine;
            var move = c.CreateBlendTreeInController("Move", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Ual("Idle_Tired"), 0f);
            tree.AddChild(Ual("Walk"), 1.3f);
            tree.AddChild(Ual("Jog_Fwd"), 3.5f);
            tree.AddChild(Ual("Sprint"), 6.5f);
            sm.defaultState = move;
            // 4 ataques de zumbi (garra D/E, agarrar e morder, pancada); a variacao é sorteada a cada ataque.
            c.AddParameter("AttackVariant", AnimatorControllerParameterType.Float);
            var attack = c.CreateBlendTreeInController("Attack", out var attackTree, 0);
            attackTree.blendParameter = "AttackVariant";
            attackTree.useAutomaticThresholds = false;
            var attackClips = BuildZombieAttackClips();
            for (var i = 0; i < attackClips.Length; i++) attackTree.AddChild(attackClips[i], i);
            Trans(move, attack, 0.15f, (AnimatorConditionMode.If, "Attacking"));
            Trans(attack, move, 0.15f, (AnimatorConditionMode.IfNot, "Attacking"));
            DeathAndDowned(sm, move, true, CrouchPose()); // "caido" do zumbi = agachado (Chorona chorando, Saltador)
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return c;
        }

        private static RuntimeAnimatorController _humanoidPlayer, _humanoidZombie;

        private static void PrepareHumanoid()
        {
            EnsureSilhouetteFeature();
            ExtractUalClips();
            _humanoidPlayer = BuildHumanoidPlayerController();
            _humanoidZombie = BuildHumanoidZombieController();
        }

        /// <summary>Material Synty do personagem com tinta (leitura dos especiais).</summary>
        private static Material SyntyTint(Material source, string name, Color tint)
        {
            ProjectSetup.EnsureFolder(ArtMaterialFolder);
            var path = $"{ArtMaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            else mat.CopyPropertiesFromMaterial(source);
            mat.SetColor("_BaseColor", tint);
            if (mat.renderQueue == 2450) MakeOpaque(mat); // sem recorte alfa: pesa na GPU do celular
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Animator AddSyntyCharacter(Transform visual, string prefabName, RuntimeAnimatorController controller,
            Color? tint, string tintName, bool shadows, bool active, bool weapons)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SyntyCharacters}/{prefabName}.prefab");
            if (prefab == null) { Debug.LogWarning("[Dead Route] Synty: personagem nao encontrado " + prefabName); return null; }
            var instance = InstantiateArt(prefab, visual);
            instance.name = prefabName;
            instance.transform.localPosition = Vector3.zero;
            // Os personagens Synty olham para -Z (a mao na pose de mira fica atras): gira para a frente do jogo (+Z).
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            instance.transform.localScale = Vector3.one;

            var animator = instance.GetComponent<Animator>();
            if (animator == null) animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            // O prefab Synty traz as malhas de todos os personagens (desligadas): remove as que nao aparecem.
            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.gameObject.activeSelf || !r.enabled) Object.DestroyImmediate(r.gameObject);
            }

            foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (tint.HasValue) r.sharedMaterial = SyntyTint(r.sharedMaterial, tintName, tint.Value);
                r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer smr) smr.quality = SkinQuality.Bone2;
            }
            CombineAttachments(instance, (tintName ?? prefabName) + "_Combined");
            if (weapons)
            {
                AddWeaponSocket(instance, animator);
                // Jogador: silhueta só quando ha cenario entre a camera e ele (CharacterAnimator troca a camada).
            }
            instance.SetActive(active);
            return animator;
        }

        /// <summary>Encaixe na mao direita alinhado com a frente do personagem na pose de mira; uma arma por categoria.</summary>
        private static void AddWeaponSocket(GameObject character, Animator animator)
        {
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) return;
            var aim = Ual("Aim");
            if (aim != null) aim.SampleAnimation(character, 0f);
            var socket = new GameObject("WeaponSocket").transform;
            socket.SetParent(hand, false);
            var front = character.transform.parent != null ? character.transform.parent.forward : -character.transform.forward;
            socket.SetPositionAndRotation(hand.position, Quaternion.LookRotation(front, Vector3.up));
            socket.localPosition += new Vector3(0f, 0f, 0f);
            foreach (var (category, prefabPath) in SyntyWeaponModels)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{SyntyGuns}/{prefabPath}.prefab");
                if (prefab == null) continue;
                var weapon = InstantiateArt(prefab, socket);
                weapon.name = category;
                weapon.transform.localPosition = Vector3.zero;
                weapon.transform.localRotation = category == "Melee" ? Quaternion.Euler(-60f, 0f, 0f) : Quaternion.identity;
                AddMuzzle(weapon);
                foreach (var r in weapon.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                weapon.SetActive(false);
            }
            // Volta a pose de bind (o prefab salva sem pose de animacao).
            animator.Rebind();
        }

        /// <summary>Ponto na ponta do cano (frente dos limites no eixo Z da arma): de onde o traçante sai.</summary>
        private static void AddMuzzle(GameObject weapon)
        {
            var inverse = weapon.transform.worldToLocalMatrix;
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            foreach (var mf in weapon.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var toWeapon = inverse * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = toWeapon.MultiplyPoint3x4(v);
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
            }
            if (max.z <= min.z) return;
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(weapon.transform, false);
            // Cano fica na parte de cima da arma (a coronha/cabo desce): usa o terco superior em Y.
            muzzle.localPosition = new Vector3((min.x + max.x) * 0.5f, Mathf.Lerp(min.y, max.y, 0.7f), max.z);
        }

        private static void ApplySyntyPlayerModels(GameObject root)
        {
            var visual = root.transform.Find("Visual");
            foreach (Transform child in visual)
            {
                if (child.TryGetComponent<Renderer>(out var r)) r.enabled = false;
            }
            var variants = new List<Animator>();
            for (var i = 0; i < SyntyPlayerCharacters.Length; i++)
            {
                var a = AddSyntyCharacter(visual, SyntyPlayerCharacters[i], _humanoidPlayer, null, null, true, i == 0, true);
                if (a != null) variants.Add(a);
            }
            SetVariants(root, variants.ToArray());
            var anim = root.GetComponent<DeadRoute.Presentation.CharacterAnimator>();
            var aso = new SerializedObject(anim);
            aso.FindProperty("occludedLayer").intValue = EnsureLayer(SilhouetteLayerName);
            aso.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Silhueta propria de cada especial deformando os ossos do zumbi Synty (escala nao é animada, entao a
        /// deformacao fica). Escalar um osso escala os filhos; onde precisa, os filhos sao compensados.
        /// </summary>
        private static void ShapeSpecial(Animator animator, string name)
        {
            void Bone(HumanBodyBones bone, float scale)
            {
                var t = animator.GetBoneTransform(bone);
                if (t != null) t.localScale = Vector3.one * scale;
            }
            void Both(HumanBodyBones left, HumanBodyBones right, float scale)
            {
                Bone(left, scale);
                Bone(right, scale);
            }
            switch (name)
            {
                case "Brute": // peito largo, bracos e maos enormes, cabeca pequena
                    Bone(HumanBodyBones.UpperChest, 1.35f);
                    Bone(HumanBodyBones.Neck, 0.72f);
                    Both(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 1.45f);
                    Both(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, 1.15f);
                    Both(HumanBodyBones.LeftHand, HumanBodyBones.RightHand, 1.25f);
                    break;
                case "Bloater": // tronco estufado, cabeca e bracos pequenos
                    Bone(HumanBodyBones.Chest, 1.6f);
                    Bone(HumanBodyBones.Neck, 0.7f);
                    Both(HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, 0.72f);
                    break;
                case "Grabber": // bracos compridos, cabeca pequena
                    Both(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 1.25f);
                    Both(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, 1.25f);
                    Both(HumanBodyBones.LeftHand, HumanBodyBones.RightHand, 1.2f);
                    Bone(HumanBodyBones.Head, 0.88f);
                    break;
                case "Screamer": // magro, cabeca grande
                    Bone(HumanBodyBones.UpperChest, 0.85f);
                    Bone(HumanBodyBones.Neck, 1.25f);
                    Bone(HumanBodyBones.Head, 1.3f);
                    break;
                case "Spitter": // pescoco comprido, cabeca projetada
                    Bone(HumanBodyBones.UpperChest, 0.9f);
                    Bone(HumanBodyBones.Neck, 1.6f);
                    Bone(HumanBodyBones.Head, 0.85f);
                    break;
                case BossName: // gigante blindado
                    Bone(HumanBodyBones.UpperChest, 1.3f);
                    Bone(HumanBodyBones.Neck, 0.78f);
                    Both(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 1.35f);
                    Both(HumanBodyBones.LeftHand, HumanBodyBones.RightHand, 1.3f);
                    break;
                case "Weeper": // magra e alta, bracos e dedos compridos (garras), cabeca baixa
                    Bone(HumanBodyBones.UpperChest, 0.82f);
                    Both(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 1.12f);
                    Both(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, 1.3f);
                    Both(HumanBodyBones.LeftHand, HumanBodyBones.RightHand, 1.55f);
                    Bone(HumanBodyBones.Head, 0.9f);
                    break;
                case "Pouncer": // atletico: coxas fortes, bracos compridos, cabeca pequena
                    Both(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, 1.15f);
                    Both(HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, 1.1f);
                    Both(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, 1.2f);
                    Both(HumanBodyBones.LeftHand, HumanBodyBones.RightHand, 1.25f);
                    Bone(HumanBodyBones.Neck, 0.8f);
                    Bone(HumanBodyBones.Head, 0.85f);
                    break;
                case "Runner": // pernas longas
                    Both(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, 1.08f);
                    Bone(HumanBodyBones.UpperChest, 0.92f);
                    break;
            }
        }

        /// <summary>Carrasco: a placa cinza do greybox vira uma placa de transito usada como escudo no peito.</summary>
        private static void ArmorShield(Transform visual, Animator animator)
        {
            var plate = visual.Find("FrontArmor");
            var chest = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            string path = null;
            foreach (var guid in AssetDatabase.FindAssets("SM_Wep_Sign_Shield_01 t:Prefab", new[] { "Assets/Synty" })) path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
            if (plate == null || chest == null || prefab == null) return;
            if (plate.TryGetComponent<Renderer>(out var cube)) cube.enabled = false;
            // Posiciona na pose em que o zumbi passa mais tempo (parado curvado), para o escudo acompanhar o peito.
            var idle = Ual("Idle_Tired");
            if (idle != null) idle.SampleAnimation(animator.gameObject, 0.3f);
            var shield = InstantiateArt(prefab, null);
            shield.name = "ShieldSign";
            // Face da placa = eixo mais fino do modelo; vira essa face para a frente do jogo.
            var bounds = ModelBounds(prefab);
            var thin = bounds.size.x < bounds.size.y ? (bounds.size.x < bounds.size.z ? Vector3.right : Vector3.forward)
                                                     : (bounds.size.y < bounds.size.z ? Vector3.up : Vector3.forward);
            var faceToForward = Quaternion.FromToRotation(thin, Vector3.forward);
            shield.transform.rotation = Quaternion.LookRotation(visual.forward, Vector3.up) * faceToForward;
            var size = Mathf.Max(Vector3.Scale(bounds.size, Vector3.one - thin).magnitude * 0.7f, 0.01f);
            shield.transform.localScale = Vector3.one * (0.9f / size);
            shield.transform.position = chest.position + visual.forward * 0.4f + Vector3.down * 0.3f;
            shield.transform.SetParent(chest, true);
            animator.Rebind();
            foreach (var r in shield.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static string SyntyEnemy(string name) => name switch
        {
            "Runner" => "SM_Chr_Zombie_Female_01",
            "Brute" => "SM_Chr_Zombie_Male_02",
            "Spitter" => "SM_Chr_Zombie_Female_02",
            "Grabber" => "SM_Chr_Zombie_Male_01",
            "Screamer" => "SM_Chr_Zombie_Female_01",
            "Bloater" => "SM_Chr_Zombie_Male_02",
            "Weeper" => "SM_Chr_Zombie_Female_02",
            "Pouncer" => "SM_Chr_Zombie_Male_01",
            BossName => "SM_Chr_Zombie_Male_02",
            _ => "SM_Chr_Zombie_Male_01",
        };

        private static void ApplySyntyEnemyModel(GameObject root, string name)
        {
            var visual = root.transform.Find("Visual");
            var body = visual.Find("Body");
            if (body != null && body.TryGetComponent<Renderer>(out var r)) r.enabled = false;
            var tint = EnemyTint(name);
            Color? tintOrNull = tint == Color.white ? null : tint;
            var animator = AddSyntyCharacter(visual, SyntyEnemy(name), _humanoidZombie, tintOrNull, "Synty_Zombie_" + name, false, true, false);
            if (animator == null) return;
            ShapeSpecial(animator, name);
            if (name == BossName) ArmorShield(visual, animator);
            // Silhueta vermelha atras de predios: o CharacterAnimator troca para esta camada só quando ha cenario
            // entre a camera e o zumbi (zumbis a vista nao custam desenho extra).
            var enemyLayer = EnsureLayer(EnemySilhouetteLayerName);
            SetVariants(root, new[] { animator });
            var anim = root.GetComponent<DeadRoute.Presentation.CharacterAnimator>();
            var aso = new SerializedObject(anim);
            aso.FindProperty("occludedLayer").intValue = enemyLayer;
            aso.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
