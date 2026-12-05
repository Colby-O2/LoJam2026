using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchToolObject : MonoBehaviour
    {
        private WatchToolType _toolType;
        private Transform _watchRoot;
        private Rigidbody _rb;
        private Collider[] _colliders;
        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();

        private WatchToolBuildRefs _refs;
        private Vector3 _oilDropBaseScale = Vector3.one;

        private Camera _lensCamera;
        private RenderTexture _lensRT;
        private Material _lensActiveMat;
        private Material _lensRestMat;
        private const float MagnifierHeldScale = 1.85f;
        private const float MagnifierZoom = 2.6f;

        private Vector3 _rackLocalPos;
        private Quaternion _rackLocalRot;
        private float _rackScale = 1.0f;
        private float _heldScale = 1.0f;
        private Vector3 _holdEulerOffset;

        private bool _isHeld;
        private bool _isHovered;
        private bool _isReturning;
        private bool _isSettling;
        private bool _isPinching;
        private float _settleTimer;

        private Vector3 _heldTargetLocalPos;
        private Vector3 _heldVel;
        private float _useAnimTimer;
        private float _useAnimDuration = 0.22f;
        private float _pinchT;

        public WatchToolType ToolType => _toolType;
        public bool IsHeld => _isHeld;
        public float RackScale => _rackScale;
        public float HeldScale => _heldScale;
        public IReadOnlyList<MeshRenderer> Renderers => _renderers;

        public void Initialize(
            WatchToolType toolType,
            Transform watchRoot,
            Vector3 rackLocalPos,
            Quaternion rackLocalRot,
            float rackScale,
            Vector3 holdEulerOffset,
            WatchToolBuildRefs refs)
        {
            _toolType = toolType;
            _watchRoot = watchRoot;
            _rackLocalPos = rackLocalPos;
            _rackLocalRot = rackLocalRot;
            _rackScale = Mathf.Clamp(rackScale, 0.02f, 1.0f);
            float heldRatio = _toolType == WatchToolType.MagnifyingGlass
                ? (MagnifierHeldScale / 0.82f)
                : (1.0f / 0.82f);
            _heldScale = Mathf.Clamp(
                _rackScale * heldRatio,
                0.04f,
                _toolType == WatchToolType.MagnifyingGlass ? MagnifierHeldScale : 1.0f
            );
            _holdEulerOffset = holdEulerOffset;
            _refs = refs;

            if (_refs.OilDropNode != null) _oilDropBaseScale = _refs.OilDropNode.localScale;

            transform.localPosition = rackLocalPos;
            transform.localRotation = rackLocalRot;
            transform.localScale = Vector3.one * _rackScale;

            _colliders = GetComponentsInChildren<Collider>(true);
            GetComponentsInChildren(true, _renderers);

            if (_toolType == WatchToolType.MagnifyingGlass && _refs.LensRenderer != null && _refs.LensTransform != null)
            {
                SetupMagnifierCamera();
            }

            _rb = gameObject.AddComponent<Rigidbody>();
            _rb.useGravity = false;
            _rb.mass = 0.25f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
            _rb.isKinematic = true;
            _isSettling = false;
        }

        public void SetHovered(bool hovered) => _isHovered = hovered && !_isHeld;

        public void SetPinching(bool pinching) => _isPinching = pinching;

        public void SetHeld(bool held)
        {
            if (_isHeld == held) return;
            _isHeld = held;
            _isHovered = false;
            _isPinching = false;

            SetMagnifierActive(_isHeld);

            if (_isHeld)
            {
                _isReturning = false;
                _isSettling = false;
                SetCollidersEnabled(false);
                _rb.isKinematic = true;
                _heldTargetLocalPos = transform.localPosition;
                _heldVel = Vector3.zero;
            }
            else
            {
                _isReturning = true;
                _isSettling = false;
                _rb.isKinematic = true;
                SetCollidersEnabled(false);
            }
        }

        public void UpdateHeldTarget(Vector3 localTipPos) => _heldTargetLocalPos = localTipPos;

        public void TriggerUseAnimation() => _useAnimTimer = _useAnimDuration;

        private void SetupMagnifierCamera()
        {
            _lensRestMat = _refs.LensRenderer.sharedMaterial;
            _lensRT = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 2,
                filterMode = FilterMode.Bilinear
            };

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            _lensActiveMat = new Material(unlitShader);
            if (_lensActiveMat.HasProperty("_BaseMap")) _lensActiveMat.SetTexture("_BaseMap", _lensRT);
            else _lensActiveMat.mainTexture = _lensRT;

            GameObject camObj = new GameObject("MagnifierCamera");
            camObj.transform.SetParent(_refs.LensTransform, false);
            camObj.transform.localPosition = new Vector3(0.0f, 0.0f, 0.02f);
            camObj.transform.localRotation = Quaternion.identity;

            _lensCamera = camObj.AddComponent<Camera>();
            _lensCamera.orthographic = true;
            _lensCamera.orthographicSize = Mathf.Max(0.01f, (_refs.LensRadius * _heldScale) / MagnifierZoom);
            _lensCamera.nearClipPlane = 0.01f;
            _lensCamera.farClipPlane = 20.0f;
            _lensCamera.clearFlags = CameraClearFlags.SolidColor;
            _lensCamera.backgroundColor = Camera.main != null ? Camera.main.backgroundColor : new Color(0.06f, 0.07f, 0.09f, 1.0f);
            _lensCamera.targetTexture = _lensRT;
            _lensCamera.enabled = false;
        }

        private void SetMagnifierActive(bool active)
        {
            if (_lensCamera == null || _refs.LensRenderer == null) return;
            _lensCamera.enabled = active;
            _refs.LensRenderer.sharedMaterial = active ? _lensActiveMat : _lensRestMat;
            if (!active && _refs.LensTransform != null)
            {
                _refs.LensTransform.localRotation = Quaternion.identity;
            }
        }

        private void SetCollidersEnabled(bool enabled)
        {
            if (_colliders == null) return;
            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null) _colliders[i].enabled = enabled;
            }
        }

        private void FixedUpdate()
        {
            if (!_isSettling || _rb == null || _rb.isKinematic || _watchRoot == null) return;

            Vector3 tableDown = _watchRoot.forward;
            _rb.AddForce(tableDown * 18.0f, ForceMode.Acceleration);

            Vector3 worldRackPos = _watchRoot.TransformPoint(_rackLocalPos);
            Vector3 toRack = worldRackPos - _rb.position;
            toRack -= Vector3.Project(toRack, tableDown);
            Vector3 pullAccel = Vector3.ClampMagnitude(toRack * 14.0f, 12.0f);

            Vector3 vel = _rb.GetPointVelocity(_rb.position);
            _rb.AddForce(pullAccel - vel * 9.0f, ForceMode.Acceleration);

            _settleTimer -= Time.fixedDeltaTime;
            if (_settleTimer <= 0.0f)
            {
                _isSettling = false;
                _rb.isKinematic = true;
                SnapToRack();
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_isHeld)
            {
                UpdateHeldMotion(dt);
                UpdateToolAnimations(dt);
                return;
            }

            if (_isReturning)
            {
                Vector3 dropPos = _rackLocalPos + new Vector3(0.0f, 0.0f, -0.14f * _rackScale);
                float k = 1.0f - Mathf.Exp(-18.0f * dt);
                transform.localPosition = Vector3.Lerp(transform.localPosition, dropPos, k);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, _rackLocalRot, k);
                transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * _rackScale, k);

                if (Vector3.Distance(transform.localPosition, dropPos) < Mathf.Max(0.005f, 0.04f * _rackScale))
                {
                    _isReturning = false;
                    transform.localPosition = dropPos;
                    transform.localRotation = _rackLocalRot;
                    transform.localScale = Vector3.one * _rackScale;
                    SetCollidersEnabled(true);
                    _rb.isKinematic = false;
                    _rb.WakeUp();
                    _isSettling = true;
                    _settleTimer = 0.45f;
                }
                return;
            }

            float targetScale = _rackScale * (_isHovered ? 1.09f : 1.0f);
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * targetScale, 1.0f - Mathf.Exp(-16.0f * dt));
        }

        private void UpdateHeldMotion(float dt)
        {
            Vector3 targetPos = _heldTargetLocalPos;

            if (_useAnimTimer > 0.0f)
            {
                float u = 1.0f - (_useAnimTimer / _useAnimDuration);
                float dip = Mathf.Sin(u * Mathf.PI);
                targetPos.z += 0.06f * dip * _heldScale;
            }

            Vector3 prevPos = transform.localPosition;
            Vector3 nextPos = Vector3.SmoothDamp(prevPos, targetPos, ref _heldVel, 0.032f, 60.0f, dt);
            transform.localPosition = nextPos;

            float tiltScale = _toolType == WatchToolType.MagnifyingGlass ? 0.15f : 1.0f;
            float tiltZ = Mathf.Clamp(-_heldVel.x * 1.4f * tiltScale, -14.0f, 14.0f);
            float tiltX = Mathf.Clamp(_heldVel.y * 1.2f * tiltScale, -12.0f, 12.0f);
            Quaternion targetRot = Quaternion.Euler(_holdEulerOffset.x + tiltX, _holdEulerOffset.y, _holdEulerOffset.z + tiltZ);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, 1.0f - Mathf.Exp(-18.0f * dt));
            transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * _heldScale, 1.0f - Mathf.Exp(-16.0f * dt));

            if (_toolType == WatchToolType.MagnifyingGlass && _refs.LensTransform != null && _watchRoot != null)
            {
                _refs.LensTransform.rotation = _watchRoot.rotation;
            }
        }

        private void UpdateToolAnimations(float dt)
        {
            if (_useAnimTimer > 0.0f)
            {
                _useAnimTimer = Mathf.Max(0.0f, _useAnimTimer - dt);
                float u = 1.0f - (_useAnimTimer / _useAnimDuration);

                if (_toolType == WatchToolType.Screwdriver && _refs.SpinNode != null)
                {
                    _refs.SpinNode.localRotation = Quaternion.Euler(0.0f, u * 360.0f, 0.0f);
                }
                else if (_toolType == WatchToolType.Oiler && _refs.OilDropNode != null)
                {
                    float dropScale = Mathf.Lerp(0.35f, 1.0f, Mathf.Abs(u * 2.0f - 1.0f));
                    _refs.OilDropNode.localScale = _oilDropBaseScale * dropScale;
                }
            }
            else
            {
                if (_refs.SpinNode != null) _refs.SpinNode.localRotation = Quaternion.identity;
                if (_refs.OilDropNode != null) _refs.OilDropNode.localScale = _oilDropBaseScale;
            }

            if (_toolType == WatchToolType.Tweezers && _refs.ProngLeft != null && _refs.ProngRight != null)
            {
                float targetPinch = (_isPinching || _useAnimTimer > 0.0f) ? 1.0f : 0.0f;
                _pinchT = Mathf.Lerp(_pinchT, targetPinch, 1.0f - Mathf.Exp(-22.0f * dt));
                float angle = _pinchT * 2.1f;
                _refs.ProngLeft.localRotation = Quaternion.Euler(0.0f, 0.0f, angle);
                _refs.ProngRight.localRotation = Quaternion.Euler(0.0f, 0.0f, -angle);
            }
        }

        public void SnapToRack()
        {
            _isHeld = false;
            _isHovered = false;
            _isPinching = false;
            _isReturning = false;
            _isSettling = false;
            _settleTimer = 0.0f;
            _heldVel = Vector3.zero;

            SetMagnifierActive(false);

            if (_rb != null)
            {
                if (!_rb.isKinematic)
                {
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                }
                _rb.isKinematic = true;
            }

            transform.localPosition = _rackLocalPos;
            transform.localRotation = _rackLocalRot;
            transform.localScale = Vector3.one * _rackScale;

            if (_rb != null)
            {
                _rb.position = transform.position;
                _rb.rotation = transform.rotation;
            }
            SetCollidersEnabled(true);
        }

        private void OnDisable()
        {
            if (_isHeld || _isReturning || _isSettling)
            {
                SnapToRack();
            }
        }

        private void OnDestroy()
        {
            if (_lensCamera != null) _lensCamera.targetTexture = null;
            if (_lensRT != null) { _lensRT.Release(); Destroy(_lensRT); }
            if (_lensActiveMat != null) Destroy(_lensActiveMat);
        }
    }
}