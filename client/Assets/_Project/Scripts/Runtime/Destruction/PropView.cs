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
        /// <summary>Armoured: bullets don't get through.</summary>
        public bool Heavy { get; private set; }
        public Surface Surface { get; private set; }
        public int Hp { get; private set; }
        public int MaxHp { get; private set; }

        /// <summary>Bullet holes hang on the model so they vanish with it.</summary>
        public Transform DecalRoot => whole != null ? whole.transform : null;

        PropArt art;
        Material kit;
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
            view.Heavy = kind.Heavy;
            view.Hp = s.Hp;
            view.MaxHp = s.MaxHp;
            view.art = content.GetProp(s.Kind);
            view.Surface = view.art != null ? view.art.surface : Surface.Wood;

            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(kind.Width, kind.Height, kind.Depth);
            box.center = new Vector3(0f, kind.Height * 0.5f, 0f);
            view.box = box;

            if (kind.Heavy)
            {
                view.Surface = Surface.Metal;
                view.kit = content.Kit;
                view.whole = PropFactory.Create(s.Kind, go.transform, view.kit);
            }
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

        public void Apply(int hp, bool broken, bool cosmetic)
        {
            if (Broken) return;
            Hp = hp;
            if (broken) Break(cosmetic);
            else if (cosmetic) shake = 0.25f;
        }

        void Break(bool cosmetic)
        {
            Broken = true;
            Hp = 0;
            box.enabled = false;
            if (whole != null) whole.SetActive(false);
            if (!cosmetic) return;
            Sfx.Play("prop_break", 1f, transform.position);
            Fx.Instance?.Collapse(transform.position);
            if (Heavy) PropFactory.Wreck(transform, 1.4f, 1.2f, kit);
            else if (art != null && art.broken != null)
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
