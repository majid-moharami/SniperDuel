using System;
using System.IO;
using SniperDuel.App;
using SniperDuel.Content;
using SniperDuel.Meta;
using SniperDuel.Protocol;
using UnityEngine;
using UnityEngine.UI;

namespace SniperDuel.UI
{
    /// <summary>Profile picture in its frame: a hero's portrait, or the player's own photo.</summary>
    public sealed class AvatarView : MonoBehaviour
    {
        Image frame, face, back;

        public static AvatarView Create(string name, Transform parent)
        {
            var root = UIFactory.Stretch(name, parent);
            var v = root.gameObject.AddComponent<AvatarView>();
            // The hollow frame goes on top, so a photo never shows square corners.
            v.back = UIFactory.Window("Window", root, UIFactory.Surface, 1.6f).Inset(6f, 6f, 6f, 6f);
            v.face = UIFactory.Image("Face", v.back.transform, Color.white);
            v.frame = UIFactory.Image("Frame", root, Color.white);
            v.frame.sprite = UIFactory.Sprite("frame");
            v.frame.type = Image.Type.Sliced;
            v.frame.fillCenter = false;
            return v;
        }

        /// <param name="avatarId">"hero:id" or "photo".</param>
        public AvatarView Set(string avatarId, string frameId)
        {
            bool photo = avatarId == "photo" && ProfilePhoto.Sprite != null;
            string hero = avatarId != null && avatarId.StartsWith("hero:") ? avatarId.Substring(5) : HeroCatalog.DefaultHeroId;
            face.sprite = photo ? ProfilePhoto.Sprite : HeroLibrary.Portrait(hero);
            face.enabled = face.sprite != null;
            if (photo) face.Inset(4f, 4f, 4f, 4f);
            else face.At(-0.06f, -0.28f, 1.06f, 1.12f); // portraits are taller than wide: show head and shoulders
            back.color = photo ? UIFactory.Ink : UIFactory.SurfaceHi;
            frame.color = UIFactory.Hex(ProfileItems.Frame(frameId).Color);
            // Thin frames on small pictures.
            frame.pixelsPerUnitMultiplier = Mathf.Clamp(210f / Mathf.Max(60f, ((RectTransform)transform).rect.width), 1f, 2.2f);
            return this;
        }

        public void Set(ProfileData p) => Set(p.AvatarId, p.FrameId);

        /// <summary>The player's own card shows their picture; rivals show their hero.</summary>
        public void Set(PlayerState p, ProfileData own) => Set(own != null ? own.AvatarId : "hero:" + p.CharacterId, p.FrameId);
    }

    /// <summary>The player's own picture. It stays on this phone; the profile only remembers that one is used.</summary>
    public static class ProfilePhoto
    {
        const int Size = 512;
        static Sprite sprite;
        static bool tried;
        static string File => Path.Combine(Application.persistentDataPath, "avatar.jpg");

        public static Sprite Sprite
        {
            get
            {
                if (!tried) { tried = true; Load(); }
                return sprite;
            }
        }

        static void Load()
        {
            if (!System.IO.File.Exists(File)) return;
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp };
            if (!tex.LoadImage(System.IO.File.ReadAllBytes(File))) { UnityEngine.Object.Destroy(tex); return; }
            if (sprite != null) { UnityEngine.Object.Destroy(sprite.texture); UnityEngine.Object.Destroy(sprite); }
            sprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Opens the phone's own photo picker. The game only ever sees the one picture chosen there.</summary>
        /// <param name="done">Null on success, "" when cancelled, else a message for the player.</param>
        public static void Pick(Action<string> done)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Listener.Wait(done);
            using var activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
            using var picker = new AndroidJavaClass("com.moharami.sniperduel.PhotoPickActivity");
            picker.CallStatic("open", activity, File, Size, Listener.Name);
#elif UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("Profile picture", "", "png,jpg,jpeg");
            done(string.IsNullOrEmpty(path) ? "" : Use(System.IO.File.ReadAllBytes(path)) ? null : "That file isn't a picture");
#else
            done("Photos can be picked on the phone");
#endif
        }

        /// <summary>Crops the middle square of a picture and saves it. False when it can't be read.</summary>
        public static bool Use(byte[] image)
        {
            var tex = new Texture2D(2, 2);
            if (!tex.LoadImage(image)) { UnityEngine.Object.Destroy(tex); return false; }
            float side = Mathf.Min(tex.width, tex.height);
            var scale = new Vector2(side / tex.width, side / tex.height);
            var rt = RenderTexture.GetTemporary(Size, Size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(tex, rt, scale, (Vector2.one - scale) * 0.5f);
            var before = RenderTexture.active;
            RenderTexture.active = rt;
            var square = new Texture2D(Size, Size, TextureFormat.RGB24, false);
            square.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(rt);
            System.IO.File.WriteAllBytes(File, square.EncodeToJPG(90));
            UnityEngine.Object.Destroy(square);
            UnityEngine.Object.Destroy(tex);
            Load();
            return true;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        sealed class Listener : MonoBehaviour
        {
            public const string Name = "PhotoPickListener";
            static Listener instance;
            Action<string> done;

            public static void Wait(Action<string> done)
            {
                if (instance == null) { instance = new GameObject(Name).AddComponent<Listener>(); DontDestroyOnLoad(instance.gameObject); }
                instance.done = done;
            }

            /// <summary>Called from Java with "ok", "cancel" or an error.</summary>
            public void OnPhoto(string result)
            {
                var call = done;
                done = null;
                if (result == "ok") Load();
                else if (result != "cancel") Debug.LogWarning("[SniperDuel] Photo: " + result);
                call?.Invoke(result == "ok" ? null : result == "cancel" ? "" : "That picture couldn't be opened");
            }
        }
#endif
    }

    /// <summary>The player's card: banner colours, picture, name, title and league progress. Same everywhere it appears.</summary>
    public sealed class PlayerCard : MonoBehaviour
    {
        Image fill;
        AvatarView avatar;
        Text title, trophies, level;
        Image progress;
        public Text NameText { get; private set; }
        Image back;

        /// <param name="big">Profile page version, 300 high; otherwise 132 for headers.</param>
        public static PlayerCard Create(Transform parent, bool big)
        {
            var card = UIFactory.Card("PlayerCard", parent, Color.white, true);
            var v = card.gameObject.AddComponent<PlayerCard>();
            v.back = card;
            float h = big ? 300f : 132f, pic = big ? 236f : 104f, pad = (h - pic) * 0.5f, x = pad + pic + (big ? 28f : 16f);
            var rays = UIFactory.Image("Stripes", card.transform, new Color(1f, 1f, 1f, 0.07f)).Inset(8f, 12f, 8f, 8f);
            rays.sprite = UIFactory.Sprite("stripes");
            rays.type = Image.Type.Tiled;
            v.avatar = AvatarView.Create("Avatar", card.transform).Box(0f, 0.5f, pad + pic * 0.5f, 2f, pic, pic);
            float chip = big ? 92f : 56f;
            var star = UIFactory.Icon("color_star", card.transform, Color.white).Box(0f, 0f, pad + chip * 0.36f, pad + chip * 0.4f, chip, chip);
            v.level = UIFactory.Text("Level", star.transform, "", big ? 34 : 22).Fit(12).Inset(chip * 0.16f, chip * 0.12f, chip * 0.16f, chip * 0.2f);
            v.NameText = UIFactory.Text("Name", card.transform, "", big ? 62 : 36, TextAnchor.MiddleLeft).Fit(20).Top(big ? 34f : 12f, big ? 80f : 48f, x, big ? 130f : 18f);
            v.title = UIFactory.Note("Title", card.transform, "", big ? 32 : 0, TextAnchor.MiddleLeft, Color.white).Top(big ? 114f : 0f, big ? 40f : 0f, x, 20f);
            v.title.gameObject.SetActive(big);
            var cup = UIFactory.Icon("color_trophy", card.transform, Color.white);
            v.trophies = UIFactory.Text("Trophies", card.transform, "", big ? 38 : 28, TextAnchor.MiddleLeft);
            v.progress = UIFactory.Meter("Progress", card.transform, UIFactory.Gold);
            if (big)
            {
                cup.Box(0f, 1f, x + 28f, -196f, 60f, 60f);
                v.trophies.Top(166f, 60f, x + 70f, 20f);
                UIFactory.Track(v.progress).Top(236f, 34f, x, 34f);
            }
            else
            {
                cup.Box(0f, 1f, x + 18f, -78f, 40f, 40f);
                v.trophies.Top(58f, 40f, x + 46f, 12f, 0f, 0.98f);
                UIFactory.Track(v.progress).Top(66f, 24f, x + 142f, 22f);
            }
            v.fill = card;
            return v;
        }

        public void Set(ProfileData p)
        {
            var b = ProfileItems.Banner(p.BannerId);
            UIFactory.Gradient(fill, UIFactory.Hex(b.Top), UIFactory.Hex(b.Bottom));
            if (back.TryGetComponent<GameButton>(out var button)) button.BaseColor = Color.white;
            avatar.Set(p);
            level.text = p.Level.ToString();
            NameText.text = p.DisplayName;
            int lv = Levels.At(p.Xp, out int into);
            title.text = $"{ProfileItems.Title(p.TitleId).Name}     Level {lv}: {into} / {Levels.ToNext(lv)} XP";
            var now = Leagues.For(p.Trophies);
            var next = Leagues.Next(p.Trophies);
            trophies.text = title.gameObject.activeSelf ? $"{p.Trophies}   {now.Name.ToUpperInvariant()}" : p.Trophies.ToString();
            UIFactory.SetFill(progress, next != null ? (p.Trophies - now.Trophies) / (float)(next.Trophies - now.Trophies) : 1f);
        }
    }
}
