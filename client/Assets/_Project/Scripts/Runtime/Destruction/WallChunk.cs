using System;
using SniperDuel.App;
using SniperDuel.Destruction;
using SniperDuel.Protocol;
using UnityEngine;

namespace SniperDuel.Gameplay
{
    /// <summary>
    /// A detached piece of wall. The chunk-authority client simulates it with a dynamic Rigidbody and streams
    /// CHUNK_TRANSFORM; other clients interpolate. Once CHUNK_SETTLED arrives it is frozen as permanent cover.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(Rigidbody))]
    public sealed class WallChunk : MonoBehaviour
    {
        public enum Mode { Idle, Simulated, Remote, Settled }

        const float SendInterval = 1f / 12f;     // 12 Hz
        const float SettleLinear = 0.06f;
        const float SettleAngular = 0.08f;
        const float SettleHold = 0.35f;
        const float MaxSimTime = 2.5f;

        public string ChunkId { get; private set; }
        public string WallId { get; private set; }
        public Mode CurrentMode { get; private set; } = Mode.Idle;

        Rigidbody body;
        float simTime, stillTime, sendTimer;
        Vector3 targetPos;
        Quaternion targetRot;
        Action<ChunkTransformMsg> onTransform, onSettled;

        public static WallChunk Create(string chunkId, DestructibleWall wall, WallGrid grid, Material material)
        {
            var go = new GameObject("Chunk_" + chunkId);
            go.layer = Layers.Chunk;
            go.tag = "Chunk";
            go.transform.SetParent(wall.transform.parent, false);
            go.transform.SetPositionAndRotation(wall.transform.position, wall.transform.rotation);
            var chunk = go.AddComponent<WallChunk>(); // RequireComponent adds MeshFilter/MeshRenderer/Rigidbody

            var buffers = new MeshBuffers();
            MarchingSquaresMesher.Build(grid, wall.Spec.Thickness, -grid.WidthMeters * 0.5f, buffers, 1f);
            var mesh = new Mesh { name = "ChunkMesh_" + chunkId };
            buffers.ApplyTo(mesh);
            mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;

            var col = go.AddComponent<MeshCollider>();
            col.sharedMesh = mesh;
            col.convex = true;

            go.AddComponent<Clatter>();
            chunk.ChunkId = chunkId;
            chunk.WallId = wall.WallId;
            chunk.body = go.GetComponent<Rigidbody>();
            float volume = grid.SolidCount * grid.CellSize * grid.CellSize * wall.Spec.Thickness;
            chunk.body.mass = Mathf.Clamp(volume * 1800f, 15f, 600f);
            chunk.body.interpolation = RigidbodyInterpolation.Interpolate;
            chunk.body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            chunk.body.isKinematic = true;
            chunk.targetPos = go.transform.position;
            chunk.targetRot = go.transform.rotation;
            return chunk;
        }

        /// <summary>This client owns the physics for the chunk.</summary>
        public void BeginSimulated(Action<ChunkTransformMsg> sendTransform, Action<ChunkTransformMsg> sendSettled, Vector3 nudge)
        {
            if (CurrentMode == Mode.Settled) return;
            CurrentMode = Mode.Simulated;
            onTransform = sendTransform;
            onSettled = sendSettled;
            body.isKinematic = false;
            body.WakeUp();
            if (nudge != Vector3.zero) body.AddForce(nudge, ForceMode.VelocityChange);
            simTime = stillTime = sendTimer = 0f;
        }

        /// <summary>Another client owns the physics; interpolate toward received transforms.</summary>
        public void BeginRemote()
        {
            if (CurrentMode == Mode.Settled) return;
            CurrentMode = Mode.Remote;
            body.isKinematic = true;
        }

        public void ApplyRemote(ChunkTransformMsg msg)
        {
            if (CurrentMode == Mode.Settled || CurrentMode == Mode.Simulated) return;
            CurrentMode = Mode.Remote;
            targetPos = ToVector(msg.Pos);
            targetRot = ToQuaternion(msg.Rot);
        }

        /// <summary>Authoritative final pose: snap and freeze as permanent cover.</summary>
        public void Settle(ChunkTransformMsg msg)
        {
            CurrentMode = Mode.Settled;
            body.isKinematic = true;
            transform.SetPositionAndRotation(ToVector(msg.Pos), ToQuaternion(msg.Rot));
            onTransform = onSettled = null;
        }

        void FixedUpdate()
        {
            if (CurrentMode != Mode.Simulated) return;
            simTime += Time.fixedDeltaTime;
            sendTimer += Time.fixedDeltaTime;
            bool still = body.linearVelocity.sqrMagnitude < SettleLinear * SettleLinear && body.angularVelocity.sqrMagnitude < SettleAngular * SettleAngular;
            stillTime = still ? stillTime + Time.fixedDeltaTime : 0f;

            if (transform.position.y < -5f) // fell through the world: park it
                transform.position = new Vector3(transform.position.x, 0.2f, transform.position.z);

            if (stillTime >= SettleHold || simTime >= MaxSimTime)
            {
                body.isKinematic = true;
                var msg = Snapshot();
                var cb = onSettled;
                CurrentMode = Mode.Idle; // wait for authoritative CHUNK_SETTLED
                cb?.Invoke(msg);
                return;
            }
            if (sendTimer >= SendInterval)
            {
                sendTimer = 0f;
                onTransform?.Invoke(Snapshot());
            }
        }

        void Update()
        {
            if (CurrentMode != Mode.Remote) return;
            float t = 1f - Mathf.Exp(-14f * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPos, t), Quaternion.Slerp(transform.rotation, targetRot, t));
        }

        public ChunkTransformMsg Snapshot()
        {
            var p = transform.position;
            var r = transform.rotation;
            return new ChunkTransformMsg
            {
                ChunkId = ChunkId,
                WallId = WallId,
                Pos = new[] { Round(p.x), Round(p.y), Round(p.z) },
                Rot = new[] { Round(r.x, 10000f), Round(r.y, 10000f), Round(r.z, 10000f), Round(r.w, 10000f) },
            };
        }

        static float Round(float v, float scale = 1000f) => Mathf.Round(v * scale) / scale;
        public static Vector3 ToVector(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.zero;
        public static Quaternion ToQuaternion(float[] a)
        {
            if (a == null || a.Length < 4) return Quaternion.identity;
            var q = new Quaternion(a[0], a[1], a[2], a[3]);
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m > 0.0001f ? new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m) : Quaternion.identity;
        }
    }
}
