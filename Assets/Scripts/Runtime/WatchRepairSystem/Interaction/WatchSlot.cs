using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public enum SlotHighlightState
    {
        Hidden,
        Available,
        HoveredAvailable,
        Blocked,
        HoveredBlocked
    }

    public class WatchSlot : MonoBehaviour
    {
        private static readonly Color AvailableColor = new Color(0.25f, 0.95f, 0.45f, 0.50f);
        private static readonly Color HoveredAvailableColor = new Color(0.55f, 1.0f, 0.65f, 0.80f);
        private static readonly Color BlockedColor = new Color(0.95f, 0.28f, 0.28f, 0.35f);
        private static readonly Color HoveredBlockedColor = new Color(1.0f, 0.35f, 0.35f, 0.65f);

        private string _slotName = "Slot";
        private PartSpec _spec;
        private Vector3 _installedPos;
        private Quaternion _installedRot = Quaternion.identity;
        private Vector3 _installedOffset;
        private Vector3 _targetInstalledOffset;
        private Quaternion _drivenRotation = Quaternion.identity;
        private bool _spinWhileRemoving;
        private float _spinDegrees = 720.0f;

        private WatchPart _installedPart;
        private RotationalBody _linkedBody;
        private WatchSimulation _linkedSim;
        private Action<WatchSlot, WatchPart, bool> _onStateChanged;
        private Action<WatchSlot> _onBlocked;

        private GameObject _markerObj;
        private MeshRenderer _markerRenderer;

        private static Material _sharedOutlineMat;
        private static readonly int _outlineBaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int _outlineColorId = Shader.PropertyToID("_Color");

        private GameObject _outlineRoot;
        private readonly List<MeshRenderer> _outlineRenderers = new List<MeshRenderer>();
        private MaterialPropertyBlock _outlinePropBlock;

        public Transform WatchRoot => transform.parent;
        private readonly List<WatchSlot> _blockers = new List<WatchSlot>();
        private readonly List<WatchSlot> _dependents = new List<WatchSlot>();

        public string SlotName => _slotName;
        public PartSpec Spec => _spec;
        public WatchPartKind Kind => _spec.Kind;
        public Vector3 InstalledPos => _installedPos;
        public Quaternion InstalledRot => _installedRot;
        public Vector3 InstalledOffset => _installedOffset;
        public Quaternion DrivenRotation => _drivenRotation;
        public bool SpinWhileRemoving => _spinWhileRemoving;
        public float SpinDegrees => _spinDegrees;

        public WatchPart InstalledPart => _installedPart;
        public bool IsOccupied => _installedPart != null;
        public bool IsFunctional => _installedPart != null && !_installedPart.IsBroken;
        public RotationalBody LinkedBody => _linkedBody;
        public IReadOnlyList<WatchSlot> Blockers => _blockers;
        public IReadOnlyList<WatchSlot> Dependents => _dependents;

        public void Initialize(
            string slotName,
            PartSpec spec,
            Vector3 installedPos,
            Quaternion installedRot,
            float markerRadius = 0.16f,
            Vector3 markerLocalOffset = default,
            bool spinWhileRemoving = false,
            float spinDegrees = 720.0f)
        {
            _slotName = slotName;
            _spec = spec;
            _installedPos = installedPos;
            _installedRot = installedRot;
            _spinWhileRemoving = spinWhileRemoving;
            _spinDegrees = spinDegrees;

            transform.localPosition = installedPos;
            transform.localRotation = installedRot;

            BuildSocketMarker(Mathf.Clamp(markerRadius, 0.10f, 0.48f), markerLocalOffset);
            SetHighlightState(SlotHighlightState.Hidden);
        }

        public void BuildOutlineFromPart(WatchPart templatePart)
        {
            if (templatePart == null || _outlineRoot != null) return;

            _outlinePropBlock ??= new MaterialPropertyBlock();
            _outlineRoot = new GameObject($"{_slotName}_Outline");
            _outlineRoot.transform.SetParent(transform, false);
            _outlineRoot.transform.localPosition = Vector3.zero;
            _outlineRoot.transform.localRotation = Quaternion.identity;

            Material mat = GetOrCreateOutlineMaterial();
            MeshFilter[] filters = templatePart.GetComponentsInChildren<MeshFilter>(true);
            Transform partRoot = templatePart.transform;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter src = filters[i];
                if (src == null || src.sharedMesh == null) continue;

                string n = src.gameObject.name;
                if (n == "DryBearingResidue" || n == "SpringFractureLine" || n == "MechanismCrack")
                    continue;

                GameObject ghost = new GameObject($"Ghost_{n}");
                ghost.transform.SetParent(_outlineRoot.transform, false);

                Matrix4x4 rel = partRoot.worldToLocalMatrix * src.transform.localToWorldMatrix;
                ghost.transform.localPosition = rel.GetColumn(3);
                ghost.transform.localRotation = rel.rotation;
                ghost.transform.localScale = rel.lossyScale;

                ghost.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                MeshRenderer mr = ghost.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                _outlineRenderers.Add(mr);
            }

            _outlineRoot.SetActive(false);
        }

        public void SetOutlineVisual(SlotHighlightState state, bool wrongToolHint = false)
        {
            SetHighlightState(state);

            if (_outlineRoot == null) return;

            bool show = state != SlotHighlightState.Hidden && !IsOccupied;
            _outlineRoot.SetActive(show);
            if (!show) return;

            Color col;
            if (wrongToolHint)
            {
                col = new Color(1.0f, 0.72f, 0.25f, 0.26f);
            }
            else
            {
                col = state switch
                {
                    SlotHighlightState.HoveredAvailable => new Color(0.35f, 1.0f, 0.55f, 0.62f),
                    SlotHighlightState.Available => new Color(0.35f, 0.92f, 0.58f, 0.28f),
                    SlotHighlightState.HoveredBlocked => new Color(1.0f, 0.35f, 0.35f, 0.50f),
                    SlotHighlightState.Blocked => new Color(1.0f, 0.35f, 0.35f, 0.20f),
                    _ => Color.clear
                };
            }

            _outlinePropBlock ??= new MaterialPropertyBlock();
            _outlinePropBlock.SetColor(_outlineBaseColorId, col);
            _outlinePropBlock.SetColor(_outlineColorId, col);

            for (int i = 0; i < _outlineRenderers.Count; i++)
            {
                if (_outlineRenderers[i] != null)
                {
                    _outlineRenderers[i].SetPropertyBlock(_outlinePropBlock);
                }
            }
        }

        private static Material GetOrCreateOutlineMaterial()
        {
            if (_sharedOutlineMat != null) return _sharedOutlineMat;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            _sharedOutlineMat = new Material(shader);
            _sharedOutlineMat.SetFloat("_Surface", 1.0f);
            _sharedOutlineMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _sharedOutlineMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _sharedOutlineMat.SetInt("_ZWrite", 0);
            _sharedOutlineMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            _sharedOutlineMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return _sharedOutlineMat;
        }

        public void SetInstalledOffset(Vector3 offset) => _targetInstalledOffset = offset;

        public void SetDrivenRotation(Quaternion localRot) => _drivenRotation = localRot;

        public void BindPhysics(WatchSimulation sim, RotationalBody body)
        {
            _linkedSim = sim;
            _linkedBody = body;
            InstalledPart?.SetHasBearing(true);
            SyncPhysicsState();
        }

        public void SetInteractionCallbacks(Action<WatchSlot, WatchPart, bool> onStateChanged, Action<WatchSlot> onBlocked)
        {
            _onStateChanged = onStateChanged;
            _onBlocked = onBlocked;
        }

        public void AddBlocker(WatchSlot blocker)
        {
            if (blocker == null || blocker == this) return;
            if (_blockers.Contains(blocker)) return;
            if (blocker.IsBlockedByTransitive(this)) return;

            _blockers.Add(blocker);
            if (!blocker._dependents.Contains(this))
            {
                blocker._dependents.Add(this);
            }
        }

        public bool IsBlockedByTransitive(WatchSlot candidate)
        {
            for (int i = 0; i < _blockers.Count; i++)
            {
                WatchSlot b = _blockers[i];
                if (b == candidate || b.IsBlockedByTransitive(candidate)) return true;
            }
            return false;
        }

        public bool AcceptsSpec(PartSpec candidate) => _spec.Matches(candidate);

        public bool CanRemove(out List<WatchSlot> activeBlockers)
        {
            activeBlockers = null;
            if (!IsOccupied) return false;

            for (int i = 0; i < _blockers.Count; i++)
            {
                if (_blockers[i] != null && _blockers[i].IsOccupied)
                {
                    activeBlockers ??= new List<WatchSlot>();
                    activeBlockers.Add(_blockers[i]);
                }
            }

            return activeBlockers == null || activeBlockers.Count == 0;
        }

        public bool CanInstall(WatchPart part, out List<WatchSlot> missingSupports)
        {
            missingSupports = null;
            if (IsOccupied || part == null || !part.IsOnTray || !AcceptsSpec(part.Spec)) return false;

            for (int i = 0; i < _dependents.Count; i++)
            {
                if (_dependents[i] != null && !_dependents[i].IsOccupied)
                {
                    missingSupports ??= new List<WatchSlot>();
                    missingSupports.Add(_dependents[i]);
                }
            }

            return missingSupports == null || missingSupports.Count == 0;
        }

        public bool CanRemove(
            WatchToolType activeTool,
            WatchToolCatalogSO toolCatalog,
            out SlotActionFailure failure,
            out List<WatchSlot> activeBlockers,
            out WatchToolType requiredTool)
        {
            requiredTool = toolCatalog != null ? toolCatalog.GetRemoveTool(Kind) : WatchToolType.Hand;
            activeBlockers = null;

            if (!IsOccupied)
            {
                failure = SlotActionFailure.NotOccupied;
                return false;
            }

            if (!CanRemove(out activeBlockers))
            {
                failure = SlotActionFailure.BlockedByParts;
                return false;
            }

            if (HasReachableJammingDebris())
            {
                failure = SlotActionFailure.BlockedByDebris;
                return false;
            }

            if (activeTool != requiredTool)
            {
                failure = SlotActionFailure.WrongTool;
                return false;
            }

            failure = SlotActionFailure.None;
            return true;
        }

        private bool HasReachableJammingDebris()
        {
            if (_linkedSim == null || _linkedBody == null || WatchRoot == null) return false;

            List<DebrisBody> debrisList = _linkedSim.Debris;
            List<GearCollider> colliders = _linkedSim.GearColliders;
            if (debrisList == null || debrisList.Count == 0 || colliders == null) return false;

            const float radialSlack = 0.025f;
            const float axialSlack = 0.015f;

            for (int i = 0; i < debrisList.Count; i++)
            {
                DebrisBody d = debrisList[i];
                if (d == null || d.IsGrabbed) continue;

                bool jamsThisBody = false;
                for (int g = 0; g < colliders.Count; g++)
                {
                    GearCollider col = colliders[g];
                    if (col == null || !col.IsActive || col.Body != _linkedBody) continue;

                    float maxZ = col.HalfThickness + d.HalfThickness + axialSlack;
                    if (Mathf.Abs(d.Z - col.Z) > maxZ) continue;

                    float dx = d.X - col.X;
                    float dy = d.Y - col.Y;
                    float maxR = col.TipRadius + d.Radius + radialSlack;
                    if (dx * dx + dy * dy <= maxR * maxR)
                    {
                        jamsThisBody = true;
                        break;
                    }
                }

                if (jamsThisBody && IsDebrisReachable(d))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsDebrisReachable(DebrisBody d)
        {
            Transform watchRoot = WatchRoot;
            if (watchRoot == null) return true;

            float scaleZ = Mathf.Max(0.001f, Mathf.Abs(watchRoot.lossyScale.z));
            Vector3 rayOrigin = watchRoot.TransformPoint(new Vector3(d.X, d.Y, _linkedSim.DialZ - 0.5f));
            Vector3 debrisCenter = watchRoot.TransformPoint(new Vector3(d.X, d.Y, d.Z));
            Vector3 rayDir = watchRoot.forward;

            float distToCenter = Vector3.Distance(rayOrigin, debrisCenter);
            float debrisFrontDist = distToCenter - (d.HalfThickness * scaleZ);
            const float frontClearance = 0.008f;

            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, rayDir, distToCenter);
            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit hit = hits[i];
                if (hit.collider == null || !hit.collider.transform.IsChildOf(watchRoot)) continue;
                if (hit.collider.GetComponentInParent<WatchDebrisItem>() != null) continue;

                WatchPart part = hit.collider.GetComponentInParent<WatchPart>();
                if (part == null || part.IsOnTray) continue;

                if (hit.distance < debrisFrontDist - frontClearance * scaleZ)
                {
                    return false;
                }
            }

            return true;
        }

        public bool CanInstall(
            WatchPart part,
            WatchToolType activeTool,
            WatchToolCatalogSO toolCatalog,
            out SlotActionFailure failure,
            out List<WatchSlot> missingSupports,
            out WatchToolType requiredTool)
        {
            requiredTool = toolCatalog != null ? toolCatalog.GetInstallTool(Kind) : WatchToolType.Hand;
            missingSupports = null;

            if (IsOccupied)
            {
                failure = SlotActionFailure.AlreadyOccupied;
                return false;
            }

            if (part == null || !part.IsOnTray || !AcceptsSpec(part.Spec))
            {
                failure = SlotActionFailure.IncompatibleSpec;
                return false;
            }

            if (!CanInstall(part, out missingSupports))
            {
                failure = SlotActionFailure.MissingSupports;
                return false;
            }

            if (activeTool != requiredTool)
            {
                failure = SlotActionFailure.WrongTool;
                return false;
            }

            failure = SlotActionFailure.None;
            return true;
        }

        public WatchPart TryRemove()
        {
            if (!CanRemove(out List<WatchSlot> blockers))
            {
                _installedPart?.TriggerBlockedShake();
                _onBlocked?.Invoke(this);
                if (blockers != null && blockers.Count > 0)
                {
                    string names = string.Join(", ", blockers.ConvertAll(b => b.SlotName));
                    Debug.Log($"Cannot remove '{_slotName}' — remove first: {names}");
                }
                return null;
            }

            WatchPart removed = _installedPart;
            _installedPart = null;
            _targetInstalledOffset = Vector3.zero;
            removed.DetachFromSlot(this, immediate: false);

            SyncPhysicsState();
            _onStateChanged?.Invoke(this, removed, true);
            Debug.Log($"Removed '{removed.PartName}' from '{_slotName}'");
            return removed;
        }

        public bool TryInstall(WatchPart part)
        {
            if (part == null || IsOccupied || !AcceptsSpec(part.Spec)) return false;

            if (!CanInstall(part, out List<WatchSlot> missing))
            {
                part.TriggerBlockedShake();
                _onBlocked?.Invoke(this);
                if (missing != null && missing.Count > 0)
                {
                    string names = string.Join(", ", missing.ConvertAll(m => m.SlotName));
                    Debug.Log($"Cannot install into '{_slotName}' — install first: {names}");
                }
                return false;
            }

            _installedPart = part;
            part.AttachToSlot(this, immediate: false);
            SetHighlightState(SlotHighlightState.Hidden);

            SyncPhysicsState();
            _onStateChanged?.Invoke(this, part, false);
            Debug.Log($"Installed '{part.PartName}' into '{_slotName}'");
            return true;
        }

        public WatchPart TryRemove(WatchToolType activeTool, WatchToolCatalogSO toolCatalog)
        {
            if (!CanRemove(activeTool, toolCatalog, out SlotActionFailure failure, out List<WatchSlot> blockers, out WatchToolType required))
            {
                _installedPart?.TriggerBlockedShake();
                _onBlocked?.Invoke(this);

                if (failure == SlotActionFailure.BlockedByParts && blockers != null && blockers.Count > 0)
                {
                    string names = string.Join(", ", blockers.ConvertAll(b => b.SlotName));
                    Debug.Log($"Cannot remove '{_slotName}' — remove first: {names}");
                }
                else if (failure == SlotActionFailure.WrongTool)
                {
                    Debug.Log($"Cannot remove '{_slotName}' — requires {required}");
                }
                else if (failure == SlotActionFailure.BlockedByDebris)
                {
                    Debug.Log($"Cannot remove '{_slotName}' — clear jammed debris with Tweezers first");
                }
                return null;
            }

            return TryRemove();
        }

        public bool TryInstall(WatchPart part, WatchToolType activeTool, WatchToolCatalogSO toolCatalog)
        {
            if (!CanInstall(part, activeTool, toolCatalog, out SlotActionFailure failure, out List<WatchSlot> missing, out WatchToolType required))
            {
                part?.TriggerBlockedShake();
                _onBlocked?.Invoke(this);

                if (failure == SlotActionFailure.MissingSupports && missing != null && missing.Count > 0)
                {
                    string names = string.Join(", ", missing.ConvertAll(m => m.SlotName));
                    Debug.Log($"Cannot install into '{_slotName}' — install first: {names}");
                }
                else if (failure == SlotActionFailure.WrongTool)
                {
                    Debug.Log($"Cannot install into '{_slotName}' — requires {required}");
                }
                return false;
            }

            return TryInstall(part);
        }

        public void SeatImmediate(WatchPart part)
        {
            _installedPart = part;
            part?.AttachToSlot(this, immediate: true);
            SyncPhysicsState();
        }

        public void SetHighlightState(SlotHighlightState state)
        {
            if (_markerObj == null) return;

            bool visible = state != SlotHighlightState.Hidden;
            if (_markerObj.activeSelf != visible) _markerObj.SetActive(visible);
            if (!visible || _markerRenderer == null) return;

            Color c = state switch
            {
                SlotHighlightState.HoveredAvailable => HoveredAvailableColor,
                SlotHighlightState.Available => AvailableColor,
                SlotHighlightState.HoveredBlocked => HoveredBlockedColor,
                _ => BlockedColor
            };

            _markerRenderer.sharedMaterial = WatchParts.GetOrCreateMaterial(c);
        }

        private void BuildSocketMarker(float radius, Vector3 localOffset)
        {
            _markerObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _markerObj.name = "SlotMarker";
            _markerObj.transform.SetParent(transform, false);
            _markerObj.transform.localPosition = localOffset + new Vector3(0.0f, 0.0f, -0.015f);
            _markerObj.transform.localRotation = Quaternion.Euler(90.0f, 0.0f, 0.0f);
            _markerObj.transform.localScale = new Vector3(radius * 2.0f, 0.014f, radius * 2.0f);

            Collider oldCol = _markerObj.GetComponent<Collider>();
            if (oldCol != null) Destroy(oldCol);
            BoxCollider box = _markerObj.AddComponent<BoxCollider>();
            box.size = new Vector3(1.25f, 3.0f, 1.25f);

            _markerRenderer = _markerObj.GetComponent<MeshRenderer>();
        }

        public void RefreshPhysicsState()
        {
            if (LinkedBody != null && InstalledPart != null)
            {
                LinkedBody.SetDamage(InstalledPart.DamageKind, InstalledPart.MissingToothAngle, InstalledPart.MissingToothHalfArc);
                LinkedBody.SetLubrication(InstalledPart.Lubrication);
            }
            SyncPhysicsState();
        }

        private void SyncPhysicsState()
        {
            if (_linkedSim == null || _linkedBody == null) return;

            if (_installedPart != null)
            {
                _linkedBody.SetDamage(
                    _installedPart.DamageKind,
                    _installedPart.MissingToothAngle,
                    _installedPart.MissingToothHalfArc
                );
            }
            else
            {
                _linkedBody.SetDamage(PartDamageKind.None);
            }

            _linkedSim.SetBodyInstalled(_linkedBody, IsOccupied);
        }

        private void Update()
        {
            _installedOffset = Vector3.Lerp(
                _installedOffset,
                _targetInstalledOffset,
                1.0f - Mathf.Exp(-16.0f * Time.deltaTime)
            );
        }
    }
}