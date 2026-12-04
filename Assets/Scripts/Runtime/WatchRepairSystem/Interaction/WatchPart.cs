using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Horology
{
    public class WatchPart : MonoBehaviour
    {
        [SerializeField] private string _partName = "Part";
        [SerializeField] private PartDamageKind _damageKind = PartDamageKind.None;
        [SerializeField] private float _animSpeed = 5.0f;
        [SerializeField] private float _hoverScaleTray = 1.12f;
        [SerializeField] private float _hoverScaleInstalled = 1.04f;
        [SerializeField] private float _heldScaleMultiplier = 1.10f;
        [SerializeField] private float _heldZLift = -0.03f;

        private PartSpec _spec;
        private float _missingToothAngle;
        private float _missingToothHalfArc = 0.55f;
        private Transform _workbenchRoot;
        private WatchSlot _currentSlot;
        private Vector3 _trayPos;
        private float _trayScale = 1.0f;
        private bool _alignUprightOnTray;
        private bool _isHeld;
        private bool _isHovered;
        private bool _isDragging;
        private Vector3 _dragWorldTarget;
        private Collider[] _colliders;
        private float _lubrication = 1.0f;
        private bool _hasBearing;
        private Vector3 _localBoundsCenter;
        private bool _hasLocalBoundsCenter;

        private float _animT;
        private float _blockedShakeTimer;

        private Vector3 _transitionStartPos;
        private Quaternion _transitionStartRot = Quaternion.identity;
        private bool _lastSpinWhileRemoving;
        private float _lastSpinDegrees = 720.0f;

        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();

        public string PartName => _partName;
        public PartSpec Spec => _spec;
        public WatchPartKind Kind => _spec.Kind;
        public WatchSlot CurrentSlot => _currentSlot;
        public Vector3 TrayPos => _trayPos;
        public bool IsOnTray => _currentSlot == null;
        public bool IsHeld => _isHeld;
        public PartDamageKind DamageKind => _damageKind;
        public float MissingToothAngle => _missingToothAngle;
        public float MissingToothHalfArc => _missingToothHalfArc;
        public bool IsBroken => _damageKind != PartDamageKind.None;
        public IReadOnlyList<MeshRenderer> Renderers => _renderers;
        public bool IsDragging => _isDragging;
        public float Lubrication => _lubrication;
        public bool HasBearing => _hasBearing || _currentSlot?.LinkedBody != null;

        public Vector3 LocalBoundsCenter
        {
            get
            {
                if (!_hasLocalBoundsCenter) RecalculateLocalBoundsCenter();
                return _localBoundsCenter;
            }
        }

        public void Initialize(
            string partName,
            PartSpec spec,
            Transform workbenchRoot,
            bool alignUprightOnTray = false,
            PartDamageKind damageKind = PartDamageKind.None
        )
        {
            _partName = partName;
            _spec = spec;
            _workbenchRoot = workbenchRoot;
            _alignUprightOnTray = alignUprightOnTray;
            _damageKind = damageKind;
        }

        public void SetHasBearing(bool hasBearing) => _hasBearing = hasBearing;

        public Vector3 GetWorldBoundsCenter()
        {
            return transform.TransformPoint(LocalBoundsCenter);
        }

        public bool ApplyOil(float amount = 0.35f)
        {
            if (!HasBearing || _lubrication >= 0.995f) return false;

            _lubrication = Mathf.Clamp01(_lubrication + amount);
            _currentSlot?.LinkedBody?.SetLubrication(_lubrication);

            if (_damageKind == PartDamageKind.DryBearing && _lubrication >= 0.995f)
            {
                ClearDamage();
            }

            return true;
        }

        public void SetDamage(PartDamageKind kind, float missingToothAngle = 0.0f, float missingToothHalfArc = 0.55f)
        {
            _damageKind = kind;
            _missingToothAngle = missingToothAngle;
            _missingToothHalfArc = missingToothHalfArc;
            if (kind == PartDamageKind.DryBearing)
            {
                _hasBearing = true;
                _lubrication = 0.0f;
            }
            WatchPartDamageVisuals.ApplyVisualDamage(this);
            _currentSlot?.RefreshPhysicsState();

        }

        public void ClearDamage()
        {
            if (_damageKind == PartDamageKind.None) return;

            PartDamageKind previous = _damageKind;
            _damageKind = PartDamageKind.None;
            WatchPartDamageVisuals.ClearVisualDamage(this);
            _currentSlot?.RefreshPhysicsState();

            if (previous == PartDamageKind.SnappedSpring
                && _spec.Kind == WatchPartKind.BalanceWheel
                && _currentSlot != null
                && _currentSlot.LinkedBody != null
                && _currentSlot.LinkedBody.IsInstalled)
            {
                RotationalBody bal = _currentSlot.LinkedBody;
                if (Mathf.Abs(bal.Angle) < 0.25f && Mathf.Abs(bal.AngularVelocity) < 0.25f)
                {
                    bal.Angle = -1.1f;
                }
            }
        }

        public void SetTrayPlacement(Vector3 trayPos, float trayScale = 1.0f)
        {
            _trayPos = trayPos;
            _trayScale = Mathf.Max(0.1f, trayScale);

            if (_currentSlot == null && _animT >= 0.999f && !_isHeld)
            {
                transform.localPosition = _trayPos;
                transform.localScale = Vector3.one * _trayScale;
            }
        }

        public void SetHeld(bool held) => _isHeld = held && _currentSlot == null;

        public void SetHovered(bool hovered) => _isHovered = hovered;

        public void TriggerBlockedShake() => _blockedShakeTimer = 0.25f;

        public void BeginDrag(Vector3 initalWorldPos)
        {
            _isDragging = true;
            _dragWorldTarget = initalWorldPos;
            SetHeld(true);
            SetCollidersEnabled(false);
        }

        public void UpdateDragWorldPosition(Vector3 worldPos)
        {
            _dragWorldTarget = worldPos;
        }

        public void EndDrag()
        {
            _isDragging = false;
            SetHeld(false);
            SetCollidersEnabled(true);
        }

        public void RefreshRenderers()
        {
            _renderers.Clear();
            GetComponentsInChildren(true, _renderers);
            _hasLocalBoundsCenter = false;
        }

        internal void SetCollidersEnabled(bool enabled)
        {
            if (_colliders == null || _colliders.Length == 0)
            {
                _colliders = GetComponentsInChildren<Collider>(true);
            }

            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null) _colliders[i].enabled = enabled;
            }
        } 

        internal void AttachToSlot(WatchSlot slot, bool immediate)
        {
            _currentSlot = slot;
            _isHeld = false;
            _lastSpinWhileRemoving = slot.SpinWhileRemoving;
            _lastSpinDegrees = slot.SpinDegrees;

            if (slot.WatchRoot != null && transform.parent != slot.WatchRoot)
            {
                transform.SetParent(slot.WatchRoot, worldPositionStays: !immediate);
            }

            if (immediate)
            {
                _animT = 0.0f;
                transform.localPosition = slot.InstalledPos + slot.InstalledOffset;
                transform.localRotation = slot.InstalledRot * slot.DrivenRotation;
                transform.localScale = Vector3.one;
            }
            else
            {
                _animT = 1.0f;
                _transitionStartPos = transform.localPosition;
                _transitionStartRot = transform.localRotation;
            }
        }

        internal void DetachFromSlot(WatchSlot fromSlot, bool immediate)
        {
            if (fromSlot != null)
            {
                _lastSpinWhileRemoving = fromSlot.SpinWhileRemoving;
                _lastSpinDegrees = fromSlot.SpinDegrees;
            }

            _currentSlot = null;
            _isHeld = false;

            if (_workbenchRoot != null && transform.parent != _workbenchRoot)
            {
                transform.SetParent(_workbenchRoot, worldPositionStays: !immediate);
            }

            if (immediate)
            {
                _animT = 1.0f;
                transform.localPosition = _trayPos;
                transform.localScale = Vector3.one * _trayScale;
                if (_alignUprightOnTray) transform.localRotation = Quaternion.identity;
            }
            else
            {
                _animT = 0.0f;
                _transitionStartPos = transform.localPosition;
                _transitionStartRot = transform.localRotation;
            }
        }

        private void Start()
        {
            RefreshRenderers();
        }

        private void Update()
        {
            if (_isDragging)
            {
                float dragLerp = 1.0f - Mathf.Exp(-24.0f * Time.deltaTime);
                Vector3 targetRootPos = _dragWorldTarget - transform.TransformVector(LocalBoundsCenter);
                transform.position = Vector3.Lerp(transform.position, targetRootPos, dragLerp);
                return;
            }

            float dt = Time.deltaTime;
            float target = _currentSlot == null ? 1.0f : 0.0f;

            if (Mathf.Abs(_animT - target) < 0.001f)
            {
                _animT = target;
            }
            else
            {
                float dir = target > _animT ? 1.0f : -1.0f;
                _animT = Mathf.Clamp01(_animT + dir * _animSpeed * dt);
            }

            float s = _animT * _animT * (3.0f - 2.0f * _animT);

            Vector3 pos;
            float targetScale;

            if (_currentSlot != null)
            {
                Vector3 slotPos = _currentSlot.InstalledPos + _currentSlot.InstalledOffset;
                pos = Vector3.Lerp(slotPos, _transitionStartPos, s);
                targetScale = Mathf.Lerp(_isHovered ? _hoverScaleInstalled : 1.0f, _trayScale, s);
            }
            else
            {
                Vector3 trayTargetPos = _isHeld ? _trayPos + new Vector3(0.0f, 0.0f, _heldZLift) : _trayPos;
                pos = Vector3.Lerp(_transitionStartPos, trayTargetPos, s);

                float trayTargetScale = _isHeld
                    ? _trayScale * _heldScaleMultiplier
                    : (_isHovered ? _trayScale * _hoverScaleTray : _trayScale);
                targetScale = Mathf.Lerp(1.0f, trayTargetScale, s);
            }

            if (_blockedShakeTimer > 0.0f)
            {
                _blockedShakeTimer = Mathf.Max(0.0f, _blockedShakeTimer - dt);
                pos.x += Mathf.Sin(_blockedShakeTimer * 55.0f) * 0.035f * (_blockedShakeTimer / 0.25f);
            }

            transform.localPosition = pos;
            transform.localScale = Vector3.Lerp(
                transform.localScale,
                Vector3.one * targetScale,
                1.0f - Mathf.Exp(-18.0f * dt)
            );

            bool spin = _currentSlot != null ? _currentSlot.SpinWhileRemoving : _lastSpinWhileRemoving;
            float spinDeg = _currentSlot != null ? _currentSlot.SpinDegrees : _lastSpinDegrees;

            if (spin)
            {
                Quaternion baseRot = _currentSlot != null ? _currentSlot.InstalledRot : _transitionStartRot;
                transform.localRotation = baseRot * Quaternion.Euler(0.0f, 0.0f, s * spinDeg);
            }
            else if (_currentSlot != null)
            {
                Quaternion targetRot = _currentSlot.InstalledRot * _currentSlot.DrivenRotation;
                transform.localRotation = s < 0.01f
                    ? targetRot
                    : Quaternion.Slerp(targetRot, _transitionStartRot, s);
            }
            else if (_alignUprightOnTray)
            {
                transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.identity, dt * 12.0f);
            }
        }

        private void RecalculateLocalBoundsCenter()
        {
            Transform root = transform;
            MeshFilter[] filters = GetComponentsInChildren<MeshFilter>(true);

            Vector3 weightedSum = Vector3.zero;
            float totalVolume = 0.0f;
            Bounds fallbackBounds = default;
            bool hasBounds = false;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mr != null && !mr.enabled) continue;

                Bounds meshBounds = mf.sharedMesh.bounds;
                Matrix4x4 toPart = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;

                Vector3 localCenter = toPart.MultiplyPoint3x4(meshBounds.center);
                Vector3 size = meshBounds.size;
                Vector3 axisX = toPart.MultiplyVector(new Vector3(size.x, 0.0f, 0.0f));
                Vector3 axisY = toPart.MultiplyVector(new Vector3(0.0f, size.y, 0.0f));
                Vector3 axisZ = toPart.MultiplyVector(new Vector3(0.0f, 0.0f, size.z));
                float volume = axisX.magnitude * axisY.magnitude * axisZ.magnitude;

                if (volume > 1e-8f)
                {
                    weightedSum += localCenter * volume;
                    totalVolume += volume;
                }

                if (!hasBounds)
                {
                    fallbackBounds = new Bounds(localCenter, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    fallbackBounds.Encapsulate(localCenter);
                }
            }

            if (totalVolume > 1e-8f)
                _localBoundsCenter = weightedSum / totalVolume;
            else if (hasBounds)
                _localBoundsCenter = fallbackBounds.center;
            else
                _localBoundsCenter = Vector3.zero;

            _hasLocalBoundsCenter = true;
        }
    }
}