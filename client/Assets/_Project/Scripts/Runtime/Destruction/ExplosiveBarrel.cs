using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    public sealed class ExplosiveBarrel : MonoBehaviour
    {
        public string BarrelId { get; private set; }
        public float BlastRadius { get; private set; }
        public bool Exploded { get; private set; }

        GameObject wreckPrefab;

        public static ExplosiveBarrel Create(BarrelState state, Transform parent, GameContent content)
        {
            var go = new GameObject("Barrel_" + state.BarrelId) { layer = Layers.Barrel, tag = "Barrel" };
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(state.X, state.Y, state.Z);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.31f;
            col.height = 1.1f;

            if (content.barrelPrefab != null)
            {
                var model = Instantiate(content.barrelPrefab, go.transform);
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                model.transform.localPosition = new Vector3(0f, -state.Y, 0f);
                model.transform.localScale = new Vector3(1f, 1.15f, 1f);
            }
            else
            {
                var model = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(model.GetComponent<Collider>());
                model.transform.SetParent(go.transform, false);
                model.transform.localScale = new Vector3(0.6f, 0.55f, 0.6f);
                model.GetComponent<Renderer>().sharedMaterial = content.barrelMaterial != null ? content.barrelMaterial : MaterialFactory.Lit(new Color(0.75f, 0.12f, 0.08f));
            }

            var barrel = go.AddComponent<ExplosiveBarrel>();
            barrel.BarrelId = state.BarrelId;
            barrel.BlastRadius = state.BlastRadius;
            barrel.wreckPrefab = content.barrelBroken;
            if (state.Exploded) barrel.MarkExploded(false);
            return barrel;
        }

        public void MarkExploded(bool cosmetic)
        {
            if (Exploded) return;
            Exploded = true;
            if (cosmetic)
            {
                var ground = new Vector3(transform.position.x, 0f, transform.position.z);
                if (wreckPrefab != null)
                {
                    var wreck = Instantiate(wreckPrefab, ground, Quaternion.identity, transform.parent);
                    foreach (var t in wreck.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layers.Character;
                    Destroy(wreck, 9f);
                }
                Fx.Instance?.Fire(ground);
            }
            gameObject.SetActive(false);
        }
    }
}
