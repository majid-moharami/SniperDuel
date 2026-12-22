using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// A duelist in the arena: hero model, shared hitboxes, movement along the lane and the clips that go with it.
    /// Gameplay owns the position (server-synced lane x); clips never move the character.
    /// </summary>
    public sealed class CharacterAvatar : MonoBehaviour
    {
        const float RunClipSpeed = 2.28f, CrouchClipSpeed = 0.54f; // metres per second the clips were made for

        public string UserId { get; private set; }
        public int Side { get; private set; }
        public bool Crouched { get; private set; }
        public bool AtFiringStep { get; private set; }
        public CharacterDefinition Definition { get; private set; }
        public WeaponDefinition Weapon { get; private set; }
        public HeroModel Hero { get; private set; }

        GameContent content;
        Transform visualRoot;
        CapsuleCollider bodyBox;
        SphereCollider headBox;
        float targetX, crouchBlend, strafe;
        float sideZ, firingZ;
        bool dead, visible = true;

        public Vector3 Facing => Side == 0 ? Vector3.forward : Vector3.back;
        public float CurrentHeight => Mathf.Lerp(Definition.standHeight, Definition.crouchHeight, crouchBlend);
        public Vector3 EyePosition => transform.position + Vector3.up * (Definition.eyeHeight - (Definition.standHeight - CurrentHeight));
        public Vector3 HeadPosition => headBox.transform.TransformPoint(headBox.center);
        public Vector3 ChestPosition => transform.position + Vector3.up * CurrentHeight * 0.6f;
        public Vector3 MuzzlePosition => Hero != null && Hero.isActiveAndEnabled ? Hero.muzzle.position : EyePosition + Facing * 0.8f + Vector3.down * 0.15f;

        public static CharacterAvatar Create(PlayerState state, GameContent content, float sideZ, float firingZ)
        {
            var go = new GameObject("Player_" + state.Side + "_" + state.UserId);
            var avatar = go.AddComponent<CharacterAvatar>();
            avatar.UserId = state.UserId;
            avatar.Side = state.Side;
            avatar.content = content;
            avatar.sideZ = sideZ;
            avatar.firingZ = firingZ;
            avatar.Definition = content.Body;
            avatar.Weapon = content.GetWeapon(state.WeaponId);
            go.transform.SetPositionAndRotation(new Vector3(state.X, 0f, state.Side == 0 ? -sideZ : sideZ), Quaternion.LookRotation(avatar.Facing));
            avatar.targetX = state.X;
            avatar.BuildVisual(state);
            avatar.BuildHitboxes();
            avatar.SetStance(state.Stance == Stances.Crouching, true);
            return avatar;
        }

        void BuildVisual(PlayerState state)
        {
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
            Hero.SetRifleSkin(content.GetRifleSkin(state.SkinId, state.CharacterId));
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
            var body = new GameObject("Hitbox_Body");
            body.layer = Layers.Hitbox;
            body.transform.SetParent(transform, false);
            bodyBox = body.AddComponent<CapsuleCollider>();
            bodyBox.isTrigger = true;
            bodyBox.radius = Definition.bodyRadius;
            var bz = body.AddComponent<HitZone>();
            bz.OwnerId = UserId;
            bz.Avatar = this;

            var head = new GameObject("Hitbox_Head");
            head.layer = Layers.Hitbox;
            head.transform.SetParent(transform, false);
            headBox = head.AddComponent<SphereCollider>();
            headBox.isTrigger = true;
            headBox.radius = Definition.headRadius;
            var hz = head.AddComponent<HitZone>();
            hz.OwnerId = UserId;
            hz.IsHead = true;
            hz.Avatar = this;

            // Kinematic body so trigger colliders are tracked when moved every frame.
            var rb = gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            UpdateHitboxes();
        }

        void UpdateHitboxes()
        {
            float h = CurrentHeight;
            float bodyHeight = h - Definition.headRadius * 2f;
            bodyBox.height = Mathf.Max(bodyHeight, Definition.bodyRadius * 2f);
            bodyBox.center = new Vector3(0f, bodyHeight * 0.5f, 0f);
            headBox.center = new Vector3(0f, h - Definition.headRadius, 0f);
        }

        public void SetTargetX(float x) => targetX = x;

        public void SnapX(float x)
        {
            targetX = x;
            var p = transform.position;
            transform.position = new Vector3(x, p.y, p.z);
        }

        public void SetStance(bool crouch, bool instant = false)
        {
            Crouched = crouch;
            if (instant) crouchBlend = crouch ? 1f : 0f;
        }

        /// <summary>The shooter steps out in front of their own cover to fire.</summary>
        public void SetFiringStep(bool atStep)
        {
            AtFiringStep = atStep;
            if (!atStep && Hero != null) Hero.Aim(Facing, 0f);
        }

        public void SetVisible(bool value)
        {
            if (visible == value) return;
            visible = value;
            if (visualRoot != null) visualRoot.gameObject.SetActive(value);
        }

        public void PlayFire()
        {
            if (Hero == null || !visible) return;
            Hero.PlayOnce(Crouched ? "Fire_Crouch" : "Fire_Stand", 0f);
        }

        public void PlayHit(bool headHit = false)
        {
            if (Hero == null || dead || !visible) return;
            Hero.PlayOnce(Crouched ? "Hit_Crouch" : headHit ? "Hit_Head" : Random.value < 0.5f ? "Hit_Chest" : Random.value < 0.5f ? "Hit_ShoulderL" : "Hit_ShoulderR", 0.05f);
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
            SetVisible(true);
            if (Hero != null)
            {
                Hero.PlayOnce(headHit ? "Death_Headshot" : Crouched ? "Death_Crouch" : blast ? "Death_Forward" : "Death_Back", 0.06f, true);
                Hero.SetExpression("Pain", 90f);
            }
            else if (visualRoot != null) visualRoot.localRotation = Quaternion.Euler(-80f, 0f, 0f);
        }

        public void PlayVictory()
        {
            if (Hero == null || dead) return;
            SetVisible(true);
            Hero.Aim(Facing, 0f);
            Hero.PlayOnce(Random.value < 0.5f ? "Victory" : "Victory_Cool", 0.2f, true);
            Hero.SetExpression("Smile", 60f);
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
            float dt = Time.deltaTime;
            var p = transform.position;
            float targetZ = (AtFiringStep ? firingZ : sideZ) * (Side == 0 ? -1f : 1f);
            float nx = Mathf.MoveTowards(p.x, targetX, 6f * dt);
            float nz = Mathf.MoveTowards(p.z, targetZ, 9f * dt);
            float vx = (nx - p.x) / Mathf.Max(dt, 0.0001f) * (Side == 0 ? 1f : -1f);
            float vz = (nz - p.z) / Mathf.Max(dt, 0.0001f) * (Side == 0 ? 1f : -1f);
            strafe = Mathf.Lerp(strafe, vx, 1f - Mathf.Exp(-14f * dt));
            transform.position = new Vector3(nx, p.y, nz);
            crouchBlend = Mathf.MoveTowards(crouchBlend, Crouched ? 1f : 0f, dt * 6f);
            UpdateHitboxes();
            if (Hero != null) UpdateClip(vz);
            else if (visualRoot != null && !dead) visualRoot.localScale = new Vector3(1f, CurrentHeight / Definition.standHeight, 1f);
        }

        void UpdateClip(float forward)
        {
            if (dead) return;
            float side = Mathf.Abs(strafe);
            if (Mathf.Abs(forward) > 0.5f) Hero.SetBase(forward > 0f ? "Run_F" : "Run_B", 0.1f, 1.6f);
            else if (AtFiringStep) Hero.SetBase("Aim_Idle", 0.12f);
            else if (Crouched)
            {
                if (side > 0.15f) Hero.SetBase(strafe > 0f ? "CrouchWalk_R" : "CrouchWalk_L", 0.15f, Mathf.Clamp(side / CrouchClipSpeed, 0.6f, 3f));
                else Hero.SetBase("Crouch_Idle", 0.2f);
            }
            else if (side > 0.2f) Hero.SetBase(strafe > 0f ? "Run_R" : "Run_L", 0.12f, Mathf.Clamp(side / RunClipSpeed, 0.5f, 2.2f));
            else Hero.SetBase("Idle_Ready", 0.18f);
        }

        /// <summary>Points the rifle along a direction (shooter and remote laser).</summary>
        public void AimWeapon(Vector3 worldDir)
        {
            if (Hero != null) Hero.Aim(worldDir, AtFiringStep ? 1f : 0f);
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }
    }
}
