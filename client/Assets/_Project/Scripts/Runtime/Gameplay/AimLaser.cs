using SniperDuel.App;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Sight line of the active shooter. It is drawn with the bullet's own trace: bright up to the first surface,
    /// faint through cover, and the dot sits where a shot fired now would end.
    /// </summary>
    public sealed class AimLaser : MonoBehaviour
    {
        LineRenderer line, through;
        Transform dot, mark;
        Vector3 origin, dir, targetOrigin, targetDir;
        Vector3? muzzle;
        string owner;
        bool smooth, showBeam = true, shown;
        float hideAt;

        public static AimLaser Create(Transform parent, Material material, Color color)
        {
            var go = new GameObject("AimLaser");
            go.transform.SetParent(parent, false);
            var laser = go.AddComponent<AimLaser>();
            laser.line = Line(go.transform, "Beam", material, color, 0.022f);
            laser.through = Line(go.transform, "Through", material, new Color(color.r, color.g, color.b, color.a * 0.5f), 0.014f);
            laser.dot = Dot(go.transform, material, color, 0.09f);
            laser.mark = Dot(go.transform, material, color, 0.05f);
            laser.Hide();
            return laser;
        }

        static LineRenderer Line(Transform parent, string name, Material material, Color color, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<LineRenderer>();
            l.sharedMaterial = material;
            l.positionCount = 2;
            l.widthMultiplier = width;
            l.startColor = l.endColor = color;
            l.numCapVertices = 2;
            l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return l;
        }

        static Transform Dot(Transform parent, Material material, Color color, float size)
        {
            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(d.GetComponent<Collider>());
            d.layer = Layers.Character;
            d.name = "LaserDot";
            d.transform.SetParent(parent, false);
            d.transform.localScale = Vector3.one * size;
            d.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Unlit(color, material);
            return d.transform;
        }

        /// <param name="ownerId">Whose rifle it is; their own body doesn't stop the beam.</param>
        /// <param name="interpolate">true for remote aim updates (10-20 Hz), false for the local shooter and for a shot.</param>
        /// <param name="beam">false hides the line and keeps only the dot (the beam would fill a scope view from the eye).</param>
        /// <param name="from">Rifle muzzle; the beam becomes visible next to it.</param>
        public void Show(string ownerId, Vector3 eye, Vector3 direction, bool interpolate, bool beam = true, Vector3? from = null)
        {
            owner = ownerId;
            targetOrigin = eye;
            targetDir = direction.normalized;
            muzzle = from;
            if (!shown || !interpolate)
            {
                origin = targetOrigin;
                dir = targetDir;
            }
            smooth = interpolate;
            shown = true;
            showBeam = beam;
            hideAt = 0f;
        }

        public void HideAfter(float seconds) { if (shown) hideAt = Time.time + seconds; }

        public void Hide()
        {
            shown = false;
            line.enabled = through.enabled = false;
            dot.gameObject.SetActive(false);
            mark.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!shown) return;
            if (hideAt > 0f && Time.time > hideAt) { Hide(); return; }
            float t = smooth ? 1f - Mathf.Exp(-24f * Time.deltaTime) : 1f;
            origin = Vector3.Lerp(origin, targetOrigin, t);
            dir = Vector3.Slerp(dir, targetDir, t);

            var hit = ShotCaster.Probe(origin, dir, owner);
            bool pierces = (hit.First - hit.Point).sqrMagnitude > 0.0025f;
            // Start beside the muzzle but stay exactly on the bullet's path.
            Vector3 start = muzzle.HasValue ? origin + dir * Mathf.Max(0f, Vector3.Dot(muzzle.Value - origin, dir)) : origin;
            line.enabled = showBeam;
            line.SetPosition(0, start);
            line.SetPosition(1, hit.First);
            through.enabled = showBeam && pierces;
            through.SetPosition(0, hit.First);
            through.SetPosition(1, hit.Point);
            dot.gameObject.SetActive(true);
            dot.position = pierces ? hit.First : hit.Point;
            mark.gameObject.SetActive(pierces);
            mark.position = hit.Point;
        }
    }
}
