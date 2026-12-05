using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchController : MonoBehaviour
    {
        [Header("Simulation Tuning")]
        [SerializeField] private int _substeps = 40;
        [SerializeField] private int _solverIterations = 10;
        [SerializeField] private float _mainspringStiffness = 2.5f;
        [SerializeField] private float _initialWind = 20.0f;
        [SerializeField] private float _targetHz = 2.5f;
        [SerializeField] private float _visualScale = 0.35f;
        [SerializeField] private float _dialAlpha = 0.85f;

        [Header("Audio")]
        [SerializeField] private WatchAudioProfileSO _audioProfile;

        public WatchDiagnosticReport InitialReport { get; private set; }

        private struct BodySlotBinding
        {
            public RotationalBody Body;
            public WatchSlot Slot;
        }

        private float _workAreaVMin = 0.23f;
        private float _workAreaVMax = 0.96f;
        private float _maxWatchScale = 1.0f;
        private float _watchBehindToolbarOffset = 0.12f;

        private readonly WatchSimulation _sim = new WatchSimulation();
        private readonly List<BodySlotBinding> _syncedSlots = new List<BodySlotBinding>();
        private readonly List<WatchSlot> _slots = new List<WatchSlot>();
        private readonly List<WatchPart> _parts = new List<WatchPart>();
        private readonly List<WatchMechanism> _mechanisms = new List<WatchMechanism>();

        private WatchAudio _audio;
        private WatchType _watchType = WatchType.Wristwatch;

        private float _realElapsedSeconds;
        private int _totalTicks;
        private float _lastTickTime;
        private float _measuredHz;
        private float _telemetryTimer;

        public WatchSimulation Sim => _sim;
        public WatchAudio Audio => _audio;
        public WatchType WatchType { get => _watchType; set => _watchType = value; }
        public float MainspringStiffness { get => _mainspringStiffness; set => _mainspringStiffness = value; }
        public float InitialWind { get => _initialWind; set => _initialWind = value; }
        public float TargetHz { get => _targetHz; set => _targetHz = value; }
        public float VisualScale { get => _visualScale; set => _visualScale = value; }
        public float DialAlpha { get => _dialAlpha; set => _dialAlpha = value; }

        public float WorkAreaVMin { get => _workAreaVMin; set => _workAreaVMin = value; }
        public float WorkAreaVMax { get => _workAreaVMax; set => _workAreaVMax = value; }
        public float MaxWatchScale { get => _maxWatchScale; set => _maxWatchScale = value; }
        public float WatchBehindToolbarOffset { get => _watchBehindToolbarOffset; set => _watchBehindToolbarOffset = value; }

        public RotationalBody BarrelBody { get; set; }
        public Mainspring Mainspring { get; set; }
        public Hairspring Hairspring { get; set; }
        public SwissLeverEscapement Escapement { get; set; }
        public IReadOnlyList<WatchSlot> Slots => _slots;
        public IReadOnlyList<WatchPart> Parts => _parts;
        public WorkbenchTray LeftTray { get; set; }
        public WorkbenchTray RightTray { get; set; }
        public float CaseRadius { get; set; }

        public void RepackTrays(Rect leftWatchLocalBounds, Rect rightWatchLocalBounds)
        {
            LeftTray?.PackIntoBounds(leftWatchLocalBounds, minScale: 0.12f);
            RightTray?.PackIntoBounds(rightWatchLocalBounds, minScale: 0.12f);
        }

        public void SetAudioProfile(WatchAudioProfileSO profile)
        {
            _audioProfile = profile;
            if (_audio == null)
            {
                _audio = GetComponent<WatchAudio>() ?? gameObject.AddComponent<WatchAudio>();
            }
            _audio.Initialize(_audioProfile);
        }

        public T AddMechanism<T>() where T : WatchMechanism
        {
            T mech = gameObject.AddComponent<T>();
            mech.BindController(this);
            _mechanisms.Add(mech);
            return mech;
        }

        public T GetMechanism<T>() where T : WatchMechanism
        {
            for (int i = 0; i < _mechanisms.Count; i++)
            {
                if (_mechanisms[i] is T typed) return typed;
            }
            return null;
        }

        public void RegisterPart(WatchPart part)
        {
            if (part != null && !_parts.Contains(part))
            {
                _parts.Add(part);
            }
        }

        public bool SetManualError(
            string slotOrPartName,
            WatchFaultKind faultKind,
            float missingToothAngle = 0.0f,
            float missingToothHalfArc = 0.58f
        )
        {
            if (faultKind == WatchFaultKind.LooseDebris)
            {
                WatchDebrisSystem debris = GetComponent<WatchDebrisSystem>();
                if (debris == null) return false;
                debris.SpawnLooseDebris();
                return true;
            }

            if (faultKind == WatchFaultKind.JammedByDebris)
            {
                if (!TryFindSlotOrPart(slotOrPartName, out WatchSlot slot, out _)) return false;
                if (slot == null || slot.LinkedBody == null) return false;

                WatchDebrisSystem debris = GetComponent<WatchDebrisSystem>();
                return debris != null && debris.SpawnDebrisOnBody(slot.LinkedBody);
            }

            PartDamageKind damage = faultKind switch
            {
                WatchFaultKind.MissingTeeth => PartDamageKind.MissingTeeth,
                WatchFaultKind.SnappedSpring => PartDamageKind.SnappedSpring,
                WatchFaultKind.BentPivot => PartDamageKind.BentPivot,
                WatchFaultKind.DryBearing => PartDamageKind.DryBearing,
                _ => PartDamageKind.LooseMechanism
            };

            return SetManualDamage(slotOrPartName, damage, missingToothAngle, missingToothHalfArc);
        }

        public bool SetManualDamage(
            string slotOrPartName,
            PartDamageKind damageKind,
            float missingToothAngle = 0.0f,
            float missingToothHalfArc = 0.58f)
        {
            if (!TryFindSlotOrPart(slotOrPartName, out _, out WatchPart part) || part == null)
            {
                Debug.LogWarning($"[WatchController] Could not find slot or part '{slotOrPartName}' to apply {damageKind}.");
                return false;
            }

            if (damageKind == PartDamageKind.None)
            {
                part.ClearDamage();
                return true;
            }

            part.SetDamage(damageKind, missingToothAngle, missingToothHalfArc);
            return true;
        }

        public bool ClearManualDamage(string slotOrPartName)
        {
            if (!TryFindSlotOrPart(slotOrPartName, out _, out WatchPart part) || part == null)
                return false;

            part.ClearDamage();
            return true;
        }

        public RotationalBody AddBody(string bodyName, float inertia, float viscousDamping, float dryFriction)
        {
            RotationalBody body = new RotationalBody(bodyName, inertia, viscousDamping, dryFriction);
            _sim.Bodies.Add(body);
            return body;
        }

        public GearCollider AddCollider(GearCollider col)
        {
            _sim.GearColliders.Add(col);
            return col;
        }

        public void BindSlotToBody(RotationalBody body, WatchSlot slot)
        {
            if (body == null || slot == null) return;
            _syncedSlots.Add(new BodySlotBinding { Body = body, Slot = slot });
        }

        public void RegisterSlot(WatchSlot slot)
        {
            if (slot == null || _slots.Contains(slot)) return;

            _slots.Add(slot);
            slot.SetInteractionCallbacks(HandleSlotStateChanged, HandleSlotBlocked);
        }

        public void HandleWatchTick(float impulse)
        {
            _totalTicks++;
            float dtTick = _realElapsedSeconds - _lastTickTime;
            if (dtTick > 0.001f)
            {
                float instantHz = 0.5f / dtTick;
                _measuredHz = _measuredHz == 0.0f
                    ? instantHz
                    : _measuredHz + (instantHz - _measuredHz) * 0.2f;
            }
            _lastTickTime = _realElapsedSeconds;
            _audio?.PlayTick(impulse);
        }

        public float GetPhysicalWatchSeconds()
        {
            if (_sim.SecondHandBody == null) return 0.0f;
            return (-_sim.SecondHandBody.Angle / (2.0f * Mathf.PI)) * 60.0f;
        }

        public float GetSecondsTime()
        {
            if (_sim.SecondHandBody == null) return -1.0f;
            float cwRad = WatchUtil.WrapAnglePos(-_sim.SecondHandBody.Angle);
            return (cwRad / (2.0f * Mathf.PI)) * 60.0f;
        }

        public float GetMinuteHandTime()
        {
            if (_sim.MinuteHandBody == null) return -1.0f;
            float cwRad = WatchUtil.WrapAnglePos(-_sim.MinuteHandBody.Angle);
            return (cwRad / (2.0f * Mathf.PI)) * 60.0f;
        }

        public float GetHourHandTime()
        {
            if (_sim.HourHandBody == null) return -1.0f;
            float cwRad = WatchUtil.WrapAnglePos(-_sim.HourHandBody.Angle);
            return (cwRad / (2.0f * Mathf.PI)) * 12.0f;
        }

        public float AlarmHand()
        {
            if (_sim.AlarmWheelBody == null) return -1.0f;
            float cwRad = WatchUtil.WrapAnglePos(-_sim.AlarmWheelBody.Angle);
            return (cwRad / (2.0f * Mathf.PI)) * 12.0f;
        }

        public bool IsAlarmRinging()
        {
            AlarmClockMechanism alarm = GetMechanism<AlarmClockMechanism>();
            return alarm != null && alarm.IsRinging;
        }

        public bool IsAlarmArmed()
        {
            AlarmClockMechanism alarm = GetMechanism<AlarmClockMechanism>();
            return alarm != null && alarm.IsArmed;
        }

        public bool TryGetAlarmTime(out int hours, out int minutes)
        {
            if (_sim.AlarmWheelBody == null)
            {
                hours = 0;
                minutes = 0;
                return false;
            }

            float cwRad = WatchUtil.WrapAnglePos(-_sim.AlarmWheelBody.Angle);
            float toalMinutes = (cwRad / (2.0f * Mathf.PI)) * 720.0f;

            hours = Mathf.FloorToInt(toalMinutes / 60.0f);
            minutes = Mathf.FloorToInt(toalMinutes % 60.0f);

            if (hours == 0) hours = 12;
            return true;
        }

        public (int hour, int minute, int seconds) GetWatchTime()
        {
            int hours = Mathf.FloorToInt(GetHourHandTime());
            if (hours == 0) hours = 12;

            int minutes = Mathf.FloorToInt(GetMinuteHandTime()) % 60;
            int seconds = Mathf.FloorToInt(GetSecondsTime()) % 60;

            return (hours, minutes, seconds);
        }

        private void Awake()
        {
            _audio = GetComponent<WatchAudio>() ?? gameObject.AddComponent<WatchAudio>();
            _audio.Initialize(_audioProfile);
        }

        private void FixedUpdate()
        {
            _sim.Step(Time.fixedDeltaTime, _substeps, _solverIterations);
            _realElapsedSeconds += Time.fixedDeltaTime;
            if (_realElapsedSeconds - _lastTickTime > 1.5f)
            {
                _measuredHz = 0.0f;
            }
        }

        private void Update()
        {
            SyncBodyTransforms();
            UpdateUnwindAudio();
            UpdateTelemetry();
        }

        private bool TryFindSlotOrPart(string slotOrPartName, out WatchSlot foundSlot, out WatchPart foundPart)
        {
            foundSlot = null;
            foundPart = null;
            if (string.IsNullOrEmpty(slotOrPartName)) return false;

            for (int i = 0; i < _slots.Count; i++)
            {
                WatchSlot slot = _slots[i];
                if (slot == null) continue;
                if (string.Equals(slot.SlotName, slotOrPartName, System.StringComparison.OrdinalIgnoreCase))
                {
                    foundSlot = slot;
                    foundPart = slot.InstalledPart;
                    return true;
                }
            }

            for (int i = 0; i < _parts.Count; i++)
            {
                WatchPart part = _parts[i];
                if (part == null) continue;
                if (string.Equals(part.PartName, slotOrPartName, System.StringComparison.OrdinalIgnoreCase))
                {
                    foundPart = part;
                    foundSlot = part.CurrentSlot;
                    return true;
                }
            }

            return false;
        }

        private void SyncBodyTransforms()
        {
            for (int i = 0; i < _syncedSlots.Count; i++)
            {
                BodySlotBinding binding = _syncedSlots[i];
                if (binding.Body == null || binding.Slot == null || !binding.Slot.IsOccupied) continue;
                binding.Slot.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, binding.Body.Angle * Mathf.Rad2Deg));
            }
        }

        private void UpdateUnwindAudio()
        {
            if (_audio == null) return;

            float barrelSpeed = (BarrelBody != null && BarrelBody.IsInstalled)
                ? Mathf.Abs(BarrelBody.AngularVelocity)
                : 0.0f;

            float maxTrainSpeed = 0.0f;
            RotationalBody balanceBody = Escapement?.BalanceWheel;
            RotationalBody forkBody = Escapement?.PalletFork;

            for (int i = 0; i < _sim.Bodies.Count; i++)
            {
                RotationalBody body = _sim.Bodies[i];
                if (body == null || !body.IsInstalled || body == balanceBody || body == forkBody) continue;

                float speed = Mathf.Abs(body.AngularVelocity);
                if (speed > maxTrainSpeed) maxTrainSpeed = speed;
            }

            float remainingWind = Mainspring != null ? Mainspring.RemainingWind : 0.0f;
            _audio.UpdateUnwindWhir(barrelSpeed, maxTrainSpeed, remainingWind, Time.deltaTime);
        }

        private void UpdateTelemetry()
        {
            _telemetryTimer += Time.deltaTime;
            if (_telemetryTimer < 1.0f) return;

            _telemetryTimer = 0.0f;
            float watchSec = GetPhysicalWatchSeconds();
            float drift = watchSec - _realElapsedSeconds;
            float powerReserve = Mainspring != null ? Mainspring.RemainingWind : 0.0f;

            //Debug.Log(
            //    $"GO: {gameObject.name} | " +
            //    $"Watch: {watchSec:F2}s | Real: {_realElapsedSeconds:F2}s | Drift: {drift:F2}s | " +
            //    $"Beat: {_measuredHz:F2} Hz | Ticks: {_totalTicks} | Mainspring: {powerReserve:F2} rad | Debris: {_sim.Debris.Count}"
            //);
        }

        private void HandleSlotStateChanged(WatchSlot slot, WatchPart part, bool isRemoved)
        {
            if (slot == null) return;

            for (int i = 0; i < _mechanisms.Count; i++)
            {
                _mechanisms[i].OnSlotStateChanged(slot, part, isRemoved);
            }

            if (_audio == null) return;
            if (isRemoved) _audio.PlayPartRemoved(slot.Kind);
            else _audio.PlayPartInstalled(slot.Kind);
        }

        private void HandleSlotBlocked(WatchSlot slot)
        {
            _audio?.PlayPartBlocked();
        }

        public WatchDiagnosticReport EvaluateDiagnostics(WatchComplaintCatalogSO catalog = null)
        {
            return WatchDiagnostics.Analyze(this, catalog);
        }

        public WatchDiagnosticReport CaptureInitialDiagnostics(WatchComplaintCatalogSO catalog = null)
        {
            InitialReport = WatchDiagnostics.Analyze(this, catalog);
            return InitialReport;
        }
    }
}