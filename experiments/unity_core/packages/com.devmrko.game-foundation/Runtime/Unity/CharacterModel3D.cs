#if UNITY_5_3_OR_NEWER
using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.Unity
{
    /// <summary>
    /// A rigged character made by tools/character, shown inside a 2D orthographic scene. The body is tilted back so the
    /// screen's upward direction is the running direction, and is sorted together with sprites.
    /// Expects a Resources folder holding Model (GLB imported with legacy clips); see docs/design/0042.
    /// </summary>
    public sealed class CharacterModel3D
    {
        private const float Tilt = 32f;
        private const float BlendSeconds = 0.18f;
        private const float MaxSidestep = 0.3f;
        private static readonly int Tint = Shader.PropertyToID("_Color");

        /// <summary>Free for the caller to hop or squash; the drawing depth is kept on a child.</summary>
        public GameObject GameObject { get; }

        private readonly Transform _turn;
        private readonly GameObject _model;
        private readonly Material _material;
        private readonly SkinnedMeshRenderer[] _skins;
        private readonly Transform[] _bones;
        private readonly Transform _hips;
        private readonly Vector3[] _fromPlace, _fromSize;
        private readonly Quaternion[] _fromTurn;
        private readonly Dictionary<string, AnimationClip> _clips = new Dictionary<string, AnimationClip>();
        private readonly float _unitScale;
        private AnimationClip _clip;
        private float _time, _blend, _yaw, _scale = 1f;

        /// <summary>Returns null when the game has no model at this path, so the caller can fall back to its 2D art.</summary>
        public static CharacterModel3D TryCreate(string folder, string shaderPath, Transform parent, int sortingOrder, float depth, float unitsPerMetre)
        {
            var prefab = Resources.Load<GameObject>(folder + "/Model");
            var shader = Resources.Load<Shader>(shaderPath);
            if (prefab == null || shader == null || !shader.isSupported) return null;
            var clips = Resources.LoadAll<AnimationClip>(folder);
            return clips.Length == 0 ? null : new CharacterModel3D(prefab, shader, clips, parent, sortingOrder, depth, unitsPerMetre);
        }

        private CharacterModel3D(GameObject prefab, Shader shader, AnimationClip[] clips, Transform parent, int sortingOrder, float depth, float unitsPerMetre)
        {
            GameObject = new GameObject("Body3D");
            GameObject.transform.SetParent(parent, false);
            _turn = new GameObject("Tilt").transform;
            _turn.SetParent(GameObject.transform, false);
            // Behind the sprites' plane: later sprites (aura, shield) still draw over the body.
            _turn.localPosition = new Vector3(0f, 0f, depth);
            _unitScale = unitsPerMetre / Mathf.Cos(Tilt * Mathf.Deg2Rad);
            _model = Object.Instantiate(prefab, _turn, false);
            foreach (var a in _model.GetComponentsInChildren<Animation>()) a.enabled = false;
            foreach (var c in clips) _clips[c.name] = c;

            _material = new Material(shader) { renderQueue = 3000 };
            _skins = _model.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var r in _skins)
            {
                var texture = r.sharedMaterial.HasProperty("baseColorTexture") ? r.sharedMaterial.GetTexture("baseColorTexture") : r.sharedMaterial.mainTexture;
                _material.mainTexture = texture;
                r.sharedMaterial = _material;
                r.sortingOrder = sortingOrder;
                r.updateWhenOffscreen = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            _bones = _model.GetComponentsInChildren<Transform>();
            foreach (var b in _bones) if (_hips == null && b.name.EndsWith("Hips")) _hips = b;
            _fromPlace = new Vector3[_bones.Length];
            _fromSize = new Vector3[_bones.Length];
            _fromTurn = new Quaternion[_bones.Length];
        }

        public void SetActive(bool on) => GameObject.SetActive(on);

        /// <summary>Moves the body before or behind the other racer.</summary>
        public void Arrange(int sortingOrder, float depth)
        {
            _turn.localPosition = new Vector3(0f, 0f, depth);
            foreach (var r in _skins) r.sortingOrder = sortingOrder;
        }

        /// <param name="yaw">0 runs up the screen, 180 looks at the player.</param>
        public void Play(string name, float rate, float yaw, float scale, Color tint, float deltaTime)
        {
            if (!_clips.TryGetValue(name, out var next) && !_clips.TryGetValue("Idle", out next)) return;
            if (next != _clip)
            {
                Remember();
                // Keep the phase between two running clips so the legs do not jump.
                _time = _clip != null ? _time / _clip.length * next.length : 0f;
                _blend = _clip != null ? 0f : 1f;
                _yaw = _clip != null ? _yaw : yaw;
                _clip = next;
            }
            _time = Mathf.Repeat(_time + deltaTime * rate, _clip.length);
            _clip.SampleAnimation(_model, _time);
            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + deltaTime / BlendSeconds);
                var t = Mathf.SmoothStep(0f, 1f, _blend);
                for (var i = 1; i < _bones.Length; i++)
                {
                    var b = _bones[i];
                    b.localPosition = Vector3.Lerp(_fromPlace[i], b.localPosition, t);
                    b.localRotation = Quaternion.Slerp(_fromTurn[i], b.localRotation, t);
                    b.localScale = Vector3.Lerp(_fromSize[i], b.localScale, t);
                }
            }
            // A clip may leap a whole lane sideways; the body must stay near the place where it can be hit.
            _model.transform.localPosition = Vector3.zero;
            if (_hips != null)
            {
                var side = _turn.InverseTransformPoint(_hips.position).x;
                _model.transform.localPosition = new Vector3(MaxSidestep * (float)System.Math.Tanh(side / MaxSidestep) - side, 0f, 0f);
            }
            var follow = 1f - Mathf.Exp(-9f * deltaTime);
            _yaw = Mathf.LerpAngle(_yaw, yaw, follow);
            _scale = Mathf.Lerp(_scale, scale, follow);
            _turn.localRotation = Quaternion.Euler(-Tilt, 0f, 0f) * Quaternion.Euler(0f, _yaw, 0f);
            _turn.localScale = Vector3.one * (_unitScale * _scale);
            _material.SetColor(Tint, tint);
        }

        private void Remember()
        {
            for (var i = 0; i < _bones.Length; i++)
            {
                _fromPlace[i] = _bones[i].localPosition;
                _fromTurn[i] = _bones[i].localRotation;
                _fromSize[i] = _bones[i].localScale;
            }
        }
    }
}
#endif
