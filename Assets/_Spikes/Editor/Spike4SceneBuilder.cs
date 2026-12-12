using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Spikes.EditorTools
{
    /// <summary>
    /// 스파이크 4의 씬 — 인물 둘 · 거리마다 기둥 · 카메라 자리 셋 · Volume 둘.
    ///   Persistent_FocusVolume — 우선순위 100, DOF만(상주 씬의 초점 Volume)
    ///   Set_SetVolume — 우선순위 10, 자기 DOF(Gaussian, 세게)와 채도 낮춤(세트 씬의 분위기 Volume 흉내)
    /// 우리 값이 이기면 흐림은 Bokeh(초점 거리대로)이고 색은 세트 것(채도 낮음)이 남는다.
    /// </summary>
    public static class Spike4SceneBuilder
    {
        private const string Folder = "Assets/_Spikes/Spike4/Generated";
        private const string ScenePath = "Assets/_Spikes/Spike4/Spike4.unity";

        [MenuItem("Spikes/4 초점 씬 만들기")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Directory.CreateDirectory(Folder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(5f, 1f, 5f);

            // 인물 둘 — 서로 마주 본다
            Person("Miti", new Vector3(-0.6f, 0f, 0f));
            Person("Terara", new Vector3(0.6f, 0f, 0f));

            // 거리마다 기둥 — 흐림이 거리대로인지 본다
            for (int i = 0; i < 12; i++)
            {
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pillar.name = $"Pillar_{(i + 1) * 2}m";
                pillar.transform.position = new Vector3(i % 2 == 0 ? -1.6f : 1.6f, 1f, -(i + 1) * 2f);
                pillar.transform.localScale = new Vector3(0.4f, 2f, 0.4f);
            }

            // 카메라 자리 셋(스테이지 기준 — 여기서는 원점)
            var cameras = new GameObject("Stage_Cameras").transform;
            var miti = Point(cameras, "miti.close", new Vector3(0.35f, 1.5f, 1.3f), new Vector3(-0.6f, 1.5f, 0f));
            var two = Point(cameras, "two_shot", new Vector3(0f, 1.5f, 4.0f), new Vector3(0f, 1.2f, 0f));
            var terara = Point(cameras, "terara.close", new Vector3(-0.35f, 1.5f, 1.3f), new Vector3(0.6f, 1.5f, 0f));

            // Volume 둘
            VolumeProfile focusProfile = Profile("Spike4FocusProfile");
            var focusDof = focusProfile.Add<DepthOfField>(true);
            focusDof.mode.value = DepthOfFieldMode.Bokeh;
            AssetDatabase.AddObjectToAsset(focusDof, focusProfile);
            var focusVolume = new GameObject("Persistent_FocusVolume").AddComponent<Volume>();
            focusVolume.isGlobal = true;
            focusVolume.priority = 100f;
            focusVolume.sharedProfile = focusProfile;

            VolumeProfile setProfile = Profile("Spike4SetProfile");
            var setDof = setProfile.Add<DepthOfField>(true);
            setDof.mode.value = DepthOfFieldMode.Gaussian;
            setDof.gaussianStart.value = 1f;
            setDof.gaussianEnd.value = 3f;
            AssetDatabase.AddObjectToAsset(setDof, setProfile);
            var color = setProfile.Add<ColorAdjustments>();
            color.saturation.Override(-70f);
            AssetDatabase.AddObjectToAsset(color, setProfile);
            var setVolume = new GameObject("Set_SetVolume").AddComponent<Volume>();
            setVolume.isGlobal = true;
            setVolume.priority = 10f;
            setVolume.sharedProfile = setProfile;

            var camera = Camera.main;
            var focus = camera.gameObject.AddComponent<Spikes.Spike4Focus>();
            focus.Camera = camera;
            focus.FocusVolume = focusVolume;
            focus.SetVolume = setVolume;
            focus.Points.Add(new Spikes.Spike4CameraPoint { Name = "miti.close", Pose = miti, FocalLength = 70f, FocusDistance = Vector3.Distance(miti.position, new Vector3(-0.6f, 1.5f, 0f)), Aperture = 2f });
            focus.Points.Add(new Spikes.Spike4CameraPoint { Name = "two_shot", Pose = two, FocalLength = 35f, FocusDistance = Vector3.Distance(two.position, new Vector3(0f, 1.2f, 0f)), Aperture = 5.6f });
            focus.Points.Add(new Spikes.Spike4CameraPoint { Name = "terara.close", Pose = terara, FocalLength = 70f, FocusDistance = Vector3.Distance(terara.position, new Vector3(0.6f, 1.5f, 0f)), Aperture = 2f });

            EditorUtility.SetDirty(focusProfile);
            EditorUtility.SetDirty(setProfile);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[Spike4] 씬을 지었다 — " + ScenePath + " · 플레이를 누른다");
        }

        private static void Person(string name, Vector3 at)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = name;
            body.transform.position = at + new Vector3(0f, 0.85f, 0f);
            body.transform.localScale = new Vector3(0.45f, 0.85f, 0.35f);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = name + "_Head";
            head.transform.position = at + new Vector3(0f, 1.5f, 0f);
            head.transform.localScale = Vector3.one * 0.24f;
        }

        private static Transform Point(Transform parent, string name, Vector3 position, Vector3 target)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(target - position, Vector3.up);
            return go.transform;
        }

        private static VolumeProfile Profile(string name)
        {
            string path = $"{Folder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }
    }
}
