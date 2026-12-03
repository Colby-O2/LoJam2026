using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class KeylessWorksMechanism : WatchMechanism
    {
        [SerializeField] private float _windRadiansPerNotch = 1.6f;
        [SerializeField] private float _crownDegreesPerWindRadian = 32.0f;
        [SerializeField] private float _crownPullDistance = 0.18f;
        [SerializeField] private float _timeSetMinutesPerNotch = 5.0f;

        private Transform _crownFallbackTf;
        private WatchSlot _crownSlot;
        private Vector3 _crownPushedPos;
        private Vector3 _crownSpinAxis = Vector3.right;
        private float _crownVisualAngle;
        private float _crownTargetAngle;
        private bool _isCrownPulledOut;
        private bool _supportsTimeSetting;

        private readonly List<WatchSlot> _windingGears = new List<WatchSlot>();
        private float _crownRadPerRatchetRad = 1.0f;

        private readonly List<WatchSlot> _settingGears = new List<WatchSlot>();
        private float _settingDrivePerMinuteRad = 1.0f;

        private Transform _clickPawlTf;
        private float _clickPawlBaseAngle;
        private float _clickPawlKickTimer;
        private float _nextBlockedSoundTime;

        public bool SupportsTimeSetting => _supportsTimeSetting;
        public bool IsCrownPulledOut => _isCrownPulledOut;

        private bool IsCrownInstalled => _crownSlot == null || _crownSlot.IsOccupied;
        private bool IsCrownUsable => _crownSlot == null || _crownSlot.IsFunctional;

        public void ConfigureCrown(
            Transform crownTf,
            WatchSlot crownSlot,
            Vector3 pushedPos,
            Vector3 spinAxis,
            bool supportsTimeSetting)
        {
            _crownFallbackTf = crownTf;
            _crownSlot = crownSlot;
            _crownPushedPos = pushedPos;
            _crownSpinAxis = spinAxis;
            _supportsTimeSetting = supportsTimeSetting;

            GameObject controlHost = crownSlot != null ? crownSlot.gameObject : crownTf.gameObject;
            WatchControl ctrl = controlHost.AddComponent<WatchControl>();
            ctrl.ControlId = _supportsTimeSetting ? "CrownTimeSet" : "CrownWindOnly";
            ctrl.BlocksPartToggle = false;
            ctrl.IsActive = () => IsCrownInstalled;
            ctrl.CanInteract = () => IsCrownUsable;
            ctrl.OnLeftClick = () =>
            {
                if (_supportsTimeSetting) ToggleCrownPull();
            };
            ctrl.OnRightClick = () =>
            {
                if (_supportsTimeSetting) ToggleCrownPull();
                else WindMainspring(_windRadiansPerNotch);
            };
            ctrl.OnScroll = signedNotches =>
            {
                if (_isCrownPulledOut && _supportsTimeSetting)
                    SetTimeByNotches(signedNotches);
                else
                    WindMainspring(Mathf.Abs(signedNotches) * _windRadiansPerNotch);
            };
        }

        public void ConfigureWinding(List<WatchSlot> windingGears, float crownRadPerRatchetRad, RatchetClickCoupling coupling)
        {
            _windingGears.Clear();
            _windingGears.AddRange(windingGears);
            _crownRadPerRatchetRad = Mathf.Max(0.1f, crownRadPerRatchetRad);

            if (coupling != null)
            {
                coupling.OnRatchetClick = HandleRatchetClick;
            }
        }

        public void ConfigureTimeSetting(List<WatchSlot> settingGears, float drivePerMinuteRad)
        {
            _settingGears.Clear();
            _settingGears.AddRange(settingGears);
            _settingDrivePerMinuteRad = drivePerMinuteRad;
        }

        public void SetClickPawl(Transform pawlTf, float baseAngleDeg)
        {
            _clickPawlTf = pawlTf;
            _clickPawlBaseAngle = baseAngleDeg;
        }

        public bool WindMainspring(float deltaRadians)
        {
            if (Controller.Mainspring == null || !IsCrownInstalled) return false;

            if (!IsCrownUsable)
            {
                PlayBrokenFeedback("Crown is broken — cannot wind mainspring");
                return false;
            }

            if (Sim.RatchetCoupling != null && Sim.RatchetCoupling.IsAtMaxWind)
            {
                Audio?.PlayPartBlocked();
                return false;
            }

            _crownTargetAngle += deltaRadians * _crownDegreesPerWindRadian;

            if (Sim.WindingDriveBody != null && Sim.WindingDriveBody.IsInstalled)
            {
                Sim.NudgeWinding(deltaRadians * _crownRadPerRatchetRad);
                return true;
            }

            Audio?.PlayTimeSetClick();
            Debug.Log("Winding train disconnected at CrownWheel — crown spinning freely");
            return false;
        }

        private void HandleRatchetClick(float fillRatio, bool wasEmpty)
        {
            _clickPawlKickTimer = 0.09f;
            Audio?.PlayWindingClick(fillRatio);

            if (!wasEmpty) return;

            StopwatchMechanism stopwatch = Controller.GetMechanism<StopwatchMechanism>();
            bool isPaused = stopwatch != null && stopwatch.IsPaused;

            if (!isPaused && Controller.Escapement?.BalanceWheel != null && Controller.Escapement.BalanceWheel.IsInstalled)
            {
                RotationalBody bal = Controller.Escapement.BalanceWheel;
                if (Mathf.Abs(bal.Angle) < 0.2f && Mathf.Abs(bal.AngularVelocity) < 0.2f)
                {
                    bal.Angle = -1.1f;
                }
            }
        }

        public void ToggleCrownPull()
        {
            if (!_supportsTimeSetting || !IsCrownInstalled) return;

            if (!IsCrownUsable)
            {
                PlayBrokenFeedback("Crown is broken — cannot pull or push crown");
                return;
            }

            _isCrownPulledOut = !_isCrownPulledOut;
            Sim.SetTimeSettingMode(_isCrownPulledOut);
            ApplyCrownPullOffset();
            Audio?.PlayCrownDetent(_isCrownPulledOut);

            Debug.Log(_isCrownPulledOut
                ? "Crown PULLED OUT — Scroll to set time via setting gear train (Right-click to push back in)"
                : "Crown PUSHED IN — Scroll to wind mainspring");
        }

        public void SetTimeByNotches(float signedNotches)
        {
            if (!_supportsTimeSetting || !_isCrownPulledOut || !IsCrownInstalled) return;

            if (!IsCrownUsable)
            {
                PlayBrokenFeedback("Crown is broken — cannot pull or push crown");
                return;
            }

            _crownTargetAngle += signedNotches * 24.0f;

            if (Sim.SettingDriveBody != null && Sim.SettingDriveBody.IsInstalled)
            {
                float minutesDelta = signedNotches * _timeSetMinutesPerNotch;
                float minuteDeltaRad = -(minutesDelta / 60.0f) * (2.0f * Mathf.PI);
                Sim.NudgeTimeSetting(minuteDeltaRad * _settingDrivePerMinuteRad);
            }

            Audio?.PlayTimeSetClick();

            if (!IsGearChainIntact(_settingGears, out string missingGear))
            {
                Debug.Log($"Time-setting train broken at {missingGear} — upstream gears spinning freely");
            }
        }

        private void PlayBrokenFeedback(string logMessage)
        {
            if (Time.unscaledDeltaTime >- _nextBlockedSoundTime)
            {
                _nextBlockedSoundTime = Time.unscaledDeltaTime + 0.18f;
                Audio?.PlayPartBlocked();
            }

            Debug.Log(logMessage);
        }

        public override void OnSlotStateChanged(WatchSlot slot, WatchPart part, bool isRemoved)
        {
            if (slot == _crownSlot && isRemoved && _isCrownPulledOut)
            {
                _isCrownPulledOut = false;
                Sim.SetTimeSettingMode(false);
                _crownSlot.SetInstalledOffset(Vector3.zero);
            }
        }

        private void ApplyCrownPullOffset()
        {
            Vector3 offset = _isCrownPulledOut ? _crownSpinAxis.normalized * _crownPullDistance : Vector3.zero;
            if (_crownSlot != null) _crownSlot.SetInstalledOffset(offset);
            else if (_crownFallbackTf != null) _crownFallbackTf.localPosition = _crownPushedPos + offset;
        }

        private void Update()
        {
            float lerpFactor = 1.0f - Mathf.Exp(-18.0f * Time.deltaTime);

            if (Mathf.Abs(_crownVisualAngle - _crownTargetAngle) >= 0.05f)
            {
                _crownVisualAngle = Mathf.Lerp(_crownVisualAngle, _crownTargetAngle, lerpFactor);
                Quaternion rot = Quaternion.AngleAxis(_crownVisualAngle, _crownSpinAxis);
                if (_crownSlot != null) _crownSlot.SetDrivenRotation(rot);
                else if (_crownFallbackTf != null) _crownFallbackTf.localRotation = rot;
            }

            if (_clickPawlTf != null && _clickPawlKickTimer > 0.0f)
            {
                _clickPawlKickTimer = Mathf.Max(0.0f, _clickPawlKickTimer - Time.deltaTime);
                float kick = Mathf.Sin((_clickPawlKickTimer / 0.09f) * Mathf.PI) * 14.0f;
                _clickPawlTf.localRotation = Quaternion.Euler(0.0f, 0.0f, _clickPawlBaseAngle + kick);
            }
        }
    }
}