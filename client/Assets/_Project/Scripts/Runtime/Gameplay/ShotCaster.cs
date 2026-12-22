using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Client-side hit detection (guide §6): one raycast through carved wall colliders, hitboxes, barrels
    /// and settled chunks, classified into a SHOT_FIRED payload for the server to validate.
    /// </summary>
    public struct ShotHit
    {
        public Vector3 Point, Normal;
        public Surface Surface;
        public Transform Target;    // null when nothing was hit
    }

    public static class ShotCaster
    {
        public const float MaxRange = 80f;

        public static ShotFiredMsg Trace(Vector3 origin, Vector3 dir, string ignoreOwnerId, out Vector3 endPoint)
        {
            var msg = Trace(origin, dir, ignoreOwnerId, out ShotHit hit);
            endPoint = hit.Point;
            return msg;
        }

        public static ShotFiredMsg Trace(Vector3 origin, Vector3 dir, string ignoreOwnerId, out ShotHit shot)
        {
            dir.Normalize();
            var msg = new ShotFiredMsg
            {
                HitType = HitTypes.Miss,
                Origin = V(origin),
                Dir = V(dir),
            };
            shot = new ShotHit { Point = origin + dir * MaxRange, Normal = -dir };

            var hits = Physics.RaycastAll(origin, dir, MaxRange, Layers.ShotMask, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                var zone = hit.collider.GetComponent<HitZone>();
                if (zone != null && zone.OwnerId == ignoreOwnerId) continue; // never hit yourself
                if (hit.collider.isTrigger && zone == null) continue;

                shot = new ShotHit { Point = hit.point, Normal = hit.normal, Surface = Surface.Concrete, Target = hit.collider.transform };
                msg.WorldHit = V(hit.point);
                if (zone != null)
                {
                    shot.Surface = Surface.Body;
                    msg.HitType = zone.IsHead ? HitTypes.Head : HitTypes.Body;
                    msg.TargetId = zone.OwnerId;
                    return msg;
                }
                var wall = hit.collider.GetComponent<DestructibleWall>();
                if (wall != null)
                {
                    var local = wall.LocalHitFromWorld(hit.point);
                    msg.HitType = HitTypes.Wall;
                    msg.WallId = wall.WallId;
                    msg.LocalHit = new[] { Round(local.x), Round(local.y) };
                    return msg;
                }
                var barrel = hit.collider.GetComponent<ExplosiveBarrel>();
                if (barrel != null)
                {
                    shot.Surface = Surface.Metal;
                    msg.HitType = HitTypes.Barrel;
                    msg.BarrelId = barrel.BarrelId;
                    return msg;
                }
                var prop = hit.collider.GetComponent<PropView>();
                if (prop != null)
                {
                    shot.Surface = prop.Surface;
                    msg.HitType = HitTypes.Prop;
                    msg.PropId = prop.PropId;
                    return msg;
                }
                if (hit.collider.GetComponent<WallChunk>() != null)
                {
                    msg.HitType = HitTypes.Cover;
                    return msg;
                }
                msg.HitType = HitTypes.Miss; // ground / scenery
                return msg;
            }
            return msg;
        }

        public static float[] V(Vector3 v) => new[] { Round(v.x), Round(v.y), Round(v.z) };
        static float Round(float v) => Mathf.Round(v * 1000f) / 1000f;
    }
}
