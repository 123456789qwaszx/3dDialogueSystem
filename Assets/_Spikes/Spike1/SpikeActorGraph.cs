using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Spikes
{
    /// <summary>한 줄의 몸 — 그 줄 머리의 act가 남긴 목표 상태(설계서 계약 3).</summary>
    public sealed class SpikeLineMotion
    {
        public AnimationClip Pose;        // 루프
        public AnimationClip Transition;  // 있으면 줄 머리에 한 번, 끝나면 Pose 루프
        public AnimationClip Gesture;     // Additive 한 번
        public float GestureAt;           // 줄 안 시각(초)

        public string Describe() =>
            (Transition != null ? Transition.name + " → " : "") + (Pose != null ? Pose.name : "-") +
            (Gesture != null ? $" + {Gesture.name}@{GestureAt:0.00}" : "");
    }

    /// <summary>
    /// 스파이크 1 — 수동 평가 PlayableGraph로 배우 하나를 그린다.
    /// 상태는 (줄의 목표 상태, 줄 안 시간)뿐이다: 프레임마다 클립 시각과 가중치를 시간에서 계산해 SetTime하고 Evaluate(0)한다.
    /// 줄 머리 블렌드의 출발점은 「화면에 있던 포즈」 — 앞 줄의 칸을 그 줄이 끝난 시각에 얼려 두고 섞는다(설계서 7절).
    ///
    ///   출력 ← 칸 섞기(2) ← 칸 = 층 섞기(기본, Additive 몸짓) ← 기본 = 섞기(전환, 포즈)
    /// </summary>
    public sealed class SpikeActorGraph
    {
        private readonly Animator _animator;
        private PlayableGraph _graph;
        private AnimationMixerPlayable _slots;
        private readonly Slot[] _slot = new Slot[2];
        private int _current;
        private float _blend;

        private sealed class Slot
        {
            public SpikeLineMotion Motion;
            public AnimationLayerMixerPlayable Layer;
            public AnimationMixerPlayable Base;
            public AnimationClipPlayable TransitionPlayable;
            public AnimationClipPlayable PosePlayable;
            public AnimationClipPlayable GesturePlayable;
            public double PosePhaseOffset; // 「이어 가기」 비교용 — 결정한 규칙(줄마다 0)에서는 늘 0
            public float LastTime;
        }

        public SpikeActorGraph(Animator animator)
        {
            _animator = animator;
            Build();
        }

        public bool IsValid => _graph.IsValid();

        /// <summary>그래프를 버리고 새로 — 시크가 「처음 연 무대」에서 시작하게.</summary>
        public void Rebuild()
        {
            Destroy();
            Build();
        }

        public void Destroy()
        {
            if (_graph.IsValid())
                _graph.Destroy();
        }

        private void Build()
        {
            _graph = PlayableGraph.Create("Spike1Actor");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Body", _animator);
            _slots = AnimationMixerPlayable.Create(_graph, 2);
            output.SetSourcePlayable(_slots);
            _slot[0] = null;
            _slot[1] = null;
            _current = 0;
            _blend = 0f;
        }

        /// <summary>
        /// 새 줄을 연다. 앞 칸은 마지막 시각에 얼어 있고, blend초 동안 새 칸으로 섞는다(0이면 바로).
        /// continuePhase가 참이면 앞 줄과 같은 포즈를 위상 이어 가기로 — 결정에서 버린 방식, 비교용.
        /// </summary>
        public void BeginLine(SpikeLineMotion motion, float blend, bool continuePhase)
        {
            Slot previous = _slot[_current];
            int next = previous == null ? _current : 1 - _current;

            if (_slot[next] != null && next != _current)
            {
                _graph.Disconnect(_slots, next);
                _graph.DestroySubgraph(_slot[next].Layer);
                _slot[next] = null;
            }

            var slot = new Slot { Motion = motion, Layer = AnimationLayerMixerPlayable.Create(_graph, 2) };
            slot.Base = AnimationMixerPlayable.Create(_graph, 2);
            _graph.Connect(slot.Base, 0, slot.Layer, 0);
            slot.Layer.SetInputWeight(0, 1f);

            if (motion.Transition != null)
            {
                slot.TransitionPlayable = AnimationClipPlayable.Create(_graph, motion.Transition);
                slot.TransitionPlayable.SetApplyFootIK(false);
                _graph.Connect(slot.TransitionPlayable, 0, slot.Base, 0);
            }

            if (motion.Pose != null)
            {
                slot.PosePlayable = AnimationClipPlayable.Create(_graph, motion.Pose);
                slot.PosePlayable.SetApplyFootIK(false);
                _graph.Connect(slot.PosePlayable, 0, slot.Base, 1);
            }

            if (motion.Gesture != null)
            {
                slot.GesturePlayable = AnimationClipPlayable.Create(_graph, motion.Gesture);
                slot.GesturePlayable.SetApplyFootIK(false);
                _graph.Connect(slot.GesturePlayable, 0, slot.Layer, 1);
                slot.Layer.SetLayerAdditive(1u, true);
            }

            if (continuePhase && previous != null && previous.Motion.Pose == motion.Pose && motion.Transition == null && previous.PosePlayable.IsValid())
                slot.PosePhaseOffset = previous.PosePlayable.GetTime();

            if (previous == null || next == _current)
            {
                _graph.Connect(slot.Layer, 0, _slots, _current);
                _slot[_current] = slot;
                _blend = 0f;
            }
            else
            {
                _graph.Connect(slot.Layer, 0, _slots, next);
                _slot[next] = slot;
                _current = next;
                _blend = blend;
            }
        }

        /// <summary>줄 안 시간 t의 화면 — 같은 줄 · 같은 t면 같은 값을 쓴다.</summary>
        public void Evaluate(float t)
        {
            Slot slot = _slot[_current];

            if (slot == null)
                return;

            Apply(slot, t);
            slot.LastTime = t;

            float w = _blend <= 0f ? 1f : Mathf.Clamp01(t / _blend);
            _slots.SetInputWeight(_current, w);
            _slots.SetInputWeight(1 - _current, _slot[1 - _current] == null ? 0f : 1f - w);
            _graph.Evaluate(0f);
        }

        private static void Apply(Slot slot, float t)
        {
            SpikeLineMotion m = slot.Motion;
            float transLength = m.Transition != null ? m.Transition.length : 0f;
            bool inTransition = m.Transition != null && t < transLength;

            if (slot.TransitionPlayable.IsValid())
            {
                slot.TransitionPlayable.SetTime(Mathf.Min(t, transLength));
                slot.Base.SetInputWeight(0, inTransition ? 1f : 0f);
            }

            if (slot.PosePlayable.IsValid())
            {
                double length = m.Pose.length;
                double local = slot.PosePhaseOffset + (t - transLength);
                double phase = local <= 0 ? 0 : local % length;
                slot.PosePlayable.SetTime(phase);
                slot.Base.SetInputWeight(1, inTransition ? 0f : 1f);
            }

            if (slot.GesturePlayable.IsValid())
            {
                float g = t - m.GestureAt;
                bool on = g >= 0f && g <= m.Gesture.length;
                slot.GesturePlayable.SetTime(Mathf.Clamp(g, 0f, m.Gesture.length));
                slot.Layer.SetInputWeight(1, on ? 1f : 0f);
            }
        }

        public string CurrentDescription => _slot[_current]?.Motion.Describe() ?? "-";
    }
}
