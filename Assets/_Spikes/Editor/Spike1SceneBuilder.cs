using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spikes.EditorTools
{
    /// <summary>
    /// 스파이크 1의 씬 — 막대 인형(절차 리그) 하나와 M1 이름의 클립 다섯을 지어 Spike1Player에 끼운다.
    /// 막대 인형은 표준 스켈레톤 이름(파이프라인 명세 1절)을 쓰고 정면은 +Z다. Mixamo 모델로 바꾸려면 씬에서 Animator와 클립을 바꿔 끼운다.
    /// </summary>
    public static class Spike1SceneBuilder
    {
        private const string Folder = "Assets/_Spikes/Spike1/Generated";
        private const string ScenePath = "Assets/_Spikes/Spike1/Spike1.unity";
        private const float Fps = 30f;

        // (이름, 부모, 부모 기준 자리)
        private static readonly (string name, string parent, Vector3 pos)[] Bones =
        {
            ("Root", null, Vector3.zero),
            ("Hips", "Root", new Vector3(0f, 0.95f, 0f)),
            ("Spine", "Hips", new Vector3(0f, 0.12f, 0f)),
            ("Chest", "Spine", new Vector3(0f, 0.18f, 0f)),
            ("Neck", "Chest", new Vector3(0f, 0.22f, 0f)),
            ("Head", "Neck", new Vector3(0f, 0.10f, 0f)),
            ("Shoulder_L", "Chest", new Vector3(0.06f, 0.18f, 0f)),
            ("UpperArm_L", "Shoulder_L", new Vector3(0.12f, 0f, 0f)),
            ("LowerArm_L", "UpperArm_L", new Vector3(0.27f, 0f, 0f)),
            ("Hand_L", "LowerArm_L", new Vector3(0.24f, 0f, 0f)),
            ("Shoulder_R", "Chest", new Vector3(-0.06f, 0.18f, 0f)),
            ("UpperArm_R", "Shoulder_R", new Vector3(-0.12f, 0f, 0f)),
            ("LowerArm_R", "UpperArm_R", new Vector3(-0.27f, 0f, 0f)),
            ("Hand_R", "LowerArm_R", new Vector3(-0.24f, 0f, 0f)),
            ("UpperLeg_L", "Hips", new Vector3(0.10f, -0.04f, 0f)),
            ("LowerLeg_L", "UpperLeg_L", new Vector3(0f, -0.43f, 0f)),
            ("Foot_L", "LowerLeg_L", new Vector3(0f, -0.43f, 0f)),
            ("UpperLeg_R", "Hips", new Vector3(-0.10f, -0.04f, 0f)),
            ("LowerLeg_R", "UpperLeg_R", new Vector3(0f, -0.43f, 0f)),
            ("Foot_R", "LowerLeg_R", new Vector3(0f, -0.43f, 0f)),
        };

        private static readonly string[] Animated =
        {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "Shoulder_L", "UpperArm_L", "LowerArm_L", "Hand_L",
            "Shoulder_R", "UpperArm_R", "LowerArm_R", "Hand_R",
            "UpperLeg_L", "LowerLeg_L", "Foot_L", "UpperLeg_R", "LowerLeg_R", "Foot_R",
        };

        private static float Wave(float t, float period, float phase = 0f) => Mathf.Sin((t / period + phase) * Mathf.PI * 2f);

        // 포즈 — 뼈마다 로컬 오일러(도). 왼팔은 +X로 뻗어 Z− 회전으로 내리고, Y− 회전으로 앞으로 굽힌다. 오른팔은 반대.
        private static Dictionary<string, Vector3> Stand(float t)
        {
            const float p = 2.0f;
            return new Dictionary<string, Vector3>
            {
                ["Chest"] = new(1.5f * Wave(t, p), 0f, 0f),
                ["Head"] = new(0f, 2f * Wave(t, p, 0.25f), 0f),
                ["UpperArm_L"] = new(0f, 0f, -65f + 1.5f * Wave(t, p)),
                ["UpperArm_R"] = new(0f, 0f, 65f - 1.5f * Wave(t, p)),
                ["LowerArm_L"] = new(0f, -10f, 0f),
                ["LowerArm_R"] = new(0f, 10f, 0f),
            };
        }

        private static Dictionary<string, Vector3> Talk(float t)
        {
            const float p = 1.6f;
            return new Dictionary<string, Vector3>
            {
                ["Chest"] = new(2f * Wave(t, p), 4f * Wave(t, p, 0.1f), 0f),
                ["Head"] = new(3f * Wave(t, p / 2f), 0f, 2f * Wave(t, p)),
                ["UpperArm_L"] = new(0f, -10f, -55f + 5f * Wave(t, p)),
                ["UpperArm_R"] = new(0f, 10f, 60f - 3f * Wave(t, p, 0.4f)),
                ["LowerArm_L"] = new(0f, -55f + 15f * Wave(t, p), 0f),
                ["LowerArm_R"] = new(0f, 25f + 8f * Wave(t, p, 0.3f), 0f),
            };
        }

        private static Dictionary<string, Vector3> HandsHip(float t)
        {
            const float p = 2.4f;
            return new Dictionary<string, Vector3>
            {
                ["Chest"] = new(1.5f * Wave(t, p), 0f, 1f * Wave(t, p, 0.3f)),
                ["Head"] = new(-3f, 3f * Wave(t, p, 0.2f), 0f),
                ["UpperArm_L"] = new(0f, 35f, -50f),
                ["UpperArm_R"] = new(0f, -35f, 50f),
                ["LowerArm_L"] = new(0f, -115f, 0f),
                ["LowerArm_R"] = new(0f, 115f, 0f),
            };
        }

        [MenuItem("Spikes/1 결정성 씬 만들기")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Directory.CreateDirectory(Folder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(2f, 1f, 2f);

            var actor = new GameObject("SpikeActor");
            Dictionary<string, Transform> bones = BuildRig(actor.transform);
            var animator = actor.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            AnimationClip stand = Loop("pose_stand_loop", 2.0f, Stand, bones, actor.transform);
            AnimationClip talk = Loop("pose_talk_loop", 1.6f, Talk, bones, actor.transform);
            AnimationClip hip = Loop("pose_hands_hip_loop", 2.4f, HandsHip, bones, actor.transform);
            AnimationClip trans = Once("trans_stand_to_hands_hip", 0.8f, t =>
            {
                float s = Mathf.SmoothStep(0f, 1f, t / 0.8f);
                Dictionary<string, Vector3> a = Stand(0f), b = HandsHip(0f);
                var mixed = new Dictionary<string, Vector3>();
                foreach (string key in Animated)
                {
                    Vector3 from = a.TryGetValue(key, out var va) ? va : Vector3.zero;
                    Vector3 to = b.TryGetValue(key, out var vb) ? vb : Vector3.zero;
                    mixed[key] = Vector3.Lerp(from, to, s);
                }
                return mixed;
            }, bones, actor.transform, Animated);
            AnimationClip nod = Once("gest_nod_add", 0.9f, t =>
            {
                float s = Mathf.Sin(Mathf.Clamp01(t / 0.9f) * Mathf.PI);
                return new Dictionary<string, Vector3> { ["Neck"] = new(8f * s, 0f, 0f), ["Head"] = new(14f * s, 0f, 0f) };
            }, bones, actor.transform, new[] { "Neck", "Head" });
            AnimationUtility.SetAdditiveReferencePose(nod, nod, 0f); // 기준 = 첫 프레임(파이프라인 명세 3절)

            var host = new GameObject("Spike1");
            var player = host.AddComponent<Spikes.Spike1Player>();
            player.Animator = animator;
            player.PoseStand = stand;
            player.PoseTalk = talk;
            player.TransToHandsHip = trans;
            player.PoseHandsHip = hip;
            player.GestNod = nod;

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = new Vector3(0.9f, 1.35f, 2.6f);
                camera.transform.LookAt(new Vector3(0f, 1.05f, 0f));
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Spike1] 씬을 지었다 — " + ScenePath + " · 플레이를 누른다");
        }

        private static Dictionary<string, Transform> BuildRig(Transform owner)
        {
            var map = new Dictionary<string, Transform>();
            foreach (var (name, parent, pos) in Bones)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent == null ? owner : map[parent], false);
                go.transform.localPosition = pos;
                map[name] = go.transform;
            }

            // 보이는 막대 — 뼈에서 자식 뼈까지(클립의 경로에는 들지 않는다)
            foreach (var (name, parent, pos) in Bones)
            {
                if (parent == null || parent == "Root" || pos.magnitude < 0.01f)
                    continue;
                var stick = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(stick.GetComponent<Collider>());
                stick.name = "Vis_" + name;
                stick.transform.SetParent(map[parent], false);
                stick.transform.localPosition = pos * 0.5f;
                stick.transform.localRotation = Quaternion.LookRotation(pos.normalized, Mathf.Abs(pos.normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
                stick.transform.localScale = new Vector3(0.06f, 0.06f, pos.magnitude);
            }

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.name = "Vis_Head";
            head.transform.SetParent(map["Head"], false);
            head.transform.localPosition = new Vector3(0f, 0.11f, 0f);
            head.transform.localScale = Vector3.one * 0.22f;

            var nose = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(nose.GetComponent<Collider>());
            nose.name = "Vis_Nose";
            nose.transform.SetParent(map["Head"], false);
            nose.transform.localPosition = new Vector3(0f, 0.11f, 0.12f);
            nose.transform.localScale = new Vector3(0.04f, 0.04f, 0.06f);
            return map;
        }

        private static AnimationClip Loop(string name, float length, Func<float, Dictionary<string, Vector3>> pose,
            Dictionary<string, Transform> bones, Transform owner)
        {
            AnimationClip clip = Once(name, length, pose, bones, owner, Animated);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>오일러 함수를 30fps로 찍어 회전 곡선으로 — 고른 뼈만, 쓰지 않은 뼈는 0도.</summary>
        private static AnimationClip Once(string name, float length, Func<float, Dictionary<string, Vector3>> pose,
            Dictionary<string, Transform> bones, Transform owner, string[] which)
        {
            var clip = new AnimationClip { name = name, frameRate = Fps, legacy = false };
            int frames = Mathf.RoundToInt(length * Fps);

            foreach (string bone in which)
            {
                var curves = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
                Quaternion previous = Quaternion.identity;

                for (int f = 0; f <= frames; f++)
                {
                    float t = f / Fps;
                    Vector3 euler = pose(t).TryGetValue(bone, out var e) ? e : Vector3.zero;
                    Quaternion q = Quaternion.Euler(euler);
                    if (f > 0 && Quaternion.Dot(previous, q) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    previous = q;
                    curves[0].AddKey(t, q.x);
                    curves[1].AddKey(t, q.y);
                    curves[2].AddKey(t, q.z);
                    curves[3].AddKey(t, q.w);
                }

                string path = AnimationUtility.CalculateTransformPath(bones[bone], owner);
                clip.SetCurve(path, typeof(Transform), "localRotation.x", curves[0]);
                clip.SetCurve(path, typeof(Transform), "localRotation.y", curves[1]);
                clip.SetCurve(path, typeof(Transform), "localRotation.z", curves[2]);
                clip.SetCurve(path, typeof(Transform), "localRotation.w", curves[3]);
            }

            clip.EnsureQuaternionContinuity();
            string assetPath = $"{Folder}/{name}.anim";
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(clip, assetPath);
            return clip;
        }
    }
}
