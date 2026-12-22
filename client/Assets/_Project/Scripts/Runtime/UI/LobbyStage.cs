using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Gameplay;
using SniperDuel.Meta;
using UnityEngine;

namespace SniperDuel.UI
{
    /// <summary>The 3D scene behind the menus: the equipped hero, or a rifle, on the rooftop.</summary>
    public sealed class LobbyStage : MonoBehaviour
    {
        public enum Shot { Lobby, Heroes, Rifle, Podium }

        static readonly Vector3 Spot = new Vector3(0f, 0f, -14f);

        GameContent content;
        CameraRig cam;
        HeroModel hero;
        GameObject rifle;
        Transform turntable;
        string heroId, skinId;
        float yaw, idleTimer = 8f;
        Shot shot;

        public static LobbyStage Create(Transform parent, GameContent content, CameraRig cam)
        {
            var stage = new GameObject("LobbyStage").AddComponent<LobbyStage>();
            stage.transform.SetParent(parent, false);
            stage.content = content;
            stage.cam = cam;
            RooftopEnvironment.Build(stage.transform, content, "rooftop");
            stage.turntable = new GameObject("Turntable").transform;
            stage.turntable.SetParent(stage.transform, false);
            stage.turntable.position = Spot;
            stage.Show(Shot.Lobby);
            cam.SnapNow();
            return stage;
        }

        public void Turn(float degrees) => yaw += degrees;

        public void Show(Shot s)
        {
            shot = s;
            yaw = 0f;
            switch (s)
            {
                // Portrait screens: the hero stands in the free area between the panels of each page.
                case Shot.Heroes: cam.Frame(Spot + new Vector3(0f, 1.2f, -5.7f), Spot + new Vector3(0f, 0.3f, 0f), 40f); break;
                case Shot.Rifle: cam.Frame(Spot + new Vector3(0f, 1.5f, -2.9f), Spot + new Vector3(0f, 0.97f, 0f), 40f); break;
                case Shot.Podium: cam.Frame(Spot + new Vector3(0.5f, 1.0f, -4.4f), Spot + new Vector3(0f, 0.75f, 0f), 42f); break;
                default: cam.Frame(Spot + new Vector3(-0.35f, 1.25f, -4.6f), Spot + new Vector3(0f, 0.93f, 0f), 40f); break;
            }
            if (hero != null) hero.gameObject.SetActive(s != Shot.Rifle);
            if (rifle != null) rifle.SetActive(s == Shot.Rifle);
        }

        public void SetHero(string id, string skin, bool celebrate = false)
        {
            if (hero == null || heroId != id)
            {
                if (hero != null) Destroy(hero.gameObject);
                hero = null;
                var prefab = HeroLibrary.Prefab(id);
                if (prefab == null) return;
                hero = Instantiate(prefab, turntable).GetComponent<HeroModel>();
                hero.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                hero.SetBase("Lobby_Idle", 0f);
                hero.SetExpression("Smile", 45f);
                hero.gameObject.SetActive(shot != Shot.Rifle);
            }
            heroId = id;
            skinId = skin;
            hero.SetRifleSkin(content.GetRifleSkin(skinId, heroId));
            if (celebrate && shot != Shot.Rifle) hero.PlayOnce("Lobby_Select", 0.15f);
        }

        public void SetRifle(string skin, string forHero)
        {
            if (content.riflePrefab == null) return;
            if (rifle == null)
            {
                rifle = Instantiate(content.riflePrefab, turntable);
                foreach (var c in rifle.GetComponentsInChildren<Collider>()) Destroy(c);
                rifle.transform.localPosition = new Vector3(0f, 1.42f, 0f);
                rifle.SetActive(shot == Shot.Rifle);
            }
            var mat = content.GetRifleSkin(skin, forHero);
            if (mat != null) foreach (var r in rifle.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
        }

        /// <summary>Win or lose pose for the results screen.</summary>
        public void Pose(bool won)
        {
            Show(Shot.Podium);
            if (hero == null) return;
            hero.SetExpression("Smile", won ? 60f : 0f);
            hero.PlayOnce(won ? "Victory" : "Defeat", 0.1f, true);
        }

        void Update()
        {
            turntable.rotation = Quaternion.Slerp(turntable.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (rifle != null && rifle.activeSelf) rifle.transform.localRotation = Quaternion.Euler(0f, 90f + Mathf.Sin(Time.time * 0.6f) * 22f, 0f);
            if (hero == null || shot == Shot.Podium || !hero.isActiveAndEnabled) return;
            idleTimer -= Time.deltaTime;
            if (idleTimer > 0f || hero.Busy) return;
            idleTimer = Random.Range(9f, 16f);
            hero.PlayOnce(Random.value < 0.6f ? "Lobby_Inspect" : Random.value < 0.5f ? "Emote_Wave" : "Emote_ThumbsUp", 0.25f);
        }
    }
}
