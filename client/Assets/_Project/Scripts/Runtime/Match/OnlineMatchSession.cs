using System;
using System.Text;
using System.Threading.Tasks;
using Nakama;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Match
{
    /// <summary>Match link over a Nakama realtime socket. Events arrive on the Unity main thread.</summary>
    public sealed class OnlineMatchSession : MatchSession
    {
        ISocket socket;
        public string MatchId { get; }
        bool left;

        public override bool IsOnline => true;

        public OnlineMatchSession(ISocket socket, string matchId, string userId)
        {
            this.socket = socket;
            MatchId = matchId;
            LocalUserId = userId;
            socket.ReceivedMatchState += OnMatchState;
        }

        /// <summary>Swap in a fresh socket after a reconnect and rejoin; the server replies with a full STATE_SYNC.</summary>
        public async Task<bool> RebindAsync(ISocket newSocket)
        {
            if (left) return false;
            socket.ReceivedMatchState -= OnMatchState;
            socket = newSocket;
            socket.ReceivedMatchState += OnMatchState;
            try
            {
                await socket.JoinMatchAsync(MatchId);
                RaiseConnection("restored");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SniperDuel] Rejoin failed: " + e.Message);
                return false;
            }
        }

        internal void NotifyConnectionLost() => RaiseConnection("lost");
        internal void NotifyConnectionFailed() => RaiseConnection("failed");

        void OnMatchState(IMatchState state)
        {
            if (state.MatchId != MatchId) return;
            Dispatch(state.OpCode, Encoding.UTF8.GetString(state.State));
        }

        public override async void Send(long opCode, object payload)
        {
            if (left || socket == null || !socket.IsConnected) return;
            try { await socket.SendMatchStateAsync(MatchId, opCode, Wire.ToJson(payload)); }
            catch (Exception e) { Debug.LogWarning($"[SniperDuel] Send op {opCode} failed: {e.Message}"); }
        }

        public override async void Leave()
        {
            if (left) return;
            left = true;
            socket.ReceivedMatchState -= OnMatchState;
            try { if (socket.IsConnected) await socket.LeaveMatchAsync(MatchId); }
            catch (Exception e) { Debug.LogWarning("[SniperDuel] Leave failed: " + e.Message); }
        }
    }
}
