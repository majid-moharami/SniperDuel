using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Where a bullet's flight ends.</summary>
    public struct ShotHit
    {
        public Vector3 Point, Normal;
        public Vector3 First;       // where it meets the first thing on its way, cover included
        public Surface Surface;
        public Transform Target;    // null when nothing was hit
    }

    /// <summary>
    /// The one place that decides what a bullet does. Bullets fly through walls, debris and ordinary props and end in
    /// a player, a barrel, armoured cover or the ground. The laser uses the same trace, so what it shows is what a
    /// shot does. The result goes to the authority, which checks it and applies the damage.
    /// </summary>
    public static class ShotCaster
    {
        public const float MaxRange = 80f;

        static readonly RaycastHit[] buffer = new RaycastHit[64];
        static readonly Comparer<RaycastHit> nearFirst = Comparer<RaycastHit>.Create((a, b) => a.distance.CompareTo(b.distance));

        public static ShotFiredMsg Trace(Vector3 origin, Vector3 dir, string ignoreOwnerId, out Vector3 endPoint)
        {
            var msg = Trace(origin, dir, ignoreOwnerId, out ShotHit hit);
            endPoint = hit.Point;
            return msg;
        }

        public static ShotFiredMsg Trace(Vector3 origin, Vector3 dir, string ignoreOwnerId, out ShotHit shot)
        {
            // Hitboxes are moved by scripts; without this the ray would test where they were last physics step.
            Physics.SyncTransforms();
            var msg = new ShotFiredMsg { HitType = HitTypes.Miss, Origin = V(origin), Dir = V5(dir.normalized), Pierced = new List<PierceMsg>() };
            shot = Follow(origin, dir, ignoreOwnerId, msg);
            return msg;
        }

        /// <summary>The same flight without a report, for drawing the laser.</summary>
        public static ShotHit Probe(Vector3 origin, Vector3 dir, string ignoreOwnerId) => Follow(origin, dir, ignoreOwnerId, null);

        static ShotHit Follow(Vector3 origin, Vector3 dir, string ignoreOwnerId, ShotFiredMsg msg)
        {
            dir.Normalize();
            var shot = new ShotHit { Point = origin + dir * MaxRange, Normal = -dir };
            bool touched = false;
            int n = Physics.RaycastNonAlloc(origin, dir, buffer, MaxRange, Layers.ShotMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(buffer, 0, n, nearFirst);
            for (int i = 0; i < n; i++)
            {
                var hit = buffer[i];
                var zone = hit.collider.GetComponent<HitZone>();
                if (zone != null && zone.OwnerId == ignoreOwnerId) continue; // never hit yourself
                if (hit.collider.isTrigger && zone == null) continue;
                if (!touched) { shot.First = hit.point; touched = true; }

                if (zone == null)
                {
                    var wall = hit.collider.GetComponent<DestructibleWall>();
                    if (wall != null)
                    {
                        var local = wall.LocalHitFromWorld(hit.point);
                        Pierce(msg, HitTypes.Wall, wall.WallId, hit.point, new[] { Round(local.x), Round(local.y) });
                        continue;
                    }
                    if (hit.collider.GetComponent<WallChunk>() != null) { Pierce(msg, HitTypes.Cover, null, hit.point, null); continue; }
                }
                var prop = zone == null ? hit.collider.GetComponent<PropView>() : null;
                if (prop != null && !prop.Heavy) { Pierce(msg, HitTypes.Prop, prop.PropId, hit.point, null); continue; }

                // Everything else stops the bullet.
                shot.Point = hit.point;
                shot.Normal = hit.normal;
                shot.Target = hit.collider.transform;
                shot.Surface = Surface.Concrete;
                if (msg != null) msg.WorldHit = V(hit.point);
                if (zone != null)
                {
                    bool head = zone.IsHead || HeadBehind(i, n, hit, zone);
                    shot.Surface = Surface.Body;
                    if (msg != null) { msg.HitType = head ? HitTypes.Head : HitTypes.Body; msg.TargetId = zone.OwnerId; }
                    return shot;
                }
                if (prop != null)
                {
                    shot.Surface = prop.Surface;
                    if (msg != null) { msg.HitType = HitTypes.Blocked; msg.PropId = prop.PropId; }
                    return shot;
                }
                var barrel = hit.collider.GetComponent<ExplosiveBarrel>();
                if (barrel != null)
                {
                    shot.Surface = Surface.Metal;
                    if (msg != null) { msg.HitType = HitTypes.Barrel; msg.BarrelId = barrel.BarrelId; }
                }
                return shot; // a barrel, or ground / scenery (still a miss)
            }
            if (!touched) shot.First = shot.Point;
            return shot;
        }

        /// <summary>The torso box reaches into the neck: a ray that enters the head within a few centimetres is a head hit.</summary>
        static bool HeadBehind(int i, int n, RaycastHit body, HitZone zone)
        {
            for (int k = i + 1; k < n && buffer[k].distance - body.distance < 0.06f; k++)
            {
                var z = buffer[k].collider.GetComponent<HitZone>();
                if (z != null && z.IsHead && z.OwnerId == zone.OwnerId) return true;
            }
            return false;
        }

        static void Pierce(ShotFiredMsg msg, string kind, string id, Vector3 at, float[] local)
        {
            if (msg == null) return;
            if (id != null) foreach (var p in msg.Pierced) if (p.Id == id) return;
            msg.Pierced.Add(new PierceMsg { Kind = kind, Id = id, LocalHit = local, WorldHit = V(at) });
        }

        public static float[] V(Vector3 v) => new[] { Round(v.x), Round(v.y), Round(v.z) };
        /// <summary>Directions keep more digits: a thousandth would be 4 cm off across the street.</summary>
        public static float[] V5(Vector3 v) => new[] { Mathf.Round(v.x * 1e5f) / 1e5f, Mathf.Round(v.y * 1e5f) / 1e5f, Mathf.Round(v.z * 1e5f) / 1e5f };
        static float Round(float v) => Mathf.Round(v * 1000f) / 1000f;
    }
}
