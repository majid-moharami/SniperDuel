using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// A duelist in the arena: hero model, hitboxes that follow the visible pose, free movement behind cover in three
    /// stances, and the clips that go with it. Gameplay owns the position; clips never move the character.
    /// </summary>
    public sealed class CharacterAvatar : MonoBehaviour
    {
        const float RunOut = 6.5f;      // to and from the firing line
        // Metres per second the clips were made for: forward, right, back, left.
        static readonly string[] RunClips = { "Run_F", "Run_R", "Run_B", "Run_L" };
        static readonly float[] RunSpeeds = { 4.03f, 2.28f, 2.41f, 2.28f };
        // Crouched: the aimed walk with the hips lowered and longer steps. The pack's crouch walk is made for half a metre per second.
        const float LowForward = 0.71f, LowBack = 0.59f;
        const float CrawlSpeed = 0.55f;

        public string UserId { get; private set; }
        public int Side { get; private set; }
        public string Stance { get; private set; } = Stances.Standing;
        public bool AtFiringStep { get; private set; }
        public CharacterDefinition Definition { get; private set; }
        public WeaponDefinition Weapon { get; private set; }
        public HeroModel Hero { get; private set; }

        GameContent content;
        Transform visualRoot;
        CapsuleCollider torsoBox, legsBox;
        SphereCollider headBox;
        Vector2 target;                 // world x, z
        Vector3 lastPos;
        Vector2 velocity;               // smoothed, x = to the right, y = forward
        float height, bodyYaw, firingZ;
        int clipDir;
        bool lowBack;
        MatchObstacles obstacles;
        static readonly DuelConfig rules = DuelConfig.Default;
        bool dead, visible = true;

        public Vector3 Facing => Side == 0 ? Vector3.forward : Vector3.back;
        public float CurrentHeight => height;
        /// <summary>On open ground behind the cover line, where the player may steer.</summary>
        public bool InZone(DuelConfig cfg) => Mathf.Abs(transform.position.z) >= cfg.MoveNearZ - 0.02f;
        public Vector3 EyePosition => transform.position + Vector3.up * (Definition.eyeHeight - (Definition.standHeight - CurrentHeight));
        public Vector3 HeadPosition => headBox.transform.TransformPoint(headBox.center);
        public Vector3 ChestPosition => transform.position + Vector3.up * CurrentHeight * 0.6f;
        float StanceHeight => Stance == Stances.Prone ? 0.55f : Stance == Stances.Crouching ? Definition.crouchHeight : Definition.standHeight;
        public Vector3 MuzzlePosition => Hero != null && Hero.isActiveAndEnabled ? Hero.muzzle.position : EyePosition + Facing * 0.8f + Vector3.down * 0.15f;

        public static CharacterAvatar Create(PlayerState state, GameContent content, MatchObstacles obstacles, float firingZ)
        {
            var go = new GameObject("Player_" + state.Side + "_" + state.UserId);
            var avatar = go.AddComponent<CharacterAvatar>();
            avatar.UserId = state.UserId;
            avatar.Side = state.Side;
            avatar.content = content;
            avatar.obstacles = obstacles;
            avatar.firingZ = firingZ;
            avatar.Definition = content.Body;
            avatar.Weapon = content.GetWeapon(state.WeaponId);
            go.transform.SetPositionAndRotation(new Vector3(state.X, 0f, state.Z), Quaternion.LookRotation(avatar.Facing));
            avatar.target = new Vector2(state.X, state.Z);
            avatar.lastPos = go.transform.position;
            avatar.BuildVisual(state);
            avatar.BuildHitboxes();
            avatar.SetStance(state.Stance, true);
            return avatar;
        }

        void BuildVisual(PlayerState state)
        {
            female = HeroCatalog.Get(state.CharacterId)?.Female ?? false;
            var prefab = HeroLibrary.Prefab(state.CharacterId);
            if (prefab == null)
            {
                visualRoot = BuildPlaceholder();
                return;
            }
            var model = Instantiate(prefab, transform);
            model.name = "Model";
            SetLayerRecursive(model, Layers.Character);
            visualRoot = model.transform;
            Hero = model.GetComponent<HeroModel>();
            Hero.SetWeapon(state.WeaponId, content.GetRifleSkin(state.SkinId, state.CharacterId), content.GetRifleKit(state.SkinId, state.CharacterId));
            OutfitPainter.Dress(Hero, state.CharacterId, state.OutfitId, state.Gear, content);
            Hero.AnimEvent += OnAnimEvent;
        }

        Transform BuildPlaceholder()
        {
            var root = new GameObject("Model(Placeholder)").transform;
            root.SetParent(transform, false);
            var cloth = MaterialFactory.Lit(Side == 0 ? new Color(0.25f, 0.55f, 0.9f) : new Color(0.85f, 0.35f, 0.2f), content.placeholderMaterial);
            var dark = MaterialFactory.Lit(new Color(0.12f, 0.12f, 0.12f), content.placeholderMaterial);
            Part(PrimitiveType.Capsule, root, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.75f, 0.4f), cloth);
            Part(PrimitiveType.Sphere, root, new Vector3(0f, 1.62f, 0f), Vector3.one * 0.3f, cloth);
            Part(PrimitiveType.Cube, root, new Vector3(0.22f, 1.35f, 0.35f), new Vector3(0.07f, 0.09f, 1.1f), dark);
            return root;
        }

        static void Part(PrimitiveType type, Transform root, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.layer = Layers.Character;
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        void BuildHitboxes()
        {
            torsoBox = Zone("Hitbox_Torso", false).AddComponent<CapsuleCollider>();
            legsBox = Zone("Hitbox_Legs", false).AddComponent<CapsuleCollider>();
            headBox = Zone("Hitbox_Head", true).AddComponent<SphereCollider>();
            torsoBox.isTrigger = legsBox.isTrigger = headBox.isTrigger = true;
            torsoBox.radius = Definition.bodyRadius;
            legsBox.radius = Definition.bodyRadius * 0.8f;
            headBox.radius = Definition.headRadius;

            // Kinematic body so trigger colliders are tracked when moved every frame.
            var rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            UpdateHitboxes();
        }

        GameObject Zone(string name, bool head)
        {
            var go = new GameObject(name) { layer = Layers.Hitbox };
            go.transform.SetParent(transform, false);
            var z = go.AddComponent<HitZone>();
            z.OwnerId = UserId;
            z.IsHead = head;
            z.Avatar = this;
            return go;
        }

        /// <summary>Lays the hitboxes on the bones, so a bullet hits exactly the body that is on screen.</summary>
        void UpdateHitboxes()
        {
            Vector3 head, pelvis, feet;
            if (Hero != null && Hero.isActiveAndEnabled && Hero.Pelvis != null && Hero.FootL != null && Hero.FootR != null)
            {
                pelvis = Hero.Pelvis.position;
                feet = (Hero.FootL.position + Hero.FootR.position) * 0.5f;
                head = Hero.head.position + (Hero.head.position - Hero.spine.position).normalized * 0.09f;
            }
            else
            {
                Vector3 p = transform.position, f = Facing;
                bool prone = Stance == Stances.Prone;
                head = prone ? p + f * 0.5f + Vector3.up * 0.42f : p + Vector3.up * (height - Definition.headRadius);
                pelvis = prone ? p - f * 0.18f + Vector3.up * 0.2f : p + Vector3.up * height * 0.52f;
                feet = prone ? p - f * 1f + Vector3.up * 0.1f : p;
            }
            headBox.transform.position = head;
            Stretch(torsoBox, pelvis, head - (head - pelvis).normalized * Definition.headRadius * 1.3f);
            Stretch(legsBox, feet, pelvis);
        }

        static void Stretch(CapsuleCollider c, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float len = d.magnitude;
            c.transform.SetPositionAndRotation((a + b) * 0.5f, len > 0.01f ? Quaternion.FromToRotation(Vector3.up, d) : Quaternion.identity);
            c.height = Mathf.Max(len, c.radius * 2f);
        }

        /// <summary>Walk to a place (remote players; updates arrive about 12 times a second).</summary>
        public void SetTarget(float x, float z) => target = new Vector2(x, z);

        /// <summary>Be at a place now. The walking clips follow from how far that is.</summary>
        public void MoveTo(float x, float z)
        {
            target = new Vector2(x, z);
            transform.position = new Vector3(x, 0f, z);
        }

        /// <summary>Appear at a place without walking there.</summary>
        public void Snap(float x, float z)
        {
            MoveTo(x, z);
            lastPos = transform.position;
            velocity = Vector2.zero;
        }

        public void SetStance(string stance, bool instant = false)
        {
            stance = Stances.Clean(stance);
            if (instant) { Stance = stance; height = StanceHeight; return; }
            if (stance == Stance) return;
            string clip = Stance == Stances.Prone ? "Prone_To_Crouch" : stance == Stances.Prone ? "Crouch_To_Prone" : stance == Stances.Crouching ? "Stand_To_Crouch" : "Crouch_To_Stand";
            Stance = stance;
            if (Hero != null && visible && !dead && !AtFiringStep) Hero.PlayOnce(clip, 0.1f, false, 1.6f, true);
        }

        /// <summary>The shooter steps out in front of their own cover to fire.</summary>
        public void SetFiringStep(bool atStep)
        {
            AtFiringStep = atStep;
            if (atStep) return;
            aim = Vector3.zero;
            if (Hero != null) Hero.Aim(Facing, 0f);
        }

        public void SetVisible(bool value)
        {
            if (visible == value) return;
            visible = value;
            if (visualRoot != null) visualRoot.gameObject.SetActive(value);
        }

        bool female;

        public void PlayFire()
        {
            if (Hero == null || !visible) return;
            Hero.PlayOnce(Stance == Stances.Prone ? "Fire_Prone" : Stance == Stances.Crouching ? "Fire_Crouch" : "Fire_Stand", 0f);
        }

        public void PlayHit(bool headHit = false)
        {
            if (dead) return;
            Sfx.Cry(female, false, transform.position + Vector3.up * 1.4f);
            if (Hero == null || !visible) return;
            Hero.PlayOnce(Stance == Stances.Prone ? "Hit_Prone" : Stance == Stances.Crouching ? "Hit_Crouch" : headHit ? "Hit_Head" : Random.value < 0.5f ? "Hit_Chest" : Random.value < 0.5f ? "Hit_ShoulderL" : "Hit_ShoulderR", 0.05f);
            Hero.SetExpression("Pain", 80f);
            CancelInvoke(nameof(RelaxFace));
            Invoke(nameof(RelaxFace), 0.9f);
        }

        void RelaxFace() { if (Hero != null && !dead) Hero.SetExpression("Pain", 0f); }

        public void PlayThrow() { if (Hero != null && visible) Hero.PlayOnce("Grenade_Throw", 0.1f); }
        public void PlayHeal() { if (Hero != null && visible) Hero.PlayOnce("Heal", 0.12f); }

        public void PlayDeath(bool headHit, bool blast)
        {
            if (dead) return;
            dead = true;
            Sfx.Cry(female, true, transform.position + Vector3.up * 1.2f);
            SetVisible(true);
            if (Hero != null)
            {
                Hero.PlayOnce(Stance == Stances.Prone ? "Death_Prone" : Stance == Stances.Crouching ? "Death_Crouch" : headHit ? "Death_Headshot" : blast ? "Death_Forward" : "Death_Back", 0.06f, true);
                Hero.SetExpression("Pain", 90f);
            }
            else if (visualRoot != null) visualRoot.localRotation = Quaternion.Euler(-80f, 0f, 0f);
        }

        public void PlayVictory()
        {
            if (Hero == null || dead) return;
            SetVisible(true);
            Hero.Aim(Facing, 0f);
            SetStance(Stances.Standing, true);
            Hero.Cheer();
        }

        void OnAnimEvent(string name)
        {
            var fx = Fx.Instance;
            if (fx == null || !visible) return;
            switch (name)
            {
                case "FootL":
                case "FootR": fx.Footstep(transform.position); break;
                case "EjectCasing": fx.Casing(MuzzlePosition - (Hero != null ? Hero.muzzle.forward : Facing) * 0.75f, transform.right); Sfx.Play("bolt", 0.5f, transform.position); break;
                case "BodyDown": fx.Dust(transform.position); Sfx.Play("impact_body", 0.6f, transform.position); break;
            }
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            var p = transform.position;
            // Running out to fire and back leads around the cover, not through it.
            Vector2 goal = AtFiringStep ? new Vector2(target.x, Side == 0 ? -firingZ : firingZ) : target;
            float tx = goal.x, tz = goal.y;
            if (obstacles != null) MoveRules.Detour(rules, Side, p.x, p.z, ref tx, ref tz, obstacles.Walls, obstacles.Props, obstacles.Barrels);
            float far = Vector2.Distance(new Vector2(p.x, p.z), goal);
            bool commute = AtFiringStep || Mathf.Abs(p.z) < firingZ + 0.7f;
            float speed = commute ? RunOut : Mathf.Max(MoveRules.Speed(Stance) * 1.15f, far * 5f);
            p = Vector3.MoveTowards(p, new Vector3(tx, p.y, tz), speed * dt);
            transform.position = p;

            Vector3 moved = Quaternion.Inverse(Quaternion.LookRotation(Facing)) * (p - lastPos) / dt;
            lastPos = p;
            velocity = Vector2.Lerp(velocity, new Vector2(moved.x, moved.z), 1f - Mathf.Exp(-16f * dt));
            height = Mathf.MoveTowards(height, StanceHeight, dt * 2.8f);
            if (Hero != null) UpdateClip(dt);
            else if (visualRoot != null && !dead) visualRoot.localScale = new Vector3(1f, height / Definition.standHeight, 1f);
        }

        // After the animator and the aim turn, so the boxes sit on this frame's pose.
        void LateUpdate() => UpdateHitboxes();

        void UpdateClip(float dt)
        {
            if (dead) return;
            float speed = velocity.magnitude;
            bool upright = AtFiringStep || Stance == Stances.Standing || Mathf.Abs(transform.position.z) < firingZ + 0.6f;
            bool moving = speed > (upright ? 0.35f : 0.15f);
            float wantedYaw = 0f, stride = 1f, way = 0f;
            bool low = moving && !upright && Stance == Stances.Crouching;
            if (!low) lowBack = false;
            if (moving)
            {
                Hero.Interrupt();
                float angle = Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg; // 0 = forward, 90 = right
                if (!upright && Stance == Stances.Prone)
                {
                    // One crawl clip: turn the whole body along the way, backing out feet first.
                    wantedYaw = Mathf.Abs(angle) <= 100f ? angle : angle - Mathf.Sign(angle) * 180f;
                    Hero.SetBase("Prone_Crawl", 0.2f, Mathf.Clamp(speed / CrawlSpeed, 0.6f, 2.4f));
                }
                else if (low)
                {
                    // Hips halfway towards the way, steps exactly along it.
                    if (Mathf.Abs(angle) > (lowBack ? 85f : 110f) != lowBack) lowBack = !lowBack;
                    way = lowBack ? Mathf.DeltaAngle(180f, angle) : angle;
                    wantedYaw = way * 0.55f;
                    float made = lowBack ? LowBack : LowForward;
                    stride = Mathf.Clamp(Mathf.Sqrt(speed / made), 1f, 1.75f);
                    Hero.SetBase(lowBack ? "AimWalk_B" : "AimWalk_F", 0.15f, Mathf.Clamp(speed / made / stride, 0.5f, 2.2f));
                }
                else
                {
                    // The nearest of four clips, and a turn of the body for what is left: walks in any direction.
                    if (Mathf.Abs(Mathf.DeltaAngle(angle, clipDir * 90f)) > 55f) clipDir = Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 90f) % 4;
                    wantedYaw = Mathf.Clamp(Mathf.DeltaAngle(clipDir * 90f, angle), -45f, 45f);
                    Hero.SetBase(RunClips[clipDir], 0.12f, Mathf.Clamp(speed / RunSpeeds[clipDir], 0.5f, 2.2f));
                }
            }
            else if (AtFiringStep) Hero.SetBase("Aim_Idle", 0.12f);
            else Hero.SetBase(Stance == Stances.Prone ? "Prone_Idle" : Stance == Stances.Crouching ? "Crouch_Idle" : "Idle_Ready", 0.18f);
            // Shouldered as soon as the runner stands at the firing line, whether or not the first aim has arrived.
            Hero.Aim(aim, AtFiringStep && !moving && aim != Vector3.zero ? 1f : 0f);
            bodyYaw = Mathf.LerpAngle(bodyYaw, wantedYaw, 1f - Mathf.Exp(-12f * dt));
            visualRoot.localRotation = Quaternion.Euler(0f, bodyYaw, 0f);
            // The hips follow the way, the chest keeps facing the enemy.
            Hero.Walk(low ? 1f : 0f, upright || low ? -bodyYaw * 0.8f : 0f, stride, way - bodyYaw);
        }

        /// <summary>At the firing line with the rifle shouldered: from here on it points where the shooter aims.</summary>
        public bool RifleUp => Hero == null || !visible || AtFiringStep && Hero.AimReady;

        /// <summary>Points the rifle along a direction (shooter and remote laser).</summary>
        public void AimWeapon(Vector3 worldDir) => aim = worldDir;
        Vector3 aim;

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }
    }

    /// <summary>What stands in the way on the ground. Shared with the rules, so walking looks and works the same.</summary>
    public sealed class MatchObstacles
    {
        /// <summary>A wall took a hit. After the last one it no longer blocks anybody.</summary>
        public void Hit(WallImpactMsg m)
        {
            foreach (var w in Walls) if (w.WallId == m.WallId) w.Hp = m.Shatter ? 0 : System.Math.Max(1, w.Hp - 1);
        }

        public List<WallSpec> Walls = new List<WallSpec>();
        public List<PropState> Props = new List<PropState>();
        public List<BarrelState> Barrels = new List<BarrelState>();
    }
}
