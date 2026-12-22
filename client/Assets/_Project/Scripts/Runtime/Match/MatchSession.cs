using System;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Match
{
    /// <summary>
    /// A client's link to a match authority (Nakama online, or the local practice host). Incoming JSON is
    /// decoded into typed events so gameplay never touches transport details.
    /// </summary>
    public abstract class MatchSession
    {
        public string LocalUserId { get; protected set; }
        public abstract bool IsOnline { get; }

        public event Action<StateSyncMsg> StateSync;
        public event Action<PlayerMoveMsg> PlayerMove;
        public event Action<AimUpdateMsg> AimUpdate;
        public event Action<ShotResultMsg> ShotResult;
        public event Action<WallImpactMsg> WallImpact;
        public event Action<BarrelExplodeMsg> BarrelExplode;
        public event Action<ChunkTransformMsg> ChunkTransform;
        public event Action<ChunkTransformMsg> ChunkSettled;
        public event Action<TurnTimeoutMsg> TurnTimeout;
        public event Action<MatchOverMsg> MatchOver;
        public event Action<BotShotMsg> BotShot;
        public event Action<GadgetEventMsg> Gadget;
        public event Action<PropStateMsg> PropState;
        public event Action<string> ConnectionChanged; // "lost" | "restored" | "failed"

        public abstract void Send(long opCode, object payload);
        public abstract void Leave();

        protected void RaiseConnection(string status) => ConnectionChanged?.Invoke(status);

        protected void Dispatch(long opCode, string json)
        {
            try
            {
                switch (opCode)
                {
                    case OpCodes.StateSync: StateSync?.Invoke(Wire.FromJson<StateSyncMsg>(json)); break;
                    case OpCodes.PlayerMove: PlayerMove?.Invoke(Wire.FromJson<PlayerMoveMsg>(json)); break;
                    case OpCodes.AimUpdate: AimUpdate?.Invoke(Wire.FromJson<AimUpdateMsg>(json)); break;
                    case OpCodes.ShotResult: ShotResult?.Invoke(Wire.FromJson<ShotResultMsg>(json)); break;
                    case OpCodes.WallImpact: WallImpact?.Invoke(Wire.FromJson<WallImpactMsg>(json)); break;
                    case OpCodes.BarrelExplode: BarrelExplode?.Invoke(Wire.FromJson<BarrelExplodeMsg>(json)); break;
                    case OpCodes.ChunkTransform: ChunkTransform?.Invoke(Wire.FromJson<ChunkTransformMsg>(json)); break;
                    case OpCodes.ChunkSettled: ChunkSettled?.Invoke(Wire.FromJson<ChunkTransformMsg>(json)); break;
                    case OpCodes.TurnTimeout: TurnTimeout?.Invoke(Wire.FromJson<TurnTimeoutMsg>(json)); break;
                    case OpCodes.MatchOver: MatchOver?.Invoke(Wire.FromJson<MatchOverMsg>(json)); break;
                    case OpCodes.BotShot: BotShot?.Invoke(Wire.FromJson<BotShotMsg>(json)); break;
                    case OpCodes.GadgetEvent: Gadget?.Invoke(Wire.FromJson<GadgetEventMsg>(json)); break;
                    case OpCodes.PropState: PropState?.Invoke(Wire.FromJson<PropStateMsg>(json)); break;
                    default: Debug.LogWarning($"[SniperDuel] Unknown op code {opCode}"); break;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[SniperDuel] Failed to handle op {opCode}: {e}\n{json}");
            }
        }
    }
}
