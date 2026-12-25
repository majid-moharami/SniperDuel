using System;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>
    /// The supply crate: how full it is, what can be in it, and opening it. The shares are always written on it, and it
    /// can only be earned by playing.
    /// </summary>
    public sealed class CrateScreen : MonoBehaviour
    {
        MetaService meta;
        Thumbs thumbs;
        Text head, note, leave;
        Button open;
        RectTransform rays, crate;
        readonly Image[] stars = new Image[Crates.Stars];
        Transform found;
        Action closed;
        float shake;
        bool busy;

        public static CrateScreen Create(Transform parent, MetaService meta, Thumbs thumbs)
        {
            var canvas = UIFactory.Canvas("Crate", 40, parent);
            var s = canvas.gameObject.AddComponent<CrateScreen>();
            s.meta = meta;
            s.thumbs = thumbs;
            UIFactory.Gradient(UIFactory.Image("Shade", canvas.transform, Color.white, true), UIFactory.Alpha(UIFactory.Hex("2A5DAE"), 0.97f), UIFactory.Alpha(UIFactory.Night, 0.99f));
            var root = UIFactory.SafeArea(canvas.transform);
            var burst = UIFactory.Image("Rays", root, new Color(1f, 1f, 1f, 0.12f)).Box(0.5f, 0.64f, 0f, 0f, 1500f, 1500f);
            burst.sprite = UIFactory.Sprite("rays");
            s.rays = burst.rectTransform;
            var band = UIFactory.Ribbon("Band", root, UIFactory.Sky).Top(90f, 170f, 90f, 90f);
            s.head = UIFactory.Text("Head", band.transform, "", 96).Fit().Inset(60f, 20f, 60f, 6f);
            s.crate = UIFactory.Icon("color_crate", root, Color.white).Box(0.5f, 0.64f, 0f, 0f, 400f, 400f).rectTransform;
            for (int i = 0; i < s.stars.Length; i++) s.stars[i] = UIFactory.Icon("color_star", root, Color.white).Box(0.5f, 0.64f, (i - 2) * 118f, -270f, 104f, 104f);
            s.found = UIFactory.Stretch("Found", root);

            s.note = UIFactory.Note("Note", root, "", 34, TextAnchor.MiddleCenter, Color.white).Fit(24).Bottom(560f, 60f, 60f, 60f);
            var shares = UIFactory.Card("Shares", root, UIFactory.Surface).Bottom(238f, 230f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.Text("Head", shares.transform, "WHAT CAN BE INSIDE", 32, TextAnchor.MiddleCenter, UIFactory.Gold).Top(16f, 44f, 20f, 20f);
            Share(shares.transform, 0, "color_coin", "ALWAYS", $"{Crates.CoinsMin} to {Crates.CoinsMax} coins");
            Share(shares.transform, 1, "color_gem", $"{Crates.GemChance * 100:0}%", $"{Crates.GemsMin} to {Crates.GemsMax} gems");
            Share(shares.transform, 2, "icon_shirt", $"{Crates.GearChance * 100:0}%", $"gear, sure by the {Crates.GearSureAfter + 1}th");
            var back = UIFactory.Button("Back", root, "CLOSE", UIFactory.Sky, s.Close, 46, null, "ui_back").Bottom(40f, 160f, UIFactory.Edge, 7f, 0f, 0.36f);
            s.leave = back.transform.Find("Label").GetComponent<Text>();
            s.open = UIFactory.Button("Open", root, "OPEN", UIFactory.Accent, s.Open, 76).Bottom(40f, 160f, 7f, UIFactory.Edge, 0.36f, 1f);
            canvas.gameObject.SetActive(false);
            return s;
        }

        static void Share(Transform card, int i, string icon, string share, string what)
        {
            float x0 = i / 3f, x1 = (i + 1) / 3f;
            UIFactory.Icon(icon, card, Color.white).Box(x0 + 1f / 6f, 1f, -74f, -104f, 74f, 74f);
            UIFactory.Text("Share", card, share, 40, TextAnchor.MiddleLeft).Fit().Top(74f, 60f, 142f, 6f, x0, x1);
            UIFactory.Note("What", card, what, 27, TextAnchor.MiddleCenter).Fit(18).Top(150f, 44f, 14f, 14f, x0, x1);
        }

        public void Show(Action onClosed = null)
        {
            closed = onClosed;
            gameObject.SetActive(true);
            Wait();
        }

        void Wait()
        {
            var p = meta.Profile;
            UIFactory.Clear(found);
            crate.gameObject.SetActive(true);
            head.text = "SUPPLY CRATE";
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].gameObject.SetActive(true);
                stars[i].color = i < p.CrateStars ? Color.white : new Color(0.12f, 0.2f, 0.36f, 0.85f);
            }
            bool full = p.CrateStars >= Crates.Stars;
            note.text = full ? (p.CrateStars >= 2 * Crates.Stars ? $"{p.CrateStars / Crates.Stars} crates are full" : "The crate is full!")
                : $"A win gives {Crates.WinStars} stars, a loss {Crates.LossStars}. {Crates.Stars - p.CrateStars} more to open it.";
            Buttons(full);
        }

        /// <summary>Yellow only when there is something to open; otherwise one plain button.</summary>
        void Buttons(bool full)
        {
            open.gameObject.SetActive(full);
            ((RectTransform)leave.transform.parent).Bottom(40f, 160f, UIFactory.Edge, full ? 7f : UIFactory.Edge, 0f, full ? 0.36f : 1f);
        }

        async void Open()
        {
            if (busy) return;
            busy = true;
            if (!crate.gameObject.activeSelf) Wait();
            Buttons(false);
            Sfx.Ui("ui_equip");
            for (shake = 0.7f; shake > 0f;) await System.Threading.Tasks.Task.Yield();
            string error = await meta.OpenCrate();
            busy = false;
            if (this == null) return;
            if (error != null) { note.text = error; Buttons(false); return; }
            Present(meta.Profile.Crate ?? new CrateContent());
        }

        void Present(CrateContent c)
        {
            Sfx.Ui("ui_reward");
            crate.gameObject.SetActive(false);
            foreach (var s in stars) s.gameObject.SetActive(false);
            var gear = string.IsNullOrEmpty(c.Gear) ? null : GearCatalog.Get(c.Gear);
            head.text = gear != null ? "NEW GEAR!" : "YOU GOT";
            note.text = gear != null ? gear.Name + " fits every hero. Put it on under HEROES, GEAR." : "";
            var cards = new List<(string icon, string text)> { ("color_coin", "+" + c.Coins) };
            if (c.Gems > 0) cards.Add(("color_gem", "+" + c.Gems));
            int n = cards.Count + (gear != null ? 1 : 0);
            const float w = 310f;
            for (int i = 0; i < n; i++)
            {
                bool last = i >= cards.Count;
                var card = Reveal.On(UIFactory.Card("Found", found, last ? UIFactory.Accent : UIFactory.SurfaceHi), 0.12f * i).Box(0.5f, 0.64f, (i - (n - 1) * 0.5f) * (w + 14f), 0f, w, 400f);
                if (last)
                {
                    var picture = UIFactory.Stretch("Picture", card.transform).gameObject.AddComponent<RawImage>().Box(0.5f, 1f, 0f, -160f, 250f, 250f);
                    picture.raycastTarget = false;
                    thumbs.Gear(picture, gear.Id);
                    UIFactory.Text("Name", card.transform, gear.Name.ToUpperInvariant(), 34).Fit(18).Bottom(34f, 70f, 16f, 16f);
                }
                else
                {
                    UIFactory.Icon(cards[i].icon, card.transform, Color.white).Box(0.5f, 1f, 0f, -150f, 190f, 190f);
                    UIFactory.Text("Value", card.transform, cards[i].text, 72).Fit().Bottom(34f, 90f, 16f, 16f);
                }
            }
            Buttons(meta.Profile.CrateStars >= Crates.Stars);
        }

        public void Close()
        {
            if (busy) return;
            gameObject.SetActive(false);
            closed?.Invoke();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            rays.Rotate(0f, 0f, dt * 12f);
            if (shake > 0f) shake -= dt;
            float s = Mathf.Max(0f, shake);
            crate.localRotation = Quaternion.Euler(0f, 0f, s > 0f ? Mathf.Sin(Time.unscaledTime * 55f) * 9f * (1f - s) : 0f);
            crate.localScale = Vector3.one * (s > 0f ? 1.18f - s * 0.25f : 1f + Mathf.Sin(Time.unscaledTime * 2.4f) * 0.025f);
        }
    }
}
