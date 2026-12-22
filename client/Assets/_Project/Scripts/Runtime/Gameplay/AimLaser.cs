using SniperDuel.App;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>Visible sight line of the active shooter (guide §1: "visible laser/sight").</summary>
    public sealed class AimLaser : MonoBehaviour
    {
        LineRenderer line;
        Transform dot;
        Vector3 origin, dir, targetOrigin, targetDir;
        bool smooth, showBeam = true;

        public static AimLaser Create(Transform parent, Material material, Color color)
        {
            var go = new GameObject("AimLaser");
            go.transform.SetParent(parent, false);
            var laser = go.AddComponent<AimLaser>();
            laser.line = go.AddComponent<LineRenderer>();
            laser.line.sharedMaterial = material;
            laser.line.positionCount = 2;
            laser.line.widthMultiplier = 0.02f;
            laser.line.startColor = color;
            laser.line.endColor = color;
            laser.line.numCapVertices = 2;

            var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(d.GetComponent<Collider>());
            d.layer = Layers.Character;
            d.name = "LaserDot";
            d.transform.SetParent(go.transform, false);
            d.transform.localScale = Vector3.one * 0.09f;
            d.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Unlit(color, material);
            laser.dot = d.transform;
            laser.Hide();
            return laser;
        }

        /// <param name="interpolate">true for remote aim updates (10-20 Hz), false for the local shooter.</param>
        /// <param name="beam">false hides the line and keeps only the dot (the beam would fill a scope view from the eye).</param>
        public void Show(Vector3 from, Vector3 direction, bool interpolate, bool beam = true)
        {
            targetOrigin = from;
            targetDir = direction.normalized;
            if (!line.enabled || !interpolate)
            {
                origin = targetOrigin;
                dir = targetDir;
            }
            smooth = interpolate;
            line.enabled = true;
            showBeam = beam;
            dot.gameObject.SetActive(true);
        }

        public void Hide()
        {
            line.enabled = false;
            dot.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            if (!line.enabled) return;
            if (smooth)
            {
                float t = 1f - Mathf.Exp(-15f * Time.deltaTime);
                origin = Vector3.Lerp(origin, targetOrigin, t);
                dir = Vector3.Slerp(dir, targetDir, t);
            }
            else
            {
                origin = targetOrigin;
                dir = targetDir;
            }
            Vector3 end = origin + dir * ShotCaster.MaxRange;
            // Collide with hitbox triggers so the beam stops on a body instead of passing through it.
            if (Physics.Raycast(origin, dir, out var hit, ShotCaster.MaxRange, Layers.ShotMask, QueryTriggerInteraction.Collide))
                end = hit.point;
            line.SetPosition(0, origin);
            line.SetPosition(1, end);
            dot.position = end;
            line.forceRenderingOff = !showBeam;
        }
    }
}
