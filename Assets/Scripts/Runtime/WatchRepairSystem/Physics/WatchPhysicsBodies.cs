using UnityEngine;

namespace Horology
{
    public class GearCollider
    {
        public RotationalBody Body { get; set; }
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float RootRadius { get; set; }
        public float TipRadius { get; set; }
        public float HalfThickness { get; set; } = 0.045f;

        public float PitchRadius => 0.5f * (RootRadius + TipRadius);
        public bool IsActive => Body != null && Body.IsInstalled;

        public GearCollider() { }

        public GearCollider(RotationalBody body, float x, float y, float z, float rootRadius, float tipRadius, float halfThickness = 0.045f)
        {
            Body = body;
            X = x;
            Y = y;
            Z = z;
            RootRadius = rootRadius;
            TipRadius = tipRadius;
            HalfThickness = halfThickness;
        }
    }

    public readonly struct StaticPillar
    {
        public float X { get; }
        public float Y { get; }
        public float ZMin { get; }
        public float ZMax { get; }
        public float Radius { get; }

        public StaticPillar(float x, float y, float zMin, float zMax, float radius)
        {
            X = x;
            Y = y;
            ZMin = zMin;
            ZMax = zMax;
            Radius = radius;
        }
    }

    public class DebrisBody
    {
        public string Name { get; set; } = string.Empty;
        public float X { get; set; }
        public float Y { get; set; }
        public float Z { get; set; }
        public float Vx { get; set; }
        public float Vy { get; set; }
        public float Vz { get; set; }
        public float Radius { get; set; }
        public float HalfThickness { get; set; } = 0.014f;
        public float Mass { get; set; } = 0.03f;
        public float LinearDamping { get; set; } = 4.0f;
        public float DryFriction { get; set; } = 0.08f;

        public bool IsGrabbed { get; set; }
        public float TargetX { get; set; }
        public float TargetY { get; set; }
        public float TargetZ { get; set; }
        public float TweezerStiffness { get; set; } = 220.0f;
        public float TweezerDamping { get; set; } = 4.5f;

        public float GravityZ { get; set; } = 9.81f;
        public float AirDampingZ { get; set; } = 0.12f;
        public bool IsSupportedInZ { get; set; }

        public float ForceX { get; set; }
        public float ForceY { get; set; }
        public float ForceZ { get; set; }

        public float InverseMass => Mass > 0.0f ? 1.0f / Mass : 0.0f;

        public DebrisBody() { }

        public DebrisBody(string name, float x, float y, float z, float radius, float mass = 0.03f, float halfThickness = 0.014f)
        {
            Name = name;
            X = x;
            Y = y;
            Z = z;
            Radius = radius;
            Mass = mass;
            HalfThickness = halfThickness;
        }

        public void IntegrateVelocity(float dt)
        {
            float invMass = InverseMass;
            if (invMass == 0.0f)
            {
                ForceX = ForceY = ForceZ = 0.0f;
                return;
            }

            if (IsGrabbed)
            {
                IsSupportedInZ = false;
                ForceX += (TargetX - X) * TweezerStiffness - (Vx * TweezerDamping);
                ForceY += (TargetY - Y) * TweezerStiffness - (Vy * TweezerDamping);
                ForceZ += (TargetZ - Z) * TweezerStiffness - (Vz * TweezerDamping);

                Vx += ((ForceX - LinearDamping * Vx) * invMass) * dt;
                Vy += ((ForceY - LinearDamping * Vy) * invMass) * dt;
                Vz += ((ForceZ - LinearDamping * Vz) * invMass) * dt;
                ForceX = ForceY = ForceZ = 0.0f;
                return;
            }

            Vx += ((ForceX - LinearDamping * Vx) * invMass) * dt;
            Vy += ((ForceY - LinearDamping * Vy) * invMass) * dt;

            if (IsSupportedInZ)
            {
                Vz = 0.0f;
            }
            else
            {
                Vz += (GravityZ + (ForceZ - AirDampingZ * Vz) * invMass) * dt;
            }

            ForceX = ForceY = ForceZ = 0.0f;

            if (DryFriction > 0.0f)
            {
                float speedSqXY = Vx * Vx + Vy * Vy;
                if (speedSqXY > 1e-10f)
                {
                    float speedXY = Mathf.Sqrt(speedSqXY);
                    float drop = (DryFriction * invMass) * dt;
                    if (speedXY <= drop)
                    {
                        Vx = Vy = 0.0f;
                    }
                    else
                    {
                        float scale = (speedXY - drop) / speedXY;
                        Vx *= scale;
                        Vy *= scale;
                    }
                }
            }
        }

        public void IntegratePosition(float dt)
        {
            X += Vx * dt;
            Y += Vy * dt;
            Z += Vz * dt;
        }
    }

    public class RotationalBody
    {
        private float _baseViscousDamping = 0.01f;
        private float _baseDryFriction = 0.005f;
        private float _lubrication = 1.0f;
        private float _smoothedAngularSpeed;
        private float _bearingFrictionImpulse;

        public string Name { get; set; } = string.Empty;
        public float Angle { get; set; }
        public float AngularVelocity { get; set; }
        public float Inertia { get; set; }
        public float ExternalTorque { get; set; }
        public float ViscousDamping { get; set; } = 0.01f;
        public float DryFriction { get; set; } = 0.005f;
        public bool IsInstalled { get; set; } = true;

        public PartDamageKind DamageKind { get; private set; } = PartDamageKind.None;
        public float MissingToothAngle { get; private set; }
        public float MissingToothHalfArc { get; private set; }

        public float Lubrication => _lubrication;
        public float AverageRpm => _smoothedAngularSpeed * (60.0f / (2.0f * Mathf.PI));
        public float InverseInertia => Inertia > 0.0f ? 1.0f / Inertia : 0.0f;

        public RotationalBody() { }

        public RotationalBody(string name, float inertia, float viscousDamping = 0.01f, float dryFriction = 0.005f)
        {
            Name = name;
            Inertia = inertia;
            _baseViscousDamping = viscousDamping;
            _baseDryFriction = dryFriction;
            UpdateEffectiveFriction();
        }

        public void SetDamage(PartDamageKind kind, float missingToothAngle = 0.0f, float missingToothHalfArc = 0.55f)
        {
            DamageKind = kind;
            MissingToothAngle = missingToothAngle;
            MissingToothHalfArc = missingToothHalfArc;

            if (kind == PartDamageKind.DryBearing)
            {
                _lubrication = 0.0f;
            }

            UpdateEffectiveFriction();
        }

        public bool HasMissingToothAtAngle(float contactAngleRad)
        {
            if (DamageKind != PartDamageKind.MissingTeeth || MissingToothHalfArc <= 0.0f) return false;
            float gapWorldAngle = MissingToothAngle + Angle;
            float deltaDeg = Mathf.Abs(Mathf.DeltaAngle(gapWorldAngle * Mathf.Rad2Deg, contactAngleRad * Mathf.Rad2Deg));
            return (deltaDeg * Mathf.Deg2Rad) <= MissingToothHalfArc;
        }

        public void SetLubrication(float level)
        {
            _lubrication = Mathf.Clamp01(level);
            if (DamageKind == PartDamageKind.DryBearing && _lubrication >= 0.995f)
            {
                DamageKind = PartDamageKind.None;
            }
            UpdateEffectiveFriction();
        }

        public bool ApplyOil(float amount = 0.35f)
        {
            if (_lubrication >= 0.995f) return false;
            SetLubrication(_lubrication + amount);
            return true;
        }

        private void UpdateEffectiveFriction()
        {
            float frictionScale = Mathf.Lerp(2.2f, 0.55f, _lubrication);
            float dampingScale = Mathf.Lerp(1.6f, 0.70f, _lubrication);

            DryFriction = _baseDryFriction * frictionScale;
            ViscousDamping = _baseViscousDamping * dampingScale;

            if (DamageKind == PartDamageKind.DryBearing)
            {
                float dryness = 1.0f - _lubrication;
                ViscousDamping += Mathf.Max(0.025f, _baseViscousDamping * 4.0f) * dryness;
            }
            else if (DamageKind == PartDamageKind.BentPivot)
            {
                ViscousDamping += Mathf.Max(0.010f, _baseViscousDamping * 2.0f);
            }
        }

        public void ResetSolverImpulses()
        {
            _bearingFrictionImpulse = 0.0f;
        }

        public void SolveBearingFriction(float dt)
        {
            if (!IsInstalled || (DamageKind != PartDamageKind.BentPivot && DamageKind != PartDamageKind.DryBearing))
                return;

            float invI = InverseInertia;
            if (invI <= 0.0f) return;

            float resistTorque;
            if (DamageKind == PartDamageKind.BentPivot)
            {
                float bindPhase = 0.5f + 0.5f * Mathf.Cos(Angle - MissingToothAngle);
                float peakTorque = Mathf.Max(1.6f, Inertia * 40.0f);
                resistTorque = peakTorque * (0.08f + 0.92f * bindPhase * bindPhase);
            }
            else
            {
                float dryness = 1.0f - _lubrication;
                if (dryness <= 0.005f) return;
                resistTorque = Mathf.Max(0.85f, Inertia * 25.0f) * dryness;
            }

            float maxImpulse = resistTorque * dt;
            float neededImpulse = -AngularVelocity / invI;
            float prevAcc = _bearingFrictionImpulse;
            float nextAcc = Mathf.Clamp(prevAcc + neededImpulse, -maxImpulse, maxImpulse);
            float deltaImpulse = nextAcc - prevAcc;

            _bearingFrictionImpulse = nextAcc;
            AngularVelocity += deltaImpulse * invI;
        }

        public void IntegrateVelocity(float dt)
        {
            if (!IsInstalled)
            {
                ExternalTorque = 0.0f;
                AngularVelocity = 0.0f;
                _smoothedAngularSpeed = 0.0f;
                return;
            }

            float invI = InverseInertia;
            if (invI == 0.0f)
            {
                ExternalTorque = 0.0f;
                return;
            }

            float netTorque = ExternalTorque - (ViscousDamping * AngularVelocity);
            AngularVelocity += (netTorque * invI) * dt;

            if (DryFriction > 0.0f && Mathf.Abs(AngularVelocity) > 1e-6f)
            {
                float frictionDelta = (DryFriction * invI) * dt;
                AngularVelocity = Mathf.Abs(AngularVelocity) <= frictionDelta
                    ? 0.0f
                    : AngularVelocity - Mathf.Sign(AngularVelocity) * frictionDelta;
            }

            ExternalTorque = 0.0f;
        }

        public void IntegratePosition(float dt)
        {
            if (!IsInstalled) return;
            Angle += AngularVelocity * dt;
            _smoothedAngularSpeed += (Mathf.Abs(AngularVelocity) - _smoothedAngularSpeed) * Mathf.Min(1.0f, dt);
        }
    }
}