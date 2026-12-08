using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>A body in a shared room: room-local position (x, z), where it looks (yaw clockwise from +z, pitch down +),
    /// what the body shows (<see cref="RoomSync"/> flags) and the line it says aloud (-1 none).</summary>
    public struct RoomPose
    {
        public float X, Z, Yaw, Pitch;
        public byte Flags;
        public sbyte Say;
        public Vector2 Pos => new Vector2(X, Z);
    }

    /// <summary>
    /// Shared rooms (docs/V6_SHARED_ROOMS.md): networked walking in the style of the meeting room's shared gaze
    /// (<see cref="MeetingGaze"/>, same 8 Hz, unreliable, sent when it changed or once a second). Each client sends its own
    /// pose (client-authoritative); the host checks it (inside the room, no faster than a brisk walk: <see cref="HostRooms"/>),
    /// adds its bots' bodies and sends each person only their roommates' poses (one packet per room member). Clients
    /// draw the colleagues 0.2 s in the past, interpolated between packets. A pocket hold's flag is forwarded only to a
    /// roommate who sees the thief at that moment (what you see is what you saw).
    /// Packets: up = [week, x, z (int16 cm), yaw (uint16), pitch (int8), flags, say]; down = [week, n] + n × [slot, the same].
    /// </summary>
    public static class RoomSync
    {
        public const float Interval = MeetingGaze.Interval;
        public const byte FlagMoving = 1, FlagHold = 2, FlagBill = 4, FlagWatch = 8, FlagSeal = 16;
        const int PoseBytes = 9;
        const float Delay = 0.2f;

        /// <summary>Client → host (set by NetSession).</summary>
        public static Action<byte[]> Transport;

        static RoomPose _local;
        static bool _hasLocal;
        static float _next, _lastSent = -10f;
        static RoomPose _sent;
        static int _week = -1;

        struct Snap { public float T; public RoomPose P; }
        static readonly List<Snap>[] Buffers = new List<Snap>[LineProtocol.MaxPlayers];
        static readonly float[] Seen = new float[LineProtocol.MaxPlayers];

        public static void Clear()
        {
            _hasLocal = false;
            for (int i = 0; i < Buffers.Length; i++) { Buffers[i]?.Clear(); Seen[i] = 0f; }
        }

        // ------------------------------------------------------------------ packing

        static void Put(byte[] b, int o, RoomPose p)
        {
            short x = (short)Mathf.Clamp(Mathf.RoundToInt(p.X * 100f), short.MinValue, short.MaxValue);
            short z = (short)Mathf.Clamp(Mathf.RoundToInt(p.Z * 100f), short.MinValue, short.MaxValue);
            ushort yaw = (ushort)Mathf.RoundToInt(Mathf.Repeat(p.Yaw, 360f) / 360f * 65535f);
            b[o] = (byte)(x & 0xFF); b[o + 1] = (byte)((x >> 8) & 0xFF);
            b[o + 2] = (byte)(z & 0xFF); b[o + 3] = (byte)((z >> 8) & 0xFF);
            b[o + 4] = (byte)(yaw & 0xFF); b[o + 5] = (byte)(yaw >> 8);
            b[o + 6] = unchecked((byte)(sbyte)Mathf.Clamp(Mathf.RoundToInt(p.Pitch), -89, 89));
            b[o + 7] = p.Flags;
            b[o + 8] = unchecked((byte)p.Say);
        }

        static RoomPose Get(byte[] b, int o)
        {
            short x = (short)(b[o] | (b[o + 1] << 8)), z = (short)(b[o + 2] | (b[o + 3] << 8));
            int yaw = b[o + 4] | (b[o + 5] << 8);
            float y = yaw / 65535f * 360f;
            if (y > 180f) y -= 360f;
            return new RoomPose { X = x / 100f, Z = z / 100f, Yaw = y, Pitch = unchecked((sbyte)b[o + 6]), Flags = b[o + 7], Say = unchecked((sbyte)b[o + 8]) };
        }

        public static byte[] PackUp(int week, RoomPose p)
        {
            var b = new byte[1 + PoseBytes];
            b[0] = (byte)(week & 0xFF);
            Put(b, 1, p);
            return b;
        }

        public static bool UnpackUp(byte[] b, out int week, out RoomPose p)
        {
            week = -1; p = default;
            if (b == null || b.Length < 1 + PoseBytes) return false;
            week = b[0];
            p = Get(b, 1);
            return !float.IsNaN(p.X) && !float.IsNaN(p.Z);
        }

        public static byte[] PackDown(int week, List<int> slots, List<RoomPose> poses)
        {
            var b = new byte[2 + slots.Count * (1 + PoseBytes)];
            b[0] = (byte)(week & 0xFF);
            b[1] = (byte)slots.Count;
            for (int i = 0; i < slots.Count; i++)
            {
                int o = 2 + i * (1 + PoseBytes);
                b[o] = (byte)slots[i];
                Put(b, o + 1, poses[i]);
            }
            return b;
        }

        // ------------------------------------------------------------------ client

        /// <summary>My own pose this frame (RoomsPresenter, the shared room only).</summary>
        public static void SetLocal(int week, RoomPose p) { _local = p; _hasLocal = true; _week = week; }

        public static bool TryGetLocal(out RoomPose p) { p = _local; return _hasLocal; }

        /// <summary>Sends my pose at 8 Hz (when it changed, or once a second).</summary>
        public static void TickLocal()
        {
            if (Transport == null || !_hasLocal) return;
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + Interval;
            bool same = Mathf.Abs(_local.X - _sent.X) < 0.01f && Mathf.Abs(_local.Z - _sent.Z) < 0.01f && Mathf.Abs(Mathf.DeltaAngle(_local.Yaw, _sent.Yaw)) < 1f
                        && Mathf.Abs(_local.Pitch - _sent.Pitch) < 1f && _local.Flags == _sent.Flags && _local.Say == _sent.Say;
            // (a pocket's hold goes out at the full rate: the host times it, and a lost packet must not shorten it)
            if (same && now - _lastSent < 1f && (_local.Flags & FlagHold) == 0) return;
            _sent = _local;
            _lastSent = now;
            try { Transport(PackUp(_week, _local)); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Leaving the room: nothing more is sent until the next one.</summary>
        public static void StopLocal() { _hasLocal = false; }

        /// <summary>Host packet: my roommates' poses.</summary>
        public static void Apply(byte[] b)
        {
            if (b == null || b.Length < 2) return;
            int n = b[1];
            if (b.Length < 2 + n * (1 + PoseBytes)) return;
            float now = Time.unscaledTime;
            for (int i = 0; i < n; i++)
            {
                int o = 2 + i * (1 + PoseBytes);
                int slot = b[o];
                if (slot < 0 || slot >= Buffers.Length) continue;
                var list = Buffers[slot] ?? (Buffers[slot] = new List<Snap>());
                list.Add(new Snap { T = now, P = Get(b, o + 1) });
                if (list.Count > 12) list.RemoveAt(0);
                Seen[slot] = now;
            }
        }

        /// <summary>A UI mock / a screenshot: a colleague standing still.</summary>
        public static void SetMock(int slot, RoomPose p)
        {
            if (slot < 0 || slot >= Buffers.Length) return;
            var list = Buffers[slot] ?? (Buffers[slot] = new List<Snap>());
            list.Clear();
            list.Add(new Snap { T = Time.unscaledTime + 3600f, P = p });
            Seen[slot] = Time.unscaledTime + 3600f;
        }

        /// <summary>A colleague's pose 0.2 s ago, interpolated; false when nothing arrived for 3 s.</summary>
        public static bool TryGet(int slot, out RoomPose p)
        {
            p = default;
            if (slot < 0 || slot >= Buffers.Length) return false;
            var list = Buffers[slot];
            float now = Time.unscaledTime;
            if (list == null || list.Count == 0 || now - Seen[slot] > 3f) return false;
            float t = now - Delay;
            if (list.Count == 1 || t <= list[0].T) { p = list[0].P; return true; }
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i].T > t) continue;
                if (i == list.Count - 1) { p = list[i].P; return true; }
                var a = list[i]; var b = list[i + 1];
                float k = Mathf.Clamp01((t - a.T) / Mathf.Max(1e-3f, b.T - a.T));
                p = b.P;
                p.X = Mathf.Lerp(a.P.X, b.P.X, k);
                p.Z = Mathf.Lerp(a.P.Z, b.P.Z, k);
                p.Yaw = a.P.Yaw + Mathf.DeltaAngle(a.P.Yaw, b.P.Yaw) * k;
                p.Pitch = Mathf.Lerp(a.P.Pitch, b.P.Pitch, k);
                return true;
            }
            p = list[0].P;
            return true;
        }
    }

    /// <summary>
    /// A bot's body in a shared room (the host's bots and the -bot test players): walks from the door to its station at a
    /// walking pace, faces the counter while it counts, turns to its partner while its <see cref="LineBot"/> watches, and
    /// shows the bill and pocket animations. Its sense goes back to the bot: at the station, seen by a roommate.
    /// </summary>
    public sealed class RoomBody
    {
        public RoomPose Pose;
        public bool AtStation;
        int _key = -1;
        float _billUntil;

        public void Reset() { _key = -1; }

        public void Tick(CountRoom room, int key, int station, LineBot bot, double hostNow, float now, float dt, Vector2? watchTarget)
        {
            if (room == null || station < 0 || station >= room.Stations.Count) return;
            var st = room.Stations[station];
            if (_key != key)
            {
                _key = key;
                Pose = new RoomPose { X = room.Spawn.x + 0.25f * station, Z = room.Spawn.y, Yaw = 0f, Pitch = 8f, Say = -1 };
            }
            Vector2 pos = Pose.Pos;
            Vector2 to = st.Stand - pos;
            byte flags = 0;
            float yaw = Pose.Yaw, pitch = Pose.Pitch;
            if (to.magnitude > 0.06f)
            {
                Vector2 step = to.normalized * Mathf.Min(to.magnitude, 1.35f * dt);
                pos = room.Resolve(pos + step);
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(to.x, to.y) * Mathf.Rad2Deg, 360f * dt);
                pitch = Mathf.MoveTowards(pitch, 6f, 60f * dt);
                flags |= RoomSync.FlagMoving;
                AtStation = false;
            }
            else
            {
                AtStation = true;
                bool watch = bot != null && bot.CountWatching(hostNow) && watchTarget.HasValue;
                float wantYaw = watch ? Mathf.Atan2(watchTarget.Value.x - pos.x, watchTarget.Value.y - pos.y) * Mathf.Rad2Deg : st.Yaw;
                float wantPitch = watch ? 6f : 38f;
                yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, 220f * dt);
                pitch = Mathf.MoveTowards(pitch, wantPitch, 90f * dt);
                if (watch) flags |= RoomSync.FlagWatch;
            }
            if (bot != null && bot.CountHolding) flags |= RoomSync.FlagHold;
            if (now < _billUntil) flags |= RoomSync.FlagBill;
            Pose.X = pos.x; Pose.Z = pos.y; Pose.Yaw = yaw; Pose.Pitch = pitch; Pose.Flags = flags;
            Pose.Say = bot != null ? (sbyte)bot.CountSay(hostNow) : (sbyte)-1;
        }

        /// <summary>The bot put a bill into the envelope: the reach animation.</summary>
        public void Bill(float now, float seconds) { _billUntil = now + seconds; }
    }
}
