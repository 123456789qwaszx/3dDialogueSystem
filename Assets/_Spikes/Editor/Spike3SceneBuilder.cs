using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Spikes.EditorTools
{
    /// <summary>
    /// 스파이크 3의 씬 셋 — 상주 씬(Spike3: 카메라 · 빛 · 무대 · 가짜 재생)과 세트 씬 둘(spike3_set_a · spike3_set_b, 카메라 없음).
    /// 세트 키 = 씬 이름(파이프라인 명세 6절). 플레이 중에는 에디터 전용 경로 로드를 써서 빌드 설정을 건드리지 않는다.
    /// </summary>
    public static class Spike3SceneBuilder
    {
        private const string Folder = "Assets/_Spikes/Spike3";

        [MenuItem("Spikes/3 세트 대기 씬 만들기")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Directory.CreateDirectory(Folder + "/Generated");
            BuildSet("spike3_set_a", new Color(0.35f, 0.6f, 0.35f), PrimitiveType.Cube);
            BuildSet("spike3_set_b", new Color(0.6f, 0.45f, 0.3f), PrimitiveType.Sphere);

            Scene main = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            Camera camera = Camera.main;
            camera.transform.position = new Vector3(0f, 4f, 9f);
            camera.transform.LookAt(Vector3.zero);

            var host = new GameObject("Spike3");
            var stage = host.AddComponent<Spikes.Spike3SetStage>();
            stage.Folder = Folder;
            host.AddComponent<Spikes.Spike3Playback>().Stage = stage;

            EditorSceneManager.SaveScene(main, Folder + "/Spike3.unity");
            Debug.Log("[Spike3] 씬을 지었다 — " + Folder + "/Spike3.unity · 플레이를 누른다");
        }

        private static void BuildSet(string key, Color color, PrimitiveType prop)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            string materialPath = $"{Folder}/Generated/{key}.mat";
            AssetDatabase.DeleteAsset(materialPath);
            AssetDatabase.CreateAsset(material, materialPath);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = key + "_Ground";
            ground.GetComponent<Renderer>().sharedMaterial = material;

            for (int i = 0; i < 5; i++)
            {
                var p = GameObject.CreatePrimitive(prop);
                p.name = $"{key}_Prop{i}";
                p.transform.position = new Vector3(-4f + i * 2f, 0.5f + i * 0.3f, -2f);
                p.GetComponent<Renderer>().sharedMaterial = material;
            }

            EditorSceneManager.SaveScene(scene, $"{Folder}/{key}.unity");
        }
    }
}
