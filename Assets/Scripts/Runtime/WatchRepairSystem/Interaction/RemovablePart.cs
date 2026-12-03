//using System;
//using System.Collections.Generic;
//using UnityEngine;

//namespace Horology
//{
//    public enum WatchPartKind
//    {
//        Screw,
//        HandCap,
//        Hand,
//        AlarmHand,
//        Dial,
//        SectorPlate,
//        Gear,
//        PalletFork,
//        BalanceWheel,
//        Crown,
//        WindingGear,
//        SettingGear,
//        ChronographLever,
//        AlarmGear,
//        AlarmMechanism
//    }

//    public class RemovablePart : MonoBehaviour
//    {
//        [SerializeField] private string _partName = "Part";
//        [SerializeField] private WatchPartKind _kind = WatchPartKind.Gear;
//        [SerializeField] private Vector3 _installedPos = Vector3.zero;
//        [SerializeField] private Vector3 _removedPos = Vector3.zero;
//        [SerializeField] private float _removedScale = 1.0f;
//        [SerializeField] private bool _isRemoved;
//        [SerializeField] private float _animSpeed = 4.5f;
//        [SerializeField] private bool _spinWhileRemoving;
//        [SerializeField] private float _spinDegrees = 720.0f;
//        [SerializeField] private bool _alignUprightWhenRemoved;

//        private float _animT;
//        private float _blockedShakeTimer;
//        private Vector3 _installedOffset = Vector3.zero;
//        private Vector3 _targetInstalledOffset = Vector3.zero;

//        private RotationalBody _linkedBody;
//        private WatchSimulation _linkedSim;
//        private Action<RemovablePart, bool> _onStateChanged;
//        private Action<RemovablePart> _onBlocked;

//        private readonly List<RemovablePart> _blockers = new List<RemovablePart>();
//        private readonly List<RemovablePart> _dependents = new List<RemovablePart>();
//        private readonly List<MeshRenderer> _renderers = new List<MeshRenderer>();

//        public string PartName => _partName;
//        public WatchPartKind Kind => _kind;
//        public bool IsRemoved => _isRemoved;
//        public RotationalBody LinkedBody => _linkedBody;
//        public IReadOnlyList<RemovablePart> Blockers => _blockers;
//        public IReadOnlyList<RemovablePart> Dependents => _dependents;
//        public IReadOnlyList<MeshRenderer> Renderers => _renderers;

//        public void Initialize(
//            string partName,
//            WatchPartKind kind,
//            Vector3 installedPos,
//            Vector3 removedPos,
//            bool startRemoved = false,
//            bool spinWhileRemoving = false,
//            float spinDegrees = 720.0f,
//            bool alignUprightWhenRemoved = false,
//            float removedScale = 1.0f)
//        {
//            _partName = partName;
//            _kind = kind;
//            _installedPos = installedPos;
//            _removedPos = removedPos;
//            _removedScale = Mathf.Max(0.1f, removedScale);
//            _isRemoved = startRemoved;
//            _spinWhileRemoving = spinWhileRemoving;
//            _spinDegrees = spinDegrees;
//            _alignUprightWhenRemoved = alignUprightWhenRemoved;

//            _animT = startRemoved ? 1.0f : 0.0f;
//            transform.localPosition = _isRemoved ? _removedPos : _installedPos;
//            transform.localScale = Vector3.one * (_isRemoved ? _removedScale : 1.0f);
//            if (_isRemoved && _alignUprightWhenRemoved)
//            {
//                transform.localRotation = Quaternion.identity;
//            }
//        }

//        public void SetRemovedPlacement(Vector3 removedPos, float removedScale = 1.0f)
//        {
//            _removedPos = removedPos;
//            _removedScale = Mathf.Max(0.1f, removedScale);

//            if (_isRemoved && _animT >= 0.999f)
//            {
//                transform.localPosition = _removedPos;
//                transform.localScale = Vector3.one * _removedScale;
//            }
//        }

//        public void SetInstalledOffset(Vector3 offset)
//        {
//            _targetInstalledOffset = offset;
//        }

//        public void BindPhysics(WatchSimulation sim, RotationalBody body)
//        {
//            _linkedSim = sim;
//            _linkedBody = body;

//            if (_linkedSim != null && _linkedBody != null)
//            {
//                _linkedSim.SetBodyInstalled(_linkedBody, !_isRemoved);
//            }
//        }

//        public void SetInteractionCallbacks(Action<RemovablePart, bool> onStateChanged, Action<RemovablePart> onBlocked)
//        {
//            _onStateChanged = onStateChanged;
//            _onBlocked = onBlocked;
//        }

//        public void RefreshRenderers()
//        {
//            _renderers.Clear();
//            GetComponentsInChildren(true, _renderers);
//        }

//        public void AddBlocker(RemovablePart blocker)
//        {
//            if (blocker == null || blocker == this) return;
//            if (_blockers.Contains(blocker)) return;
//            if (blocker.IsBlockedByTransitive(this)) return;

//            _blockers.Add(blocker);
//            if (!blocker._dependents.Contains(this))
//            {
//                blocker._dependents.Add(this);
//            }
//        }

//        public bool IsBlockedByTransitive(RemovablePart candidate)
//        {
//            for (int i = 0; i < _blockers.Count; i++)
//            {
//                RemovablePart b = _blockers[i];
//                if (b == candidate || b.IsBlockedByTransitive(candidate)) return true;
//            }
//            return false;
//        }

//        public bool CanRemove(out List<RemovablePart> activeBlockers)
//        {
//            activeBlockers = null;
//            if (_isRemoved) return false;

//            for (int i = 0; i < _blockers.Count; i++)
//            {
//                if (_blockers[i] != null && !_blockers[i]._isRemoved)
//                {
//                    if (activeBlockers == null) activeBlockers = new List<RemovablePart>();
//                    activeBlockers.Add(_blockers[i]);
//                }
//            }

//            return activeBlockers == null || activeBlockers.Count == 0;
//        }

//        public bool CanReinstall(out List<RemovablePart> missingSupports)
//        {
//            missingSupports = null;
//            if (!_isRemoved) return false;

//            for (int i = 0; i < _dependents.Count; i++)
//            {
//                if (_dependents[i] != null && _dependents[i]._isRemoved)
//                {
//                    if (missingSupports == null) missingSupports = new List<RemovablePart>();
//                    missingSupports.Add(_dependents[i]);
//                }
//            }

//            return missingSupports == null || missingSupports.Count == 0;
//        }

//        public bool CanToggleNow()
//        {
//            return _isRemoved
//                ? CanReinstall(out _)
//                : CanRemove(out _);
//        }

//        public bool TryToggle()
//        {
//            return _isRemoved ? TryReinstall() : TryRemove();
//        }

//        public bool TryRemove()
//        {
//            if (!CanRemove(out List<RemovablePart> blockers))
//            {
//                _blockedShakeTimer = 0.25f;
//                _onBlocked?.Invoke(this);
//                if (blockers != null && blockers.Count > 0)
//                {
//                    string names = string.Join(", ", blockers.ConvertAll(b => b.PartName));
//                    Debug.Log($"Cannot remove '{_partName}' — remove first: {names}");
//                }
//                return false;
//            }

//            ApplyRemovedState(true);
//            Debug.Log($"Removed '{_partName}'");
//            return true;
//        }

//        public bool TryReinstall()
//        {
//            if (!CanReinstall(out List<RemovablePart> missing))
//            {
//                _blockedShakeTimer = 0.25f;
//                _onBlocked?.Invoke(this);
//                if (missing != null && missing.Count > 0)
//                {
//                    string names = string.Join(", ", missing.ConvertAll(m => m.PartName));
//                    Debug.Log($"Cannot reinstall '{_partName}' — install first: {names}");
//                }
//                return false;
//            }

//            ApplyRemovedState(false);
//            Debug.Log($"Reinstalled '{_partName}'");
//            return true;
//        }

//        public void SetRemovedImmediate(bool removed)
//        {
//            _isRemoved = removed;
//            _animT = removed ? 1.0f : 0.0f;
//            transform.localPosition = _isRemoved ? _removedPos : (_installedPos + _installedOffset);
//            transform.localScale = Vector3.one * (_isRemoved ? _removedScale : 1.0f);

//            if (_linkedSim != null && _linkedBody != null)
//            {
//                _linkedSim.SetBodyInstalled(_linkedBody, !_isRemoved);
//            }
//        }

//        private void ApplyRemovedState(bool removed)
//        {
//            _isRemoved = removed;
//            if (removed) _targetInstalledOffset = Vector3.zero;

//            if (_linkedSim != null && _linkedBody != null)
//            {
//                _linkedSim.SetBodyInstalled(_linkedBody, !_isRemoved);
//            }

//            _onStateChanged?.Invoke(this, _isRemoved);
//        }

//        private void Start()
//        {
//            RefreshRenderers();
//            _animT = _isRemoved ? 1.0f : 0.0f;
//            transform.localPosition = _isRemoved ? _removedPos : (_installedPos + _installedOffset);
//            transform.localScale = Vector3.one * (_isRemoved ? _removedScale : 1.0f);
//        }

//        private void Update()
//        {
//            float target = _isRemoved ? 1.0f : 0.0f;
//            if (Mathf.Abs(_animT - target) < 0.001f)
//            {
//                _animT = target;
//            }
//            else
//            {
//                float dir = target > _animT ? 1.0f : -1.0f;
//                _animT = Mathf.Clamp01(_animT + dir * _animSpeed * Time.deltaTime);
//            }

//            _installedOffset = Vector3.Lerp(_installedOffset, _targetInstalledOffset, 1.0f - Mathf.Exp(-16.0f * Time.deltaTime));

//            float s = _animT * _animT * (3.0f - 2.0f * _animT);
//            Vector3 installedCurrent = _installedPos + _installedOffset;
//            Vector3 pos = installedCurrent + (_removedPos - installedCurrent) * s;

//            if (_blockedShakeTimer > 0.0f)
//            {
//                _blockedShakeTimer = Mathf.Max(0.0f, _blockedShakeTimer - Time.deltaTime);
//                float shake = Mathf.Sin(_blockedShakeTimer * 55.0f) * 0.035f * (_blockedShakeTimer / 0.25f);
//                pos.x += shake;
//            }

//            transform.localPosition = pos;
//            transform.localScale = Vector3.one * Mathf.Lerp(1.0f, _removedScale, s);

//            if (_spinWhileRemoving)
//            {
//                transform.localRotation = Quaternion.Euler(0.0f, 0.0f, s * _spinDegrees);
//            }
//            else if (_alignUprightWhenRemoved && _isRemoved)
//            {
//                transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.identity, Time.deltaTime * 12.0f);
//            }
//        }
//    }
//}