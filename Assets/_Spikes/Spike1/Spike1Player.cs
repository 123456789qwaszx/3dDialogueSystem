using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Spikes
{
    /// <summary>
    /// 스파이크 1 — 수동 평가의 결정성(설계서 9절).
    ///   질문 1: 순서대로 온 N줄의 화면 = N줄로 바로 시크한 화면인가(줄 머리 블렌드가 끝난 뒤)
    ///   질문 2: 줄마다 포즈 루프 위상을 0으로 돌릴 때 0.2초 블렌드로 튐이 안 보이나(눈)
    ///   질문 3: Additive 몸짓이 기준 포즈(첫 프레임)에서의 차이로만 얹히나(눈)
    /// 메뉴 Spikes/1 결정성 씬 만들기가 절차 리그와 클립으로 이 씬을 짓는다. Mixamo 모델로 하려면 animator와 클립 다섯을 바꿔 끼운다.
    /// </summary>
    public sealed class Spike1Player : MonoBehaviour
    {
        [Header("배우")]
        public Animator Animator;

        [Header("클립 — 파이프라인 명세 4절의 M1 이름")]
        public AnimationClip PoseStand;      // pose_stand_loop
        public AnimationClip PoseTalk;       // pose_talk_loop
        public AnimationClip TransToHandsHip; // trans_stand_to_hands_hip
        public AnimationClip PoseHandsHip;   // pose_hands_hip_loop
        public AnimationClip GestNod;        // gest_nod_add

        [Header("재생")]
        public int Seed = 1213;
        public int LineCount = 12;
        public float BlendSeconds = 0.2f;
        public bool ContinuePhase;           // 끄면 결정한 규칙(줄마다 위상 0)
        public bool AutoAdvance = true;
        public float Rate = 1f;              // 재생 시계의 배율(느린 배속 0.5 · 0.25)

        [Header("시험")]
        public int Trials = 30;
        public float[] ProbeTimes = { 0.25f, 0.5f, 1.0f, 1.7f, 3.3f };

        private SpikeActorGraph _actor;
        private List<(SpikeLineMotion motion, float hold)> _script;
        private int _line;
        private float _lineTime;
        private Transform[] _bones;
        private string _report = "결정성 시험을 누르면 결과가 여기 나온다";
        private readonly List<float> _frameMs = new();

        private void OnEnable()
        {
            if (Animator == null)
            {
                _report = "Animator가 비었다 — 메뉴 Spikes/1 결정성 씬 만들기로 다시 짓는다";
                enabled = false;
                return;
            }

            Animator.applyRootMotion = false;
            Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (Animator.avatar == null)
                Animator.avatar = AvatarBuilder.BuildGenericAvatar(Animator.gameObject, "");

            _bones = Animator.GetComponentsInChildren<Transform>();
            _actor = new SpikeActorGraph(Animator);
            _script = MakeScript(new System.Random(Seed), LineCount);
            StartFrom(0, seek: true);
        }

        private void OnDisable() => _actor?.Destroy();

        // ── 대본 ─────────────────────────────────────────────────────────────

        /// <summary>무작위 줄 — act 없는 줄 · 포즈 바꾸기 · 전환 · 몸짓을 섞는다. 기다리는 시간도 줄마다 다르다.</summary>
        private List<(SpikeLineMotion motion, float hold)> MakeScript(System.Random rng, int count)
        {
            var lines = new List<(SpikeLineMotion motion, float hold)>();
            AnimationClip pose = PoseStand;

            for (int i = 0; i < count; i++)
            {
                var m = new SpikeLineMotion();
                int kind = i == 0 ? 0 : rng.Next(4);

                switch (kind)
                {
                    case 0: // 포즈 그대로(act 없음)
                        break;
                    case 1: // 포즈 바꾸기
                        pose = pose == PoseTalk ? PoseStand : PoseTalk;
                        break;
                    case 2: // 전환
                        if (pose == PoseHandsHip || TransToHandsHip == null)
                            pose = PoseStand;
                        else
                        {
                            m.Transition = TransToHandsHip;
                            pose = PoseHandsHip;
                        }
                        break;
                    case 3: // 몸짓
                        m.Gesture = GestNod;
                        m.GestureAt = (float)(rng.NextDouble() * 1.2);
                        break;
                }

                m.Pose = pose;
                float hold = 0.3f + (float)rng.NextDouble() * 2.7f;
                lines.Add((m, hold));
            }

            return lines;
        }

        // ── 화면에서 돌리기 ──────────────────────────────────────────────────

        private void StartFrom(int line, bool seek)
        {
            if (seek)
            {
                _actor.Rebuild();
                _actor.BeginLine(_script[line].motion, 0f, ContinuePhase);
            }
            else
            {
                _actor.BeginLine(_script[line].motion, BlendSeconds, ContinuePhase);
            }

            _line = line;
            _lineTime = 0f;
            _actor.Evaluate(0f);
        }

        private void Update()
        {
            if (_actor == null || !_actor.IsValid)
                return;

            _lineTime += Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime) * Rate;
            _actor.Evaluate(_lineTime);

            if (AutoAdvance && _lineTime >= _script[_line].hold + 1.2f)
                Next();

            _frameMs.Add(Time.unscaledDeltaTime * 1000f);
            if (_frameMs.Count > 120)
                _frameMs.RemoveAt(0);
        }

        private void Next() => StartFrom((_line + 1) % _script.Count, seek: _line + 1 >= _script.Count);

        // ── 결정성 시험 ──────────────────────────────────────────────────────

        /// <summary>
        /// 시험 하나: 무작위 대본을 프레임 간격까지 흔들며 순서대로 달린 뒤 마지막 줄을 재고,
        /// 그래프를 새로 지어 마지막 줄로 바로 시크해 같은 시각을 잰다. 본마다 월드 위치 · 회전의 차이 중 가장 큰 것.
        /// </summary>
        private void RunTrials()
        {
            double worstMm = 0, worstDeg = 0;
            string worstAt = "";
            var sb = new StringBuilder();
            int compared = 0;

            for (int trial = 0; trial < Trials; trial++)
            {
                var rng = new System.Random(Seed * 1000 + trial);
                var script = MakeScript(rng, 2 + rng.Next(9));
                int last = script.Count - 1;

                foreach (float probe in ProbeTimes)
                {
                    if (probe < BlendSeconds)
                        continue;

                    // 순서대로 — 프레임 간격을 1/144 ~ 1/24초로 흔든다
                    _actor.Rebuild();
                    for (int i = 0; i < last; i++)
                    {
                        _actor.BeginLine(script[i].motion, i == 0 ? 0f : BlendSeconds, ContinuePhase);
                        float t = 0f;
                        while (t < script[i].hold)
                        {
                            t = Mathf.Min(t + (float)(1.0 / 144 + rng.NextDouble() * (1.0 / 24 - 1.0 / 144)), script[i].hold);
                            _actor.Evaluate(t);
                        }
                    }
                    _actor.BeginLine(script[last].motion, last == 0 ? 0f : BlendSeconds, ContinuePhase);
                    for (float t = 0f; t < probe; t += 1f / 60f)
                        _actor.Evaluate(t);
                    _actor.Evaluate(probe);
                    var a = Capture();

                    // 바로 시크 — 새 그래프, 블렌드 끔
                    _actor.Rebuild();
                    _actor.BeginLine(script[last].motion, 0f, ContinuePhase);
                    _actor.Evaluate(probe);
                    var b = Capture();

                    for (int k = 0; k < _bones.Length; k++)
                    {
                        double mm = Vector3.Distance(a[k].p, b[k].p) * 1000.0;
                        double deg = Quaternion.Angle(a[k].r, b[k].r);
                        if (mm > worstMm || deg > worstDeg)
                            worstAt = $"시험 {trial} · 줄 {last + 1}/{script.Count} · t={probe:0.00} · {_bones[k].name}";
                        worstMm = Math.Max(worstMm, mm);
                        worstDeg = Math.Max(worstDeg, deg);
                    }

                    compared++;
                }
            }

            sb.AppendLine($"결정성 시험 — 시험 {Trials} · 비교 {compared}회 · 본 {_bones.Length}개 · 블렌드 {BlendSeconds:0.00}s · 위상 {(ContinuePhase ? "이어 가기" : "줄마다 0")}");
            sb.AppendLine($"가장 큰 차이 — 위치 {worstMm:0.0000}mm · 회전 {worstDeg:0.0000}도");
            sb.AppendLine(worstAt.Length > 0 ? $"그 자리 — {worstAt}" : "차이 없음");
            sb.Append(worstMm <= 1.0 && worstDeg <= 0.1 ? "판정 — 통과(제안한 허용 오차 1mm · 0.1도 안)" : "판정 — 넘음(허용 오차 밖)");
            _report = sb.ToString();
            Debug.Log("[Spike1] " + _report);

            StartFrom(0, seek: true);
        }

        private (Vector3 p, Quaternion r)[] Capture()
        {
            var values = new (Vector3, Quaternion)[_bones.Length];
            for (int i = 0; i < _bones.Length; i++)
                values[i] = (_bones[i].position, _bones[i].rotation);
            return values;
        }

        // ── 화면 ─────────────────────────────────────────────────────────────

        private void OnGUI()
        {
            if (_actor == null)
            {
                GUI.Label(new Rect(10, 10, 600, 30), _report);
                return;
            }

            GUILayout.BeginArea(new Rect(10, 10, 560, Screen.height - 20), GUI.skin.box);
            GUILayout.Label($"스파이크 1 — 줄 {_line + 1}/{_script.Count} · t={_lineTime:0.00}s · {_actor.CurrentDescription}");
            GUILayout.Label($"블렌드 {BlendSeconds:0.00}s · 위상 {(ContinuePhase ? "이어 가기(버린 방식)" : "줄마다 0(정함)")} · 배속 {Rate:0.##} · 프레임 {Average(_frameMs):0.0}ms");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("다음 줄")) Next();
            if (GUILayout.Button("이 줄로 시크")) StartFrom(_line, seek: true);
            if (GUILayout.Button("처음부터")) StartFrom(0, seek: true);
            AutoAdvance = GUILayout.Toggle(AutoAdvance, "자동 넘김");
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("블렌드 0.2")) BlendSeconds = 0.2f;
            if (GUILayout.Button("블렌드 0")) BlendSeconds = 0f;
            if (GUILayout.Button(ContinuePhase ? "위상: 이어 가기 → 0으로" : "위상: 0 → 이어 가기로")) ContinuePhase = !ContinuePhase;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("배속 1")) Rate = 1f;
            if (GUILayout.Button("0.5")) Rate = 0.5f;
            if (GUILayout.Button("0.25")) Rate = 0.25f;
            if (GUILayout.Button("몸짓만 보기")) ShowGesture();
            GUILayout.EndHorizontal();

            if (GUILayout.Button($"결정성 시험 ({Trials}회)")) RunTrials();
            GUILayout.Label(_report);
            GUILayout.EndArea();
        }

        private void ShowGesture()
        {
            _script = new List<(SpikeLineMotion motion, float hold)>
            {
                (new SpikeLineMotion { Pose = PoseStand }, 1f),
                (new SpikeLineMotion { Pose = PoseStand, Gesture = GestNod, GestureAt = 0.3f }, 2f),
                (new SpikeLineMotion { Pose = PoseHandsHip, Transition = TransToHandsHip }, 1.5f),
                (new SpikeLineMotion { Pose = PoseHandsHip, Gesture = GestNod, GestureAt = 0.3f }, 2f),
            };
            StartFrom(0, seek: true);
        }

        private static float Average(List<float> values)
        {
            if (values.Count == 0)
                return 0f;
            float sum = 0f;
            foreach (float v in values)
                sum += v;
            return sum / values.Count;
        }
    }
}
