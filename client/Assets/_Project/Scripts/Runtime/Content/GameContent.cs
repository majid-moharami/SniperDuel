using System;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Meta;
using UnityEngine;

namespace SniperDuel.Content
{
    /// <summary>What a bullet hits, for picking effects, decals and sounds.</summary>
    public enum Surface { Concrete, Brick, Wood, Sand, Metal, Body }

    [Serializable]
    public sealed class PropArt
    {
        public string kind;
        public GameObject whole;
        public GameObject broken;
        public Surface surface;
    }

    [Serializable]
    public sealed class SurfaceArt
    {
        public Surface surface;
        public GameObject impact;
        public GameObject[] decals;
    }

    [Serializable]
    public sealed class RifleSkin
    {
        public string id;
        public Material material;
        public Color color = Color.white;   // accent, for the rifles built in code
    }

    /// <summary>Light, sky and wall look of one arena.</summary>
    [Serializable]
    public sealed class ArenaLook
    {
        public string arenaId;
        public Material sky;
        public Material wall;
        public Material ground;
        [Tooltip("Around the playable yard; empty = the same floor everywhere.")]
        public Material outer;
        public Material building;   // unlike the cover walls, so cover stands out
        public Surface wallSurface;
        public Color sun = Color.white;
        public float sunIntensity = 1.3f;
        public Vector3 sunAngles = new Vector3(48f, -35f, 0f);
        public Color ambientSky, ambientEquator, ambientGround;
        public Color haze;
        [Tooltip("Film look: exposure in stops, contrast and colour strength in percent, glow of bright things.")]
        public float exposure = 0.1f, contrast = 10f, saturation = 10f, glow = 0.45f;
        [Tooltip("The floor mirrors the scene.")]
        public bool mirror;
    }

    /// <summary>
    /// Central content registry, loaded from Resources/GameContent and filled by "Sniper Duel/Setup Project".
    /// Every field is optional: missing entries fall back to placeholders, so the game always runs.
    /// </summary>
    [CreateAssetMenu(menuName = "Sniper Duel/Game Content", fileName = "GameContent")]
    public sealed class GameContent : ScriptableObject
    {
        public CharacterDefinition body;
        public List<WeaponDefinition> weapons = new List<WeaponDefinition>();
        public List<RifleSkin> rifleSkins = new List<RifleSkin>();
        [Tooltip("Rifle model for the armory.")]
        public GameObject riflePrefab;

        [Header("Arena")]
        public List<PropArt> props = new List<PropArt>();
        public List<ArenaLook> looks = new List<ArenaLook>();
        public GameObject barrelPrefab;
        public GameObject barrelBroken;
        public GameObject roofTile, parapet, railing;
        public Material groundMaterial, wallMaterial, chunkMaterial, debrisMaterial, barrelMaterial;
        public Material buildingMaterial, skylineMaterial, kitMaterial, waterMaterial, lavaMaterial, puddleMaterial;
        [Tooltip("Draws walls and pack props with bullet holes.")]
        public Shader coverShader;
        public Shader outfitPaint;
        [Tooltip("Outfit material with glow switched on, so builds keep that shader variant.")]
        public Material outfitGlow;
        public Material fxMaterial;
        [Tooltip("Soft particles: smoke and steam, floating specks, sparks.")]
        public Material puffMaterial, moteMaterial, sparkMaterial;
        public Material placeholderMaterial;

        [Header("Effects")]
        public List<SurfaceArt> surfaces = new List<SurfaceArt>();
        public GameObject muzzleFlash, tracer, explosion, scorch, fireLoop, smokeCloud, collapseDust, footDust, heal;
        public Texture2D hitMarker, hitMarkerHead;
        public GameObject casing, bullet, fragGrenade, smokeGrenade;

        static GameContent cached;

        public static GameContent Load()
        {
            if (cached != null) return cached;
            cached = Resources.Load<GameContent>("GameContent");
            if (cached == null)
            {
                Debug.LogWarning("[SniperDuel] Resources/GameContent not found. Run 'Sniper Duel/Setup Project'. Using placeholders.");
                cached = CreateInstance<GameContent>();
            }
            return cached;
        }

        Material kitFallback;
        /// <summary>Material for meshes built with MeshKit.</summary>
        public Material Kit => kitMaterial != null ? kitMaterial : kitFallback != null ? kitFallback : kitFallback = MaterialFactory.Lit(new Color(0.6f, 0.62f, 0.65f), placeholderMaterial);

        readonly Dictionary<string, Material> paintedKits = new Dictionary<string, Material>();
        /// <summary>Kit material painted with a rifle skin's accent colour.</summary>
        public Material GetRifleKit(string skinId, string heroId)
        {
            string id = HeroCatalog.SkinOwner(skinId, heroId).Id;
            if (paintedKits.TryGetValue(id, out var m) && m != null) return m;
            m = new Material(Kit);
            var skin = rifleSkins.Find(s => s.id == id);
            if (m.HasProperty("_Skin")) m.SetColor("_Skin", skin != null ? skin.color : Color.white);
            return paintedKits[id] = m;
        }

        public CharacterDefinition Body => body != null ? body : body = CreateInstance<CharacterDefinition>();

        public WeaponDefinition GetWeapon(string id)
        {
            foreach (var w in weapons) if (w != null && w.id == id) return w;
            var fallback = CreateInstance<WeaponDefinition>();
            fallback.id = id ?? "rifle_scout";
            weapons.Add(fallback);
            return fallback;
        }

        public PropArt GetProp(string kind) => props.Find(p => p.kind == kind);
        public SurfaceArt GetSurface(Surface s) => surfaces.Find(x => x.surface == s);
        public ArenaLook GetLook(string arenaId) => looks.Find(l => l.arenaId == arenaId) ?? (looks.Count > 0 ? looks[0] : null);

        /// <summary>Rifle material for a loadout; "default" means the hero's own skin.</summary>
        public Material GetRifleSkin(string skinId, string heroId)
        {
            string id = HeroCatalog.SkinOwner(skinId, heroId).Id;
            return rifleSkins.Find(s => s.id == id)?.material;
        }
    }

    /// <summary>Loads hero prefabs and portraits on demand, so only the heroes on screen are in memory.</summary>
    public static class HeroLibrary
    {
        public static GameObject Prefab(string heroId) => Resources.Load<GameObject>("Heroes/" + HeroCatalog.Get(heroId).Name);
        public static Sprite Portrait(string heroId) => Resources.Load<Sprite>("Portraits/" + HeroCatalog.Get(heroId).Name);
    }
}
