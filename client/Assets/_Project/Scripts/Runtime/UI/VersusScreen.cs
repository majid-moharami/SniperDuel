using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Short "you versus them" card while the round is being prepared.</summary>
    public sealed class VersusScreen : MonoBehaviour
    {
        const float Seconds = 2.4f;

        sealed class Half { public RectTransform Root; public Image Face; public Text Name, Info; }

        Half mine, enemy;
        CanvasGroup group;
        RectTransform vs;
        float time;

        public static VersusScreen Create(Transform parent)
        {
            var canvas = UIFactory.Canvas("Versus", 25, parent);
            var s = canvas.gameObject.AddComponent<VersusScreen>();
            s.group = canvas.gameObject.AddComponent<CanvasGroup>();
            UIFactory.Image("Back", canvas.transform, new Color(0.03f, 0.05f, 0.1f, 0.8f), true);
            s.enemy = MakeHalf(canvas.transform, new Color(0.5f, 0.14f, 0.12f, 0.96f), 0.52f, 0.84f, false);
            s.mine = MakeHalf(canvas.transform, new Color(0.1f, 0.24f, 0.45f, 0.96f), 0.16f, 0.48f, true);
            var v = UIFactory.Text("VS", canvas.transform, "VS", 150, TextAnchor.MiddleCenter, UIFactory.Accent).At(0f, 0.44f, 1f, 0.56f);
            s.vs = v.rectTransform;
            canvas.gameObject.SetActive(false);
            return s;
        }

        static Half MakeHalf(Transform root, Color color, float y0, float y1, bool faceLeft)
        {
            var h = new Half();
            var p = UIFactory.Panel(faceLeft ? "Mine" : "Enemy", root, color, true).At(-0.05f, y0, 1.05f, y1);
            h.Root = p.rectTransform;
            h.Face = UIFactory.Image("Face", p.transform, Color.white).At(faceLeft ? 0.07f : 0.53f, 0f, faceLeft ? 0.47f : 0.93f, 1f);
            h.Face.preserveAspect = true;
            float x0 = faceLeft ? 0.51f : 0.1f, x1 = faceLeft ? 0.93f : 0.51f;
            h.Name = UIFactory.Text("Name", p.transform, "", 64, faceLeft ? TextAnchor.LowerLeft : TextAnchor.LowerRight).At(x0, 0.45f, x1, 0.8f);
            h.Name.resizeTextForBestFit = true;
            h.Name.resizeTextMaxSize = 64;
            h.Name.resizeTextMinSize = 30;
            h.Info = UIFactory.Text("Info", p.transform, "", 36, faceLeft ? TextAnchor.UpperLeft : TextAnchor.UpperRight, UIFactory.Gold).At(x0, 0.2f, x1, 0.43f);
            return h;
        }

        public void Show(PlayerState me, PlayerState other)
        {
            Fill(mine, me);
            Fill(enemy, other);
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
            h.Info.text = $"{hero.Name.ToUpperInvariant()}\n{Leagues.For(p.Trophies).Name.ToUpperInvariant()}  {p.Trophies}";
        }

        public void Hide() => gameObject.SetActive(false);

        void Update()
        {
            time += Time.unscaledDeltaTime;
            float slide = 1f - Mathf.Pow(1f - Mathf.Clamp01(time / 0.35f), 3f);
            mine.Root.anchoredPosition = new Vector2((slide - 1f) * 1300f, 0f);
            enemy.Root.anchoredPosition = new Vector2((1f - slide) * 1300f, 0f);
            vs.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, Mathf.Clamp01((time - 0.25f) / 0.2f));
            group.alpha = Mathf.Clamp01((Seconds - time) / 0.3f);
            if (time >= Seconds) Hide();
        }
    }
}
