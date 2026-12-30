#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Small picture of something the main view has lost, such as the leader of a race. A second camera draws a small
    /// texture every few frames without shadows, and only while the watched point is out of the main view.
    /// Show Picture in a RawImage while Tick returns true.
    /// </summary>
    public sealed class SecondViewCamera
    {
        /// <summary>Seconds out of view before it shows, and in view before it hides: no flicker at the edge.</summary>
        public float ShowAfter = 0.6f, HideAfter = 0.8f;
        public int EveryFrames = 3;

        private readonly Camera _main;
        private readonly Camera _cam;
        private readonly RenderTexture _picture;
        private float _away, _near;
        private bool _on;

        public Texture Picture => _picture;

        public SecondViewCamera(Camera main, int width = 264, int height = 192, float fieldOfView = 42f, float farClip = 600f)
        {
            _main = main;
            _picture = new RenderTexture(width, height, 16) { name = "SecondView" };
            _cam = new GameObject("SecondViewCamera").AddComponent<Camera>();
            _cam.enabled = false; // drawn by hand, not every frame
            _cam.targetTexture = _picture;
            _cam.fieldOfView = fieldOfView;
            _cam.nearClipPlane = main.nearClipPlane;
            _cam.farClipPlane = farClip;
            _cam.clearFlags = main.clearFlags;
            _cam.backgroundColor = main.backgroundColor;
            _cam.cullingMask = main.cullingMask;
        }

        public void Hide()
        {
            _on = false;
            _away = _near = 0f;
        }

        /// <summary>watched: the point that should not be lost. eye, lookAt: where the second camera stands and looks.</summary>
        public bool Tick(Vector3 watched, Vector3 eye, Vector3 lookAt, float dt)
        {
            var p = _main.WorldToViewportPoint(watched);
            var seen = p.z > 0f && p.x > 0.04f && p.x < 0.96f && p.y > 0f && p.y < 1f;
            if (seen) { _near += dt; _away = 0f; } else { _away += dt; _near = 0f; }
            var starts = !_on && _away > ShowAfter; // drawn at once, or an old picture would show for a moment
            if (starts) _on = true;
            else if (_on && _near > HideAfter) _on = false;
            if (!_on || !starts && Time.frameCount % EveryFrames != 0) return _on;

            _cam.transform.position = eye;
            _cam.transform.LookAt(lookAt);
            var shadows = QualitySettings.shadows;
            QualitySettings.shadows = ShadowQuality.Disable;
            _cam.Render();
            QualitySettings.shadows = shadows;
            return true;
        }

        public void Dispose()
        {
            Object.Destroy(_cam.gameObject);
            _picture.Release();
            Object.Destroy(_picture);
        }
    }
}
#endif
