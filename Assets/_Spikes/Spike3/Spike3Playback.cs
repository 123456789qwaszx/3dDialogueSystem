using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Spikes
{
    /// <summary>
    /// 스파이크 3 — 세트를 여는 동안의 대기(설계서 9절).
    /// 가짜 재생 루프: 장면 둘(A · B), 장면 머리 줄에 set_open. 되감기는 runtime처럼 재생 단위(장면)의 루트부터 압축으로 다시 달린다 —
    /// 압축 중에도 set_open은 연다(ExecuteEvenIfSkipping). 줄은 세트가 다 열려야 화면에 선다(WaitForCompletion).
    /// 「시나리오 시험」이 여는 중 정지 · 여는 중 되감기 · 같은 세트 다시 · 빠르게 바꾸기 · 여는 중 닫기를 돌리고 판정한다.
    /// </summary>
    public sealed class Spike3Playback : MonoBehaviour
    {
        public Spike3SetStage Stage;

        private readonly (string setOpen, string text)[] _lines =
        {
            ("spike3_set_a", "A1"), (null, "A2"), (null, "A3"),
            ("spike3_set_b", "B1"), (null, "B2"), (null, "B3"),
        };

        private int _line = -1;          // 화면에 선 줄
        private bool _running;
        private Coroutine _run;
        private string _status = "-";
        private string _report = "시나리오 시험을 누르면 결과가 여기 나온다";

        private int RootOf(int line)
        {
            for (int i = line; i >= 0; i--)
                if (_lines[i].setOpen != null)
                    return i;
            return 0;
        }

        /// <summary>그 줄부터 — 단위 루트에서 압축으로 달려 와서 그 줄을 세운다.</summary>
        public void PlayFrom(int target)
        {
            Stop();
            _run = StartCoroutine(Run(Mathf.Clamp(target, 0, _lines.Length - 1)));
        }

        public void Stop()
        {
            if (_run != null)
                StopCoroutine(_run);
            _run = null;
            _running = false;
        }

        private IEnumerator Run(int target)
        {
            _running = true;
            _line = -1;
            int root = RootOf(target);

            for (int i = root; i <= target; i++)
            {
                if (_lines[i].setOpen != null)
                {
                    Stage.Request(_lines[i].setOpen);
                    _status = $"세트 여는 중 — {_lines[i].setOpen}{(i < target ? " (압축)" : "")}";
                    while (!Stage.Settled)
                        yield return null;
                }
            }

            _line = target;
            _status = $"줄 {_lines[target].text} — 세트 {Stage.Loaded}";
            _running = false;
        }

        // ── 시나리오 시험 ────────────────────────────────────────────────────

        private IEnumerator Scenarios()
        {
            var sb = new StringBuilder();
            int pass = 0, total = 0;

            void Check(string name, bool ok, string detail)
            {
                total++;
                if (ok) pass++;
                sb.AppendLine($"{(ok ? "통과" : "실패")} — {name} · {detail}");
            }

            IEnumerator Settle()
            {
                while (_running || !Stage.Settled)
                    yield return null;
                yield return null;
            }

            string State()
            {
                int n = Stage.CountLoadedSets(out string names);
                return $"열린 세트 {n}개({names}) · 줄 {(_line >= 0 ? _lines[_line].text : "-")}";
            }

            bool Only(string set) => Stage.CountLoadedSets(out string names) == 1 && names == set;

            // 0 처음 — 깨끗하게
            Stop();
            Stage.Close();
            yield return Settle();

            // 1 처음부터
            PlayFrom(0);
            yield return Settle();
            Check("처음부터", Only("spike3_set_a") && _line == 0, State());

            // 2 같은 세트 다시 — 장면 A 안의 되감기는 세트를 다시 열지 않는다
            PlayFrom(2);
            yield return Settle();
            int loads = Stage.LoadCount;
            PlayFrom(1);
            yield return Settle();
            Check("같은 세트 다시(되감기)", Only("spike3_set_a") && Stage.LoadCount == loads && _line == 1, State() + $" · 연 횟수 그대로 {Stage.LoadCount == loads}");

            // 3 여는 중 되감기 — B를 여는 동안 A3으로 되감는다
            PlayFrom(3);
            yield return new WaitForSecondsRealtime(Stage.FakeLoadSeconds * 0.4f);
            PlayFrom(2);
            yield return Settle();
            Check("여는 중 되감기", Only("spike3_set_a") && _line == 2, State());

            // 4 여는 중 정지 — B를 여는 동안 재생을 멈춘다
            PlayFrom(3);
            yield return new WaitForSecondsRealtime(Stage.FakeLoadSeconds * 0.4f);
            Stop();
            while (!Stage.Settled)
                yield return null;
            yield return null;
            Check("여는 중 정지", Only("spike3_set_b") && !_running, State() + " · 세트는 끝까지 열려 하나만 남는다");

            // 5 다시 단 화면 — 정지 뒤 같은 줄로 다시 달리면 세트를 다시 열지 않고 같은 화면
            loads = Stage.LoadCount;
            PlayFrom(3);
            yield return Settle();
            Check("정지 뒤 다시 달리기", Only("spike3_set_b") && _line == 3 && Stage.LoadCount == loads, State());

            // 6 빠르게 바꾸기 — 한 프레임에 A · B · A · B
            PlayFrom(0);
            PlayFrom(3);
            PlayFrom(0);
            PlayFrom(3);
            yield return Settle();
            Check("빠르게 바꾸기", Only("spike3_set_b") && _line == 3, State());

            // 7 여는 중 닫기 — 이야기에서 나간다
            PlayFrom(0);
            yield return new WaitForSecondsRealtime(Stage.FakeLoadSeconds * 0.4f);
            Stop();
            Stage.Close();
            while (!Stage.Settled)
                yield return null;
            yield return null;
            Check("여는 중 닫기", Stage.CountLoadedSets(out _) == 0, State());

            sb.Insert(0, $"시나리오 {pass}/{total} 통과 · 연 횟수 {Stage.LoadCount} · 내린 횟수 {Stage.UnloadCount}\n");
            _report = sb.ToString();
            Debug.Log("[Spike3] " + _report);
        }

        // ── 화면 ─────────────────────────────────────────────────────────────

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(10, 10, 560, Screen.height - 20), GUI.skin.box);
            GUILayout.Label($"스파이크 3 — {_status}");
            GUILayout.Label($"바라는 세트 {Stage.Target ?? "-"} · 열린 세트 {Stage.Loaded ?? "-"} · {(Stage.Busy ? "여는 중" : "쉼")}");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("처음부터")) PlayFrom(0);
            if (GUILayout.Button("다음 줄")) PlayFrom(_line + 1);
            if (GUILayout.Button("한 줄 되감기")) PlayFrom(_line - 1);
            if (GUILayout.Button("정지")) Stop();
            if (GUILayout.Button("닫기")) { Stop(); Stage.Close(); }
            GUILayout.EndHorizontal();

            if (GUILayout.Button("시나리오 시험")) StartCoroutine(Scenarios());
            GUILayout.Label(_report);
            GUILayout.EndArea();
        }
    }
}
