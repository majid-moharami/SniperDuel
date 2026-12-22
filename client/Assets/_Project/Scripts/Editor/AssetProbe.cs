using System.IO;
using System.Linq;
using System.Text;
using SniperDuel.Gameplay;
using UnityEditor;
using UnityEngine;

namespace SniperDuel.EditorTools
{
    /// <summary>QA: renders key poses and prints head height and muzzle direction, to match hitboxes to the art.</summary>
    public static class AssetProbe
    {
        public static void RunPoses()
        {
            string dir = System.Environment.GetEnvironmentVariable("SD_POSES") ?? "Logs/poses";
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder("[Probe]\n");
            using (var studio = new ArtBuilder.Studio(360, 480))
                foreach (var hero in new[] { "Rook", "Reef" })
                {
                    int n = 0;
                    foreach (var clip in new[] { "Idle_Ready", "Aim_Idle", "Crouch_Idle", "Crouch_Aim", "Cover_Idle", "Run_R", "CrouchWalk_R", "Lobby_Idle", "Victory_Cool", "Death_Back" })
                    {
                        float t = clip == "Death_Back" ? 1.4f : clip == "Victory_Cool" ? 1.5f : 0.3f;
                        var tex = studio.Shoot(hero, clip, t, 0f, h => (new Vector3(1.6f, 1.3f, 3.2f), new Vector3(0f, 0.85f, 0f)), 34f);
                        File.WriteAllBytes($"{dir}/{hero}_{n++}_{clip}.png", tex.EncodeToPNG());
                        Object.DestroyImmediate(tex);

                        var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Resources/Heroes/{hero}.prefab"));
                        var m = go.GetComponent<HeroModel>();
                        m.animator.runtimeAnimatorController.animationClips.First(k => k.name == clip).SampleAnimation(m.animator.gameObject, t);
                        sb.AppendLine($"{hero} {clip}: head={m.head.position:F2} muzzle={m.muzzle.position:F2} dir={m.muzzle.forward:F2}");
                        Object.DestroyImmediate(go);
                    }
                }
            Debug.Log(sb.ToString());
        }

        public static void Batch()
        {
            ProjectSetup.Setup();
            ArtBuilder.BuildAll();
            RunPoses();
            EditorApplication.Exit(0);
        }
    }
}
