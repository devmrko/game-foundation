#if UNITY_5_3_OR_NEWER
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Reusable 2D orthographic camera rig with SolidColor clear flags,
    /// speed-reactive smooth zoom, and decaying screen shake for impact juice.
    /// </summary>
    public sealed class CameraRig2D
    {
        public Camera Camera { get; }

        private readonly float _baseOrthoSize;
        private float _currentOrthoSize;
        private float _shakeTime;
        private float _shakeDuration;
        private float _shakeIntensity;

        public CameraRig2D(float orthographicSize, Color initialBackground)
        {
            _baseOrthoSize = Mathf.Max(2f, orthographicSize);
            _currentOrthoSize = _baseOrthoSize;

            var cam = Camera.main;
            if (cam == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                cam = camObj.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = _baseOrthoSize;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = initialBackground;
            cam.transform.position = new Vector3(0f, 3f, -10f);
            Camera = cam;
        }

        /// <summary>Extra picture-only offset for this frame, for example from ImpactFeel.</summary>
        public Vector2 ShakeOffset { get; set; }

        public float WorldWidth => Camera.orthographicSize * 2f * Camera.aspect;

        public void TriggerShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeDuration = Mathf.Max(_shakeDuration, duration);
            _shakeTime = Mathf.Max(_shakeTime, duration);
        }

        public void ResetEffects()
        {
            _shakeTime = 0f;
            _shakeDuration = 0f;
            _shakeIntensity = 0f;
            ShakeOffset = Vector2.zero;
            _currentOrthoSize = _baseOrthoSize;
            Camera.orthographicSize = _baseOrthoSize;
        }

        public void FollowY(float targetY, Color backgroundColor)
        {
            FollowY(targetY, backgroundColor, 0f, Time.deltaTime);
        }

        public void FollowY(float targetY, Color backgroundColor, float speedRatio, float deltaTime)
        {
            float clampedRatio = Mathf.Clamp01(speedRatio);
            float desiredSize = _baseOrthoSize * (1f + clampedRatio * 0.14f);
            float blend = 1f - Mathf.Exp(-Mathf.Max(0.001f, deltaTime) * 4.5f);
            _currentOrthoSize = Mathf.Lerp(_currentOrthoSize, desiredSize, blend);
            Camera.orthographicSize = _currentOrthoSize;

            float offsetX = ShakeOffset.x;
            float offsetY = ShakeOffset.y;
            if (_shakeTime > 0f && _shakeDuration > 0f)
            {
                _shakeTime = Mathf.Max(0f, _shakeTime - deltaTime);
                float decay = _shakeTime / _shakeDuration;
                float mag = _shakeIntensity * decay;
                offsetX += Mathf.Sin(Time.unscaledTime * 72f) * mag;
                offsetY += Mathf.Cos(Time.unscaledTime * 89f) * mag * 0.8f;
                if (_shakeTime <= 0f)
                {
                    _shakeIntensity = 0f;
                    _shakeDuration = 0f;
                }
            }

            Camera.transform.position = new Vector3(offsetX, targetY + offsetY, -10f);
            Camera.backgroundColor = backgroundColor;
        }
    }
}
#endif
