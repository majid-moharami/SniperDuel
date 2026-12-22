#if UNITY_ANDROID
using System.IO;
using UnityEditor.Android;
using UnityEngine;

namespace SniperDuel.EditorTools
{
    /// <summary>
    /// Unity lists plugins.gradle.org first for Android plugins. Some networks can't reach it, and Gradle then stops
    /// before trying Google, where the Android plugin really lives. Ask Google and Maven Central first.
    /// </summary>
    sealed class AndroidGradle : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 0;

        public void OnPostGenerateGradleAndroidProject(string unityLibraryPath)
        {
            string file = Path.Combine(unityLibraryPath, "..", "settings.gradle");
            if (!File.Exists(file)) return;
            string text = File.ReadAllText(file);
            int at = text.IndexOf("gradlePluginPortal()", System.StringComparison.Ordinal);
            if (at < 0) return;
            text = text.Remove(at, "gradlePluginPortal()".Length);
            int end = text.IndexOf('}', at);
            File.WriteAllText(file, text.Insert(end, "    gradlePluginPortal()\n    "));
            Debug.Log("[SniperDuel] Gradle: Google repository first.");
        }
    }
}
#endif
