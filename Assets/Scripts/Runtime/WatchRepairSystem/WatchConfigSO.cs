using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public enum WatchType
    {
        Wristwatch,
        PocketWatch,
        AlarmClock,
        Stopwatch
    }

    [CreateAssetMenu(fileName = "WatchConfig", menuName = "Watch Sim/Watch Config")]
    public class WatchConfigSO : ScriptableObject
    {
        [Header("Core Setup")]
        [SerializeField] private WatchType _type = WatchType.Wristwatch;
        [SerializeField] private uint _seed = 1337;
        [SerializeField] private int _intermediateWheels = 2;
        [SerializeField] private int _panelCount = 4;
        [SerializeField] private int _pillarCount = 6;
        [SerializeField] private bool _startWithPanelsInstalled = true;

        [Header("Workbench Setup")]
        [SerializeField] private float _workAreaVMin = 0.2f;
        [SerializeField] private float _workAreaVMax = 0.8f;
        [SerializeField] private float _maxWatchScale = 1.0f;
        [SerializeField] private float _watchBehindToolbarOffset = 0.12f;

        [Header("Dimensions/Timing")]
        [SerializeField] private float _timeScale = 1.0f;
        [SerializeField] private float _visualScale = 0.35f;
        [SerializeField] private float _caseRadiusUnits = 6.8f;
        [SerializeField] private float _layerSpacing = 0.056f;
        [SerializeField] private float _backplateThickness = 0.022f;
        [SerializeField] private float _targetHz = 2.5f;
        [SerializeField] private float _mainspringStiffness = 2.5f;
        [SerializeField] private float _initialWind = 20.0f;
        [SerializeField] private float _maxWindAngle = 40.0f;
        [SerializeField] private bool _allowCrownRemoval = true;
        [SerializeField] private bool _stopwatchStartsPaused = false;
        [SerializeField] private float _initialAlarmHours = 0.25f;
        [SerializeField] private float _alarmSnoozeMinutes = 15.0f;
        [SerializeField] private bool _alarmArmedByDefault = true;

        [Header("Damage")]
        [SerializeField] private int _brokenPartCount = 2;

        [Header("Visual Theme")]
        [SerializeField] private Color _caseColor = new Color(0.34f, 0.36f, 0.40f, 1.0f);
        [SerializeField] private Color _plateColor = new Color(0.17f, 0.18f, 0.21f, 1.0f);
        [SerializeField] private Color _bridgeColor = new Color(0.44f, 0.45f, 0.49f, 1.0f);
        [SerializeField] private Color _accentColor = new Color(0.78f, 0.65f, 0.32f, 1.0f);
        [SerializeField] private Color _dialColor = new Color(0.92f, 0.90f, 0.84f, 0.85f);
        [SerializeField] private Color _strapColor = new Color(0.24f, 0.15f, 0.10f, 1.0f);

        public WatchType Type { get => _type; set => _type = value; }
        public uint Seed { get => _seed; set => _seed = value; }
        public int IntermediateWheels { get => _intermediateWheels; set => _intermediateWheels = value; }
        public int PanelCount { get => _panelCount; set => _panelCount = value; }
        public int PillarCount { get => _pillarCount; set => _pillarCount = value; }
        public bool StartWithPanelsInstalled { get => _startWithPanelsInstalled; set => _startWithPanelsInstalled = value; }

        public float TimeScale { get => _timeScale; set => _timeScale = value; }
        public float MaxWatchScale { get => _maxWatchScale; set => _maxWatchScale = value; }
        public float WorkAreaVMin { get => _workAreaVMin; set => _workAreaVMin = value; }
        public float WorkAreaVMax { get => _workAreaVMax; set => _workAreaVMax = value; }
        public float WatchBehindToolbarOffset { get => _watchBehindToolbarOffset; set => _watchBehindToolbarOffset = value; }

        public float VisualScale { get => _visualScale; set => _visualScale = value; }
        public float CaseRadiusUnits { get => _caseRadiusUnits; set => _caseRadiusUnits = value; }
        public float LayerSpacing { get => _layerSpacing; set => _layerSpacing = value; }
        public float BackplateThickness { get => _backplateThickness; set => _backplateThickness = value; }
        public float TargetHz { get => _targetHz; set => _targetHz = value; }
        public float MainspringStiffness { get => _mainspringStiffness; set => _mainspringStiffness = value; }
        public float InitialWind { get => _initialWind; set => _initialWind = value; }
        public float MaxWindAngle { get => _maxWindAngle; set => _maxWindAngle = value; }
        public bool AllowCrownRemoval { get => _allowCrownRemoval; set => _allowCrownRemoval = value; }
        public bool StopwatchStartsPaused { get => _stopwatchStartsPaused; set => _stopwatchStartsPaused = value; }
        public float InitialAlarmHours { get => _initialAlarmHours; set => _initialAlarmHours = value; }
        public float AlarmSnoozeMinutes { get => _alarmSnoozeMinutes; set => _alarmSnoozeMinutes = value; }
        public bool AlarmArmedByDefault { get => _alarmArmedByDefault; set => _alarmArmedByDefault = value; }

        public Color CaseColor { get => _caseColor; set => _caseColor = value; }
        public Color PlateColor { get => _plateColor; set => _plateColor = value; }
        public Color BridgeColor { get => _bridgeColor; set => _bridgeColor = value; }
        public Color AccentColor { get => _accentColor; set => _accentColor = value; }
        public Color DialColor { get => _dialColor; set => _dialColor = value; }
        public Color StrapColor { get => _strapColor; set => _strapColor = value; }

        public int BrokenPartCount { get => _brokenPartCount; set => _brokenPartCount = Mathf.Max(0, value); }

        [ContextMenu("Apply Current Type Preset")]
        public void ApplyCurrentTypePreset()
        {
            ApplyPreset(_type, _seed);
        }

        public void ApplyPreset(WatchType watchType, uint watchSeed = 1337)
        {
            _type = watchType;
            _seed = watchSeed;

            switch (watchType)
            {
                case WatchType.Wristwatch:
                    _intermediateWheels = 2;
                    _panelCount = 3;
                    _caseRadiusUnits = 6.8f;
                    _layerSpacing = 0.052f;
                    _backplateThickness = 0.020f;
                    _targetHz = 2.5f;
                    _workAreaVMax = 1.4f;
                    _workAreaVMin = -0.3f;
                    _maxWatchScale = 4.0f;
                    _caseColor = new Color(0.38f, 0.40f, 0.44f, 1.0f);
                    _plateColor = new Color(0.17f, 0.18f, 0.21f, 1.0f);
                    _bridgeColor = new Color(0.46f, 0.48f, 0.52f, 1.0f);
                    _accentColor = new Color(0.80f, 0.68f, 0.35f, 1.0f);
                    _dialColor = new Color(0.92f, 0.90f, 0.84f, 1.0f);
                    _strapColor = new Color(0.26f, 0.16f, 0.10f, 1.0f);
                    break;

                case WatchType.PocketWatch:
                    _intermediateWheels = 3;
                    _panelCount = 5;
                    _caseRadiusUnits = 7.4f;
                    _layerSpacing = 0.058f;
                    _backplateThickness = 0.026f;
                    _targetHz = 2.5f;
                    _workAreaVMax = 1.0f;
                    _workAreaVMin = 0.2f;
                    _maxWatchScale = 4.0f;
                    _caseColor = new Color(0.76f, 0.60f, 0.26f, 1.0f);
                    _plateColor = new Color(0.26f, 0.22f, 0.15f, 1.0f);
                    _bridgeColor = new Color(0.68f, 0.55f, 0.28f, 1.0f);
                    _accentColor = new Color(0.88f, 0.74f, 0.36f, 1.0f);
                    _dialColor = new Color(0.96f, 0.93f, 0.84f, 1.0f);
                    break;

                case WatchType.AlarmClock:
                    _intermediateWheels = 2;
                    _panelCount = 3;
                    _caseRadiusUnits = 7.6f;
                    _layerSpacing = 0.068f;
                    _backplateThickness = 0.032f;
                    _targetHz = 2.0f;
                    _workAreaVMax = 1.0f;
                    _workAreaVMin = 0.2f;
                    _maxWatchScale = 4.0f;
                    _watchBehindToolbarOffset = -0.3f;
                    _caseColor = new Color(0.24f, 0.42f, 0.44f, 1.0f);
                    _plateColor = new Color(0.18f, 0.20f, 0.22f, 1.0f);
                    _bridgeColor = new Color(0.62f, 0.50f, 0.30f, 1.0f);
                    _accentColor = new Color(0.82f, 0.64f, 0.30f, 1.0f);
                    _dialColor = new Color(0.95f, 0.94f, 0.90f, 1.0f);
                    break;

                case WatchType.Stopwatch:
                    _intermediateWheels = 3;
                    _panelCount = 4;
                    _caseRadiusUnits = 7.0f;
                    _layerSpacing = 0.054f;
                    _backplateThickness = 0.022f;
                    _targetHz = 4.0f;
                    _workAreaVMax = 1.0f;
                    _workAreaVMin = 0.2f;
                    _maxWatchScale = 4.0f;
                    _caseColor = new Color(0.22f, 0.23f, 0.26f, 1.0f);
                    _plateColor = new Color(0.13f, 0.14f, 0.16f, 1.0f);
                    _bridgeColor = new Color(0.36f, 0.38f, 0.42f, 1.0f);
                    _accentColor = new Color(0.82f, 0.22f, 0.20f, 1.0f);
                    _dialColor = new Color(0.16f, 0.17f, 0.19f, 1.0f);
                    break;
            }
        }

        public static WatchConfigSO CreateRuntimePreset(WatchType watchType, uint watchSeed = 1337)
        {
            WatchConfigSO cfg = CreateInstance<WatchConfigSO>();
            cfg.ApplyPreset(watchType, watchSeed);
            return cfg;
        }
    }

    public class WatchRng
    {
        private uint _state;

        public WatchRng(uint seed)
        {
            _state = seed != 0 ? seed : 0x9E3779B9u;
        }

        public uint NextUInt()
        {
            uint x = _state;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            _state = x;
            return x;
        }

        public float NextFloat()
        {
            return (NextUInt() & 0x00FFFFFFu) / (float)0x01000000u;
        }

        public float Range(float lo, float hi)
        {
            return lo + (hi - lo) * NextFloat();
        }
    }

    public struct PlacedDisk
    {
        private float _x;
        private float _y;
        private float _z;
        private float _radius;
        private int _id;

        public float X => _x;
        public float Y => _y;
        public float Z => _z;
        public float Radius => _radius;
        public int Id => _id;

        public PlacedDisk(float x, float y, float z, float radius, int id = -1)
        {
            _x = x;
            _y = y;
            _z = z;
            _radius = radius;
            _id = id;
        }
    }

    public struct MeshPairInfo
    {
        private float _ax;
        private float _ay;
        private float _rA;
        private float _bx;
        private float _by;
        private float _rB;
        private float _z;

        public float Ax => _ax;
        public float Ay => _ay;
        public float RA => _rA;
        public float Bx => _bx;
        public float By => _by;
        public float RB => _rB;
        public float Z => _z;

        public MeshPairInfo(float ax, float ay, float rA, float bx, float by, float rB, float z)
        {
            _ax = ax;
            _ay = ay;
            _rA = rA;
            _bx = bx;
            _by = by;
            _rB = rB;
            _z = z;
        }
    }

    public struct PlateRegion
    {
        private float _startAngle;
        private float _endAngle;
        private float _innerR;
        private float _outerR;
        private float _zPos;
        private float _halfThick;

        public float StartAngle => _startAngle;
        public float EndAngle => _endAngle;
        public float InnerR => _innerR;
        public float OuterR => _outerR;
        public float ZPos => _zPos;
        public float HalfThick => _halfThick;

        public PlateRegion(float startAngle, float endAngle, float innerR, float outerR, float zPos, float halfThick)
        {
            _startAngle = startAngle;
            _endAngle = endAngle;
            _innerR = innerR;
            _outerR = outerR;
            _zPos = zPos;
            _halfThick = halfThick;
        }
    }

    public struct TrainStagePlan
    {
        private Vector3 _pos;
        private float _rPinion;
        private float _rWheel;
        private int _pinionPlaneIdx;
        private int _wheelPlaneIdx;
        private float _zPinion;
        private float _zWheel;

        public Vector3 Pos => _pos;
        public float RPinion => _rPinion;
        public float RWheel => _rWheel;
        public int PinionPlaneIdx => _pinionPlaneIdx;
        public int WheelPlaneIdx => _wheelPlaneIdx;
        public float ZPinion => _zPinion;
        public float ZWheel => _zWheel;

        public TrainStagePlan(Vector3 pos, float rPinion, float rWheel, int pinionPlaneIdx, int wheelPlaneIdx, float zPinion, float zWheel)
        {
            _pos = pos;
            _rPinion = rPinion;
            _rWheel = rWheel;
            _pinionPlaneIdx = pinionPlaneIdx;
            _wheelPlaneIdx = wheelPlaneIdx;
            _zPinion = zPinion;
            _zWheel = zWheel;
        }
    }

    public class WatchLayoutPlan
    {
        private float _rBarrel = 2.50f;
        private Vector3 _barrelPos = Vector3.zero;
        private readonly List<TrainStagePlan> _stages = new List<TrainStagePlan>();
        private Vector3 _escapePos = Vector3.zero;
        private Vector3 _forkPos = Vector3.zero;
        private Vector3 _balancePos = Vector3.zero;
        private float _escapementLineAngle;
        private float _rSecondWheel = 1.50f;
        private float _minRedAngle;
        private float _hourRedAngle;
        private int _maxTrainPlaneIdx = 1;
        private int _balancePlaneIdx = 2;
        private float _zEscape;
        private float _zBalance;
        private readonly List<PlacedDisk> _placedDisks = new List<PlacedDisk>();
        private readonly List<MeshPairInfo> _meshPairs = new List<MeshPairInfo>();
        private bool _valid;

        public float RBarrel { get => _rBarrel; set => _rBarrel = value; }
        public Vector3 BarrelPos { get => _barrelPos; set => _barrelPos = value; }
        public List<TrainStagePlan> Stages => _stages;
        public Vector3 EscapePos { get => _escapePos; set => _escapePos = value; }
        public Vector3 ForkPos { get => _forkPos; set => _forkPos = value; }
        public Vector3 BalancePos { get => _balancePos; set => _balancePos = value; }
        public float EscapementLineAngle { get => _escapementLineAngle; set => _escapementLineAngle = value; }
        public float RSecondWheel { get => _rSecondWheel; set => _rSecondWheel = value; }
        public float MinRedAngle { get => _minRedAngle; set => _minRedAngle = value; }
        public float HourRedAngle { get => _hourRedAngle; set => _hourRedAngle = value; }
        public int MaxTrainPlaneIdx { get => _maxTrainPlaneIdx; set => _maxTrainPlaneIdx = value; }
        public int BalancePlaneIdx { get => _balancePlaneIdx; set => _balancePlaneIdx = value; }
        public float ZEscape { get => _zEscape; set => _zEscape = value; }
        public float ZBalance { get => _zBalance; set => _zBalance = value; }
        public List<PlacedDisk> PlacedDisks => _placedDisks;
        public List<MeshPairInfo> MeshPairs => _meshPairs;
        public bool Valid { get => _valid; set => _valid = value; }
    }

    public static class WatchUtil
    {
        public static Color ScaleRGB(Color c, float s)
        {
            return new Color(c.r * s, c.g * s, c.b * s, c.a);
        }

        public static float WrapAnglePos(float a)
        {
            const float twoPi = 2.0f * Mathf.PI;
            while (a < 0.0f) a += twoPi;
            while (a >= twoPi) a -= twoPi;
            return a;
        }
    }
}