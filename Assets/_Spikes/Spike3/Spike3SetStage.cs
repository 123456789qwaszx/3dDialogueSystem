using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace Spikes
{
    /// <summary>
    /// 스파이크 3 — 세트 씬을 Additive로 여닫는 무대 쪽(설계서 계약 1 · set_open).
    /// 규칙:
    ///   · 바라는 세트(Target)는 마지막 요청 하나 — 같은 키면 아무것도 하지 않는다(되감기가 세트를 다시 열지 않는다)
    ///   · 열고 닫기는 한 번에 하나 — 앞의 것이 끝나야 다음을 시작하고, 그사이 더 새 요청이 오면 낡은 요청은 건너뛴다
    ///   · 여는 일은 멈출 수 없다(Unity) — 재생이 멈춰도 끝까지 열고, 그 뒤에 바라는 세트와 다르면 바꾼다
    /// 재생은 Settled가 참이 될 때까지 기다린다.
    /// </summary>
    public sealed class Spike3SetStage : MonoBehaviour
    {
        public string Folder = "Assets/_Spikes/Spike3";
        public float FakeLoadSeconds = 1.0f;   // 무거운 세트 흉내 — 이만큼 활성화를 미룬다

        public string Target { get; private set; }
        public string Loaded { get; private set; }
        public bool Busy { get; private set; }
        public int LoadCount { get; private set; }
        public int UnloadCount { get; private set; }
        public bool Settled => !Busy && Loaded == Target;

        private Scene _scene;
        private int _generation;

        public string PathOf(string key) => $"{Folder}/{key}.unity";

        /// <summary>세트를 바란다 — 같으면 그대로.</summary>
        public void Request(string key)
        {
            if (key == Target)
                return;
            Target = key;
            StartCoroutine(Run(++_generation));
        }

        /// <summary>무대를 닫는다 — 세트도 내린다(호스트가 이야기에서 나갈 때).</summary>
        public void Close()
        {
            if (Target == null && Loaded == null)
                return;
            Target = null;
            StartCoroutine(Run(++_generation));
        }

        private IEnumerator Run(int generation)
        {
            while (Busy)
                yield return null;

            if (generation != _generation || Loaded == Target)
                yield break; // 더 새 요청이 맡는다 · 이미 그 세트

            Busy = true;

            if (_scene.IsValid() && _scene.isLoaded)
            {
                AsyncOperation unload = SceneManager.UnloadSceneAsync(_scene);
                while (unload != null && !unload.isDone)
                    yield return null;
                UnloadCount++;
            }

            _scene = default;
            Loaded = null;

            if (Target != null)
            {
                string key = Target;
                string path = PathOf(key);
#if UNITY_EDITOR
                AsyncOperation load = EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Additive));
#else
                AsyncOperation load = SceneManager.LoadSceneAsync(key, LoadSceneMode.Additive);
#endif
                LoadCount++;
                load.allowSceneActivation = false;
                float waited = 0f;
                while (waited < FakeLoadSeconds)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                load.allowSceneActivation = true;
                while (!load.isDone)
                    yield return null;

                _scene = SceneManager.GetSceneByPath(path);
                Loaded = key;
            }

            Busy = false;

            // 여는 동안 바라는 것이 바뀌었으면 이어서 맞춘다
            if (Loaded != Target)
                StartCoroutine(Run(++_generation));
        }

        /// <summary>지금 열린 세트 씬의 수 — 이 폴더의 씬만 센다.</summary>
        public int CountLoadedSets(out string names)
        {
            int count = 0;
            names = "";
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && s.path.StartsWith(Folder + "/spike3_set_"))
                {
                    count++;
                    names += (names.Length > 0 ? ", " : "") + s.name;
                }
            }
            return count;
        }
    }
}
