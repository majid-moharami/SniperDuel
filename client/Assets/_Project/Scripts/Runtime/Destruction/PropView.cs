using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using SniperDuel.Arena;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Breakable cover with health. Collision is a box from the rules table, so what a bullet can hit is the same
    /// for everyone; the collapse is a baked clip, identical on every device.
    /// </summary>
    public sealed class PropView : MonoBehaviour
    {
        public string PropId { get; private set; }
        public bool Broken { get; private set; }
        public Surface Surface { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp { get; private set; }

        PropArt art;
        CoverDamage damage;
        Vector3 size, lastHit;
        string kindId;
        GameObject whole;
        Collider box;
        float shake;
        Vector3 home;

        public static PropView Create(PropState s, Transform parent, GameContent content)
        {
            var kind = ArenaLayouts.PropKinds[s.Kind];
            var go = new GameObject("Prop_" + s.PropId) { layer = Layers.Barrel };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(new Vector3(s.X, 0f, s.Z), Quaternion.Euler(0f, s.Yaw, 0f));
            var view = go.AddComponent<PropView>();
            view.PropId = s.PropId;
            view.kindId = s.Kind;
            view.Hp = s.Hp;
            view.MaxHp = s.MaxHp;
            view.art = content.GetProp(s.Kind);
            view.Surface = view.art != null ? view.art.surface : PropFactory.SurfaceOf(s.Kind);

            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(kind.Width, kind.Height, kind.Depth);
            box.center = new Vector3(0f, kind.Height * 0.5f, 0f);
            view.box = box;
            view.size = box.size;
            var model = PropFactory.Model(s.Kind);

            if (model != null) view.whole = model.ToObject("Model", go.transform, content.Kit);
            else if (view.art != null && view.art.whole != null)
            {
                view.whole = Instantiate(view.art.whole, go.transform);
                foreach (var c in view.whole.GetComponentsInChildren<Collider>()) Destroy(c);
                Fit(view.whole, box.size);
            }
            else
            {
                view.whole = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(view.whole.GetComponent<Collider>());
                view.whole.transform.SetParent(go.transform, false);
                view.whole.transform.localPosition = box.center;
                view.whole.transform.localScale = box.size;
                view.whole.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Lit(new Color(0.6f, 0.45f, 0.3f), content.placeholderMaterial);
            }
            // Its own copy of the material, which shows this prop's bullet holes.
            var skin = view.whole.GetComponentInChildren<Renderer>();
            view.damage = new CoverDamage(skin.sharedMaterial, content.coverShader);
            foreach (var r in view.whole.GetComponentsInChildren<Renderer>()) r.sharedMaterial = view.damage.Material;
            view.home = view.whole.transform.localPosition;
            if (s.Broken) view.Break(false);
            return view;
        }

        /// <summary>Scales the model so what you see is what blocks bullets.</summary>
        static void Fit(GameObject model, Vector3 size)
        {
            var rs = model.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            model.transform.localScale = Vector3.one;
            var filter = model.GetComponentInChildren<MeshFilter>();
            if (filter == null) return;
            // Bounds in the model root's space (props have one mesh, possibly on a rotated child).
            var m = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            var b = filter.sharedMesh.bounds;
            Vector3 e = b.extents;
            Vector3 ext = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z);
            Vector3 c = m.MultiplyPoint3x4(b.center);
            var scale = new Vector3(size.x / (2f * ext.x), size.y / (c.y + ext.y), size.z / (2f * ext.z));
            model.transform.localScale = scale;
            model.transform.localPosition = new Vector3(-c.x * scale.x, 0f, -c.z * scale.z);
        }

        void OnDestroy() => damage?.Release();

        /// <summary>A bullet went through here: tear a hole, wider with every hit, and let cracks run from it.</summary>
        public void Pierced(Vector3 at, Vector3 dir)
        {
            if (Broken) return;
            lastHit = dir;
            int before = MaxHp - Hp; // hits it already took
            damage.Hit(at, dir, 0.075f + 0.04f * before, 0.5f + 0.3f * before);
            PropFactory.Chips(transform, kindId, at, -dir);
            PropFactory.Chips(transform, kindId, at + dir * 0.4f, dir);
        }

        public void Apply(int hp, bool broken, bool cosmetic)
        {
            if (Broken) return;
            Hp = hp;
            if (broken) Break(cosmetic);
            else if (cosmetic) shake = 0.3f;
        }

        void Break(bool cosmetic)
        {
            Broken = true;
            Hp = 0;
            box.enabled = false;
            if (whole != null) whole.SetActive(false);
            if (!cosmetic) return;
            Sfx.Play(Surface switch
            {
                Surface.Metal => "prop_break_metal",
                Surface.Sand => "prop_break_sand",
                Surface.Wood => "prop_break",
                _ => "prop_break_stone",
            }, 1f, transform.position);
            Fx.Instance?.Collapse(transform.position);
            Vector3 push = lastHit.sqrMagnitude > 0.01f ? new Vector3(lastHit.x, 0f, lastHit.z).normalized * 2.4f : Vector3.zero;
            if (art == null || art.broken == null) PropFactory.Wreck(transform, kindId, size, push, GameContent.Load().Kit, Surface);
            if (art != null && art.broken != null)
            {
                var wreck = Instantiate(art.broken, transform);
                wreck.transform.localPosition = whole.transform.localPosition;
                wreck.transform.localScale = whole.transform.localScale;
                foreach (var t in wreck.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Character;
                Destroy(wreck, 9f);
            }
        }

        void Update()
        {
            if (shake <= 0f || whole == null) return;
            shake = Mathf.Max(0f, shake - Time.deltaTime);
            whole.transform.localPosition = home + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * (0.03f * shake / 0.25f);
        }
    }
}
