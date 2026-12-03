using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public static class DebrisContactSolver
    {
        private const float PosCorrection = 0.25f;
        private const float PenSlop = 0.0005f;
        private const float MaxToothGripForce = 80.0f;

        public static void Solve(
            List<DebrisBody> debris,
            List<StaticPillar> pillars,
            List<GearCollider> gearColliders,
            float mainplateZ,
            float dialZ,
            bool enforceDialZBound,
            float caseInnerRadius,
            float dt)
        {
            for (int i = 0; i < debris.Count; i++)
            {
                DebrisBody d = debris[i];
                float invMass = d.InverseMass;
                if (invMass <= 0.0f) continue;

                float hz = d.HalfThickness;

                // Dial Z bounds
                ResolveZBound(d, mainplateZ - hz, normalZ: -1.0f);
                if (enforceDialZBound)
                {
                    ResolveZBound(d, dialZ + hz, normalZ: 1.0f);
                }

                // Case inner wall
                bool liftedOverBezel = d.IsGrabbed && d.Z <= dialZ + 0.12f;
                if (caseInnerRadius > 0.0f && !liftedOverBezel)
                {
                    float rDist = Mathf.Sqrt(d.X * d.X + d.Y * d.Y);
                    float maxR = caseInnerRadius - d.Radius;
                    if (rDist > maxR && rDist > 1e-5f)
                    {
                        ResolvePlanarContact(d, -d.X / rDist, -d.Y / rDist, rDist - maxR);
                    }
                }

                // Static pillars
                for (int p = 0; p < pillars.Count; p++)
                {
                    StaticPillar pillar = pillars[p];
                    if (d.Z + hz < pillar.ZMin || d.Z - hz > pillar.ZMax) continue;

                    float dx = d.X - pillar.X;
                    float dy = d.Y - pillar.Y;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float minDist = d.Radius + pillar.Radius;

                    if (dist < minDist && dist > 1e-5f)
                    {
                        ResolvePlanarContact(d, dx / dist, dy / dist, minDist - dist);
                    }
                }

                // Gear faces, roots, and teeth
                for (int g = 0; g < gearColliders.Count; g++)
                {
                    GearCollider gear = gearColliders[g];
                    if (gear == null || !gear.IsActive) continue;

                    float dz = d.Z - gear.Z;
                    float maxZDist = gear.HalfThickness + hz;
                    if (Mathf.Abs(dz) >= maxZDist) continue;

                    float dx = d.X - gear.X;
                    float dy = d.Y - gear.Y;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float toothReach = gear.TipRadius + d.Radius;

                    if (dist >= toothReach || dist < 1e-5f) continue;

                    float zPen = maxZDist - Mathf.Abs(dz);
                    float rPen = toothReach - dist;
                    if (dist < gear.RootRadius && zPen < rPen)
                    {
                        float nz = dz >= 0.0f ? 1.0f : -1.0f;
                        if (zPen > PenSlop) d.Z += nz * (zPen - PenSlop) * PosCorrection;
                        if (d.Vz * nz < 0.0f) d.Vz = 0.0f;
                        continue;
                    }

                    float nx = dx / dist;
                    float ny = dy / dist;

                    float rootMin = gear.RootRadius + d.Radius;
                    if (dist < rootMin)
                    {
                        ResolvePlanarContact(d, nx, ny, rootMin - dist);
                    }

                    float tx = -ny;
                    float ty = nx;
                    float rContact = Mathf.Max(gear.RootRadius, dist - d.Radius);
                    float invIGear = gear.Body.InverseInertia;
                    float invMassSum = invMass + (rContact * rContact * invIGear);
                    if (invMassSum <= 0.0f) continue;

                    float relVelT = (d.Vx * tx + d.Vy * ty) - (gear.Body.AngularVelocity * rContact);
                    float maxImpulse = MaxToothGripForce * dt;
                    float lambdaT = Mathf.Clamp(-relVelT / invMassSum, -maxImpulse, maxImpulse);

                    d.Vx += lambdaT * tx * invMass;
                    d.Vy += lambdaT * ty * invMass;
                    gear.Body.AngularVelocity -= lambdaT * rContact * invIGear;
                }
            }
        }

        private static void ResolveZBound(DebrisBody d, float limitZ, float normalZ)
        {
            float pen = (limitZ - d.Z) * normalZ;
            if (pen <= 0.0f) return;

            if (pen > PenSlop) d.Z += normalZ * (pen - PenSlop) * PosCorrection;
            if (d.Vz * normalZ < 0.0f) d.Vz = 0.0f;
        }

        private static void ResolvePlanarContact(DebrisBody d, float nx, float ny, float pen)
        {
            if (pen > PenSlop)
            {
                float corr = (pen - PenSlop) * PosCorrection;
                d.X += nx * corr;
                d.Y += ny * corr;
            }

            float vn = d.Vx * nx + d.Vy * ny;
            if (vn < 0.0f)
            {
                d.Vx -= vn * nx;
                d.Vy -= vn * ny;
            }
        }
    }
}