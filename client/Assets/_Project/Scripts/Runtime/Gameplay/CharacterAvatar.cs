using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// Visual + hitboxes for one player. Uses the CharacterDefinition prefab when assigned, otherwise a
    /// placeholder. Hitboxes are generated from the definition so they stay consistent across models.
    /// </summary>
    public sealed class CharacterAvatar : MonoBehaviour
    {
        public string UserId { get; private set; }
        public int Side { get; private set; }
        public bool Crouched { get; private set; }
        public bool AtFiringStep { get; private set; }
        public CharacterDefinition Definition { get; private set; }
        public WeaponDefinition Weapon { get; private set; }

        Transform visualRoot;
        Transform weaponRoot;
        Vector3 muzzleLocal;
        Animator animator;
        CapsuleCollider bodyBox;
        SphereCollider headBox;
        float targetX;
        float crouchBlend;
        float speed;
        float sideZ, firingZ;
        bool dead;

        public Vector3 Facing => Side == 0 ? Vector3.forward : Vector3.back;
        public float CurrentHeight => Mathf.Lerp(Definition.standHeight, Definition.crouchHeight, crouchBlend);
        public Vector3 EyePosition => transform.position + Vector3.up * (Definition.eyeHeight - (Definition.standHeight - CurrentHeight));
        public Vector3 HeadPosition => headBox.transform.TransformPoint(headBox.center);
        public Vector3 ChestPosition => transform.position + Vector3.up * CurrentHeight * 0.6f;

        public Vector3 MuzzlePosition
        {
            get
            {
                if (weaponRoot == null) return EyePosition + Facing * 0.6f;
                return weaponRoot.TransformPoint(muzzleLocal);
            }
        }

        public static CharacterAvatar Create(PlayerState state, GameContent content, float sideZ, float firingZ)
        {
            var go = new GameObject("Player_" + state.Side + "_" + state.UserId);
            var avatar = go.AddComponent<CharacterAvatar>();
            avatar.UserId = state.UserId;
            avatar.Side = state.Side;
            avatar.sideZ = sideZ;
            avatar.firingZ = firingZ;
            avatar.Definition = content.GetCharacter(state.CharacterId);
            avatar.Weapon = content.GetWeapon(state.WeaponId);
            go.transform.SetPositionAndRotation(new Vector3(state.X, 0f, state.Side == 0 ? -sideZ : sideZ), Quaternion.LookRotation(avatar.Facing));
            avatar.targetX = state.X;
            avatar.BuildVisual(content, state.SkinId);
            avatar.BuildHitboxes();
            avatar.SetStance(state.Stance == Stances.Crouching, true);
            return avatar;
        }

        void BuildVisual(GameContent content, string skinId)
        {
            var def = Definition;
            var skin = def.GetSkin(skinId);
            muzzleLocal = Weapon.muzzleLocal;
            if (def.modelPrefab != null)
            {
                var model = Instantiate(def.modelPrefab, transform);
                model.name = "Model";
                model.transform.localPosition = def.modelOffset;
                model.transform.localRotation = Quaternion.Euler(def.modelEuler);
                model.transform.localScale = Vector3.one * def.modelScale;
                SetLayerRecursive(model, Layers.Character);
                foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
                if (skin.materials != null && skin.materials.Length > 0)
                {
                    var renderers = model.GetComponentsInChildren<Renderer>();
                    for (int i = 0; i < renderers.Length && i < skin.materials.Length; i++)
                        if (skin.materials[i] != null) renderers[i].sharedMaterial = skin.materials[i];
                }
                animator = model.GetComponentInChildren<Animator>();
                visualRoot = model.transform;
            }
            else
            {
                visualRoot = BuildPlaceholder(content, skin.tint);
            }

            // Weapon
            Transform socket = transform;
            if (!string.IsNullOrEmpty(def.weaponSocket))
            {
                var found = FindDeep(visualRoot, def.weaponSocket);
                if (found != null) socket = found;
            }
            if (Weapon.modelPrefab != null)
            {
                var w = Instantiate(Weapon.modelPrefab, socket);
                w.name = "Weapon";
                foreach (var c in w.GetComponentsInChildren<Collider>()) Destroy(c);
                SetLayerRecursive(w, Layers.Character);
                weaponRoot = w.transform;
            }
            else
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                w.name = "Weapon(Placeholder)";
                Destroy(w.GetComponent<Collider>());
                w.layer = Layers.Character;
                w.transform.SetParent(socket, false);
                w.transform.localScale = new Vector3(0.07f, 0.09f, 1.1f);
                w.GetComponent<Renderer>().sharedMaterial = MaterialFactory.Lit(new Color(0.12f, 0.12f, 0.12f), content.placeholderMaterial);
                // muzzleLocal is in the weapon's local space; for the unit cube the front face is z = 0.5.
                muzzleLocal = new Vector3(0f, 0f, 0.5f);
                weaponRoot = w.transform;
            }
            if (socket == transform)
            {
                weaponRoot.localPosition = Weapon.holdOffset;
                weaponRoot.localRotation = Quaternion.Euler(Weapon.holdEuler);
            }
            if (Weapon.modelPrefab != null) weaponRoot.localScale = Vector3.one * Weapon.modelScale;
        }

        Transform BuildPlaceholder(GameContent content, Color tint)
        {
            var root = new GameObject("Model(Placeholder)").transform;
            root.SetParent(transform, false);
            var mat = MaterialFactory.Lit(tint, content.placeholderMaterial);
            var skinMat = MaterialFactory.Lit(new Color(0.93f, 0.76f, 0.6f), content.placeholderMaterial);

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Destroy(body.GetComponent<Collider>());
            body.layer = Layers.Character;
            body.transform.SetParent(root, false);
            body.transform.localScale = new Vector3(0.55f, 0.75f, 0.4f);
            body.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            body.GetComponent<Renderer>().sharedMaterial = mat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "Head";
            Destroy(head.GetComponent<Collider>());
            head.layer = Layers.Character;
            head.transform.SetParent(root, false);
            head.transform.localScale = Vector3.one * 0.3f;
            head.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            head.GetComponent<Renderer>().sharedMaterial = skinMat;
            return root;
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
            if (animator != null && !string.IsNullOrEmpty(Definition.crouchParam)) SafeSetBool(Definition.crouchParam, crouch);
        }

        /// <summary>The shooter steps out in front of their own cover to fire.</summary>
        public void SetFiringStep(bool atStep)
        {
            AtFiringStep = atStep;
            if (animator != null && !string.IsNullOrEmpty(Definition.aimParam)) SafeSetBool(Definition.aimParam, atStep);
        }

        public void SetVisible(bool visible)
        {
            if (visualRoot != null) visualRoot.gameObject.SetActive(visible);
            if (weaponRoot != null) weaponRoot.gameObject.SetActive(visible);
        }

        public void PlayFire()
        {
            if (animator != null && !string.IsNullOrEmpty(Definition.fireTrigger)) SafeSetTrigger(Definition.fireTrigger);
        }

        public void PlayHit()
        {
            if (animator != null && !string.IsNullOrEmpty(Definition.hitTrigger)) SafeSetTrigger(Definition.hitTrigger);
        }

        public void PlayDeath()
        {
            dead = true;
            if (animator != null && !string.IsNullOrEmpty(Definition.deadParam)) SafeSetBool(Definition.deadParam, true);
            else if (visualRoot != null) visualRoot.localRotation = Quaternion.Euler(-80f, 0f, 0f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var p = transform.position;
            float targetZ = Side == 0 ? -(AtFiringStep ? firingZ : sideZ) : (AtFiringStep ? firingZ : sideZ);
            float nx = Mathf.MoveTowards(p.x, targetX, 6f * dt);
            float nz = Mathf.MoveTowards(p.z, targetZ, 9f * dt);
            speed = Mathf.Abs(nx - p.x) / Mathf.Max(dt, 0.0001f);
            transform.position = new Vector3(nx, p.y, nz);
            crouchBlend = Mathf.MoveTowards(crouchBlend, Crouched ? 1f : 0f, dt * 6f);
            if (visualRoot != null && animator == null && !dead)
                visualRoot.localScale = new Vector3(1f, CurrentHeight / Definition.standHeight, 1f);
            UpdateHitboxes();
            if (animator != null && !string.IsNullOrEmpty(Definition.speedParam)) SafeSetFloat(Definition.speedParam, speed);
        }

        /// <summary>Aim the weapon visual along a direction (shooter + remote laser).</summary>
        public void AimWeapon(Vector3 worldDir)
        {
            if (weaponRoot == null || weaponRoot.parent != transform || worldDir.sqrMagnitude < 0.0001f) return;
            weaponRoot.rotation = Quaternion.LookRotation(worldDir) * Quaternion.Euler(Weapon.holdEuler);
        }

        void SafeSetBool(string p, bool v) { if (HasParam(p)) animator.SetBool(p, v); }
        void SafeSetFloat(string p, float v) { if (HasParam(p)) animator.SetFloat(p, v); }
        void SafeSetTrigger(string p) { if (HasParam(p)) animator.SetTrigger(p); }

        bool HasParam(string name)
        {
            if (animator.runtimeAnimatorController == null) return false;
            foreach (var p in animator.parameters) if (p.name == name) return true;
            return false;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform t in root)
            {
                var r = FindDeep(t, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
