using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spikes
{
    /// <summary>카메라 자리 하나 — 스테이지 프리팹의 Cameras 아래 것을 흉내 낸다(설계서 6절).</summary>
    [System.Serializable]
    public sealed class Spike4CameraPoint
    {
        public string Name;
        public Transform Pose;
        public float FocalLength = 50f;    // mm
        public float FocusDistance = 2f;   // m
        public float Aperture = 2.8f;      // f
    }

    /// <summary>
    /// 스파이크 4 — 줄마다 초점(설계서 9절).
    ///   질문 1: 상주 씬의 우선순위 높은 Volume에 무대가 Depth of Field 값을 매 프레임 쓰면 그 프레임에 바로 반영되나
    ///   질문 2: 세트 씬의 Volume(낮은 우선순위, 자기 DOF를 가진)과 겹칠 때 우리 값이 이기고 나머지(색)는 세트 것이 남나
    ///   질문 3: 비용 — DOF를 켜고 끌 때의 프레임 시간
    /// 반영은 카메라 렌더가 끝난 뒤 Volume 스택에서 읽어, 이번 프레임에 쓴 값과 같은지 센다.
    /// </summary>
    public sealed class Spike4Focus : MonoBehaviour
    {
        public Camera Camera;
        public Volume FocusVolume;     // 상주 씬 — 우선순위 높음
        public Volume SetVolume;       // 세트 씬 흉내 — 우선순위 낮음, 자기 DOF(Gaussian)와 색 보정
        public List<Spike4CameraPoint> Points = new();
        public float BlendSeconds = 0.5f;
        public bool DofOn = true;

        private DepthOfField _dof;
        private int _from, _to;
        private float _t, _blend;
        private float _writtenFocus, _writtenAperture;
        private int _frames, _matched, _firstFrameChecks, _firstFrameOk;
        private bool _cutPending;
        private string _stackMode = "-";
        private readonly List<float> _frameMs = new();

        private void OnEnable()
        {
            // profile은 sharedProfile의 사본이다 — 플레이 중 쓴 값이 에셋에 남지 않게
            if (FocusVolume == null || FocusVolume.sharedProfile == null || !FocusVolume.profile.TryGet(out _dof))
            {
                Debug.LogError("[Spike4] FocusVolume의 프로필에 Depth Of Field가 없다 — 메뉴 Spikes/4 초점 씬 만들기로 다시 짓는다");
                enabled = false;
                return;
            }

            Camera.usePhysicalProperties = true;
            Camera.sensorSize = new Vector2(36f, 24f);
            Camera.gateFit = Camera.GateFitMode.Vertical;
            Camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            Cut(0);
        }

        private void OnDisable() => RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;

        private void Cut(int index)
        {
            _from = _to = index;
            _t = 0f;
            _blend = 0f;
            _cutPending = true;
        }

        private void BlendTo(int index)
        {
            _from = _to;
            _to = index;
            _t = 0f;
            _blend = BlendSeconds;
        }

        private void LateUpdate()
        {
            _t += Time.unscaledDeltaTime;
            float w = _blend <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_t / _blend));
            Spike4CameraPoint a = Points[_from], b = Points[_to];

            Camera.transform.SetPositionAndRotation(
                Vector3.Lerp(a.Pose.position, b.Pose.position, w),
                Quaternion.Slerp(a.Pose.rotation, b.Pose.rotation, w));
            float focal = Mathf.Lerp(a.FocalLength, b.FocalLength, w);
            Camera.focalLength = focal;

            _writtenFocus = Mathf.Lerp(a.FocusDistance, b.FocusDistance, w);
            _writtenAperture = Mathf.Lerp(a.Aperture, b.Aperture, w);

            _dof.mode.Override(DofOn ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off);
            _dof.focusDistance.Override(_writtenFocus);
            _dof.aperture.Override(_writtenAperture);
            _dof.focalLength.Override(focal);

            _frameMs.Add(Time.unscaledDeltaTime * 1000f);
            if (_frameMs.Count > 120)
                _frameMs.RemoveAt(0);
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera != Camera)
                return;

            VolumeStack stack = Camera.GetUniversalAdditionalCameraData().volumeStack ?? VolumeManager.instance.stack;
            var dof = stack.GetComponent<DepthOfField>();
            bool same = Mathf.Abs(dof.focusDistance.value - _writtenFocus) < 1e-4f &&
                        Mathf.Abs(dof.aperture.value - _writtenAperture) < 1e-4f;
            _stackMode = dof.mode.value.ToString();
            _frames++;
            if (same)
                _matched++;

            if (_cutPending)
            {
                _cutPending = false;
                _firstFrameChecks++;
                if (same)
                    _firstFrameOk++;
            }
        }

        private void OnGUI()
        {
            if (_dof == null)
                return;

            GUILayout.BeginArea(new Rect(10, 10, 520, 330), GUI.skin.box);
            GUILayout.Label($"스파이크 4 — {Points[_from].Name} → {Points[_to].Name} · 초점 {_writtenFocus:0.00}m · f{_writtenAperture:0.0} · {Camera.focalLength:0}mm");
            GUILayout.Label($"반영 — 그 프레임에 같은 값 {_matched}/{_frames} · 컷 첫 프레임 {_firstFrameOk}/{_firstFrameChecks}");
            GUILayout.Label($"스택의 DOF 모드 — {_stackMode} (Bokeh면 우리 Volume이 세트의 Gaussian을 이겼다)");
            GUILayout.Label($"프레임 {Average(_frameMs):0.00}ms · DOF {(DofOn ? "켬" : "끔")} — VSync가 켜져 있으면 끄고 잰다");

            GUILayout.BeginHorizontal();
            for (int i = 0; i < Points.Count; i++)
                if (GUILayout.Button("컷 " + Points[i].Name))
                    Cut(i);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            for (int i = 0; i < Points.Count; i++)
                if (GUILayout.Button("블렌드 → " + Points[i].Name))
                    BlendTo(i);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(DofOn ? "DOF 끄기" : "DOF 켜기")) DofOn = !DofOn;
            if (SetVolume != null && GUILayout.Button(SetVolume.enabled ? "세트 Volume 끄기" : "세트 Volume 켜기")) SetVolume.enabled = !SetVolume.enabled;
            if (GUILayout.Button("셈 비우기")) _frames = _matched = _firstFrameChecks = _firstFrameOk = 0;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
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
