using SniperDuel.App;
using SniperDuel.Arena;
using SniperDuel.Content;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Short "you versus them" card while the round is being prepared.</summary>
    public sealed class VersusScreen : MonoBehaviour
    {
        const float Seconds = 2.6f;

        sealed class Half { public RectTransform Root; public Image Face, Back; public AvatarView Avatar; public Text Name, Info, Trophies; }

        Half mine, enemy;
        CanvasGroup group;
        RectTransform vs, rays;
        Text map;
        float time;

        public static VersusScreen Create(Transform parent)
        {
            var canvas = UIFactory.Canvas("Versus", 25, parent);
            var s = canvas.gameObject.AddComponent<VersusScreen>();
            s.group = canvas.gameObject.AddComponent<CanvasGroup>();
            UIFactory.Image("Back", canvas.transform, UIFactory.Ink, true);
            s.enemy = MakeHalf(canvas.transform, false);
            s.mine = MakeHalf(canvas.transform, true);
            var line = UIFactory.Image("Line", canvas.transform, UIFactory.Ink).At(0f, 0.5f, 1f, 0.5f);
            line.rectTransform.sizeDelta = new Vector2(400f, 22f);
            line.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f);
            var burst = UIFactory.Image("Rays", canvas.transform, UIFactory.Alpha(UIFactory.Accent, 0.55f)).Box(0.5f, 0.5f, 0f, 0f, 760f, 760f);
            burst.sprite = UIFactory.Sprite("rays");
            s.rays = burst.rectTransform;
            s.vs = UIFactory.Text("VS", canvas.transform, "VS", 210, TextAnchor.MiddleCenter, UIFactory.Accent).Box(0.5f, 0.5f, 0f, 0f, 600f, 260f).rectTransform;
            var place = UIFactory.Pill("Map", canvas.transform, UIFactory.Alpha(UIFactory.Ink, 0.85f)).Box(0.5f, 0f, 0f, 130f, 560f, 78f);
            s.map = UIFactory.Text("Text", place.transform, "", 36).Fit().Inset(40f, 0f, 40f, 0f);
            canvas.gameObject.SetActive(false);
            return s;
        }

        static Half MakeHalf(Transform root, bool me)
        {
            var h = new Half { Root = UIFactory.Stretch(me ? "Mine" : "Enemy", root).At(0f, me ? 0f : 0.5f, 1f, me ? 0.5f : 1f) };
            h.Back = UIFactory.Image("Back", h.Root, Color.white).Inset(-60f, me ? -60f : -60f, -60f, me ? -60f : -60f);
            var stripes = UIFactory.Image("Stripes", h.Back.transform, new Color(1f, 1f, 1f, 0.05f));
            stripes.sprite = UIFactory.Sprite("stripes");
            stripes.type = Image.Type.Tiled;
            stripes.pixelsPerUnitMultiplier = 0.5f;
            h.Face = UIFactory.Image("Face", h.Root, Color.white).At(me ? 0f : 0.42f, me ? 0f : 0.02f, me ? 0.58f : 1f, me ? 0.92f : 0.92f);
            h.Face.preserveAspect = true;
            var info = UIFactory.Stretch("Info", h.Root).At(me ? 0.5f : 0.04f, 0.5f, me ? 0.96f : 0.5f, 0.5f);
            info.sizeDelta = new Vector2(0f, 330f);
            info.anchoredPosition = new Vector2(0f, me ? -60f : 60f);
            h.Avatar = AvatarView.Create("Avatar", info).Box(me ? 0f : 1f, 1f, me ? 75f : -75f, -75f, 150f, 150f);
            var side = me ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
            h.Name = UIFactory.Text("Name", info, "", 68, side).Fit(28).Top(158f, 84f);
            h.Info = UIFactory.Note("Info", info, "", 32, side, Color.white).Fit().Top(244f, 42f);
            var cup = UIFactory.Icon("color_trophy", info, Color.white).Box(me ? 0f : 1f, 1f, me ? 196f : -196f, -76f, 64f, 64f);
            h.Trophies = UIFactory.Text("Trophies", info, "", 46, side).Top(44f, 64f, me ? 238f : 0f, me ? 0f : 238f);
            return h;
        }

        public void Show(PlayerState me, PlayerState other, ProfileData own, string arenaId)
        {
            var b = ProfileItems.Banner(own.BannerId);
            UIFactory.Gradient(mine.Back, UIFactory.Hex(b.Top), UIFactory.Hex(b.Bottom));
            UIFactory.Gradient(enemy.Back, UIFactory.Hex("E8483F"), UIFactory.Hex("8E1F3A"));
            Fill(mine, me);
            Fill(enemy, other);
            mine.Avatar.Set(me, own);
            enemy.Avatar.Set(other, null);
            map.text = ArenaLayouts.Info(arenaId).Name.ToUpperInvariant();
            time = 0f;
            gameObject.SetActive(true);
            Sfx.Ui("match_found");
            Update();
        }

        static void Fill(Half h, PlayerState p)
        {
            var hero = HeroCatalog.Get(p.CharacterId);
            h.Face.sprite = HeroLibrary.Portrait(hero.Id);
            h.Face.enabled = h.Face.sprite != null;
            h.Name.text = p.DisplayName ?? "Sniper";
            h.Trophies.text = p.Trophies.ToString();
            h.Info.text = $"{hero.Name} with the {WeaponCatalog.Get(p.WeaponId).DisplayName}";
        }

        public void Hide() => gameObject.SetActive(false);

        void Update()
        {
            time += Time.unscaledDeltaTime;
            float slide = 1f - Mathf.Pow(1f - Mathf.Clamp01(time / 0.35f), 3f);
            mine.Root.anchoredPosition = new Vector2((slide - 1f) * 1300f, 0f);
            enemy.Root.anchoredPosition = new Vector2((1f - slide) * 1300f, 0f);
            float pop = Mathf.Clamp01((time - 0.3f) / 0.2f);
            vs.localScale = Vector3.one * (pop <= 0f ? 0f : Mathf.Lerp(2.4f, 1f, pop));
            rays.localScale = Vector3.one * Mathf.Clamp01((time - 0.45f) / 0.2f);
            rays.Rotate(0f, 0f, Time.unscaledDeltaTime * 20f);
            group.alpha = Mathf.Clamp01((Seconds - time) / 0.3f);
            if (time >= Seconds) Hide();
        }
    }
}
