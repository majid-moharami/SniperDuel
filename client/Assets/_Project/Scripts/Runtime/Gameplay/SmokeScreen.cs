using SniperDuel.Content;
using SniperDuel.Rules;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>The defender's smoke: a row of clouds in front of their cover for as long as the rules say.</summary>
    public sealed class SmokeScreen : MonoBehaviour
    {
        const int Clouds = 5;

        readonly ParticleSystem[] systems = new ParticleSystem[Clouds];
        DuelConfig cfg;
        bool active;

        public static SmokeScreen Create(Transform parent, GameContent content, DuelConfig cfg)
        {
            var s = new GameObject("SmokeScreen").AddComponent<SmokeScreen>();
            s.transform.SetParent(parent, false);
            s.cfg = cfg;
            if (content.smokeCloud == null) return s;
            for (int i = 0; i < Clouds; i++)
            {
                var go = Instantiate(content.smokeCloud, s.transform);
                go.layer = App.Layers.Character;
                var ps = go.GetComponentInChildren<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
                var emission = ps.emission;
                emission.rateOverTime = 7f; // five clouds overlap, so each one stays cheap
                s.systems[i] = ps;
            }
            return s;
        }

        public void Set(int defenderSide, float left)
        {
            bool on = left > 0f;
            if (on == active) return;
            active = on;
            float z = (cfg.FiringZ - 0.4f) * (defenderSide == 0 ? -1f : 1f);
            for (int i = 0; i < Clouds; i++)
            {
                if (systems[i] == null) continue;
                systems[i].transform.parent.position = new Vector3(Mathf.Lerp(-cfg.LaneHalfWidth, cfg.LaneHalfWidth, i / (Clouds - 1f)), 0.2f, z);
                if (on) { systems[i].Play(); systems[i].Emit(6); } // thick from the first moment
                else systems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
