using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Ataques de zumbi feitos nos musculos humanoides (o UAL1 só tem socos, e zumbi nao soca): garra pela direita,
    /// garra pela esquerda, agarrar e morder, pancada com os dois braços. Pernas e raiz vêm do Idle_Tired (postura
    /// curvada); bracos, tronco e cabeca sao chaveados por cima. Clipes nossos (no git), em Art/Animations.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const float AttackLength = 1.1f;

        private static readonly string[] AttackClipNames = { "Zombie_Attack_ClawRight", "Zombie_Attack_ClawLeft", "Zombie_Attack_GrabBite", "Zombie_Attack_Slam" };

        // (musculo, valores nas chaves 0 / 0.35 / 0.55 / 1.1 s): prepara, golpe, recupera, volta.
        private static Dictionary<string, float[]> AttackPose(int variant)
        {
            var d = new Dictionary<string, float[]>();
            void M(string muscle, params float[] v) => d[muscle] = v;
            // Base de zumbi: bracos meio estendidos para a frente.
            M("Left Arm Front-Back", 0.7f, 0.7f, 0.7f, 0.7f);
            M("Right Arm Front-Back", 0.7f, 0.7f, 0.7f, 0.7f);
            M("Left Arm Down-Up", 0.1f, 0.1f, 0.1f, 0.1f);
            M("Right Arm Down-Up", 0.1f, 0.1f, 0.1f, 0.1f);
            M("Left Forearm Stretch", 0.6f, 0.6f, 0.6f, 0.6f);
            M("Right Forearm Stretch", 0.6f, 0.6f, 0.6f, 0.6f);
            M("Spine Front-Back", 0.3f, 0.3f, 0.3f, 0.3f);
            M("Chest Front-Back", 0.2f, 0.2f, 0.2f, 0.2f);
            M("Head Nod Down-Up", 0.2f, 0.2f, 0.2f, 0.2f);
            switch (variant)
            {
                case 0: // garra pela direita: ergue o braço e rasga em diagonal
                    M("Right Arm Down-Up", 0.2f, 0.9f, -0.4f, 0.1f);
                    M("Right Arm Front-Back", 0.7f, 0.2f, 1f, 0.7f);
                    M("Right Forearm Stretch", 0.6f, 0f, 1f, 0.6f);
                    M("Chest Twist Left-Right", 0f, -0.5f, 0.6f, 0f);
                    M("Spine Twist Left-Right", 0f, -0.3f, 0.4f, 0f);
                    M("Spine Front-Back", 0.3f, 0.1f, 0.7f, 0.3f);
                    break;
                case 1: // garra pela esquerda
                    M("Left Arm Down-Up", 0.2f, 0.9f, -0.4f, 0.1f);
                    M("Left Arm Front-Back", 0.7f, 0.2f, 1f, 0.7f);
                    M("Left Forearm Stretch", 0.6f, 0f, 1f, 0.6f);
                    M("Chest Twist Left-Right", 0f, 0.5f, -0.6f, 0f);
                    M("Spine Twist Left-Right", 0f, 0.3f, -0.4f, 0f);
                    M("Spine Front-Back", 0.3f, 0.1f, 0.7f, 0.3f);
                    break;
                case 2: // agarra com os dois braços, puxa e morde
                    M("Left Arm Front-Back", 0.7f, 1f, 0.9f, 0.7f);
                    M("Right Arm Front-Back", 0.7f, 1f, 0.9f, 0.7f);
                    M("Left Arm Down-Up", 0.1f, 0.35f, 0.15f, 0.1f);
                    M("Right Arm Down-Up", 0.1f, 0.35f, 0.15f, 0.1f);
                    M("Left Forearm Stretch", 0.6f, 1f, -0.4f, 0.6f);
                    M("Right Forearm Stretch", 0.6f, 1f, -0.4f, 0.6f);
                    M("Spine Front-Back", 0.3f, 0.2f, 0.8f, 0.3f);
                    M("Chest Front-Back", 0.2f, 0.1f, 0.6f, 0.2f);
                    M("Neck Nod Down-Up", 0f, -0.4f, 0.6f, 0f);
                    M("Head Nod Down-Up", 0.2f, -0.5f, 0.8f, 0.2f);
                    break;
                default: // pancada dupla: ergue os dois braços e desce com tudo
                    M("Left Arm Down-Up", 0.1f, 1f, -0.3f, 0.1f);
                    M("Right Arm Down-Up", 0.1f, 1f, -0.3f, 0.1f);
                    M("Left Arm Front-Back", 0.7f, 0.5f, 1f, 0.7f);
                    M("Right Arm Front-Back", 0.7f, 0.5f, 1f, 0.7f);
                    M("Left Forearm Stretch", 0.6f, 0.1f, 0.9f, 0.6f);
                    M("Right Forearm Stretch", 0.6f, 0.1f, 0.9f, 0.6f);
                    M("Spine Front-Back", 0.3f, -0.3f, 1f, 0.3f);
                    M("Chest Front-Back", 0.2f, -0.3f, 0.8f, 0.2f);
                    break;
            }
            return d;
        }

        private static AnimationClip[] BuildZombieAttackClips()
        {
            var baseClip = Ual("Idle_Tired");
            var times = new[] { 0f, 0.35f, 0.55f, AttackLength };
            var clips = new AnimationClip[AttackClipNames.Length];
            for (var v = 0; v < clips.Length; v++)
            {
                var clip = new AnimationClip { name = AttackClipNames[v] };
                var pose = AttackPose(v);
                // Pernas, raiz e o resto do corpo do Idle_Tired (valor da primeira chave, parado).
                if (baseClip != null)
                {
                    foreach (var binding in AnimationUtility.GetCurveBindings(baseClip))
                    {
                        if (pose.ContainsKey(binding.propertyName)) continue;
                        var value = AnimationUtility.GetEditorCurve(baseClip, binding).Evaluate(0f);
                        AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0f, AttackLength, value));
                    }
                }
                foreach (var (muscle, rawValues) in pose)
                {
                    // Neste avatar (Synty + UAL) frente/tras sai invertido: positivo curva para tras. Valores escritos
                    // no sentido natural (positivo = frente/baixo) e invertidos aqui.
                    var values = (float[])rawValues.Clone();
                    if (muscle.Contains("Front-Back") || muscle.Contains("Nod")) for (var k = 0; k < values.Length; k++) values[k] = -values[k];
                    var keys = new Keyframe[times.Length];
                    for (var k = 0; k < times.Length; k++) keys[k] = new Keyframe(times[k], values[k]);
                    var curve = new AnimationCurve(keys);
                    for (var k = 0; k < keys.Length; k++) AnimationUtility.SetKeyLeftTangentMode(curve, k, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
                }
                var settings = baseClip != null ? AnimationUtility.GetAnimationClipSettings(baseClip) : new AnimationClipSettings();
                settings.loopTime = true;
                settings.stopTime = AttackLength;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                var path = $"Assets/_Project/Art/Animations/{AttackClipNames[v]}.anim";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(clip, path);
                clips[v] = clip;
            }
            return clips;
        }
    }
}
