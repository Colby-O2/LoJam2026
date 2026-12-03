using System;
using UnityEngine;

namespace Horology
{
    public class GearMeshConstraint
    {
        private const float BiasFactor = 0.2f;

        public RotationalBody GearA { get; set; }
        public RotationalBody GearB { get; set; }
        public float RadiusA { get; set; }
        public float RadiusB { get; set; }
        public float Backlash { get; set; }
        public float PhaseOffset { get; set; }
        public GearCollider ColliderA { get; set; }
        public GearCollider ColliderB { get; set; }
        public float MeshTolerance { get; set; } = 0.08f;

        public bool IsEnabled { get; set; } = true;
        public bool IsWindingMesh { get; set; }
        public bool IsSettingMesh { get; set; }
        public bool IsCannonPinionClutch { get; set; }
        public bool IsChronographResetClutch { get; set; }

        public void ResyncPhase()
        {
            if (GearA == null || GearB == null) return;
            PhaseOffset = -((RadiusA * GearA.Angle) + (RadiusB * GearB.Angle));
        }

        public bool IsPhysicallyMeshed()
        {
            if (!IsEnabled) return false;
            if (GearA == null || GearB == null || !GearA.IsInstalled || !GearB.IsInstalled) return false;
            if (ColliderA == null || ColliderB == null) return true;

            if (Mathf.Abs(ColliderA.Z - ColliderB.Z) > (ColliderA.HalfThickness + ColliderB.HalfThickness))
                return false;

            float dx = ColliderA.X - ColliderB.X;
            float dy = ColliderA.Y - ColliderB.Y;
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            float expectedDist = ColliderA.PitchRadius + ColliderB.PitchRadius;

            return Mathf.Abs(dist - expectedDist) <= MeshTolerance;
        }

        public void Solve(float dt)
        {
            if (!IsPhysicallyMeshed()) return;

            if (ColliderA != null && ColliderB != null
                && (GearA.DamageKind == PartDamageKind.MissingTeeth || GearB.DamageKind == PartDamageKind.MissingTeeth))
            {
                float dx = ColliderB.X - ColliderA.X;
                float dy = ColliderB.Y - ColliderA.Y;
                if (dx * dx + dy * dy > 1e-6f)
                {
                    float contactAngleA = Mathf.Atan2(dy, dx);
                    float contactAngleB = contactAngleA + Mathf.PI;
                    if (GearA.HasMissingToothAtAngle(contactAngleA) || GearB.HasMissingToothAtAngle(contactAngleB))
                    {
                        ResyncPhase();
                        return;
                    }
                }
            }

            float s = (RadiusA * GearA.Angle) + (RadiusB * GearB.Angle) + PhaseOffset;
            if (Mathf.Abs(s) <= Backlash) return;

            float penetration = s > Backlash ? (s - Backlash) : (s + Backlash);
            float relVel = (RadiusA * GearA.AngularVelocity) + (RadiusB * GearB.AngularVelocity);

            float invIA = GearA.InverseInertia;
            float invIB = GearB.InverseInertia;
            float invMassSum = (RadiusA * RadiusA * invIA) + (RadiusB * RadiusB * invIB);
            if (invMassSum <= 0.0f) return;

            float bias = (BiasFactor / dt) * penetration;
            float lambda = -(relVel + bias) / invMassSum;

            if (penetration > 0.0f && lambda > 0.0f) lambda = 0.0f;
            if (penetration < 0.0f && lambda < 0.0f) lambda = 0.0f;

            GearA.AngularVelocity += lambda * RadiusA * invIA;
            GearB.AngularVelocity += lambda * RadiusB * invIB;
        }
    }

    public class FrictionClutchConstraint
    {
        public RotationalBody BodyA { get; set; }
        public RotationalBody BodyB { get; set; }
        public float MaxSlipTorque { get; set; } = 0.5f;

        public void Solve(float dt)
        {
            if (BodyA == null || BodyB == null || !BodyA.IsInstalled || !BodyB.IsInstalled) return;

            float invIA = BodyA.InverseInertia;
            float invIB = BodyB.InverseInertia;
            float invMassSum = invIA + invIB;
            if (invMassSum <= 0.0f) return;

            float relVel = BodyA.AngularVelocity - BodyB.AngularVelocity;
            float maxImpulse = MaxSlipTorque * dt;
            float lambda = Mathf.Clamp(-relVel / invMassSum, -maxImpulse, maxImpulse);

            BodyA.AngularVelocity += lambda * invIA;
            BodyB.AngularVelocity -= lambda * invIB;
        }
    }

    public class Mainspring
    {
        private float _maxWindAngle = 40.0f;
        private float _driveDirection = 1.0f;

        public RotationalBody Barrel { get; set; }
        public float Stiffness { get; set; }
        public float WindAngle { get; set; }
        public float MaxWindAngle { get => _maxWindAngle; set => _maxWindAngle = Mathf.Max(0.1f, value); }
        public float DriveDirection { get => _driveDirection; set => _driveDirection = value >= 0.0f ? 1.0f : -1.0f; }
        public bool ClickIntact { get; set; } = true;

        public bool IsSnapped => Barrel != null && Barrel.DamageKind == PartDamageKind.SnappedSpring;

        public float RemainingWind => (Barrel != null && !IsSnapped)
            ? Mathf.Max(0.0f, WindAngle - (Barrel.Angle * _driveDirection))
            : 0.0f;

        public float FillRatio => _maxWindAngle > 0.0f
            ? Mathf.Clamp01(RemainingWind / _maxWindAngle)
            : 0.0f;

        public Mainspring() { }

        public Mainspring(RotationalBody barrel, float stiffness, float initialWind, float driveDirection = 1.0f, float maxWindAngle = 40.0f)
        {
            Barrel = barrel;
            Stiffness = stiffness;
            WindAngle = initialWind;
            DriveDirection = driveDirection;
            MaxWindAngle = Mathf.Max(initialWind, maxWindAngle);
        }

        public float Wind(float deltaRadians)
        {
            if (Barrel == null || !Barrel.IsInstalled || IsSnapped || deltaRadians <= 0.0f) return 0.0f;

            float headroom = Mathf.Max(0.0f, _maxWindAngle - RemainingWind);
            float applied = Mathf.Min(deltaRadians, headroom);
            if (applied <= 0.0001f) return 0.0f;

            WindAngle += applied;
            return applied;
        }

        public void ApplyTorque()
        {
            if (Barrel == null || !Barrel.IsInstalled || IsSnapped) return;

            float signedAngle = Barrel.Angle * _driveDirection;
            float delta = WindAngle - signedAngle;

            if (delta > 0.0f)
            {
                Barrel.ExternalTorque += _driveDirection * Stiffness * delta;
            }
            else if (Barrel.AngularVelocity * _driveDirection > 0.0f)
            {
                Barrel.AngularVelocity = 0.0f;
                Barrel.Angle = WindAngle * _driveDirection;
            }

            if (ClickIntact && Barrel.AngularVelocity * _driveDirection < 0.0f)
            {
                Barrel.AngularVelocity = 0.0f;
            }
        }
    }

    public class RatchetClickCoupling
    {
        private float _lastRatchetAngle;
        private float _clickAccumulator;

        public RotationalBody RatchetBody { get; set; }
        public Mainspring Mainspring { get; set; }
        public float WindDirection { get; set; } = 1.0f;
        public float WindScale { get; set; } = 1.0f;
        public float BackPressureTorque { get; set; } = 0.08f;
        public float ClickStepRad { get; set; } = 0.26f;
        public Action<float, bool> OnRatchetClick { get; set; }

        public bool IsConnected =>
            RatchetBody != null && RatchetBody.IsInstalled
            && Mainspring != null
            && Mainspring.Barrel != null && Mainspring.Barrel.IsInstalled
            && !Mainspring.IsSnapped;

        public bool IsAtMaxWind =>
            IsConnected && Mainspring.RemainingWind >= Mainspring.MaxWindAngle - 0.002f;

        public RatchetClickCoupling(RotationalBody ratchetBody, Mainspring mainspring, float windDirection = 1.0f, float windScale = 1.0f)
        {
            RatchetBody = ratchetBody;
            Mainspring = mainspring;
            WindDirection = windDirection >= 0.0f ? 1.0f : -1.0f;
            WindScale = Mathf.Max(0.1f, windScale);
            SyncToCurrentAngle();
        }

        public void SyncToCurrentAngle()
        {
            if (RatchetBody != null) _lastRatchetAngle = RatchetBody.Angle;
            _clickAccumulator = 0.0f;
        }

        public void ApplyTorque()
        {
            if (!IsConnected) return;

            float resistance = BackPressureTorque * (0.35f + 0.65f * Mainspring.FillRatio);
            RatchetBody.ExternalTorque += -WindDirection * resistance;
        }

        public void SolveConstraint()
        {
            if (!IsConnected) return;

            float signedVel = RatchetBody.AngularVelocity * WindDirection;

            if (signedVel < 0.0f)
            {
                RatchetBody.AngularVelocity = 0.0f;
            }

            else if (IsAtMaxWind && signedVel > 0.0f)
            {
                RatchetBody.AngularVelocity = 0.0f;
            }
        }

        public void ConsumeWindingDelta()
        {
            if (RatchetBody == null || !RatchetBody.IsInstalled) return;

            if (!IsConnected)
            {
                _lastRatchetAngle = RatchetBody.Angle;
                return;
            }

            float signedDelta = (RatchetBody.Angle - _lastRatchetAngle) * WindDirection;
            if (signedDelta < 0.0f)
            {
                RatchetBody.Angle = _lastRatchetAngle;
                RatchetBody.AngularVelocity = 0.0f;
                return;
            }

            if (signedDelta <= 1e-6f) return;

            bool wasEmpty = Mainspring.RemainingWind <= 0.05f;
            float applied = Mainspring.Wind(signedDelta * WindScale);

            if (applied <= 0.0f)
            {
                RatchetBody.Angle = _lastRatchetAngle;
                RatchetBody.AngularVelocity = 0.0f;
                return;
            }

            _lastRatchetAngle = RatchetBody.Angle;
            _clickAccumulator += applied;

            if (_clickAccumulator >= ClickStepRad)
            {
                _clickAccumulator -= ClickStepRad;
                OnRatchetClick?.Invoke(Mainspring.FillRatio, wasEmpty);
            }
        }
    }

    public class Hairspring
    {
        public RotationalBody BalanceWheel { get; set; }
        public float Stiffness { get; set; }
        public float EquilibriumAngle { get; set; }

        public Hairspring() { }

        public Hairspring(RotationalBody balanceWheel, float stiffness, float equilibriumAngle = 0.0f)
        {
            BalanceWheel = balanceWheel;
            Stiffness = stiffness;
            EquilibriumAngle = equilibriumAngle;
        }

        public void ApplyTorque()
        {
            if (BalanceWheel == null || !BalanceWheel.IsInstalled) return;
            if (BalanceWheel.DamageKind == PartDamageKind.SnappedSpring) return;

            BalanceWheel.ExternalTorque += -Stiffness * (BalanceWheel.Angle - EquilibriumAngle);
        }
    }

    public class SwissLeverEscapement
    {
        public RotationalBody EscapeWheel { get; set; }
        public RotationalBody PalletFork { get; set; }
        public RotationalBody BalanceWheel { get; set; }

        public int ToothCount { get; set; } = 15;
        public float BankAngle { get; set; } = 0.15f;
        public float UnlockAngle { get; set; } = 0.08f;
        public float EngageAngle { get; set; } = 0.26f;
        public float ForkToBalanceRatio { get; set; } = 2.0f;
        public float ImpulsePlaneGain { get; set; } = 0.6f;
        public Action<float> OnTick { get; set; }

        public float HalfToothPitch => Mathf.PI / ToothCount;

        private float _nextLockAngle;
        private int _activeSide = -1;
        private bool _hasTickedCurrentLock = true;

        public SwissLeverEscapement() { }

        public SwissLeverEscapement(RotationalBody escapeWheel, RotationalBody palletFork, RotationalBody balanceWheel)
        {
            EscapeWheel = escapeWheel;
            PalletFork = palletFork;
            BalanceWheel = balanceWheel;

            if (PalletFork != null) PalletFork.Angle = -BankAngle;
            _activeSide = -1;
            _nextLockAngle = EscapeWheel != null ? EscapeWheel.Angle : 0.0f;
            _hasTickedCurrentLock = true;
        }

        public void Solve(float dt)
        {
            bool hasEscape = EscapeWheel != null && EscapeWheel.IsInstalled;
            bool hasFork = PalletFork != null && PalletFork.IsInstalled;
            bool hasBalance = BalanceWheel != null && BalanceWheel.IsInstalled;

            if (hasFork) SolveBankingPins(dt);
            if (hasBalance && hasFork) SolveImpulsePinContact(dt);
            if (hasEscape && hasFork) SolveEscapeToothInteraction(dt);
        }

        public void ResyncToCurrentAngle()
        {
            if (EscapeWheel == null || PalletFork == null) return;
            float pitch = HalfToothPitch;
            _nextLockAngle = Mathf.Ceil(EscapeWheel.Angle / pitch) * pitch;
            _activeSide = PalletFork.Angle >= 0.0f ? 1 : -1;
            _hasTickedCurrentLock = true;
        }

        private void SolveBankingPins(float dt)
        {
            const float biasFactor = 0.2f;
            float invIFork = PalletFork.InverseInertia;
            if (invIFork <= 0.0f) return;

            if (PalletFork.Angle < -BankAngle)
            {
                float pen = PalletFork.Angle + BankAngle;
                float lambda = -(PalletFork.AngularVelocity + (biasFactor / dt) * pen) / invIFork;
                if (lambda > 0.0f) PalletFork.AngularVelocity += lambda * invIFork;
            }
            else if (PalletFork.Angle > BankAngle)
            {
                float pen = PalletFork.Angle - BankAngle;
                float lambda = -(PalletFork.AngularVelocity + (biasFactor / dt) * pen) / invIFork;
                if (lambda < 0.0f) PalletFork.AngularVelocity += lambda * invIFork;
            }
        }

        private void SolveImpulsePinContact(float dt)
        {
            if (Mathf.Abs(BalanceWheel.Angle) > EngageAngle) return;

            float error = BalanceWheel.Angle - (ForkToBalanceRatio * PalletFork.Angle);
            float relVel = BalanceWheel.AngularVelocity - (ForkToBalanceRatio * PalletFork.AngularVelocity);

            float invIBal = BalanceWheel.InverseInertia;
            float invIFork = PalletFork.InverseInertia;
            float invMassSum = invIBal + (ForkToBalanceRatio * ForkToBalanceRatio * invIFork);
            if (invMassSum <= 0.0f) return;

            float lambda = -(relVel + (0.15f / dt) * error) / invMassSum;
            BalanceWheel.AngularVelocity += lambda * invIBal;
            PalletFork.AngularVelocity -= lambda * ForkToBalanceRatio * invIFork;
        }

        private void SolveEscapeToothInteraction(float dt)
        {
            if (_hasTickedCurrentLock)
            {
                if (_activeSide == -1 && PalletFork.Angle >= UnlockAngle)
                {
                    _activeSide = 1;
                    _nextLockAngle += HalfToothPitch;
                    _hasTickedCurrentLock = false;
                }
                else if (_activeSide == 1 && PalletFork.Angle <= -UnlockAngle)
                {
                    _activeSide = -1;
                    _nextLockAngle += HalfToothPitch;
                    _hasTickedCurrentLock = false;
                }
            }

            bool isLocked = (_activeSide == -1 && PalletFork.Angle <= -UnlockAngle)
                         || (_activeSide == 1 && PalletFork.Angle >= UnlockAngle);

            float invIEsc = EscapeWheel.InverseInertia;
            float invIFork = PalletFork.InverseInertia;

            if (isLocked)
            {
                if (EscapeWheel.Angle >= _nextLockAngle)
                {
                    if (!_hasTickedCurrentLock)
                    {
                        _hasTickedCurrentLock = true;
                        OnTick?.Invoke(Mathf.Abs(EscapeWheel.AngularVelocity));
                    }

                    if (invIEsc <= 0.0f) return;

                    float pen = EscapeWheel.Angle - _nextLockAngle;
                    float lambda = -(EscapeWheel.AngularVelocity + (0.25f / dt) * pen) / invIEsc;
                    if (lambda < 0.0f)
                    {
                        float prevVel = EscapeWheel.AngularVelocity;
                        float newVel = Mathf.Max(0.0f, prevVel + lambda * invIEsc);
                        float actualImpulse = (prevVel - newVel) * EscapeWheel.Inertia;
                        EscapeWheel.AngularVelocity = newVel;

                        if (actualImpulse > 0.0f)
                        {
                            PalletFork.AngularVelocity += _activeSide * actualImpulse * 0.05f * invIFork;
                        }
                    }
                }
                return;
            }

            if (EscapeWheel.AngularVelocity <= 0.0f) return;

            float pushDir = -_activeSide;
            float forkAlongPush = pushDir * PalletFork.AngularVelocity;
            if (forkAlongPush < 0.0f) return;

            float relVel = EscapeWheel.AngularVelocity - (ImpulsePlaneGain * forkAlongPush);
            if (relVel > 0.0f)
            {
                float invMassSum = invIEsc + (ImpulsePlaneGain * ImpulsePlaneGain * invIFork);
                if (invMassSum <= 0.0f) return;

                float lambda = -relVel / invMassSum;
                EscapeWheel.AngularVelocity = Mathf.Max(0.0f, EscapeWheel.AngularVelocity + lambda * invIEsc);
                PalletFork.AngularVelocity -= lambda * pushDir * ImpulsePlaneGain * invIFork;
            }
        }
    }
}