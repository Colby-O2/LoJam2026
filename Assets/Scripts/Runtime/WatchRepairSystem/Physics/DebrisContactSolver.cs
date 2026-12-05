using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public static class DebrisContactSolver
    {
        private const float PosCorrection = 0.25f;
        private const float PenSlop = 0.0005f;
        private const float ContactSkin = 0.002f;
        private const float MaxToothGripForce = 800.0f;

        private const float GearFaceFrictionMu = 0.45f;
        private const float BalanceFaceFrictionMu = 0.65f;
        private const float HairspringFrictionMu = 0.85f;
        private const float HairspringPinchMultiplier = 2.2f;
        private const float PalletForkFrictionMu = 0.60f;

        private struct BroadphaseRange
        {
            public int PillarStart;
            public int PillarCount;
            public int GearStart;
            public int GearCount;
        }

        private struct NormalContact
        {
            public DebrisBody Debris;
            public float Nx;
            public float Ny;
            public float FrictionMu;
            public float SqueezeForce;
            public float AccNormalImpulse;
            public float AccTangentImpulse;
        }

        private struct ToothContact
        {
            public DebrisBody Debris;
            public RotationalBody GearBody;
            public float Tx;
            public float Ty;
            public float RContact;
            public float DebrisInvMass;
            public float GearInvInertia;
            public float InvMassSum;
            public float MaxForce;
            public float AccImpulse;
        }

        private struct LeverContact
        {
            public DebrisBody Debris;
            public RotationalBody ForkBody;
            public float Nx;
            public float Ny;
            public float ArmN;
            public float ArmT;
            public float DebrisInvMass;
            public float ForkInvInertia;
            public float InvMassSumN;
            public float InvMassSumT;
            public float FrictionMu;
            public float WeightForce;
            public float AccNormalImpulse;
            public float AccTangentImpulse;
        }

        private static readonly List<BroadphaseRange> _ranges = new List<BroadphaseRange>(32);
        private static readonly List<StaticPillar> _nearbyPillars = new List<StaticPillar>(64);
        private static readonly List<GearCollider> _nearbyGears = new List<GearCollider>(128);
        private static readonly List<NormalContact> _normalContacts = new List<NormalContact>(64);
        private static readonly List<ToothContact> _toothContacts = new List<ToothContact>(64);
        private static readonly List<LeverContact> _leverContacts = new List<LeverContact>(32);

        private static GearCollider _escapeCollider;
        private static GearCollider _balanceCollider;

        public static void PrepareFixedStep(
            List<DebrisBody> debris,
            List<StaticPillar> pillars,
            List<GearCollider> gearColliders,
            SwissLeverEscapement escapement,
            float fixedDt)
        {
            _ranges.Clear();
            _nearbyPillars.Clear();
            _nearbyGears.Clear();
            _escapeCollider = null;
            _balanceCollider = null;

            int debrisCount = debris.Count;
            if (debrisCount == 0) return;

            int pillarCount = pillars.Count;
            int gearCount = gearColliders.Count;

            if (escapement != null)
            {
                for (int g = 0; g < gearCount; g++)
                {
                    GearCollider gear = gearColliders[g];
                    if (gear == null || !gear.IsActive) continue;
                    if (gear.Body == escapement.EscapeWheel) _escapeCollider = gear;
                    else if (gear.Body == escapement.BalanceWheel) _balanceCollider = gear;
                }
            }

            for (int i = 0; i < debrisCount; i++)
            {
                DebrisBody d = debris[i];
                float speed = Mathf.Sqrt(d.Vx * d.Vx + d.Vy * d.Vy + d.Vz * d.Vz);
                float margin = speed * fixedDt + (d.IsGrabbed ? 0.40f : 0.10f);
                float hz = d.HalfThickness + margin;
                float r = d.Radius + margin;

                int pStart = _nearbyPillars.Count;
                float dZMin = d.Z - hz;
                float dZMax = d.Z + hz;
                for (int p = 0; p < pillarCount; p++)
                {
                    StaticPillar pillar = pillars[p];
                    if (dZMax < pillar.ZMin || dZMin > pillar.ZMax) continue;

                    float maxDist = r + pillar.Radius;
                    float dx = d.X - pillar.X;
                    if (dx > maxDist || dx < -maxDist) continue;
                    float dy = d.Y - pillar.Y;
                    if (dy > maxDist || dy < -maxDist) continue;

                    if (dx * dx + dy * dy <= maxDist * maxDist)
                    {
                        _nearbyPillars.Add(pillar);
                    }
                }

                int gStart = _nearbyGears.Count;
                for (int g = 0; g < gearCount; g++)
                {
                    GearCollider gear = gearColliders[g];
                    if (gear == null || !gear.IsActive) continue;

                    float maxZ = gear.HalfThickness + hz;
                    float dz = d.Z - gear.Z;
                    if (dz > maxZ || dz < -maxZ) continue;

                    float maxDist = gear.TipRadius + r;
                    float dx = d.X - gear.X;
                    if (dx > maxDist || dx < -maxDist) continue;
                    float dy = d.Y - gear.Y;
                    if (dy > maxDist || dy < -maxDist) continue;

                    if (dx * dx + dy * dy <= maxDist * maxDist)
                    {
                        _nearbyGears.Add(gear);
                    }
                }

                _ranges.Add(new BroadphaseRange
                {
                    PillarStart = pStart,
                    PillarCount = _nearbyPillars.Count - pStart,
                    GearStart = gStart,
                    GearCount = _nearbyGears.Count - gStart
                });
            }
        }

        public static void BuildSubstepContacts(
            List<DebrisBody> debris,
            SwissLeverEscapement escapement,
            float mainplateZ,
            float dialZ,
            bool enforceDialZBound,
            float caseInnerRadius)
        {
            _normalContacts.Clear();
            _toothContacts.Clear();
            _leverContacts.Clear();

            int debrisCount = debris.Count;
            if (debrisCount == 0 || _ranges.Count != debrisCount) return;

            float bezelLiftZ = dialZ + 0.12f;

            for (int i = 0; i < debrisCount; i++)
            {
                DebrisBody d = debris[i];
                float invMass = d.InverseMass;
                if (invMass <= 0.0f) continue;

                BroadphaseRange range = _ranges[i];
                float hz = d.HalfThickness;
                float dRadius = d.Radius;
                float weightForce = d.Mass * d.GravityZ;

                d.IsSupportedInZ = false;

                if (d.Z >= mainplateZ - hz - ContactSkin)
                {
                    d.IsSupportedInZ = true;
                }

                ResolveZBound(d, mainplateZ - hz, normalZ: -1.0f);
                if (enforceDialZBound)
                {
                    ResolveZBound(d, dialZ + hz, normalZ: 1.0f);
                }

                int toothGearCount = 0;
                int gearNormalStart = _normalContacts.Count;
                int toothStart = _toothContacts.Count;
                int gEnd = range.GearStart + range.GearCount;
                for (int g = range.GearStart; g < gEnd; g++)
                {
                    GearCollider gear = _nearbyGears[g];
                    if (gear == null || !gear.IsActive) continue;

                    float dz = d.Z - gear.Z;
                    float maxZDist = gear.HalfThickness + hz;
                    float maxZSkin = maxZDist + ContactSkin;
                    if (dz >= maxZSkin || dz <= -maxZSkin) continue;

                    float toothReach = gear.TipRadius + dRadius;
                    float dx = d.X - gear.X;
                    if (dx >= toothReach || dx <= -toothReach) continue;
                    float dy = d.Y - gear.Y;
                    if (dy >= toothReach || dy <= -toothReach) continue;

                    float distSq = dx * dx + dy * dy;
                    if (distSq >= toothReach * toothReach) continue;

                    float dist = distSq > 1e-10f ? Mathf.Sqrt(distSq) : 0.0f;
                    float absDz = dz >= 0.0f ? dz : -dz;
                    float zPen = maxZDist - absDz;
                    float rPen = toothReach - dist;

                    if (dist < gear.RootRadius && (absDz >= gear.HalfThickness || zPen < rPen))
                    {
                        float nz = dz >= 0.0f ? 1.0f : -1.0f;
                        if (nz < 0.0f) d.IsSupportedInZ = true;
                        if (zPen > PenSlop) d.Z += nz * (zPen - PenSlop) * PosCorrection;
                        if (d.Vz * nz < 0.0f) d.Vz = 0.0f;

                        if (!d.IsGrabbed && nz < 0.0f)
                        {
                            AddFaceFrictionContact(d, gear, dx, dy, dist, invMass, weightForce);
                        }
                        continue;
                    }

                    if (absDz >= maxZDist || dist <= 1e-5f) continue;

                    float invD = 1.0f / dist;
                    float nx = dx * invD;
                    float ny = dy * invD;

                    float rootMin = gear.RootRadius + dRadius;
                    if (dist < rootMin + ContactSkin)
                    {
                        float pen = rootMin - dist;
                        if (pen > PenSlop)
                        {
                            float corr = (pen - PenSlop) * PosCorrection;
                            d.X += nx * corr;
                            d.Y += ny * corr;
                        }

                        _normalContacts.Add(new NormalContact
                        {
                            Debris = d,
                            Nx = nx,
                            Ny = ny,
                            FrictionMu = d.IsGrabbed ? 0.0f : 0.35f,
                            SqueezeForce = 0.0f
                        });
                    }

                    if (!d.IsGrabbed && d.Z >= gear.Z - gear.HalfThickness * 0.25f)
                    {
                        d.IsSupportedInZ = true;
                        if (d.Vz > 0.0f) d.Vz = 0.0f;
                    }

                    RotationalBody body = gear.Body;
                    float invIGear = body.InverseInertia;
                    float rContact = dist - dRadius;
                    if (rContact < gear.RootRadius) rContact = gear.RootRadius;

                    float invMassSum = invMass + (rContact * rContact * invIGear);
                    if (invMassSum <= 0.0f) continue;

                    toothGearCount++;

                    _toothContacts.Add(new ToothContact
                    {
                        Debris = d,
                        GearBody = body,
                        Tx = -ny,
                        Ty = nx,
                        RContact = rContact,
                        DebrisInvMass = invMass,
                        GearInvInertia = invIGear,
                        InvMassSum = invMassSum,
                        MaxForce = MaxToothGripForce,
                        AccImpulse = 0.0f
                    });
                }

                bool touchingGearTeeth = toothGearCount > 0;

                if (!d.IsGrabbed && toothGearCount >= 2)
                {
                    for (int n = gearNormalStart; n < _normalContacts.Count; n++)
                    {
                        NormalContact nc = _normalContacts[n];
                        nc.FrictionMu = 1.15f;
                        nc.SqueezeForce = MaxToothGripForce;
                        _normalContacts[n] = nc;
                    }

                    if (_normalContacts.Count - gearNormalStart < 2)
                    {
                        for (int t = toothStart; t < _toothContacts.Count; t++)
                        {
                            ToothContact tc = _toothContacts[t];
                            if (tc.MaxForce < MaxToothGripForce * 0.5f) continue;

                            _normalContacts.Add(new NormalContact
                            {
                                Debris = d,
                                Nx = tc.Ty,
                                Ny = -tc.Tx,
                                FrictionMu = 1.15f,
                                SqueezeForce = MaxToothGripForce
                            });
                        }
                    }
                }

                float dZMin = d.Z - hz;
                float dZMax = d.Z + hz;
                int pEnd = range.PillarStart + range.PillarCount;
                for (int p = range.PillarStart; p < pEnd; p++)
                {
                    StaticPillar pillar = _nearbyPillars[p];
                    if (dZMax < pillar.ZMin || dZMin > pillar.ZMax) continue;

                    float minDist = dRadius + pillar.Radius;
                    float skinDist = minDist + ContactSkin;
                    float dx = d.X - pillar.X;
                    if (dx >= skinDist || dx <= -skinDist) continue;
                    float dy = d.Y - pillar.Y;
                    if (dy >= skinDist || dy <= -skinDist) continue;

                    float distSq = dx * dx + dy * dy;
                    if (distSq >= skinDist * skinDist || distSq <= 1e-10f) continue;

                    float dist = Mathf.Sqrt(distSq);
                    float invD = 1.0f / dist;
                    float nx = dx * invD;
                    float ny = dy * invD;

                    float pen = minDist - dist;
                    if (pen > PenSlop)
                    {
                        float corr = (pen - PenSlop) * PosCorrection;
                        d.X += nx * corr;
                        d.Y += ny * corr;
                    }

                    float squeeze = 0.0f;
                    if (!d.IsGrabbed)
                    {
                        if (touchingGearTeeth)
                        {
                            squeeze = MaxToothGripForce;
                        }
                        else if (pen > PenSlop)
                        {
                            squeeze = Mathf.Min(MaxToothGripForce, (pen - PenSlop) * 120000.0f);
                        }
                    }

                    _normalContacts.Add(new NormalContact
                    {
                        Debris = d,
                        Nx = nx,
                        Ny = ny,
                        FrictionMu = d.IsGrabbed ? 0.0f : 1.15f,
                        SqueezeForce = squeeze
                    });
                }

                bool liftedOverBezel = d.IsGrabbed && d.Z <= bezelLiftZ;
                if (caseInnerRadius > 0.0f && !liftedOverBezel)
                {
                    float maxR = caseInnerRadius - dRadius;
                    float skinR = maxR - ContactSkin;
                    float rDistSq = d.X * d.X + d.Y * d.Y;
                    if (rDistSq > skinR * skinR && rDistSq > 1e-10f)
                    {
                        float rDist = Mathf.Sqrt(rDistSq);
                        float invR = 1.0f / rDist;
                        float nx = -d.X * invR;
                        float ny = -d.Y * invR;

                        float pen = rDist - maxR;
                        if (pen > PenSlop)
                        {
                            float corr = (pen - PenSlop) * PosCorrection;
                            d.X += nx * corr;
                            d.Y += ny * corr;
                        }

                        float squeeze = !d.IsGrabbed && pen > PenSlop
                            ? Mathf.Min(MaxToothGripForce * 0.5f, (pen - PenSlop) * 60000.0f)
                            : 0.0f;

                        _normalContacts.Add(new NormalContact
                        {
                            Debris = d,
                            Nx = nx,
                            Ny = ny,
                            FrictionMu = d.IsGrabbed ? 0.0f : 0.65f,
                            SqueezeForce = squeeze
                        });
                    }
                }

                if (!d.IsGrabbed && escapement != null)
                {
                    BuildPalletForkContact(d, escapement, invMass, weightForce);
                }
            }
        }

        private static void AddFaceFrictionContact(
            DebrisBody d,
            GearCollider gear,
            float dx,
            float dy,
            float dist,
            float invMass,
            float weightForce)
        {
            RotationalBody body = gear.Body;
            float invIGear = body.InverseInertia;
            if (invIGear <= 0.0f || weightForce <= 0.0f) return;

            float tx, ty;
            if (dist > 1e-4f)
            {
                float invD = 1.0f / dist;
                tx = -dy * invD;
                ty = dx * invD;
            }
            else
            {
                tx = 1.0f;
                ty = 0.0f;
            }

            float rContact = Mathf.Max(0.05f, dist);
            float invMassSum = invMass + (rContact * rContact * invIGear);
            if (invMassSum <= 0.0f) return;

            float maxForce;
            if (gear == _balanceCollider)
            {
                bool inHairspring = dist < gear.RootRadius * 0.78f;
                maxForce = inHairspring
                    ? weightForce * HairspringPinchMultiplier * HairspringFrictionMu
                    : weightForce * BalanceFaceFrictionMu;
            }
            else
            {
                maxForce = weightForce * GearFaceFrictionMu;
            }

            _toothContacts.Add(new ToothContact
            {
                Debris = d,
                GearBody = body,
                Tx = tx,
                Ty = ty,
                RContact = rContact,
                DebrisInvMass = invMass,
                GearInvInertia = invIGear,
                InvMassSum = invMassSum,
                MaxForce = maxForce,
                AccImpulse = 0.0f
            });
        }

        private static void BuildPalletForkContact(
            DebrisBody d,
            SwissLeverEscapement escapement,
            float invMass,
            float weightForce)
        {
            RotationalBody fork = escapement.PalletFork;
            if (_escapeCollider == null || _balanceCollider == null || fork == null || !fork.IsInstalled)
                return;

            float invIFork = fork.InverseInertia;
            if (invIFork <= 0.0f) return;

            float hz = d.HalfThickness;
            float zMin = Mathf.Min(_escapeCollider.Z - _escapeCollider.HalfThickness, _balanceCollider.Z - _balanceCollider.HalfThickness) - hz - ContactSkin;
            float zMax = Mathf.Max(_escapeCollider.Z + _escapeCollider.HalfThickness, _balanceCollider.Z + _balanceCollider.HalfThickness) + hz + ContactSkin;
            if (d.Z < zMin || d.Z > zMax) return;

            float ex = _escapeCollider.X;
            float ey = _escapeCollider.Y;
            float abx = _balanceCollider.X - ex;
            float aby = _balanceCollider.Y - ey;
            float abLen = Mathf.Sqrt(abx * abx + aby * aby);
            if (abLen < 1e-4f) return;

            float u0x = abx / abLen;
            float u0y = aby / abLen;

            float sEsc = _escapeCollider.TipRadius;
            float sBal = abLen - _balanceCollider.TipRadius;
            float sPivot = Mathf.Clamp(0.5f * (sEsc + sBal), abLen * 0.25f, abLen * 0.75f);

            float px = ex + u0x * sPivot;
            float py = ey + u0y * sPivot;

            float cosA = Mathf.Cos(fork.Angle);
            float sinA = Mathf.Sin(fork.Angle);
            float ux = u0x * cosA - u0y * sinA;
            float uy = u0x * sinA + u0y * cosA;

            float backLen = Mathf.Max(0.08f, sPivot - _escapeCollider.RootRadius * 0.65f);
            float frontLen = Mathf.Max(0.08f, abLen - sPivot - _balanceCollider.RootRadius * 0.35f);

            float rx = d.X - px;
            float ry = d.Y - py;
            float s = Mathf.Clamp(rx * ux + ry * uy, -backLen, frontLen);

            float qx = px + ux * s;
            float qy = py + uy * s;

            float dx = d.X - qx;
            float dy = d.Y - qy;
            float forkHalfWidth = Mathf.Clamp(abLen * 0.045f, 0.028f, 0.060f);
            float minDist = forkHalfWidth + d.Radius;
            float skinDist = minDist + ContactSkin;

            float distSq = dx * dx + dy * dy;
            if (distSq >= skinDist * skinDist) return;

            d.IsSupportedInZ = true;
            if (d.Vz > 0.0f) d.Vz = 0.0f;

            float dist = distSq > 1e-10f ? Mathf.Sqrt(distSq) : 0.0f;
            float nx, ny;
            if (dist > 1e-5f)
            {
                float invD = 1.0f / dist;
                nx = dx * invD;
                ny = dy * invD;
            }
            else
            {
                nx = -uy;
                ny = ux;
            }

            float pen = minDist - dist;
            if (pen > PenSlop)
            {
                float corr = (pen - PenSlop) * PosCorrection;
                d.X += nx * corr;
                d.Y += ny * corr;
            }

            float armX = qx - px;
            float armY = qy - py;
            float tx = -ny;
            float ty = nx;

            float armN = armX * ny - armY * nx;
            float armT = armX * ty - armY * tx;

            float invMassSumN = invMass + (armN * armN * invIFork);
            float invMassSumT = invMass + (armT * armT * invIFork);
            if (invMassSumN <= 0.0f || invMassSumT <= 0.0f) return;

            _leverContacts.Add(new LeverContact
            {
                Debris = d,
                ForkBody = fork,
                Nx = nx,
                Ny = ny,
                ArmN = armN,
                ArmT = armT,
                DebrisInvMass = invMass,
                ForkInvInertia = invIFork,
                InvMassSumN = invMassSumN,
                InvMassSumT = invMassSumT,
                FrictionMu = PalletForkFrictionMu,
                WeightForce = weightForce
            });

            if (Mathf.Abs(s) < 0.03f && weightForce > 0.0f)
            {
                const float rPivot = 0.045f;
                float pivotSum = invMass + (rPivot * rPivot * invIFork);
                if (pivotSum > 0.0f)
                {
                    _toothContacts.Add(new ToothContact
                    {
                        Debris = d,
                        GearBody = fork,
                        Tx = -uy,
                        Ty = ux,
                        RContact = rPivot,
                        DebrisInvMass = invMass,
                        GearInvInertia = invIFork,
                        InvMassSum = pivotSum,
                        MaxForce = weightForce * PalletForkFrictionMu,
                        AccImpulse = 0.0f
                    });
                }
            }
        }

        public static void SolveVelocityConstraints(float dt)
        {
            int toothCount = _toothContacts.Count;
            for (int i = 0; i < toothCount; i++)
            {
                ToothContact c = _toothContacts[i];
                DebrisBody d = c.Debris;
                RotationalBody body = c.GearBody;

                float maxImpulse = c.MaxForce * dt;
                float relVelT = (d.Vx * c.Tx + d.Vy * c.Ty) - (body.AngularVelocity * c.RContact);
                float deltaLambda = -relVelT / c.InvMassSum;

                float prevAcc = c.AccImpulse;
                float nextAcc = Mathf.Clamp(prevAcc + deltaLambda, -maxImpulse, maxImpulse);
                float applied = nextAcc - prevAcc;

                c.AccImpulse = nextAcc;
                _toothContacts[i] = c;

                d.Vx += applied * c.Tx * c.DebrisInvMass;
                d.Vy += applied * c.Ty * c.DebrisInvMass;
                body.AngularVelocity -= applied * c.RContact * c.GearInvInertia;
            }

            int leverCount = _leverContacts.Count;
            for (int i = 0; i < leverCount; i++)
            {
                LeverContact c = _leverContacts[i];
                DebrisBody d = c.Debris;
                RotationalBody fork = c.ForkBody;

                float relVelN = (d.Vx * c.Nx + d.Vy * c.Ny) - (fork.AngularVelocity * c.ArmN);
                float deltaN = -relVelN / c.InvMassSumN;
                float prevN = c.AccNormalImpulse;
                float nextN = Mathf.Max(0.0f, prevN + deltaN);
                float appliedN = nextN - prevN;
                c.AccNormalImpulse = nextN;

                d.Vx += appliedN * c.Nx * c.DebrisInvMass;
                d.Vy += appliedN * c.Ny * c.DebrisInvMass;
                fork.AngularVelocity -= appliedN * c.ArmN * c.ForkInvInertia;

                float tx = -c.Ny;
                float ty = c.Nx;
                float relVelT = (d.Vx * tx + d.Vy * ty) - (fork.AngularVelocity * c.ArmT);
                float maxT = c.FrictionMu * (c.AccNormalImpulse + c.WeightForce * dt);
                float deltaT = -relVelT / c.InvMassSumT;
                float prevT = c.AccTangentImpulse;
                float nextT = Mathf.Clamp(prevT + deltaT, -maxT, maxT);
                float appliedT = nextT - prevT;
                c.AccTangentImpulse = nextT;

                d.Vx += appliedT * tx * c.DebrisInvMass;
                d.Vy += appliedT * ty * c.DebrisInvMass;
                fork.AngularVelocity -= appliedT * c.ArmT * c.ForkInvInertia;

                _leverContacts[i] = c;
            }

            int normalCount = _normalContacts.Count;
            for (int i = 0; i < normalCount; i++)
            {
                NormalContact c = _normalContacts[i];
                DebrisBody d = c.Debris;
                float invMass = d.InverseMass;
                if (invMass <= 0.0f) continue;

                float vn = d.Vx * c.Nx + d.Vy * c.Ny;
                float deltaN = -vn / invMass;
                float prevN = c.AccNormalImpulse;
                float nextN = Mathf.Max(0.0f, prevN + deltaN);
                float appliedN = nextN - prevN;
                c.AccNormalImpulse = nextN;

                d.Vx += appliedN * c.Nx * invMass;
                d.Vy += appliedN * c.Ny * invMass;

                if (c.FrictionMu > 0.0f)
                {
                    float maxFriction = c.FrictionMu * (c.AccNormalImpulse + c.SqueezeForce * dt);
                    if (maxFriction > 0.0f)
                    {
                        float tx = -c.Ny;
                        float ty = c.Nx;
                        float vt = d.Vx * tx + d.Vy * ty;
                        float deltaT = -vt / invMass;
                        float prevT = c.AccTangentImpulse;
                        float nextT = Mathf.Clamp(prevT + deltaT, -maxFriction, maxFriction);
                        float appliedT = nextT - prevT;
                        c.AccTangentImpulse = nextT;

                        d.Vx += appliedT * tx * invMass;
                        d.Vy += appliedT * ty * invMass;
                    }
                }

                _normalContacts[i] = c;
            }
        }

        private static void ResolveZBound(DebrisBody d, float limitZ, float normalZ)
        {
            float pen = (limitZ - d.Z) * normalZ;
            if (pen <= 0.0f) return;

            if (pen > PenSlop) d.Z += normalZ * (pen - PenSlop) * PosCorrection;
            if (d.Vz * normalZ < 0.0f) d.Vz = 0.0f;
        }
    }
}