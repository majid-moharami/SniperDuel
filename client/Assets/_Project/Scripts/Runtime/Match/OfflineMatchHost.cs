using System.Collections.Generic;
using SniperDuel.Protocol;
using SniperDuel.Rules;
using UnityEngine;

namespace SniperDuel.Match
{
    /// <summary>
    /// Runs <see cref="DuelAuthority"/> locally for practice matches. Every message is round-tripped through
    /// the same JSON wire format as online play, so offline matches exercise the real protocol.
    /// </summary>
    public sealed class OfflineMatchHost : MonoBehaviour, DuelAuthority.IOutbox
    {
        public sealed class LocalLink : MatchSession
        {
            readonly OfflineMatchHost host;
            public LocalLink(OfflineMatchHost host, string userId) { this.host = host; LocalUserId = userId; }
            public override bool IsOnline => false;
            public override void Send(long opCode, object payload) => host.inbound.Enqueue((LocalUserId, opCode, Wire.ToJson(payload)));
            public override void Leave() => host.Forfeit(LocalUserId);
            internal void Deliver(long opCode, string json) => Dispatch(opCode, json);
        }

        public DuelAuthority Authority { get; private set; }

        readonly Queue<(string user, long op, string json)> inbound = new Queue<(string, long, string)>();
        readonly Queue<(LocalLink link, long op, string json)> outbound = new Queue<(LocalLink, long, string)>();
        readonly Dictionary<string, LocalLink> links = new Dictionary<string, LocalLink>();
        bool forfeitRequested;
        string forfeitUser;

        public static OfflineMatchHost Create(DuelConfig config, int seed, string arenaId = Arena.ArenaLayouts.DefaultArenaId)
        {
            var host = new GameObject("OfflineMatchHost").AddComponent<OfflineMatchHost>();
            host.Authority = new DuelAuthority(config, host, seed, arenaId);
            return host;
        }

        public LocalLink Connect(PlayerState player, DuelAuthority.Loadout loadout)
        {
            var link = new LocalLink(this, player.UserId);
            links[player.UserId] = link;
            Authority.AddPlayer(player, loadout);
            return link;
        }

        void DuelAuthority.IOutbox.Send(long opCode, object payload, string to, string except)
        {
            string json = Wire.ToJson(payload);
            foreach (var kv in links)
            {
                if (to != null && kv.Key != to) continue;
                if (except != null && kv.Key == except) continue;
                outbound.Enqueue((kv.Value, opCode, json));
            }
        }

        void Forfeit(string userId)
        {
            forfeitRequested = true;
            forfeitUser = userId;
        }

        void Update()
        {
            while (inbound.Count > 0)
            {
                var m = inbound.Dequeue();
                Authority.Handle(m.user, m.op, m.json);
            }
            if (forfeitRequested)
            {
                forfeitRequested = false;
                Authority.Forfeit(forfeitUser);
            }
            Authority.Tick(Time.deltaTime);
            // Deliver after ticking; handlers may enqueue more inbound messages (processed next frame).
            int guard = 256;
            while (outbound.Count > 0 && guard-- > 0)
            {
                var m = outbound.Dequeue();
                m.link.Deliver(m.op, m.json);
            }
        }
    }
}
