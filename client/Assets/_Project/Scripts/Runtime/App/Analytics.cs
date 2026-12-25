using System;
using System.Collections.Generic;
using System.IO;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.App
{
    /// <summary>Where events go besides the file on the device. A later analytics service implements this.</summary>
    public interface IAnalyticsSink { void Log(string name, Dictionary<string, object> values); }

    /// <summary>
    /// What happens in the game, to tune it with numbers. Written to events.jsonl on this device and sent nowhere:
    /// sending needs the player's consent first (docs/MONETIZATION.md). Never put names or other personal data in it.
    /// </summary>
    public static class Analytics
    {
        const long MaxBytes = 400_000;
        public static IAnalyticsSink Sink { get; set; }
        static string Path => System.IO.Path.Combine(Application.persistentDataPath, "events.jsonl");

        public static void Log(string name, params (string key, object value)[] values)
        {
            var all = new Dictionary<string, object> { ["event"] = name, ["at"] = DateTime.UtcNow.ToString("s") };
            foreach (var (key, value) in values) all[key] = value;
            Sink?.Log(name, all);
            try
            {
                var file = new FileInfo(Path);
                if (file.Exists && file.Length > MaxBytes) file.Delete();
                File.AppendAllText(Path, Wire.ToJson(all) + "\n");
            }
            catch (IOException) { } // a full disk must not stop a duel
        }
    }
}
