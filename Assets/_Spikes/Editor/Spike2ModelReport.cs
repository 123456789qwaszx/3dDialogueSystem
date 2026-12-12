using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Spikes.EditorTools
{
    /// <summary>
    /// 스파이크 2 — 모델 보고서. Project 창에서 모델(FBX 또는 프리팹)을 고르고 메뉴를 누르면
    /// Assets/_Spikes/Spike2/Reports/모델이름.txt에 적는다 — 계층 · 스키닝 본 · 바인드 자리 · 블렌드셰이프 · 재질 · 임포트 설정 · 키.
    /// 이 보고서로 표준 스켈레톤 대응표 초안을 만든다(파이프라인 명세 1 · 2절).
    /// </summary>
    public static class Spike2ModelReport
    {
        private const string Folder = "Assets/_Spikes/Spike2/Reports";

        [MenuItem("Spikes/2 모델 보고서 (Project에서 모델을 고른 뒤)")]
        public static void Report()
        {
            var selected = Selection.activeObject as GameObject;
            if (selected == null)
            {
                EditorUtility.DisplayDialog("모델 보고서", "Project 창에서 모델(FBX 또는 프리팹)을 하나 고른다.", "확인");
                return;
            }

            string assetPath = AssetDatabase.GetAssetPath(selected);
            var sb = new StringBuilder();
            sb.AppendLine($"# 모델 보고서 — {selected.name}");
            sb.AppendLine($"자리: {assetPath}");

            if (AssetImporter.GetAtPath(assetPath) is ModelImporter importer)
            {
                sb.AppendLine($"임포트: animationType={importer.animationType} · globalScale={importer.globalScale} · useFileScale={importer.useFileScale} · fileScale={importer.fileScale} · importBlendShapes={importer.importBlendShapes} · avatarSetup={importer.avatarSetup}");
                sb.AppendLine($"애니메이션: importAnimation={importer.importAnimation} · 클립 {importer.defaultClipAnimations.Length}개");
            }

            var root = selected.transform;
            var skinned = selected.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var boneSet = new HashSet<Transform>(skinned.SelectMany(s => s.bones).Where(b => b != null));
            var animator = selected.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.avatar != null)
                sb.AppendLine($"아바타: {animator.avatar.name} · isHuman={animator.avatar.isHuman} · isValid={animator.avatar.isValid}");

            Bounds bounds = default;
            bool hasBounds = false;
            foreach (var r in selected.GetComponentsInChildren<Renderer>(true))
            {
                if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
                else bounds.Encapsulate(r.bounds);
            }
            if (hasBounds)
                sb.AppendLine($"크기(m, 프리팹 상태 그대로): 키 {bounds.size.y:0.000} · 폭 {bounds.size.x:0.000} · 깊이 {bounds.size.z:0.000} · 바닥 y {bounds.min.y:0.000} · 가운데 {bounds.center}");

            sb.AppendLine();
            sb.AppendLine("## 계층 — 깊이 · 이름 · [S]=스키닝 본 · 로컬 자리(m) · 로컬 회전(도)");
            Walk(root, 0, boneSet, sb);

            sb.AppendLine();
            sb.AppendLine($"## 스키닝 메시 {skinned.Length}개");
            foreach (var s in skinned)
            {
                Mesh mesh = s.sharedMesh;
                sb.AppendLine($"- {Path(s.transform, root)} · 본 {s.bones.Length} · rootBone {(s.rootBone ? s.rootBone.name : "-")} · 정점 {(mesh ? mesh.vertexCount : 0)} · 삼각형 {(mesh ? mesh.triangles.Length / 3 : 0)} · 블렌드셰이프 {(mesh ? mesh.blendShapeCount : 0)}");
                foreach (var m in s.sharedMaterials)
                    sb.AppendLine($"    재질 {(m ? m.name : "-")} · 셰이더 {(m && m.shader ? m.shader.name : "-")}");
                if (mesh != null)
                    for (int i = 0; i < mesh.blendShapeCount; i++)
                        sb.AppendLine($"    셰이프 {i:000} {mesh.GetBlendShapeName(i)} · 프레임 {mesh.GetBlendShapeFrameCount(i)}");
            }

            Directory.CreateDirectory(Folder);
            string outPath = $"{Folder}/{selected.name}.txt";
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(outPath);
            Debug.Log($"[Spike2] 보고서를 적었다 — {outPath} · 본 {boneSet.Count} · 스키닝 메시 {skinned.Length}");
        }

        private static void Walk(Transform t, int depth, HashSet<Transform> bones, StringBuilder sb)
        {
            Vector3 p = t.localPosition, r = t.localEulerAngles;
            sb.AppendLine($"{new string(' ', depth * 2)}{t.name}{(bones.Contains(t) ? " [S]" : "")} · ({p.x:0.0000}, {p.y:0.0000}, {p.z:0.0000}) · ({r.x:0.0}, {r.y:0.0}, {r.z:0.0})");
            foreach (Transform child in t)
                Walk(child, depth + 1, bones, sb);
        }

        private static string Path(Transform t, Transform root) =>
            t == root ? t.name : Path(t.parent, root) + "/" + t.name;
    }
}
