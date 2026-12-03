using UnityEngine;

namespace Horology
{
    public class StopwatchMechanism : WatchMechanism
    {
        private WatchControl _startStopControl;
        private WatchControl _resetControl;

        private WatchSlot _startStopLinkageSlot;
        private Vector3 _startStopLinkagePushDir;
        private float _startStopLinkagePressT;

        private WatchSlot _columnWheelSlot;
        private float _columnWheelVisualDeg;
        private float _columnWheelTargetDeg;

        private WatchSlot _resetLinkageSlot;
        private Vector3 _resetLinkagePushDir;
        private float _resetLinkagePressT;

        private WatchSlot _brakeLeverSlot;
        private float _brakeLeverCurrentOffsetDeg = -20.0f;

        private WatchSlot _resetHammerSlot;
        private float _resetHammerStrikeTimer;

        private bool _isPaused;

        public bool IsPaused => _isPaused;

        public void ConfigurePushers(
            Transform startStopTf, Vector3 startRest, Vector3 startPressDir,
            Transform resetTf, Vector3 resetRest, Vector3 resetPressDir)
        {
            _startStopControl = startStopTf.gameObject.AddComponent<WatchControl>();
            _startStopControl.ControlId = "StartStopPusher";
            _startStopControl.ConfigurePressAnimation(startRest, startPressDir);
            _startStopControl.CanInteract = () =>
            {
                bool linkageOk = (_startStopLinkageSlot == null || _startStopLinkageSlot.IsFunctional)
                    && (_columnWheelSlot == null || _columnWheelSlot.IsFunctional);
                bool brakeOk = _isPaused || (_brakeLeverSlot == null || _brakeLeverSlot.IsFunctional);
                return linkageOk && brakeOk;
            };
            _startStopControl.OnLeftClick = PressStartStopPusher;

            _resetControl = resetTf.gameObject.AddComponent<WatchControl>();
            _resetControl.ControlId = "ResetPusher";
            _resetControl.ConfigurePressAnimation(resetRest, resetPressDir);
            _resetControl.CanInteract = () =>
                _isPaused
                && (_resetLinkageSlot == null || _resetLinkageSlot.IsFunctional)
                && (_resetHammerSlot == null || _resetHammerSlot.IsFunctional);
            _resetControl.OnLeftClick = PressResetPusher;
        }

        public void ConfigureInternalSlots(
            WatchSlot brakeLeverSlot,
            WatchSlot startLinkageSlot, Vector3 startLinkageDir,
            WatchSlot columnWheelSlot,
            WatchSlot resetHammerSlot,
            WatchSlot resetLinkageSlot, Vector3 resetLinkageDir)
        {
            _brakeLeverSlot = brakeLeverSlot;
            _startStopLinkageSlot = startLinkageSlot;
            _startStopLinkagePushDir = startLinkageDir;
            _columnWheelSlot = columnWheelSlot;
            _resetHammerSlot = resetHammerSlot;
            _resetLinkageSlot = resetLinkageSlot;
            _resetLinkagePushDir = resetLinkageDir;

            _brakeLeverSlot?.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, -20.0f));
            _resetHammerSlot?.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, -24.0f));
        }

        public void SetPaused(bool paused, bool silent = false)
        {
            if (paused && _brakeLeverSlot != null && !_brakeLeverSlot.IsFunctional)
            {
                if (!silent)
                {
                    Audio?.PlayPartBlocked();
                    Debug.Log("Cannot pause stopwatch — ChronographBrakeLever is missing or broken");
                }
                return;
            }

            _isPaused = paused;
            Sim.SetChronographPaused(paused);
            if (!silent) Debug.Log(_isPaused ? "Stopwatch: PAUSED" : "Stopwatch: RUNNING");
        }

        public void PressStartStopPusher()
        {
            _startStopControl?.TriggerPress();

            if (_startStopLinkageSlot != null && !_startStopLinkageSlot.IsFunctional)
            {
                Audio?.PlayPartBlocked();
                Debug.Log("Start/Stop pusher disconnected — install StartStopLinkage");
                return;
            }
            _startStopLinkagePressT = 1.0f;

            if (_columnWheelSlot != null && !_columnWheelSlot.IsFunctional)
            {
                Audio?.PlayPartBlocked();
                Debug.Log("Start/Stop linkage disconnected — install ColumnWheel");
                return;
            }
            _columnWheelTargetDeg += 45.0f;

            if (!_isPaused && _brakeLeverSlot != null && !_brakeLeverSlot.IsFunctional)
            {
                Audio?.PlayPartBlocked();
                Debug.Log("Cannot pause stopwatch — install ChronographBrakeLever");
                return;
            }

            SetPaused(!_isPaused);
            Audio?.PlayPusherClick(isReset: false);
        }

        public void PressResetPusher()
        {
            _resetControl?.TriggerPress();

            if (!_isPaused)
            {
                Audio?.PlayPartBlocked();
                Debug.Log("Stopwatch: Pause before resetting (click the green Start/Stop pusher first)");
                return;
            }

            if (_resetLinkageSlot != null && !_resetLinkageSlot.IsFunctional)
            {
                Audio?.PlayPartBlocked();
                Debug.Log("Reset pusher disconnected — install ResetLinkage");
                return;
            }
            _resetLinkagePressT = 1.0f;

            if (_resetHammerSlot != null && !_resetHammerSlot.IsFunctional)
            {
                Audio?.PlayPartBlocked();
                Debug.Log("Cannot reset stopwatch — install ResetHammer");
                return;
            }

            _resetHammerStrikeTimer = 0.20f;
            Sim.TriggerHeartCamReset(0.12f);
            Audio?.PlayPusherClick(isReset: true);
            Debug.Log("Stopwatch: HEART-CAM RESET TO 00:00:00");
        }

        public override void OnSlotStateChanged(WatchSlot slot, WatchPart part, bool isRemoved)
        {
            if (slot == _brakeLeverSlot && isRemoved && _isPaused)
            {
                _isPaused = false;
                Sim.SetChronographPaused(false);
                Debug.Log("ChronographBrakeLever removed — balance wheel released");
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float lerpFactor = 1.0f - Mathf.Exp(-20.0f * dt);

            StepLinkageAnimation(_startStopLinkageSlot, _startStopLinkagePushDir, ref _startStopLinkagePressT, 0.11f, dt);
            StepLinkageAnimation(_resetLinkageSlot, _resetLinkagePushDir, ref _resetLinkagePressT, 0.11f, dt);

            if (_columnWheelSlot != null && _columnWheelSlot.IsOccupied && Mathf.Abs(_columnWheelVisualDeg - _columnWheelTargetDeg) >= 0.05f)
            {
                _columnWheelVisualDeg = Mathf.Lerp(_columnWheelVisualDeg, _columnWheelTargetDeg, lerpFactor);
                _columnWheelSlot.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, _columnWheelVisualDeg));
            }

            if (_brakeLeverSlot != null && _brakeLeverSlot.IsOccupied)
            {
                float targetOffset = _isPaused ? 0.0f : -20.0f;
                _brakeLeverCurrentOffsetDeg = Mathf.Lerp(_brakeLeverCurrentOffsetDeg, targetOffset, lerpFactor);
                _brakeLeverSlot.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, _brakeLeverCurrentOffsetDeg));
            }

            if (_resetHammerSlot != null && _resetHammerSlot.IsOccupied)
            {
                float angleOffset = -24.0f;
                if (_resetHammerStrikeTimer > 0.0f)
                {
                    _resetHammerStrikeTimer = Mathf.Max(0.0f, _resetHammerStrikeTimer - dt);
                    angleOffset = Mathf.Lerp(-24.0f, 0.0f, Mathf.Sin((_resetHammerStrikeTimer / 0.20f) * Mathf.PI));
                }
                _resetHammerSlot.SetDrivenRotation(Quaternion.Euler(0.0f, 0.0f, angleOffset));
            }
        }
    }
}