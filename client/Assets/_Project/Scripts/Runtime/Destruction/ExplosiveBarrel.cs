using SniperDuel.App;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    public sealed class ExplosiveBarrel : MonoBehaviour
    {
        public string BarrelId { get; private set; }
        public float BlastRadius { get; private set; }
        public bool Exploded { get; private set; }

        public static ExplosiveBarrel Create(BarrelState state, Transform parent, GameObject prefab, Material material)
        {
            GameObject go;
            if (prefab != null)
            {
                go = Instantiate(prefab, parent);
                go.name = "Barrel_" + state.BarrelId;
                foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            }
            else
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                go.name = "Barrel_" + state.BarrelId;
                go.transform.SetParent(parent, false);
                go.transform.localScale = new Vector3(0.6f, 0.55f, 0.6f);
                go.GetComponent<Renderer>().sharedMaterial = material;
                Destroy(go.GetComponent<Collider>());
            }
            go.transform.position = new Vector3(state.X, state.Y, state.Z);
            go.layer = Layers.Barrel;
            go.tag = "Barrel";
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = prefab != null ? 0.3f : 0.5f;
            col.height = prefab != null ? 1.1f : 2f;

            var barrel = go.AddComponent<ExplosiveBarrel>();
            barrel.BarrelId = state.BarrelId;
            barrel.BlastRadius = state.BlastRadius;
            if (state.Exploded) barrel.MarkExploded();
            return barrel;
        }

        public void MarkExploded()
        {
            Exploded = true;
            gameObject.SetActive(false);
        }
    }
}
