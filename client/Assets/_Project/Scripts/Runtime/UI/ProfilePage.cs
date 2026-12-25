using System;
using System.Collections.Generic;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>The player's own page: picture, name, frame, title and banner, with lifetime numbers.</summary>
    public sealed class ProfilePage : MenuPage
    {
        sealed class Choice { public Button Button; public Image Tick, Lock; public Func<bool> Open, Used; public Color Color; public Action Extra; }

        PlayerCard card;
        readonly Text[] stats = new Text[6];
        readonly List<Choice> choices = new List<Choice>();
        readonly GameObject[] grids = new GameObject[4];
        Tabs tabs;
        GameObject dialog;
        InputField field;
        Text fieldNote;

        public override string Title => "PROFILE";
        public override bool Solid => true;

        protected override void Build()
        {
            card = PlayerCard.Create(Root, true).Top(20f, 300f, UIFactory.Edge, UIFactory.Edge);
            UIFactory.RoundButton("Edit", card.transform, UIFactory.Sky, "icon_edit", () => ShowDialog(true)).Box(1f, 1f, -76f, -76f, 104f, 104f);

            var box = UIFactory.Card("Stats", Root, UIFactory.Surface).Top(334f, 270f, UIFactory.Edge, UIFactory.Edge);
            string[] names = { "DUELS", "WINS", "BEST STREAK", "ACCURACY", "HEAD SHOTS", "COVER BROKEN" };
            for (int i = 0; i < 6; i++)
            {
                float x0 = 0.02f + i % 3 * 0.32f, y = 18f + i / 3 * 116f;
                var cell = UIFactory.Panel(names[i], box.transform, UIFactory.Alpha(UIFactory.Ink, 0.3f)).Top(y, 108f, 6f, 6f, x0, x0 + 0.32f);
                stats[i] = UIFactory.Text("Value", cell.transform, "", 46).Fit().Top(8f, 58f, 8f, 8f);
                UIFactory.Note("Name", cell.transform, names[i], 23, TextAnchor.MiddleCenter).Fit(16).Top(66f, 32f, 8f, 8f);
            }

            tabs = UIFactory.Tabs(Root, new[] { "PICTURE", "FRAME", "TITLE", "BANNER" }, _ => ShowTab(), 30).Top(620f, 88f, UIFactory.Edge, UIFactory.Edge);
            var area = UIFactory.Stretch("Choices", Root).Inset(0f, 0f, 0f, 718f);

            var grid = UIFactory.ScrollGrid("Pictures", area, 4, new Vector2(245f, 245f));
            grids[0] = grid.parent.gameObject;
            var photo = Add(grid, UIFactory.Sky, () => ProfilePhoto.Sprite != null, () => Profile.AvatarId == "photo", PickPhoto);
            var shot = UIFactory.Window("Photo", photo.Button.transform, Color.white, 1.4f).Inset(10f, 16f, 10f, 10f);
            var own = UIFactory.Image("Own", shot.transform, Color.white);
            var camera = UIFactory.Icon("icon_photo", photo.Button.transform, Color.white).Box(0.5f, 0.5f, 0f, 24f, 116f, 116f);
            var upload = UIFactory.Text("Label", photo.Button.transform, "", 30).Fit().Bottom(20f, 50f, 14f, 14f);
            photo.Extra = () =>
            {
                bool has = ProfilePhoto.Sprite != null;
                shot.enabled = shot.GetComponent<Mask>().enabled = has;
                own.enabled = has;
                own.sprite = ProfilePhoto.Sprite;
                camera.enabled = !has;
                upload.text = has ? "CHANGE" : "YOUR PHOTO";
                photo.Lock.enabled = false;
            };
            foreach (var h in HeroCatalog.All)
            {
                string id = h.Id;
                var c = Add(grid, UIFactory.Tier(h.Tier), () => Profile.OwnsHero(id), () => Profile.AvatarId == "hero:" + id, () => Use(avatar: "hero:" + id, locked: Profile.OwnsHero(id) ? null : $"Unlock {HeroCatalog.Get(id).Name} first"));
                var window = UIFactory.Window("Window", c.Button.transform, UIFactory.Alpha(UIFactory.Ink, 0.28f), 1.4f).Inset(10f, 16f, 10f, 10f);
                var face = UIFactory.Image("Face", window.transform, Color.white).At(-0.02f, -0.24f, 1.02f, 1.06f);
                face.sprite = HeroLibrary.Portrait(id);
                face.preserveAspect = true;
                face.enabled = face.sprite != null;
                c.Extra = () => face.color = Profile.OwnsHero(id) ? Color.white : new Color(0.35f, 0.42f, 0.55f);
            }

            grid = UIFactory.ScrollGrid("Frames", area, 3, new Vector2(332f, 300f));
            grids[1] = grid.parent.gameObject;
            foreach (var f in ProfileItems.Frames)
            {
                var frame = f;
                var c = Add(grid, UIFactory.Surface, () => ProfileItems.Open(Profile, frame), () => Profile.FrameId == frame.Id, () => Use(frame: frame.Id, locked: ProfileItems.Open(Profile, frame) ? null : $"Opens at {frame.Trophies} trophies"));
                var view = AvatarView.Create("Frame", c.Button.transform).Box(0.5f, 1f, 0f, -112f, 176f, 176f);
                UIFactory.Text("Name", c.Button.transform, frame.Name.ToUpperInvariant(), 34).Fit().Bottom(50f, 44f, 12f, 12f);
                UIFactory.Note("How", c.Button.transform, frame.Trophies == 0 ? "Yours from the start" : $"{frame.Trophies} trophies", 24, TextAnchor.MiddleCenter).Fit(16).Bottom(20f, 32f, 12f, 12f);
                c.Extra = () => view.Set(Profile.AvatarId, frame.Id);
            }

            grid = UIFactory.ScrollGrid("Titles", area, 1, new Vector2(1010f, 128f));
            grids[2] = grid.parent.gameObject;
            foreach (var t in ProfileItems.Titles)
            {
                var title = t;
                var c = Add(grid, UIFactory.Surface, () => ProfileItems.Open(Profile, title), () => Profile.TitleId == title.Id, () => Use(title: title.Id, locked: ProfileItems.Open(Profile, title) ? null : title.How));
                UIFactory.Text("Name", c.Button.transform, title.Name.ToUpperInvariant(), 42, TextAnchor.MiddleLeft).Fit().Top(14f, 54f, 34f, 0f, 0f, 0.6f);
                var how = UIFactory.Note("How", c.Button.transform, "", 27).Fit().Top(68f, 38f, 34f, 0f, 0f, 0.6f);
                var bar = UIFactory.Meter("Progress", c.Button.transform, UIFactory.Gold);
                UIFactory.Track(bar).Top(48f, 32f, 0f, 118f, 0.6f, 1f);
                c.Extra = () =>
                {
                    int done = ProfileItems.Progress(Profile, title.Metric);
                    how.text = title.Need == 0 ? "Everyone starts here" : ProfileItems.Open(Profile, title) ? title.How : $"{title.How}   {done} / {title.Need}";
                    UIFactory.Track(bar).gameObject.SetActive(!ProfileItems.Open(Profile, title));
                    UIFactory.SetFill(bar, title.Need == 0 ? 1f : done / (float)title.Need);
                };
            }

            grid = UIFactory.ScrollGrid("Banners", area, 2, new Vector2(505f, 180f));
            grids[3] = grid.parent.gameObject;
            foreach (var b in ProfileItems.Banners)
            {
                var banner = b;
                var c = Add(grid, UIFactory.Surface, () => true, () => Profile.BannerId == banner.Id, () => Use(banner: banner.Id));
                UIFactory.Gradient(UIFactory.Panel("Fill", c.Button.transform, Color.white).Inset(12f, 18f, 12f, 12f), UIFactory.Hex(banner.Top), UIFactory.Hex(banner.Bottom)).pixelsPerUnitMultiplier = 1.6f;
                UIFactory.Text("Name", c.Button.transform, banner.Name.ToUpperInvariant(), 40);
            }
            foreach (var c in choices) { c.Lock.transform.SetAsLastSibling(); c.Tick.transform.SetAsLastSibling(); }
            BuildDialog();
        }

        Choice Add(Transform grid, Color color, Func<bool> open, Func<bool> used, Action pick)
        {
            var c = new Choice { Open = open, Used = used, Color = color, Button = UIFactory.CardButton("Choice", grid, color, pick) };
            c.Lock = UIFactory.Icon("icon_lock", c.Button.transform, Color.white).Box(1f, 1f, -42f, -42f, 56f, 56f);
            c.Tick = UIFactory.Image("Tick", c.Button.transform, UIFactory.Friendly).Box(1f, 1f, -36f, -36f, 68f, 68f);
            c.Tick.sprite = UIFactory.Sprite("btn_round");
            UIFactory.Icon("icon_check", c.Tick.transform, Color.white).At(0.16f, 0.2f, 0.84f, 0.88f);
            choices.Add(c);
            return c;
        }

        void BuildDialog()
        {
            var shade = UIFactory.Image("NameDialog", Root, UIFactory.Alpha(UIFactory.Ink, 0.75f), true).Inset(-200f, -400f, -200f, -400f);
            dialog = shade.gameObject;
            // High on the screen: the keyboard covers the lower half.
            var box = UIFactory.Card("Box", dialog.transform, UIFactory.Surface).Box(0.5f, 1f, 0f, -760f, 940f, 470f);
            UIFactory.Text("Head", box.transform, "YOUR NAME", 54).Top(24f, 70f, 30f, 30f);
            field = UIFactory.InputField("Name", box.transform, "", "3 to 16 characters", 50).Top(112f, 124f, 44f, 44f);
            field.characterLimit = 16;
            fieldNote = UIFactory.Note("Note", box.transform, "", 28, TextAnchor.MiddleCenter).Top(244f, 42f, 44f, 44f);
            UIFactory.Button("Cancel", box.transform, "CANCEL", UIFactory.Slate, () => ShowDialog(false), 44, null, "ui_back").Bottom(34f, 124f, 44f, 8f, 0f, 0.45f);
            UIFactory.Button("Save", box.transform, "SAVE", UIFactory.Accent, SaveName, 48).Bottom(34f, 124f, 8f, 44f, 0.45f, 1f);
            dialog.SetActive(false);
        }

        void ShowDialog(bool open)
        {
            dialog.SetActive(open);
            if (!open) return;
            field.text = Profile.DisplayName;
            fieldNote.text = "Letters, digits, spaces, _ and -";
            fieldNote.color = UIFactory.Muted;
            field.ActivateInputField();
        }

        async void SaveName()
        {
            string error = await Meta.SetName(field.text);
            Sfx.Ui(error == null ? "ui_reward" : "ui_error");
            if (error == null) { ShowDialog(false); Shell.Toast("Name saved"); }
            else { fieldNote.text = error; fieldNote.color = UIFactory.Gold; }
        }

        void PickPhoto() => ProfilePhoto.Pick(error =>
        {
            if (error == null) Use(avatar: "photo");
            else if (error.Length > 0) { Sfx.Ui("ui_error"); Shell.Toast(error, true); }
            Refresh();
        });

        void Use(string frame = null, string title = null, string banner = null, string avatar = null, string locked = null)
        {
            if (locked != null) { Sfx.Ui("ui_error"); Shell.Toast(locked, true); return; }
            Run(Meta.SetProfile(frame, title, banner, avatar), "Profile updated", "ui_equip");
        }

        protected override void OnOpen()
        {
            dialog.SetActive(false);
            tabs.Select(0, false);
            ShowTab();
        }

        /// <summary>For screenshots and deep links.</summary>
        public void ShowTab(int i) => tabs.Select(i);
        void ShowTab() { for (int i = 0; i < grids.Length; i++) grids[i].SetActive(i == tabs.Current); }

        public override void Refresh()
        {
            var p = Profile;
            card.Set(p);
            string[] v =
            {
                p.Matches.ToString(), p.Matches > 0 ? $"{p.Wins}  ({Mathf.RoundToInt(100f * p.Wins / p.Matches)}%)" : "0", p.BestStreak.ToString(),
                p.Shots > 0 ? Mathf.RoundToInt(100f * p.Hits / p.Shots) + "%" : "-", p.Headshots.ToString(), p.CoverBroken.ToString(),
            };
            for (int i = 0; i < v.Length; i++) stats[i].text = v[i];
            foreach (var c in choices)
            {
                bool open = c.Open(), used = c.Used();
                c.Lock.enabled = !open;
                c.Tick.gameObject.SetActive(used);
                UIFactory.SetColor(c.Button, used ? UIFactory.Accent : open ? c.Color : Color.Lerp(c.Color, UIFactory.Night, 0.45f));
                c.Extra?.Invoke();
            }
        }
    }
}
