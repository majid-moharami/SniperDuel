// Breakline asset pack: import helper. Editor only, contains no gameplay code.
// Menu: Tools > Breakline Assets > Build Everything
// Sets texture types, creates materials (Built-in or URP), sets clip loops and events,
// and saves ready-to-place prefabs for heroes, props, ammo and effects.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class BreaklineAssetSetup
{
    const string Root = "Assets/BreaklineAssets";
    const string Out = Root + "/Prefabs";

    [Serializable] class ClipEvent { public string name = ""; public int frame = 0; }
    [Serializable] class ClipInfo { public string name = ""; public string group = ""; public int frames = 0; public bool loop = false; public float speed = 0; public ClipEvent[] events = null; }
    [Serializable] class HeroInfo { public string name = ""; public string set = "Male"; }
    [Serializable] class HeroList { public HeroInfo[] heroes = null; }
    [Serializable] class ClipList { public int fps = 30; public ClipInfo[] clips = null; }

    [MenuItem("Tools/Breakline Assets/Build Everything")]
    public static void BuildAll()
    {
        try
        {
            Textures();
            foreach (string d in new[] { "Characters", "Props", "Ammo", "Weapons", "Effects" }) Folder(Out + "/" + d);
            Folder(Root + "/Materials");
            Characters(); Weapons(); Props(); Ammo(); Effects();
            AssetDatabase.SaveAssets();
            Debug.Log("Breakline Assets: finished. Prefabs are in " + Out);
        }
        finally { EditorUtility.ClearProgressBar(); AssetDatabase.Refresh(); }
    }

    // ------------------------------------------------------------ helpers
    static bool Urp { get { return UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null; } }

    static void Folder(string p)
    {
        if (AssetDatabase.IsValidFolder(p)) return;
        string parent = Path.GetDirectoryName(p).Replace('\\', '/');
        Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(p));
    }

    static void Textures()
    {
        string[] ids = AssetDatabase.FindAssets("t:Texture2D", new[] { Root });
        for (int i = 0; i < ids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(ids[i]);
            EditorUtility.DisplayProgressBar("Breakline Assets", p, (float)i / ids.Length);
            var t = AssetImporter.GetAtPath(p) as TextureImporter;
            if (t == null) continue;
            string n = Path.GetFileNameWithoutExtension(p);
            bool vfx = p.Contains("/Effects/");
            if (n.EndsWith("_N")) { t.textureType = TextureImporterType.NormalMap; }
            else if (n.EndsWith("_M")) { t.sRGBTexture = false; t.alphaSource = TextureImporterAlphaSource.FromInput; }
            if (vfx) { t.wrapMode = TextureWrapMode.Clamp; if (!n.EndsWith("_N")) t.alphaIsTransparency = true; }
            if (n.EndsWith("_Hair_C")) { t.alphaIsTransparency = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = .35f; }
            t.maxTextureSize = 2048;
            t.mipmapEnabled = true;
            t.SaveAndReimport();
        }
    }

    static Texture2D Tex(string p) { return AssetDatabase.LoadAssetAtPath<Texture2D>(p); }

    static Material Save(Material m, string name)
    {
        string p = Root + "/Materials/" + name + ".mat";
        var old = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (old != null) { old.shader = m.shader; old.CopyPropertiesFromMaterial(m); EditorUtility.SetDirty(old); return old; }
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    // C = colour, N = normal, M = metallic (R), occlusion (G), smoothness (A)
    static Material Lit(string name, string texBase, float smooth = .5f, string sharedMaps = null, bool cutout = false)
    {
        var m = new Material(Shader.Find(Urp ? "Universal Render Pipeline/Lit" : "Standard"));
        string mb = sharedMaps ?? texBase;
        Texture2D c = Tex(texBase + "_C.png"), n = Tex(mb + "_N.png"), k = Tex(mb + "_M.png");
        m.SetTexture(Urp ? "_BaseMap" : "_MainTex", c);
        if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        if (k != null)
        {
            m.SetTexture("_MetallicGlossMap", k);
            m.EnableKeyword(Urp ? "_METALLICSPECGLOSSMAP" : "_METALLICGLOSSMAP");
            m.SetTexture("_OcclusionMap", k);
            m.EnableKeyword("_OCCLUSIONMAP");
            m.SetFloat(Urp ? "_Smoothness" : "_GlossMapScale", 1f);
        }
        else m.SetFloat(Urp ? "_Smoothness" : "_Glossiness", smooth);
        if (cutout)     // hair, brows, lashes and beards are alpha cards: clip them and draw both sides
        {
            m.SetFloat("_Cutoff", .35f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            if (Urp) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
            else { m.SetFloat("_Mode", 1f); Shader two = Shader.Find("Breakline/HairCutout"); if (two != null) m.shader = two; }
        }
        m.enableInstancing = true;
        return Save(m, name);
    }

    static Material Particle(string name, string tex, bool additive)
    {
        Shader s = Urp ? Shader.Find("Universal Render Pipeline/Particles/Unlit") : Shader.Find(additive ? "Legacy Shaders/Particles/Additive" : "Legacy Shaders/Particles/Alpha Blended");
        var m = new Material(s);
        Texture2D t = Tex(Root + "/Effects/Textures/" + tex + ".png");
        m.mainTexture = t;
        if (Urp)
        {
            m.SetTexture("_BaseMap", t);
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0); m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }
        m.renderQueue = 3000;
        return Save(m, "FX_" + name);
    }

    static ModelImporter Model(string p, bool anim)
    {
        var mi = AssetImporter.GetAtPath(p) as ModelImporter;
        if (mi == null) return null;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = anim;
        mi.preserveHierarchy = false;
        mi.importBlendShapes = true;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        return mi;
    }

    static void SavePrefab(GameObject g, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(g, path);
        UnityEngine.Object.DestroyImmediate(g);
    }

    static GameObject Spawn(string p)
    {
        var a = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        if (a == null) { Debug.LogWarning("Breakline Assets: missing " + p); return null; }
        var g = (GameObject)PrefabUtility.InstantiatePrefab(a);
        PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        return g;
    }

    static void Group(GameObject g, float a, float b, float cull)
    {
        if (g.GetComponent<LODGroup>() != null) UnityEngine.Object.DestroyImmediate(g.GetComponent<LODGroup>());
        var all = g.GetComponentsInChildren<Renderer>(true);
        Func<string, Renderer[]> pick = s => all.Where(r => r.name.EndsWith(s)).ToArray();
        if (pick("_LOD1").Length == 0) return;
        var l = g.AddComponent<LODGroup>();
        l.SetLODs(new[] { new LOD(a, pick("_LOD0")), new LOD(b, pick("_LOD1")), new LOD(cull, pick("_LOD2")) });
        l.RecalculateBounds();
    }

    // ------------------------------------------------------------ heroes
    static void Characters()
    {
        var controllers = new Dictionary<string, AnimatorController>();
        foreach (string set in new[] { "Male", "Female" }) controllers[set] = AnimationSet(set);
        var heroes = JsonUtility.FromJson<HeroList>(File.ReadAllText(Root + "/Characters/Heroes.json"));
        foreach (var hero in heroes.heroes)
        {
            string n = hero.name, dir = Root + "/Characters/" + n, body = dir + "/" + n + ".fbx";
            EditorUtility.DisplayProgressBar("Breakline Assets", "Hero: " + n, .5f);
            var mi = Model(body, false);
            if (mi == null) { Debug.LogWarning("Breakline Assets: missing " + body); continue; }
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(body).OfType<Avatar>().FirstOrDefault();
            AnimatorController ac = controllers[hero.set];

            var g = Spawn(body);
            if (g == null) continue;
            var mats = new Dictionary<string, Material>();
            foreach (string part in new[] { "Skin", "Eyes", "Hair", "Outfit", "Rifle" })
                mats[part] = part == "Rifle"
                    ? Lit("Rifle_" + n, Root + "/Weapons/Textures/SniperRifle_" + n, .5f, Root + "/Weapons/Textures/SniperRifle")
                    : Lit(n + "_" + part, dir + "/Textures/" + n + "_" + part, part == "Eyes" ? .92f : .5f, null, part == "Hair");
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string key = r.name.Contains("_Skin") ? "Skin" : r.name.Contains("_Eyes") ? "Eyes" : r.name.Contains("Hair") ? "Hair" : r.name.Contains("_Rifle") ? "Rifle" : "Outfit";
                r.sharedMaterials = r.sharedMaterials.Select(x => mats[key]).ToArray();
                r.updateWhenOffscreen = false;
            }
            Group(g, .45f, .16f, .01f);
            var an = g.GetComponent<Animator>();
            if (an == null) an = g.AddComponent<Animator>();
            an.runtimeAnimatorController = ac; if (avatar != null) an.avatar = avatar;
            SavePrefab(g, Out + "/Characters/" + n + ".prefab");
        }
    }

    // One clip set drives every hero of that sex: the skeletons are identical.
    static AnimatorController AnimationSet(string set)
    {
        var list = JsonUtility.FromJson<ClipList>(File.ReadAllText(Root + "/Animations/Clips.json"));
        var info = list.clips.ToDictionary(c => c.name);
        string clips = Root + "/Animations/" + set + "_Animations.fbx";
        EditorUtility.DisplayProgressBar("Breakline Assets", "Animations: " + set, .4f);
        var ma = Model(clips, true);
        if (ma == null) { Debug.LogWarning("Breakline Assets: missing " + clips); return null; }
        ma.animationType = ModelImporterAnimationType.Generic;
        ma.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        ma.animationCompression = ModelImporterAnimationCompression.Optimal;
        var takes = ma.defaultClipAnimations;
        foreach (var c in takes)
        {
            string k = c.takeName.Contains("|") ? c.takeName.Substring(c.takeName.LastIndexOf('|') + 1) : c.takeName;
            c.name = k;
            ClipInfo f;
            if (!info.TryGetValue(k, out f)) continue;
            c.loopTime = f.loop;
            if (f.events != null && f.frames > 1)
                c.events = f.events.Select(e => new AnimationEvent { functionName = "OnAnimEvent", stringParameter = e.name, time = Mathf.Clamp01(e.frame / (float)(f.frames - 1)), messageOptions = SendMessageOptions.DontRequireReceiver }).ToArray();
        }
        ma.clipAnimations = takes;
        ma.SaveAndReimport();

        // plain controller: one state per clip, no transitions, for browsing and scripting
        string cp = Root + "/Animations/" + set + "_AllClips.controller";
        AssetDatabase.DeleteAsset(cp);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(cp);
        var sm = ac.layers[0].stateMachine;
        int i = 0;
        foreach (var c in AssetDatabase.LoadAllAssetsAtPath(clips).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).OrderBy(c => c.name))
        {
            var s = sm.AddState(c.name, new Vector3(260 * (i % 6), 60 * (i / 6), 0)); s.motion = c; i++;
            if (c.name == "Idle_Ready") sm.defaultState = s;
        }
        return ac;
    }

    // ------------------------------------------------------------ static models
    static GameObject StaticModel(string fbx, Material m, bool convex)
    {
        var mi = Model(fbx, false); if (mi == null) return null;
        mi.animationType = ModelImporterAnimationType.None; mi.SaveAndReimport();
        var g = Spawn(fbx); if (g == null) return null;
        foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.sharedMaterials = r.sharedMaterials.Select(x => m).ToArray();
            var c = r.gameObject.AddComponent<MeshCollider>(); c.convex = convex;
        }
        return g;
    }

    static void Weapons()
    {
        var heroes = JsonUtility.FromJson<HeroList>(File.ReadAllText(Root + "/Characters/Heroes.json"));
        foreach (string skin in heroes.heroes.Select(h => h.name))
        {
            var g = StaticModel(Root + "/Weapons/SniperRifle.fbx", Lit("Rifle_" + skin, Root + "/Weapons/Textures/SniperRifle_" + skin, .5f, Root + "/Weapons/Textures/SniperRifle"), true);
            if (g != null) SavePrefab(g, Out + "/Weapons/SniperRifle_" + skin + ".prefab");
        }
    }

    static void Ammo()
    {
        foreach (string n in new[] { "Bullet", "Casing", "Cartridge", "FragGrenade", "SmokeGrenade" })
        {
            var g = StaticModel(Root + "/Ammo/" + n + ".fbx", Lit(n, Root + "/Ammo/Textures/" + n), true);
            if (g != null) SavePrefab(g, Out + "/Ammo/" + n + ".prefab");
        }
    }

    static void Props()
    {
        foreach (string id in AssetDatabase.FindAssets("_Break t:Model", new[] { Root + "/Props" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(id);
            string n = Path.GetFileNameWithoutExtension(p); if (!n.EndsWith("_Break")) continue;
            n = n.Substring(0, n.Length - 6);
            EditorUtility.DisplayProgressBar("Breakline Assets", "Prop: " + n, .8f);
            string t = Root + "/Props/Textures/" + n;
            var whole = StaticModel(Root + "/Props/" + n + ".fbx", Lit(n, t), false);
            if (whole != null) SavePrefab(whole, Out + "/Props/" + n + ".prefab");

            var broken = Lit(n + "_Broken", t + "_Broken");
            var ch = StaticModel(Root + "/Props/" + n + "_Chunks.fbx", broken, true);   // separate pieces for live physics
            if (ch != null) SavePrefab(ch, Out + "/Props/" + n + "_Chunks.prefab");

            var mi = Model(p, true); mi.animationType = ModelImporterAnimationType.Generic;    // baked simulation
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            var cl = mi.defaultClipAnimations; foreach (var c in cl) { c.loopTime = false; if (c.takeName.Contains("|")) c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1); }
            mi.clipAnimations = cl; mi.SaveAndReimport();
            var g = Spawn(p); if (g == null) continue;
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { r.sharedMaterials = r.sharedMaterials.Select(x => broken).ToArray(); r.localBounds = new Bounds(Vector3.zero, Vector3.one * 16); }
            var clip = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__"));
            if (clip != null)
            {
                string cp = Root + "/Props/" + n + "_Break.controller"; AssetDatabase.DeleteAsset(cp);
                var ac = AnimatorController.CreateAnimatorControllerAtPath(cp); ac.layers[0].stateMachine.AddState(clip.name).motion = clip;
                var an = g.GetComponent<Animator>(); if (an == null) an = g.AddComponent<Animator>();
                an.runtimeAnimatorController = ac; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
            SavePrefab(g, Out + "/Props/" + n + "_Break.prefab");
        }
    }

    // ------------------------------------------------------------ effects
    static ParticleSystem Ps(GameObject root, string name, Material m, float life, float size, int burst, float speed = 0, float gravity = 0, int tx = 1, int ty = 1, bool random = false, float duration = 1)
    {
        var o = new GameObject(name); o.transform.SetParent(root.transform, false);
        var ps = o.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var a = ps.main; a.duration = duration; a.loop = false; a.startLifetime = life; a.startSize = size; a.startSpeed = speed; a.gravityModifier = gravity; a.playOnAwake = true; a.maxParticles = 200;
        a.simulationSpace = ParticleSystemSimulationSpace.World;
        a.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        var e = ps.emission; e.rateOverTime = 0; if (burst > 0) e.SetBursts(new[] { new ParticleSystem.Burst(0, (short)burst) });
        var s = ps.shape; s.enabled = speed > 0; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 35; s.radius = .02f;
        var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.renderMode = ParticleSystemRenderMode.Billboard;
        if (tx * ty > 1)
        {
            var t = ps.textureSheetAnimation; t.enabled = true; t.numTilesX = tx; t.numTilesY = ty;
            if (random) { t.frameOverTime = new ParticleSystem.MinMaxCurve(0); t.startFrame = new ParticleSystem.MinMaxCurve(0f, .999f); }
            else t.frameOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0, 1, .999f));
        }
        return ps;
    }

    static void Rand(ParticleSystem ps, float l0, float l1, float s0, float s1, float v0, float v1)
    { var a = ps.main; a.startLifetime = new ParticleSystem.MinMaxCurve(l0, l1); a.startSize = new ParticleSystem.MinMaxCurve(s0, s1); a.startSpeed = new ParticleSystem.MinMaxCurve(v0, v1); }

    static void Fade(ParticleSystem ps, Color a, Color b)
    {
        var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, .4f), new GradientAlphaKey(0, 1) }); c.color = g;
    }

    static void Grow(ParticleSystem ps, float a, float b)
    { var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, a, 1, b)); }

    static void Stretch(ParticleSystem ps, float len, float vel)
    { var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = len; r.velocityScale = vel; var m = ps.main; m.startRotation = 0; }

    static void Fx(string name, Action<GameObject> build)
    { var g = new GameObject("FX_" + name); build(g); SavePrefab(g, Out + "/Effects/FX_" + name + ".prefab"); }

    static void Effects()
    {
        Material flashF = Particle("MuzzleFront", "MuzzleFlash_Front_2x2", true), flashS = Particle("MuzzleSide", "MuzzleFlash_Side_2x2", true), glow = Particle("Glow", "Glow_Soft", true), smoke = Particle("Smoke", "Smoke_8x4", false),
            dust = Particle("Dust", "Dust_Puff_4x4", false), spark = Particle("Spark", "Spark", true), debris = Particle("Debris", "Debris_4x2", false), boom = Particle("Explosion", "Explosion_8x8", false), fire = Particle("Fire", "Fire_Loop_8x4", false),
            wave = Particle("Shockwave", "Shockwave_4x4", true), star = Particle("Star", "Flare_Star", true), trail = Particle("BulletTrail", "Bullet_Trail", true);
        Color warm = new Color(1, .75f, .35f), orange = new Color(1, .45f, .12f);

        Fx("MuzzleFlash", g =>
        {
            Ps(g, "Front", flashF, .06f, .45f, 1, 0, 0, 2, 2, true, .3f);
            var s = Ps(g, "Side", flashS, .06f, .3f, 1, .5f, 0, 2, 2, true, .3f); var sh = s.shape; sh.angle = 0; sh.radius = .001f; Stretch(s, 2.2f, 0);
            var l = Ps(g, "Glow", glow, .08f, 1.4f, 1, 0, 0, 1, 1, false, .3f); var m = l.main; m.startColor = new Color(1, .7f, .3f, .6f);
            var sp = Ps(g, "Sparks", spark, .18f, .035f, 7, 6, .4f, 1, 1, false, .3f); Rand(sp, .08f, .2f, .02f, .05f, 4, 11); Stretch(sp, 1.5f, .04f); Fade(sp, Color.white, orange);
            var k = Ps(g, "Smoke", smoke, .8f, .3f, 2, .7f, -.03f, 8, 4, false, .3f); var sk = k.shape; sk.angle = 10; Grow(k, .6f, 1.8f); var mk = k.main; mk.startColor = new Color(1, 1, 1, .55f);
        });
        Fx("Impact_Concrete", g => Impact(g, dust, debris, spark, new Color(.86f, .83f, .78f), new Color(.72f, .69f, .64f), 10, 4));
        Fx("Impact_Brick", g => Impact(g, dust, debris, spark, new Color(.88f, .62f, .5f), new Color(.75f, .28f, .17f), 12, 3));
        Fx("Impact_Wood", g => Impact(g, dust, debris, spark, new Color(.93f, .8f, .58f), new Color(.86f, .6f, .3f), 14, 0));
        Fx("Impact_Sand", g => Impact(g, dust, debris, spark, new Color(.9f, .8f, .56f), new Color(.8f, .68f, .42f), 6, 0));
        Fx("Impact_Metal", g => { Impact(g, dust, debris, spark, new Color(.7f, .72f, .75f, .5f), new Color(.6f, .63f, .68f), 3, 26); var s = Ps(g, "Star", star, .09f, .8f, 1); Fade(s, Color.white, warm); });
        Fx("Impact_Character", g =>    // stylised hit, no blood
        {
            var s = Ps(g, "Star", star, .12f, .75f, 1); Fade(s, Color.white, warm);
            var p = Ps(g, "Puff", dust, .35f, .4f, 1, 0, 0, 4, 4); var m = p.main; m.startColor = new Color(1, .95f, .9f, .8f);
            var k = Ps(g, "Sparks", spark, .25f, .05f, 10, 5, .6f); Rand(k, .12f, .3f, .03f, .06f, 3, 7); Stretch(k, 1.6f, .04f); Fade(k, Color.white, new Color(1, .35f, .25f));
        });
        Fx("Explosion", g =>
        {
            var b = Ps(g, "Fireball", boom, 2f, 4.2f, 1, 0, 0, 8, 8, false, 3); b.transform.localPosition = Vector3.up * .9f; var bm = b.main; bm.startRotation = 0;
            var w = Ps(g, "Shockwave", wave, .45f, 7f, 1, 0, 0, 4, 4, false, 3); var wr = w.GetComponent<ParticleSystemRenderer>(); wr.renderMode = ParticleSystemRenderMode.HorizontalBillboard; w.transform.localPosition = Vector3.up * .15f;
            var l = Ps(g, "Flash", glow, .22f, 10f, 1, 0, 0, 1, 1, false, 3); l.transform.localPosition = Vector3.up * .7f; Fade(l, new Color(1, .85f, .55f), orange);
            var s = Ps(g, "Sparks", spark, 1f, .08f, 46, 8, 1f, 1, 1, false, 3); Rand(s, .4f, 1.1f, .04f, .1f, 4, 13); var sh = s.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = .3f; s.transform.localRotation = Quaternion.Euler(-90, 0, 0); Stretch(s, 1.8f, .05f); Fade(s, Color.white, orange);
            var d = Ps(g, "Debris", debris, 1.4f, .12f, 22, 7, 1.6f, 4, 2, true, 3); Rand(d, .8f, 1.6f, .05f, .16f, 3, 9); var dh = d.shape; dh.shapeType = ParticleSystemShapeType.Hemisphere; d.transform.localRotation = Quaternion.Euler(-90, 0, 0); Spin(d); var dm = d.main; dm.startColor = new Color(.25f, .23f, .22f);
            var k = Ps(g, "Smoke", smoke, 3f, 1.8f, 0, .8f, -.05f, 8, 4, false, 2.5f); var e = k.emission; e.rateOverTime = 7; k.transform.localRotation = Quaternion.Euler(-90, 0, 0); Grow(k, .6f, 1.7f); var km = k.main; km.startDelay = .35f; km.startColor = new Color(.42f, .4f, .4f, .75f);
        });
        Fx("Fire_Loop", g =>
        {
            var f = Ps(g, "Flames", fire, .9f, .9f, 0, .15f, 0, 8, 4, false, 2); var m = f.main; m.loop = true; m.startRotation = 0; Rand(f, .7f, 1.1f, .6f, 1.1f, .1f, .3f); var e = f.emission; e.rateOverTime = 7; var sh = f.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = .22f; f.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var k = Ps(g, "Smoke", smoke, 2.6f, 1f, 0, .9f, -.04f, 8, 4, false, 2); var km = k.main; km.loop = true; km.startColor = new Color(.35f, .33f, .33f, .55f); var ke = k.emission; ke.rateOverTime = 4; k.transform.localPosition = Vector3.up * .6f; k.transform.localRotation = Quaternion.Euler(-90, 0, 0); Grow(k, .5f, 1.9f);
            var s = Ps(g, "Embers", spark, 1.4f, .03f, 0, 1.4f, -.08f, 1, 1, false, 2); var sm = s.main; sm.loop = true; var se = s.emission; se.rateOverTime = 9; s.transform.localRotation = Quaternion.Euler(-90, 0, 0); Fade(s, warm, orange);
        });
        Fx("SmokeGrenade", g =>
        {
            var k = Ps(g, "Cloud", smoke, 5.5f, 2.6f, 0, 1.2f, -.01f, 8, 4, false, 9); var e = k.emission; e.rateOverTime = 14; Rand(k, 4, 6.5f, 2, 3.4f, .6f, 1.8f); var sh = k.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = .4f; k.transform.localRotation = Quaternion.Euler(-90, 0, 0); Grow(k, .4f, 1.6f);
            var t = k.textureSheetAnimation; t.frameOverTime = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .10f), new Keyframe(.7f, .45f), new Keyframe(1, .999f))); var l = k.limitVelocityOverLifetime; l.enabled = true; l.limit = .25f; l.dampen = .08f;
        });
        Fx("Collapse_Dust", g => { var d = Ps(g, "Dust", dust, 1.5f, 1.6f, 9, .9f, -.01f, 4, 4, false, 2); Rand(d, 1f, 1.9f, 1f, 2f, .3f, 1.3f); var sh = d.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2.2f, .5f, .3f); d.transform.localRotation = Quaternion.Euler(-90, 0, 0); });
        Fx("Footstep_Dust", g => { var d = Ps(g, "Dust", dust, .5f, .32f, 2, .4f, -.02f, 4, 4, false, .6f); var m = d.main; m.startColor = new Color(.9f, .87f, .82f, .5f); d.transform.localRotation = Quaternion.Euler(-90, 0, 0); });
        Fx("Heal", g => { var s = Ps(g, "Plus", glow, 1f, .12f, 0, .7f, -.05f, 1, 1, false, 1.2f); var e = s.emission; e.rateOverTime = 26; var sh = s.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = .45f; s.transform.localRotation = Quaternion.Euler(-90, 0, 0); Fade(s, new Color(.5f, 1, .7f), new Color(.1f, .9f, .6f)); });

        // bullet with tracer: move it with your own code
        var tr = new GameObject("FX_BulletTracer"); var line = tr.AddComponent<TrailRenderer>(); line.time = .07f; line.widthCurve = new AnimationCurve(new Keyframe(0, .055f), new Keyframe(1, .01f)); line.sharedMaterial = trail; line.minVertexDistance = .05f; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var tg = new Gradient(); tg.SetKeys(new[] { new GradientColorKey(new Color(1, .95f, .8f), 0), new GradientColorKey(orange, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); line.colorGradient = tg;
        var bp = AssetDatabase.LoadAssetAtPath<GameObject>(Out + "/Ammo/Bullet.prefab");
        if (bp != null) { var b = (GameObject)PrefabUtility.InstantiatePrefab(bp); foreach (var c in b.GetComponentsInChildren<Collider>()) c.enabled = false; b.transform.SetParent(tr.transform, false); }
        SavePrefab(tr, Out + "/Effects/FX_BulletTracer.prefab");

        foreach (string n in new[] { "Decal_Bullet_Concrete_1", "Decal_Bullet_Concrete_2", "Decal_Bullet_Concrete_3", "Decal_Bullet_Metal", "Decal_Bullet_Wood", "Decal_Scorch" })
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = "FX_" + n; UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.localScale = Vector3.one * (n.EndsWith("Scorch") ? 2.4f : .16f);
            var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = Particle(n, n + "_C", false); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SavePrefab(q, Out + "/Effects/FX_" + n + ".prefab");
        }
    }

    static void Spin(ParticleSystem ps) { var r = ps.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-7, 7); }

    static void Impact(GameObject g, Material dust, Material debris, Material spark, Color dc, Color cc, int chips, int sparks)
    {
        var p = Ps(g, "Puff", dust, .7f, .55f, 2, .6f, -.02f, 4, 4); var m = p.main; m.startColor = dc; Rand(p, .4f, .8f, .3f, .7f, .2f, 1f);
        var d = Ps(g, "Chips", debris, .7f, .05f, chips, 3.4f, 1.3f, 4, 2, true); var dm = d.main; dm.startColor = cc; Rand(d, .4f, .9f, .02f, .07f, 1.6f, 4.6f); Spin(d);
        if (sparks > 0) { var s = Ps(g, "Sparks", spark, .3f, .03f, sparks, 6, .7f); Rand(s, .1f, .35f, .015f, .04f, 3, 9); Stretch(s, 1.6f, .04f); Fade(s, Color.white, new Color(1, .5f, .15f)); }
    }
}
