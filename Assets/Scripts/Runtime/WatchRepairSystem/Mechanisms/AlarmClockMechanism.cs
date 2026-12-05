using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

namespace Horology
{
    public class AlarmClockMechanism : WatchMechanism
    {
        [SerializeField] private float _alarmSetMinutesPerNotch = 15.0f;

        private Transform _hammerPivotTf;
        private WatchControl _snoozeControl;
        private Transform _alarmKnobFallbackTf;
        private WatchSlot _alarmKnobSlot;
        private float _alarmKnobVisualAngle;
        private float _alarmKnobTargetAngle;

        private WatchSlot _hourWheelSlot;
        private WatchSlot _alarmWheelSlot;
        private readonly List<WatchSlot> _alarmSetGears = new List<WatchSlot>();
        private float _alarmDrivePerWheelRad = 1.0f;

        private WatchSlot _releaseLeverSlot;
        private float _releaseCurrentOffsetDeg = 4.0f;

        private WatchSlot _snoozeLinkageSlot;
        private Vector3 _snoozeLinkagePushDir;
        private float _snoozeLinkagePressT;

        private float _snoozeMinutes = 15.0f;
        private bool _isArmed;
        private bool _isRinging;
        private float _hammerPhase;
        private float _prevHourCwRad;
        private bool _hasPrevHourCw;
        private float _nextBlockedSoundTime;

        public bool IsArmed => _isArmed;
        public bool IsRinging => _isRinging;

        private bool IsAlarmKnobInstalled => _alarmKnobSlot == null || _alarmKnobSlot.IsOccupied;
        private bool IsAlarmKnobUsable => _alarmKnobSlot == null || _alarmKnobSlot.IsFunctional;

        public void ConfigureHardware(
            Transform hammerPivotTf,
            Transform snoozeTf, Vector3 snoozeRest, Vector3 snoozePressDir,
            Transform alarmKnobTf, WatchSlot alarmKnobSlot,
            float snoozeMinutes, bool armedByDefault)
        {
            _hammerPivotTf = hammerPivotTf;
            _alarmKnobFallbackTf = alarmKnobTf;
            _alarmKnobSlot = alarmKnobSlot;
            _snoozeMinutes = Mathf.Max(1.0f, snoozeMinutes);
            _isArmed = armedByDefault;

            _snoozeControl = snoozeTf.gameObject.AddComponent<WatchControl>();
            _snoozeControl.ControlId = "SnoozeButton";
            _snoozeControl.ConfigurePressAnimation(snoozeRest, snoozePressDir, travel: 0.12f);
            _snoozeControl.CanInteract = () => _snoozeLinkageSlot == null || _snoozeLinkageSlot.IsFunctional;
            _snoozeControl.OnLeftClick = () => PressSnoozeButton(disarm: false);
            _snoozeControl.OnRightClick = () => PressSnoozeButton(disarm: true);

            GameObject knobHost = alarmKnobSlot != null ? alarmKnobSlot.gameObject : alarmKnobTf.gameObject;
            WatchControl knobControl = knobHost.AddComponent<WatchControl>();
            knobControl.ControlId = "AlarmSetKnob";
            knobControl.BlocksPartToggle = false;
            knobControl.IsActive = () => IsAlarmKnobInstalled;
            knobControl.CanInteract = () => IsAlarmKnobUsable;
            knobControl.OnLeftClick = () => AdjustAlarmByNotches(1.0f);
            knobControl.OnRightClick = () => AdjustAlarmByNotches(1.0f);
            knobControl.OnScroll = AdjustAlarmByNotches;
        }

        public void ConfigureInternalSlots(
            WatchSlot hourWheelSlot,
            WatchSlot alarmWheelSlot,
            List<WatchSlot> alarmSetGears,
            float drivePerWheelRad,
            WatchSlot releaseLeverSlot,
            WatchSlot snoozeLinkageSlot, Vector3 snoozePushDir)
        {
            _hourWheelSlot = hourWheelSlot;
            _alarmWheelSlot = alarmWheelSlot;
            _alarmSetGears.Clear();
            _alarmSetGears.AddRange(alarmSetGears);
            _alarmDrivePerWheelRad = drivePerWheelRad;

            _releaseLeverSlot = releaseLeverSlot;
            _snoozeLinkageSlot = snoozeLinkageSlot;
            _snoozeLinkagePushDir = snoozePushDir;

            _releaseLeverSlot?.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, 4.0f));
        }

        public bool IsAlarmSettingTrainIntact(out string missingSlotName)
        {
            if (!IsGearChainIntact(_alarmSetGears, out missingSlotName)) return false;
            if (_alarmWheelSlot != null && !_alarmWheelSlot.IsFunctional)
            {
                missingSlotName = _alarmWheelSlot.SlotName;
                return false;
            }
            return true;
        }

        public void AdjustAlarmByNotches(float signedNotches)
        {
            if (!IsAlarmKnobInstalled) return;

            if (!IsAlarmKnobUsable)
            {
                if (Time.unscaledTime >= _nextBlockedSoundTime)
                {
                    _nextBlockedSoundTime = Time.unscaledTime + 0.18f;
                    Audio?.PlayPartBlocked();
                }
                Debug.Log("AlarmSetKnob is broken cannot adjust alarm");
                return;
            }

            _alarmKnobTargetAngle += signedNotches * 24.0f;

            if (Sim.AlarmSetDriveBody != null && Sim.AlarmSetDriveBody.IsInstalled)
            {
                float minutesDelta = signedNotches * _alarmSetMinutesPerNotch;
                float alarmWheelDeltaRad = -(minutesDelta / 720.0f) * (2.0f * Mathf.PI);
                Sim.NudgeAlarmSetting(alarmWheelDeltaRad * _alarmDrivePerWheelRad);
            }

            if (_isRinging && IsAlarmSettingTrainIntact(out _))
            {
                SetRinging(false);
            }

            Audio?.PlayTimeSetClick();

            if (!IsAlarmSettingTrainIntact(out string missingGear))
            {
                Debug.Log($"Alarm setting train broken at {missingGear} � upstream gears spinning freely");
            }
            else if (Sim.AlarmWheelBody != null)
            {
                float targetCw = WatchUtil.WrapAnglePos(-Sim.AlarmWheelBody.Angle + (signedNotches * _alarmSetMinutesPerNotch / 720.0f) * 2.0f * Mathf.PI);
                Debug.Log($"Alarm set to {FormatClockAngle(targetCw)} (Armed: {_isArmed})");
            }
        }

        public void PressSnoozeButton(bool disarm = false)
        {
            _snoozeControl?.TriggerPress();

            if (_snoozeLinkageSlot != null && !_snoozeLinkageSlot.IsFunctional)
            {
                Audio?.PlayPartBlocked();
                Debug.Log("Snooze button disconnected � install SnoozeLinkage");
                return;
            }
            _snoozeLinkagePressT = 1.0f;

            if (_isRinging)
            {
                SetRinging(false);
                if (disarm)
                {
                    _isArmed = false;
                    Audio?.PlayPusherClick(isReset: true);
                    Debug.Log("Alarm: SILENCED & DISARMED");
                }
                else
                {
                    float snoozeDeltaRad = -(_snoozeMinutes / 720.0f) * (2.0f * Mathf.PI);
                    if (IsAlarmSettingTrainIntact(out _))
                        Sim.NudgeAlarmSetting(snoozeDeltaRad * _alarmDrivePerWheelRad);
                    else
                        Sim.AdvanceAlarmWheelDirect(snoozeDeltaRad);

                    Audio?.PlayPusherClick(isReset: false);
                    Debug.Log($"Alarm: SNOOZED +{_snoozeMinutes:F0} min");
                }
                return;
            }

            _isArmed = !_isArmed;
            Audio?.PlayPusherClick(isReset: !_isArmed);
            string targetStr = Sim.AlarmWheelBody != null
                ? FormatClockAngle(WatchUtil.WrapAnglePos(-Sim.AlarmWheelBody.Angle))
                : "N/A";
            Debug.Log($"Alarm: {(_isArmed ? "ARMED" : "DISARMED")} (Target: {targetStr})");
        }

        public override void OnSlotStateChanged(WatchSlot slot, WatchPart part, bool isRemoved)
        {
            if (isRemoved && _isRinging && (slot == _releaseLeverSlot || slot == _alarmWheelSlot || slot == _hourWheelSlot))
            {
                SetRinging(false);
                Debug.Log($"{slot.SlotName} emptied � alarm mechanism silenced");
            }
        }

        public void ForceArmedState(bool armed, bool silent = true)
        {
            _isArmed = armed;

            if (!_isArmed && _isRinging)
            {
                SetRinging(false);
            }

            if (!silent)
            {
                Audio?.PlayPusherClick(isReset: !_isArmed);
            }
        }

        public bool ForceAlarmTime(int hours, int minutes, bool silent = true)
        {
            return ForceAlarmTime(hours + (minutes / 60.0f), silent);
        }


        public bool ForceAlarmTime(float hours, bool silent = true)
        {
            if (Sim.AlarmWheelBody == null) return false;

            float wrappedHours = Mathf.Repeat(hours, 12f);
            float targetCwRad = (wrappedHours / 12.0f) * (2.0f * Mathf.PI);
            float currentCwRad = WatchUtil.WrapAnglePos(-Sim.AlarmWheelBody.Angle);

            float deltaRad = -(targetCwRad - currentCwRad);
            Sim.AdvanceAlarmWheelDirect(deltaRad);

            if (silent && _isRinging)
            {
                SetRinging(false);
            }

            return true;
        }

        public bool ForceAlarmState(int hours, int minutes, bool armed, bool silent = true)
        {
            bool setOk = ForceAlarmTime(hours, minutes, silent);
            ForceArmedState(armed, silent);
            return setOk;
        }

        private void SetRinging(bool ringing)
        {
            if (_isRinging == ringing) return;
            _isRinging = ringing;
            Audio?.SetAlarmRinging(_isRinging);

            if (!_isRinging && _hammerPivotTf != null)
            {
                _hammerPivotTf.localRotation = Quaternion.identity;
            }
            if (_isRinging)
            {
                Debug.Log("ALARM RINGING! Click top Snooze button to snooze (or Right-click Snooze to disarm)");
            }
        }

        private static string FormatClockAngle(float cwRad)
        {
            float totalMinutes = (WatchUtil.WrapAnglePos(cwRad) / (2.0f * Mathf.PI)) * 720.0f;
            int hours = Mathf.FloorToInt(totalMinutes / 60.0f);
            int mins = Mathf.FloorToInt(totalMinutes % 60.0f);
            if (hours == 0) hours = 12;
            return $"{hours:D2}:{mins:D2}";
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float lerpFactor = 1.0f - Mathf.Exp(-18.0f * dt);

            if (Mathf.Abs(_alarmKnobVisualAngle - _alarmKnobTargetAngle) >= 0.05f)
            {
                _alarmKnobVisualAngle = Mathf.Lerp(_alarmKnobVisualAngle, _alarmKnobTargetAngle, lerpFactor);
                Quaternion rot = Quaternion.AngleAxis(_alarmKnobVisualAngle, Vector3.right);
                if (_alarmKnobSlot != null) _alarmKnobSlot.SetDrivenRotation(rot);
                else if (_alarmKnobFallbackTf != null) _alarmKnobFallbackTf.localRotation = rot;
            }

            StepLinkageAnimation(_snoozeLinkageSlot, _snoozeLinkagePushDir, ref _snoozeLinkagePressT, 0.10f, dt);

            bool releaseOk = _releaseLeverSlot == null || _releaseLeverSlot.IsFunctional;
            Debug.Log($"{Sim} {Controller.gameObject.transform.parent.gameObject.name}");
            bool camIntact = Sim.HourHandBody != null && Sim.HourHandBody.IsInstalled
                          && Sim.AlarmWheelBody != null && Sim.AlarmWheelBody.IsInstalled
                          && releaseOk;

            if (camIntact)
            {
                float currHourCw = WatchUtil.WrapAnglePos(-Sim.HourHandBody.Angle);
                float alarmCamCw = WatchUtil.WrapAnglePos(-Sim.AlarmWheelBody.Angle);

                if (_hasPrevHourCw && _isArmed && !_isRinging)
                {
                    float delta = WatchUtil.WrapAnglePos(currHourCw - _prevHourCwRad);
                    if (delta > 0.0001f && delta < Mathf.PI)
                    {
                        float distToNotch = WatchUtil.WrapAnglePos(alarmCamCw - _prevHourCwRad);
                        if (distToNotch <= delta) SetRinging(true);
                    }
                }
                _prevHourCwRad = currHourCw;
                _hasPrevHourCw = true;
            }
            else if (_isRinging)
            {
                SetRinging(false);
            }

            if (_releaseLeverSlot != null && _releaseLeverSlot.IsOccupied)
            {
                float targetOffset = !_isArmed ? 20.0f : (_isRinging ? -10.0f : 4.0f);
                _releaseCurrentOffsetDeg = Mathf.Lerp(_releaseCurrentOffsetDeg, targetOffset, lerpFactor);
                _releaseLeverSlot.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, _releaseCurrentOffsetDeg));
            }

            if (_isRinging && _hammerPivotTf != null)
            {
                _hammerPhase += dt * 20.0f * Mathf.PI;
                _hammerPivotTf.localRotation = Quaternion.Euler(0.0f, 0.0f, Mathf.Sin(_hammerPhase) * 24.0f);
            }
        }
    }
}