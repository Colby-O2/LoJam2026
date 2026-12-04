using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchSimulation
    {
        private struct AngularServoDrive
        {
            public RotationalBody Body;
            public float TargetAngle;
            public bool Active;

            public void Bind(RotationalBody body, bool active)
            {
                Body = body;
                Active = active;
                SyncToCurrent();
            }

            public void SyncToCurrent()
            {
                if (Body != null) TargetAngle = Body.Angle;
            }

            public void Nudge(float deltaRad)
            {
                if (!Active || Body == null || !Body.IsInstalled) return;
                TargetAngle += deltaRad;
            }

            public void ClampTargetLead(float maxLeadRad)
            {
                if (!Active || Body == null) return;
                TargetAngle = Mathf.Clamp(TargetAngle, Body.Angle - maxLeadRad, Body.Angle + maxLeadRad);
            }

            public void ApplyTorque(float stiffness = 0.60f, float damping = 0.032f)
            {
                if (!Active || Body == null || !Body.IsInstalled) return;
                float err = TargetAngle - Body.Angle;
                Body.ExternalTorque += err * stiffness - Body.AngularVelocity * damping;
            }
        }

        private AngularServoDrive _windingDrive;
        private AngularServoDrive _timeSettingDrive;
        private AngularServoDrive _alarmSettingDrive;

        private bool _isChronographPaused;
        private float _heartCamResetTimer;
        private readonly List<(RotationalBody body, float targetAngle)> _heartCamTargets = new List<(RotationalBody, float)>();

        public List<RotationalBody> Bodies { get; } = new List<RotationalBody>();
        public List<GearMeshConstraint> Meshes { get; } = new List<GearMeshConstraint>();
        public List<FrictionClutchConstraint> Clutches { get; } = new List<FrictionClutchConstraint>();
        public List<Mainspring> Mainsprings { get; } = new List<Mainspring>();
        public List<Hairspring> Hairsprings { get; } = new List<Hairspring>();
        public SwissLeverEscapement Escapement { get; set; }
        public RatchetClickCoupling RatchetCoupling { get; set; }

        public RotationalBody SecondHandBody { get; set; }
        public RotationalBody MinuteHandBody { get; set; }
        public RotationalBody HourHandBody { get; set; }
        public RotationalBody MinuteReductionBody { get; set; }
        public RotationalBody HourReductionBody { get; set; }
        public RotationalBody AlarmWheelBody { get; set; }

        public RotationalBody WindingDriveBody
        {
            get => _windingDrive.Body;
            set => _windingDrive.Bind(value, active: !_timeSettingDrive.Active);
        }

        public RotationalBody SettingDriveBody
        {
            get => _timeSettingDrive.Body;
            set => _timeSettingDrive.Bind(value, _timeSettingDrive.Active);
        }

        public RotationalBody AlarmSetDriveBody
        {
            get => _alarmSettingDrive.Body;
            set => _alarmSettingDrive.Bind(value, active: true);
        }

        public bool IsTimeSetting => _timeSettingDrive.Active;
        public bool IsChronographPaused => _isChronographPaused;
        public bool IsHeartCamResetting => _heartCamResetTimer > 0.0f;

        public List<GearCollider> GearColliders { get; } = new List<GearCollider>();
        public List<StaticPillar> Pillars { get; } = new List<StaticPillar>();
        public List<DebrisBody> Debris { get; } = new List<DebrisBody>();

        public float MainplateZ { get; set; } = 0.16f;
        public float DialZ { get; set; } = -0.46f;
        public float CaseInnerRadius { get; set; }
        public bool EnforceDialZBound { get; set; }

        public void SetBodyInstalled(RotationalBody body, bool installed)
        {
            if (body == null) return;

            body.IsInstalled = installed;
            body.AngularVelocity = 0.0f;
            body.ExternalTorque = 0.0f;

            if (!installed) return;

            ResyncMeshesForBody(body);

            if (body == _windingDrive.Body) _windingDrive.SyncToCurrent();
            else if (body == _timeSettingDrive.Body) _timeSettingDrive.SyncToCurrent();
            else if (body == _alarmSettingDrive.Body) _alarmSettingDrive.SyncToCurrent();

            if (RatchetCoupling != null && body == RatchetCoupling.RatchetBody)
            {
                RatchetCoupling.SyncToCurrentAngle();
            }

            if (Escapement != null)
            {
                if (Escapement.EscapeWheel == body || Escapement.PalletFork == body)
                {
                    Escapement.ResyncToCurrentAngle();
                }

                if (Escapement.BalanceWheel == body && Mathf.Abs(body.Angle) < 0.25f)
                {
                    body.Angle = -1.2f;
                }
            }
        }

        public bool IsBodyJammedByDebris(RotationalBody body)
        {
            if (body == null || Debris.Count == 0) return false;

            for (int g = 0; g < GearColliders.Count; g++)
            {
                GearCollider gear = GearColliders[g];
                if (gear == null || gear.Body != body || !gear.IsActive) continue;

                for (int i = 0; i < Debris.Count; i++)
                {
                    DebrisBody d = Debris[i];
                    if (Mathf.Abs(d.Z - gear.Z) >= gear.HalfThickness + d.HalfThickness + 0.02f)
                        continue;

                    float dx = d.X - gear.X;
                    float dy = d.Y - gear.Y;
                    float reach = gear.TipRadius + d.Radius + 0.03f;
                    if (dx * dx + dy * dy <= reach * reach)
                        return true;
                }
            }

            return false;
        }

        public void SetTimeSettingMode(bool enabled)
        {
            if (_timeSettingDrive.Active == enabled) return;

            _timeSettingDrive.Active = enabled;
            _timeSettingDrive.SyncToCurrent();
            if (_timeSettingDrive.Body != null) _timeSettingDrive.Body.AngularVelocity = 0.0f;

            _windingDrive.Active = !enabled;
            _windingDrive.SyncToCurrent();
            if (_windingDrive.Body != null) _windingDrive.Body.AngularVelocity = 0.0f;

            for (int i = 0; i < Meshes.Count; i++)
            {
                GearMeshConstraint m = Meshes[i];
                if (m.IsSettingMesh)
                {
                    m.IsEnabled = enabled;
                    if (enabled) m.ResyncPhase();
                }
                else if (m.IsWindingMesh || m.IsCannonPinionClutch)
                {
                    m.IsEnabled = !enabled;
                    if (!enabled) m.ResyncPhase();
                }
            }
        }

        public void NudgeWinding(float windingDriveDeltaRad) => _windingDrive.Nudge(windingDriveDeltaRad);

        public void NudgeTimeSetting(float settingDriveDeltaRad) => _timeSettingDrive.Nudge(settingDriveDeltaRad);

        public void NudgeAlarmSetting(float alarmDriveDeltaRad) => _alarmSettingDrive.Nudge(alarmDriveDeltaRad);

        public void AdvanceAlarmWheelDirect(float deltaRad)
        {
            if (AlarmWheelBody == null || !AlarmWheelBody.IsInstalled) return;
            AlarmWheelBody.Angle += deltaRad;
            AlarmWheelBody.AngularVelocity = 0.0f;
            ResyncMeshesForBody(AlarmWheelBody);
        }

        public void SetChronographPaused(bool paused)
        {
            _isChronographPaused = paused;
            RotationalBody bal = Escapement?.BalanceWheel;
            if (bal == null) return;

            if (_isChronographPaused)
            {
                bal.AngularVelocity = 0.0f;
                bal.ExternalTorque = 0.0f;

                if (Mathf.Abs(bal.Angle) <= Escapement.EngageAngle)
                {
                    float sign = bal.Angle >= 0.0f ? 1.0f : -1.0f;
                    bal.Angle = sign * (Escapement.EngageAngle + 0.25f);
                }
            }
            else if (bal.IsInstalled && Mathf.Abs(bal.Angle) < 0.25f && Mathf.Abs(bal.AngularVelocity) < 0.25f)
            {
                bal.Angle = -1.2f;
            }
        }

        public void TriggerHeartCamReset(float duration = 0.12f)
        {
            _heartCamTargets.Clear();
            const float twoPi = 2.0f * Mathf.PI;

            AddHeartCamTarget(SecondHandBody, twoPi);
            AddHeartCamTarget(MinuteReductionBody, twoPi);
            AddHeartCamTarget(MinuteHandBody, twoPi);
            AddHeartCamTarget(HourReductionBody, twoPi);
            AddHeartCamTarget(HourHandBody, twoPi);

            for (int i = 0; i < Meshes.Count; i++)
            {
                if (Meshes[i].IsChronographResetClutch) Meshes[i].IsEnabled = false;
            }

            _heartCamResetTimer = duration;
        }

        public void Step(float fixedDt, int substeps = 40, int solverIterations = 8)
        {
            float dt = fixedDt / substeps;
            RotationalBody brakedBalance = _isChronographPaused ? Escapement?.BalanceWheel : null;

            bool resetting = _heartCamResetTimer > 0.0f;
            if (resetting) _heartCamResetTimer -= fixedDt;

            if (RatchetCoupling != null && RatchetCoupling.IsAtMaxWind)
            {
                _windingDrive.ClampTargetLead(0.12f);
            }

            bool hasDebris = Debris.Count > 0;
            if (hasDebris)
            {
                DebrisContactSolver.PrepareFixedStep(Debris, Pillars, GearColliders, Escapement, fixedDt);
            }

            for (int s = 0; s < substeps; s++)
            {
                for (int i = 0; i < Mainsprings.Count; i++) Mainsprings[i].ApplyTorque();
                for (int i = 0; i < Hairsprings.Count; i++) Hairsprings[i].ApplyTorque();

                _windingDrive.ApplyTorque(stiffness: 0.75f, damping: 0.040f);
                RatchetCoupling?.ApplyTorque();
                _timeSettingDrive.ApplyTorque();
                _alarmSettingDrive.ApplyTorque();

                if (resetting)
                {
                    for (int i = 0; i < _heartCamTargets.Count; i++)
                    {
                        var (b, target) = _heartCamTargets[i];
                        if (b == null || !b.IsInstalled) continue;
                        float err = target - b.Angle;
                        b.ExternalTorque += err * (b.Inertia * 2400.0f) - b.AngularVelocity * (b.Inertia * 95.0f);
                    }
                }

                if (brakedBalance != null)
                {
                    brakedBalance.ExternalTorque = 0.0f;
                    brakedBalance.AngularVelocity = 0.0f;
                }

                for (int i = 0; i < Bodies.Count; i++)
                {
                    Bodies[i].IntegrateVelocity(dt);
                    Bodies[i].ResetSolverImpulses();
                }
                for (int i = 0; i < Debris.Count; i++) Debris[i].IntegrateVelocity(dt);

                if (hasDebris)
                {
                    DebrisContactSolver.BuildSubstepContacts(
                        Debris, Escapement, MainplateZ, DialZ, EnforceDialZBound, CaseInnerRadius
                    );
                }

                for (int iter = 0; iter < solverIterations; iter++)
                {
                    for (int i = 0; i < Meshes.Count; i++) Meshes[i].Solve(dt);
                    for (int i = 0; i < Clutches.Count; i++) Clutches[i].Solve(dt);
                    for (int i = 0; i < Bodies.Count; i++) Bodies[i].SolveBearingFriction(dt);

                    RatchetCoupling?.SolveConstraint();
                    Escapement?.Solve(dt);

                    if (hasDebris)
                    {
                        DebrisContactSolver.SolveVelocityConstraints(dt);
                    }

                    if (brakedBalance != null) brakedBalance.AngularVelocity = 0.0f;
                }

                for (int i = 0; i < Bodies.Count; i++) Bodies[i].IntegratePosition(dt);
                for (int i = 0; i < Debris.Count; i++) Debris[i].IntegratePosition(dt);

                RatchetCoupling?.ConsumeWindingDelta();
            }

            if (resetting && _heartCamResetTimer <= 0.0f)
            {
                _heartCamResetTimer = 0.0f;
                FinishHeartCamReset();
            }
        }

        private void AddHeartCamTarget(RotationalBody body, float twoPi)
        {
            if (body == null || !body.IsInstalled) return;
            _heartCamTargets.Add((body, Mathf.Round(body.Angle / twoPi) * twoPi));
        }

        private void FinishHeartCamReset()
        {
            for (int i = 0; i < _heartCamTargets.Count; i++)
            {
                RotationalBody b = _heartCamTargets[i].body;
                if (b == null || !b.IsInstalled) continue;
                b.Angle = 0.0f;
                b.AngularVelocity = 0.0f;
                b.ExternalTorque = 0.0f;
            }

            for (int i = 0; i < Meshes.Count; i++)
            {
                GearMeshConstraint m = Meshes[i];
                if (m.IsChronographResetClutch)
                {
                    m.IsEnabled = true;
                    m.ResyncPhase();
                }
                else if (IsHandTrainBody(m.GearA) || IsHandTrainBody(m.GearB))
                {
                    m.ResyncPhase();
                }
            }

            _heartCamTargets.Clear();
        }

        private bool IsHandTrainBody(RotationalBody b)
        {
            return b != null && (b == SecondHandBody || b == MinuteReductionBody || b == MinuteHandBody || b == HourReductionBody || b == HourHandBody);
        }

        private void ResyncMeshesForBody(RotationalBody body)
        {
            for (int i = 0; i < Meshes.Count; i++)
            {
                GearMeshConstraint m = Meshes[i];
                if ((m.GearA == body || m.GearB == body)
                    && m.GearA != null && m.GearB != null
                    && m.GearA.IsInstalled && m.GearB.IsInstalled)
                {
                    m.ResyncPhase();
                }
            }
        }
    }
}