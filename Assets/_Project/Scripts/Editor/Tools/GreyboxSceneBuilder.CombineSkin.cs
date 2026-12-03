using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DeadRoute.EditorTools
{
    /// <summary>
    /// Junta as pecas presas nos ossos (cabelo, barba, capacete) na malha do corpo: 1 draw call por personagem
    /// em vez de 3 (orcamento de 150 com 50-70 zumbis). A malha gerada é derivada do Synty: fica em
    /// Assets/_Project/Art/Generated/Synty (fora do git) e é refeita pelo gerador.
    /// </summary>
    internal static partial class GreyboxSceneBuilder
    {
        private const string GeneratedSynty = "Assets/_Project/Art/Generated/Synty";

        private static void CombineAttachments(GameObject character, string meshName)
        {
            SkinnedMeshRenderer body = null;
            foreach (var smr in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (body == null || smr.sharedMesh.vertexCount > body.sharedMesh.vertexCount) body = smr;
            }
            if (body == null) return;
            var attachments = new List<MeshRenderer>();
            var bones = new List<Transform>(body.bones);
            foreach (var mr in character.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr.transform.parent == null) continue;
                if (FindSocketAncestor(mr.transform)) continue; // armas ficam separadas (liga/desliga)
                if (!bones.Contains(mr.transform.parent)) continue;
                if (mr.sharedMaterial != body.sharedMaterial) continue;
                attachments.Add(mr);
            }
            if (attachments.Count == 0) return;

            var src = body.sharedMesh;
            // Malha do pacote sem Read/Write: os vertices vêm vazios e a malha juntada sairia vazia (personagem
            // invisivel). Nao mexemos na importacao do Synty: sem leitura, deixa as pecas separadas.
            if (src.vertexCount == 0 || src.vertices.Length == 0)
            {
                Debug.LogWarning($"[Dead Route] Synty: malha {src.name} sem leitura; pecas do personagem ficam separadas.");
                return;
            }
            foreach (var mr in attachments)
            {
                var m = mr.GetComponent<MeshFilter>().sharedMesh;
                if (m != null && m.vertexCount > 0 && m.vertices.Length == 0) return;
            }
            var vertices = new List<Vector3>(src.vertices);
            var normals = new List<Vector3>(src.normals);
            var uvs = new List<Vector2>(src.uv);
            var weights = new List<BoneWeight>(src.boneWeights);
            var triangles = new List<int>(src.GetTriangles(0));
            var bindposes = src.bindposes;

            foreach (var mr in attachments)
            {
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                if (mesh == null) continue;
                var boneIndex = bones.IndexOf(mr.transform.parent);
                // Espaco da malha do corpo na pose de bind: inverso do bindpose do osso * (osso <- peca).
                var toMesh = bindposes[boneIndex].inverse * Matrix4x4.TRS(mr.transform.localPosition, mr.transform.localRotation, mr.transform.localScale);
                var offset = vertices.Count;
                var mv = mesh.vertices;
                var mn = mesh.normals;
                var mu = mesh.uv;
                for (var i = 0; i < mv.Length; i++)
                {
                    vertices.Add(toMesh.MultiplyPoint3x4(mv[i]));
                    normals.Add(i < mn.Length ? toMesh.MultiplyVector(mn[i]).normalized : Vector3.up);
                    uvs.Add(i < mu.Length ? mu[i] : Vector2.zero);
                    weights.Add(new BoneWeight { boneIndex0 = boneIndex, weight0 = 1f });
                }
                foreach (var t in mesh.triangles) triangles.Add(t + offset);
            }

            var combined = new Mesh { name = meshName };
            if (vertices.Count > 65535) combined.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            combined.SetVertices(vertices);
            combined.SetNormals(normals);
            combined.SetUVs(0, uvs);
            combined.boneWeights = weights.ToArray();
            combined.bindposes = bindposes;
            combined.SetTriangles(triangles, 0);
            combined.RecalculateBounds();

            ProjectSetup.EnsureFolder(GeneratedSynty);
            var path = $"{GeneratedSynty}/{meshName}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(combined, path);
            body.sharedMesh = combined;
            body.localBounds = combined.bounds;
            foreach (var mr in attachments) Object.DestroyImmediate(mr.gameObject);
        }

        private static bool FindSocketAncestor(Transform t)
        {
            for (var p = t; p != null; p = p.parent) if (p.name == "WeaponSocket") return true;
            return false;
        }
    }
}
