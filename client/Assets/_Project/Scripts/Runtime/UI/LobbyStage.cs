using System.Linq;
using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using UnityEngine;

namespace SniperDuel.UI
{
    /// <summary>The 3D scene behind the menus: the chosen map with the equipped hero, or a rifle on its own.</summary>
    public sealed class LobbyStage : MonoBehaviour
    {
        public enum Shot { Lobby, Heroes, Head, Chest, Back, Feet, Rifle, Podium }

        static readonly Vector3 Spot = new Vector3(0f, 0f, -14f);

        GameContent content;
        CameraRig cam;
        ArenaEnvironment scene;
        HeroModel hero;
        GameObject rifle;
        Transform turntable;
        string mapId, heroId, outfitId, gearIds, rifleKey;
        float yaw, idleTimer = 6f;
        Shot shot;

        /// <summary>Map the menus show: a freshly opened one, the chosen one, or with random maps the newest that is open.</summary>
        public static string MapFor(ProfileData p, MetaService meta)
        {
            string id = meta.FreshMap ?? GameSettings.Map;
            if (!string.IsNullOrEmpty(id) && ArenaLayouts.All.Contains(id) && ArenaLayouts.Info(id).Trophies <= p.BestTrophies) return id;
            return ArenaLayouts.Infos.Last(m => m.Trophies <= p.BestTrophies).Id;
        }

        public static LobbyStage Create(Transform parent, GameContent content, CameraRig cam, string map)
        {
            var stage = new GameObject("LobbyStage").AddComponent<LobbyStage>();
            stage.transform.SetParent(parent, false);
            stage.content = content;
            stage.cam = cam;
            stage.SetMap(map);
            stage.turntable = new GameObject("Turntable").transform;
            stage.turntable.SetParent(stage.transform, false);
            stage.turntable.position = Spot;
            stage.Show(Shot.Lobby);
            cam.SnapNow();
            return stage;
        }

        public void SetMap(string id)
        {
            if (scene != null && mapId == id) return;
            if (scene != null) { scene.gameObject.SetActive(false); Destroy(scene.gameObject); }
            mapId = id;
            scene = ArenaEnvironment.Build(transform, content, id);
        }

        public void Turn(float degrees) => yaw += degrees;

        public void Show(Shot s)
        {
            if (hero != null && shot == Shot.Podium && s != Shot.Podium) hero.ReleaseHold();
            shot = s;
            yaw = s == Shot.Lobby ? -14f : 0f;
            switch (s)
            {
                // Portrait screens: the hero stands in the free area between the panels of each page.
                case Shot.Heroes: cam.Frame(Spot + new Vector3(0f, 1.25f, -5.4f), Spot + new Vector3(0f, 0.02f, 0f), 40f); break;
                case Shot.Head: Near(1.60f, 2.5f); break;
                case Shot.Chest: Near(1.30f, 3.9f); break;
                case Shot.Back: Near(1.28f, 3.9f); yaw = 155f; break;
                case Shot.Feet: Near(0.17f, 2.1f); yaw = -24f; break;
                case Shot.Rifle: cam.Frame(Spot + new Vector3(0f, 1.5f, -3.75f), Spot + new Vector3(0f, 0.63f, 0f), 40f); break;
                case Shot.Podium: cam.Frame(Spot + new Vector3(0.3f, 1.2f, -6.1f), Spot + new Vector3(0f, 0.92f, 0f), 45f); break;
                default: cam.Frame(Spot + new Vector3(-0.3f, 1.3f, -4.9f), Spot + new Vector3(0f, 0.68f, 0f), 40f); break;
            }
            if (hero != null) hero.gameObject.SetActive(s != Shot.Rifle);
            if (rifle != null) rifle.SetActive(s == Shot.Rifle);
        }

        /// <summary>Another view of the same page.</summary>
        public void Focus(Shot s) { if (shot != s) Show(s); }

        /// <summary>A part of the hero, in the free space above the lists.</summary>
        void Near(float height, float away)
        {
            if (hero != null && height > 1f) height *= (hero.headAnchor.position.y - Spot.y) / 1.66f; // heroes differ in size
            float down = height - away * 0.19f;
            cam.Frame(Spot + new Vector3(0f, Mathf.Max(0.3f, down + away * 0.09f), -away), Spot + new Vector3(0f, down, 0f), 40f);
        }

        public void SetHero(string id, string skin, string weapon, string outfit, string gear, bool celebrate = false)
        {
            bool fresh = hero == null || heroId != id;
            if (fresh)
            {
                if (hero != null) Destroy(hero.gameObject);
                hero = null;
                var prefab = HeroLibrary.Prefab(id);
                if (prefab == null) return;
                hero = Instantiate(prefab, turntable).GetComponent<HeroModel>();
                hero.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                // At ease: the rifle in front of the body in both hands, never shouldered.
                hero.SetBase("Idle_Ready", 0f);
                hero.SetExpression("Smile", 45f);
                hero.gameObject.SetActive(shot != Shot.Rifle);
            }
            heroId = id;
            hero.SetWeapon(weapon, content.GetRifleSkin(skin, id), content.GetRifleKit(skin, id));
            if (fresh || outfitId != outfit || gearIds != gear) OutfitPainter.Dress(hero, id, outfit, gear, content);
            outfitId = outfit;
            gearIds = gear;
            if (celebrate && fresh && shot == Shot.Heroes) { hero.PlayOnce("Idle_LookAround", 0.2f); idleTimer = 10f; }
        }

        public void SetRifle(string weapon, string skin, string forHero)
        {
            string key = weapon + "/" + skin + "/" + forHero;
            if (rifle != null && rifleKey == key) return;
            if (rifle != null) Destroy(rifle);
            rifleKey = key;
            rifle = RifleFactory.CreatePainted(weapon, turntable, content, skin, forHero);
            if (rifle != null) rifle.SetActive(shot == Shot.Rifle);
        }

        /// <summary>Win or lose pose for the results screen.</summary>
        public void Pose(bool won)
        {
            Show(Shot.Podium);
            if (hero == null) return;
            if (won) hero.Cheer();
            else { hero.SetExpression("Smile", 0f); hero.PlayOnce("Defeat", 0.1f, true); }
        }

        void Update()
        {
            turntable.rotation = Quaternion.Slerp(turntable.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (rifle != null && rifle.activeSelf)
            {
                // Sideways, floating and swaying around its own middle.
                var middle = rifle.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                var turn = Quaternion.Euler(0f, 90f + Mathf.Sin(Time.time * 0.6f) * 22f, 0f);
                rifle.transform.localRotation = turn;
                rifle.transform.localPosition = new Vector3(0f, 1.36f + Mathf.Sin(Time.time * 1.3f) * 0.015f, 0f) - turn * middle;
            }
            if (hero == null || shot == Shot.Podium || !hero.isActiveAndEnabled) return;
            idleTimer -= Time.deltaTime;
            if (idleTimer > 0f || hero.Busy) return;
            idleTimer = Random.Range(8f, 14f);
            // Both hands stay on the rifle: looking around, or lifting it for a closer look.
            hero.PlayOnce(Random.value < 0.6f ? "Idle_LookAround" : "Lobby_Inspect", 0.35f);
        }
    }
}
