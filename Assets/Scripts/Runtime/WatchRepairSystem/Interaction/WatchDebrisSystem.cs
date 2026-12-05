using System.Collections.Generic;
using UnityEngine;

namespace Horology
{
    public class WatchDebrisItem : MonoBehaviour
    {
        private DebrisBody _body;
        private MeshRenderer _renderer;

        public DebrisBody Body => _body;
        public MeshRenderer Renderer => _renderer;

        public void Bind(DebrisBody body)
        {
            _body = body;
            _renderer = GetComponent<MeshRenderer>();
        }
    }

    public class WatchDebrisSystem : MonoBehaviour
    {
        private struct DebrisTrapSpot
        {
            public string Kind;
            public Vector3 BasePos;
            public Vector3 JawNormal;
            public float JawOffset;
            public RotationalBody DriverBody;
            public float Radius;
            public float HalfThickness;
        }

        [SerializeField] private Color _debrisColor = new Color(0.88f, 0.84f, 0.72f, 1.0f);

        private WatchController _ctrl;
        private Vector3 _escapePosFallback;
        private readonly List<DebrisTrapSpot> _trapSpots = new List<DebrisTrapSpot>();
        private readonly List<WatchDebrisItem> _items = new List<WatchDebrisItem>();
        private int _nextTrapIndex;

        public void Initialize(WatchController ctrl, Vector3 escapePosFallback)
        {
            _ctrl = ctrl;
            _escapePosFallback = escapePosFallback;
        }

        private void Start()
        {
            if (_ctrl == null) _ctrl = GetComponent<WatchController>();
            CollectTrapSpots();
        }

        private void Update()
        {
            for (int i = _items.Count - 1; i >= 0; i--)
            {
                WatchDebrisItem item = _items[i];
                if (item == null || item.Body == null)
                {
                    _items.RemoveAt(i);
                    continue;
                }

                DebrisBody d = item.Body;
                item.transform.localPosition = new Vector3(d.X, d.Y, d.Z);
            }
        }

        public bool SpawnDebrisOnBody(RotationalBody targetBody)
        {
            if (_ctrl == null || targetBody == null || !targetBody.IsInstalled) return false;

            WatchSimulation sim = _ctrl.Sim;

            GearMeshConstraint bestMesh = null;
            float bestTargetRadius = -1.0f;
            float bestZ = float.PositiveInfinity;

            for (int i = 0; i < sim.Meshes.Count; i++)
            {
                GearMeshConstraint m = sim.Meshes[i];
                if (m.GearA != targetBody && m.GearB != targetBody) continue;
                if (m.ColliderA == null || m.ColliderB == null) continue;
                if (!m.IsPhysicallyMeshed()) continue;

                GearCollider targetCol = m.GearA == targetBody ? m.ColliderA : m.ColliderB;
                float targetR = targetCol.PitchRadius;
                float mz = 0.5f * (m.ColliderA.Z + m.ColliderB.Z);

                if (targetR > bestTargetRadius + 0.01f
                    || (Mathf.Abs(targetR - bestTargetRadius) <= 0.01f && mz < bestZ))
                {
                    bestTargetRadius = targetR;
                    bestZ = mz;
                    bestMesh = m;
                }
            }

            if (bestMesh != null)
            {
                float dx = bestMesh.ColliderB.X - bestMesh.ColliderA.X;
                float dy = bestMesh.ColliderB.Y - bestMesh.ColliderA.Y;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist >= 0.001f)
                {
                    float ux = dx / dist;
                    float uy = dy / dist;
                    float rA = bestMesh.ColliderA.PitchRadius;
                    float rB = bestMesh.ColliderB.PitchRadius;
                    float mz = 0.5f * (bestMesh.ColliderA.Z + bestMesh.ColliderB.Z);
                    float minGearHalfThick = Mathf.Min(bestMesh.ColliderA.HalfThickness, bestMesh.ColliderB.HalfThickness);

                    float rootGap = Mathf.Max(0.0f, dist - bestMesh.ColliderA.RootRadius - bestMesh.ColliderB.RootRadius);
                    float minWedgeR = rootGap * 0.5f + 0.018f;
                    float rDebris = Mathf.Clamp(Mathf.Max(minWedgeR, Mathf.Min(rA, rB) * 0.28f), 0.055f, 0.115f);

                    float halfThick = minGearHalfThick * 0.90f;

                    float dA = Mathf.Min(bestMesh.ColliderA.PitchRadius + rDebris * 0.35f, bestMesh.ColliderA.TipRadius + rDebris * 0.55f);
                    float dB = Mathf.Min(bestMesh.ColliderB.PitchRadius + rDebris * 0.35f, bestMesh.ColliderB.TipRadius + rDebris * 0.55f);
                    if (dA + dB <= dist + 0.005f)
                    {
                        float bump = (dist + 0.015f - (dA + dB)) * 0.5f;
                        dA += bump;
                        dB += bump;
                    }

                    float along = (dA * dA - dB * dB + dist * dist) / (2.0f * dist);
                    float jawOffset = Mathf.Sqrt(Mathf.Max(0.0f, dA * dA - along * along));

                    float spinDirA = GetExpectedSpinDirection(sim, bestMesh.GearA);
                    float side = spinDirA >= 0.0f ? -1.0f : 1.0f;

                    Vector3 pos = new Vector3(
                        bestMesh.ColliderA.X + ux * along - uy * (side * jawOffset),
                        bestMesh.ColliderA.Y + uy * along + ux * (side * jawOffset),
                        mz
                    );

                    CreateDebrisShard(pos, rDebris, halfThick, $"ManualJaw:{targetBody.Name}");
                    return true;
                }
            }

            GearCollider bestCol = null;
            float bestColR = -1.0f;
            for (int i = 0; i < sim.GearColliders.Count; i++)
            {
                GearCollider col = sim.GearColliders[i];
                if (col == null || col.Body != targetBody || !col.IsActive) continue;
                if (col.PitchRadius > bestColR)
                {
                    bestColR = col.PitchRadius;
                    bestCol = col;
                }
            }

            if (bestCol != null)
            {
                const float rDebris = 0.070f;
                float halfThick = bestCol.HalfThickness * 0.90f;

                if (targetBody.Name == "BalanceWheel")
                {
                    float springR = bestCol.RootRadius * 0.48f;
                    float zTop = bestCol.Z - bestCol.HalfThickness - halfThick * 0.85f;
                    Vector3 pos = new Vector3(bestCol.X + Mathf.Cos(0.65f) * springR, bestCol.Y + Mathf.Sin(0.65f) * springR, zTop);
                    CreateDebrisShard(pos, rDebris, halfThick, $"ManualHairspring:{targetBody.Name}");
                    return true;
                }

                float rimR = bestCol.RootRadius + rDebris * 0.95f;
                Vector3 rimPos = new Vector3(bestCol.X + Mathf.Cos(0.65f) * rimR, bestCol.Y + Mathf.Sin(0.65f) * rimR, bestCol.Z);
                CreateDebrisShard(rimPos, rDebris, halfThick, $"ManualRim:{targetBody.Name}");
                return true;
            }

            return false;
        }

        public void SpawnLooseDebris()
        {
            if (_ctrl == null) return;

            WatchSimulation sim = _ctrl.Sim;
            const float radius = 0.065f;
            const float halfThick = 0.013f;
            float z = sim.MainplateZ - halfThick - 0.004f;
            float ringR = Mathf.Max(0.35f, sim.CaseInnerRadius - radius - 0.14f);

            Vector3 bestPos = new Vector3(ringR, 0.0f, z);
            float bestClearance = float.NegativeInfinity;

            const int samples = 24;
            for (int s = 0; s < samples; s++)
            {
                float ang = (s / (float)samples) * Mathf.PI * 2.0f;
                float px = Mathf.Cos(ang) * ringR;
                float py = Mathf.Sin(ang) * ringR;

                float minClearance = float.PositiveInfinity;
                for (int g = 0; g < sim.GearColliders.Count; g++)
                {
                    GearCollider gear = sim.GearColliders[g];
                    if (gear == null || !gear.IsActive) continue;

                    float dx = px - gear.X;
                    float dy = py - gear.Y;
                    float clearance = Mathf.Sqrt(dx * dx + dy * dy) - (gear.TipRadius + radius);
                    if (clearance < minClearance) minClearance = clearance;
                }

                if (minClearance > bestClearance)
                {
                    bestClearance = minClearance;
                    bestPos = new Vector3(px, py, z);
                }
            }

            CreateDebrisShard(bestPos, radius, halfThick, "ManualLoose");
        }

        private static float GetExpectedSpinDirection(WatchSimulation sim, RotationalBody target)
        {
            if (target == null) return 1.0f;
            if (Mathf.Abs(target.AngularVelocity) > 1e-4f)
            {
                return target.AngularVelocity >= 0.0f ? 1.0f : -1.0f;
            }

            if (sim == null || sim.Mainsprings.Count == 0 || sim.Mainsprings[0].Barrel == null)
            {
                return 1.0f;
            }

            Dictionary<RotationalBody, float> dirs = new Dictionary<RotationalBody, float>();
            Queue<RotationalBody> queue = new Queue<RotationalBody>();

            RotationalBody barrel = sim.Mainsprings[0].Barrel;
            float barrelDir = sim.Mainsprings[0].DriveDirection;
            dirs[barrel] = barrelDir;
            queue.Enqueue(barrel);

            while (queue.Count > 0)
            {
                RotationalBody cur = queue.Dequeue();
                float curDir = dirs[cur];
                if (cur == target) return curDir;

                for (int i = 0; i < sim.Meshes.Count; i++)
                {
                    GearMeshConstraint m = sim.Meshes[i];
                    if (!m.IsPhysicallyMeshed()) continue;

                    RotationalBody next = null;
                    if (m.GearA == cur) next = m.GearB;
                    else if (m.GearB == cur) next = m.GearA;

                    if (next != null && !dirs.ContainsKey(next))
                    {
                        dirs[next] = -curDir;
                        queue.Enqueue(next);
                    }
                }
            }

            return 1.0f;
        }

        public void CreateDebrisShard(Vector3 localPos, float radius, float halfThick, string spotKind = "Manual")
        {
            if (_ctrl == null) return;

            float spawnZ = Mathf.Min(localPos.z, _ctrl.Sim.MainplateZ - halfThick - 0.002f);
            DebrisBody d = new DebrisBody("BoneShard", localPos.x, localPos.y, spawnZ, radius, 0.03f, halfThick);
            _ctrl.Sim.Debris.Add(d);

            float diameter = d.Radius * 2.0f;
            GameObject obj = WatchParts.CreatePrimitive(
                transform, PrimitiveType.Sphere,
                new Vector3(d.X, d.Y, d.Z),
                Quaternion.identity,
                new Vector3(diameter, diameter, d.HalfThickness * 2.0f),
                _debrisColor, $"DebrisShard_{_ctrl.Sim.Debris.Count}",
                keepCollider: true
            );

            SphereCollider sc = obj.GetComponent<SphereCollider>();
            if (sc != null) sc.radius = 0.85f;

            WatchDebrisItem item = obj.AddComponent<WatchDebrisItem>();
            item.Bind(d);
            _items.Add(item);

            _ctrl.Audio?.PlayDebrisSpawn();
            Debug.Log($"Spawned debris #{_ctrl.Sim.Debris.Count} [{spotKind}] at ({d.X:F3}, {d.Y:F3}, {d.Z:F3}) r={d.Radius:F3} hz={d.HalfThickness:F3}");
        }

        public void CollectTrapSpots()
        {
            if (_ctrl == null) return;
            _trapSpots.Clear();
            WatchSimulation sim = _ctrl.Sim;

            for (int i = 0; i < sim.Meshes.Count; i++)
            {
                GearMeshConstraint m = sim.Meshes[i];
                if (m.ColliderA == null || m.ColliderB == null) continue;

                float dx = m.ColliderB.X - m.ColliderA.X;
                float dy = m.ColliderB.Y - m.ColliderA.Y;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist < 0.001f) continue;

                float ux = dx / dist;
                float uy = dy / dist;
                float rA = m.ColliderA.PitchRadius;
                float rB = m.ColliderB.PitchRadius;
                float mz = 0.5f * (m.ColliderA.Z + m.ColliderB.Z);

                float rDebris = Mathf.Clamp(Mathf.Min(rA, rB) * 0.28f, 0.055f, 0.085f);
                float halfThick = Mathf.Min(m.ColliderA.HalfThickness, m.ColliderB.HalfThickness) * 0.90f;

                float dA = m.ColliderA.RootRadius + rDebris * 0.98f;
                float dB = m.ColliderB.RootRadius + rDebris * 0.98f;
                if (dA + dB <= dist + 0.005f)
                {
                    float bump = (dist + 0.015f - (dA + dB)) * 0.5f;
                    dA += bump;
                    dB += bump;
                }

                float along = (dA * dA - dB * dB + dist * dist) / (2.0f * dist);
                float perpSq = Mathf.Max(0.0f, dA * dA - along * along);

                _trapSpots.Add(new DebrisTrapSpot
                {
                    Kind = "GearMeshJaw",
                    BasePos = new Vector3(m.ColliderA.X + ux * along, m.ColliderA.Y + uy * along, mz),
                    JawNormal = new Vector3(-uy, ux, 0.0f),
                    JawOffset = Mathf.Sqrt(perpSq),
                    DriverBody = m.GearA,
                    Radius = rDebris,
                    HalfThickness = halfThick
                });
            }

            for (int i = 0; i < sim.GearColliders.Count; i++)
            {
                GearCollider col = sim.GearColliders[i];
                if (col?.Body == null || col.Body.Name != "BalanceWheel") continue;

                const float rDebris = 0.070f;
                float halfThick = col.HalfThickness * 0.90f;
                float rimR = col.RootRadius + rDebris * 0.95f;
                float[] angles = { 0.65f, 3.80f };

                for (int a = 0; a < angles.Length; a++)
                {
                    _trapSpots.Add(new DebrisTrapSpot
                    {
                        Kind = "BalanceWheelRim",
                        BasePos = new Vector3(col.X + Mathf.Cos(angles[a]) * rimR, col.Y + Mathf.Sin(angles[a]) * rimR, col.Z),
                        Radius = rDebris,
                        HalfThickness = halfThick
                    });
                }
                break;
            }

            for (int p = 0; p < sim.Pillars.Count; p++)
            {
                StaticPillar pillar = sim.Pillars[p];
                GearCollider bestGear = null;
                float bestGap = 0.24f;

                for (int g = 0; g < sim.GearColliders.Count; g++)
                {
                    GearCollider gear = sim.GearColliders[g];
                    if (gear == null) continue;
                    if (gear.Z < pillar.ZMin - 0.01f || gear.Z > pillar.ZMax + 0.01f) continue;

                    float dx = pillar.X - gear.X;
                    float dy = pillar.Y - gear.Y;
                    float gap = Mathf.Sqrt(dx * dx + dy * dy) - gear.RootRadius - pillar.Radius;

                    if (gap > 0.04f && gap < bestGap)
                    {
                        bestGap = gap;
                        bestGear = gear;
                    }
                }

                if (bestGear != null)
                {
                    float dx = pillar.X - bestGear.X;
                    float dy = pillar.Y - bestGear.Y;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float midR = bestGear.RootRadius + bestGap * 0.5f;

                    _trapSpots.Add(new DebrisTrapSpot
                    {
                        Kind = "GearPillarWedge",
                        BasePos = new Vector3(bestGear.X + (dx / dist) * midR, bestGear.Y + (dy / dist) * midR, bestGear.Z),
                        Radius = Mathf.Clamp(bestGap * 0.55f, 0.055f, 0.090f),
                        HalfThickness = bestGear.HalfThickness * 0.90f
                    });
                }
            }
        }

        public void SpawnDebris()
        {
            if (_ctrl == null) return;
            if (_trapSpots.Count == 0) CollectTrapSpots();

            Vector3 spawnPos = _escapePosFallback * 0.72f;
            float radius = 0.11f;
            float halfThick = 0.013f;
            string spotKind = "Fallback";

            if (_trapSpots.Count > 0)
            {
                DebrisTrapSpot spot = _trapSpots[_nextTrapIndex++ % _trapSpots.Count];
                spawnPos = spot.BasePos;
                radius = spot.Radius;
                halfThick = spot.HalfThickness;
                spotKind = spot.Kind;

                if (spot.JawOffset > 0.0f)
                {
                    float omega = GetExpectedSpinDirection(_ctrl.Sim, spot.DriverBody);
                    float side = omega >= 0.0f ? -1.0f : 1.0f;
                    spawnPos += spot.JawNormal * (side * spot.JawOffset);
                }
            }

            float spawnZ = Mathf.Min(spawnPos.z, _ctrl.Sim.MainplateZ - halfThick - 0.002f);
            DebrisBody d = new DebrisBody("BoneShard", spawnPos.x, spawnPos.y, spawnZ, radius, 0.03f, halfThick);
            _ctrl.Sim.Debris.Add(d);

            float diameter = d.Radius * 2.0f;
            GameObject obj = WatchParts.CreatePrimitive(
                transform, PrimitiveType.Sphere,
                new Vector3(d.X, d.Y, d.Z),
                Quaternion.identity,
                new Vector3(diameter, diameter, d.HalfThickness * 2.0f),
                _debrisColor, $"DebrisShard_{_ctrl.Sim.Debris.Count}",
                keepCollider: true
            );

            SphereCollider sc = obj.GetComponent<SphereCollider>();
            if (sc != null) sc.radius = 0.85f;

            WatchDebrisItem item = obj.AddComponent<WatchDebrisItem>();
            item.Bind(d);
            _items.Add(item);

            _ctrl.Audio?.PlayDebrisSpawn();
            Debug.Log($"Spawned debris #{_ctrl.Sim.Debris.Count} [{spotKind}] at ({d.X:F3}, {d.Y:F3}, {d.Z:F3}) r={d.Radius:F3} hz={d.HalfThickness:F3}");
        }

        public void RemoveDebris(DebrisBody body)
        {
            if (_ctrl == null || body == null) return;
            _ctrl.Sim.Debris.Remove(body);

            for (int i = _items.Count - 1; i >= 0; i--)
            {
                if (_items[i] != null && _items[i].Body == body)
                {
                    Destroy(_items[i].gameObject);
                    _items.RemoveAt(i);
                }
            }
        }

        public void RemoveLastDebris()
        {
            if (_ctrl == null || _ctrl.Sim.Debris.Count == 0) return;
            DebrisBody last = _ctrl.Sim.Debris[_ctrl.Sim.Debris.Count - 1];
            RemoveDebris(last);
            Debug.Log($"Removed last debris. Remaining: {_ctrl.Sim.Debris.Count}");
        }

        public void ClearAllDebris()
        {
            if (_ctrl == null) return;
            _ctrl.Sim.Debris.Clear();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i] != null) Destroy(_items[i].gameObject);
            }
            _items.Clear();
            Debug.Log("Cleared all debris.");
        }
    }
}