using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>A body in a shared room: room-local position (x, z), where it looks (yaw clockwise from +z, pitch down +),
    /// what it shows (<see cref="RoomSync"/> flags), what its hands do (<see cref="RoomActs"/> and its target), the item it
    /// carries (host-filled, -1 none) and the line it says aloud (-1 none).</summary>
    public struct RoomPose
    {
        public float X, Z, Yaw, Pitch;
        public byte Flags;
        public sbyte Say;
        public byte Act, ActTarget;
        public sbyte Carry;
        public Vector2 Pos => new Vector2(X, Z);
    }

    /// <summary>What a body's hands do in a shared room (the animation others see). <see cref="Pocket"/> and <see cref="Erase"/>
    /// are the secret ones: the host forwards them only to a roommate who sees the body at that moment.</summary>
    public static class RoomActs
    {
        public const byte None = 0, Lock = 1, Camera = 2, Write = 3, Wipe = 4, Pocket = 5, Erase = 6, Use = 7, Drink = 8, Feed = 9,
            Throw = 10, Cheer = 11, Monitor = 12, Spin = 13, Brew = 14,
            // Müşteri Teklifi: typing the login at the terminal (E held), taking the commission (R held, secret), ringing the
            // deal bell (E held), writing the claim on the note board (E held; ActTarget = the number), turning a price knob
            Login = 15, Accept = 16, Ring = 17, Claim = 18, Knob = 19,
            // "Elektrik Kesildi": the makas's snip (R held on a colleague in reach; ActTarget = the colleague). Never shown to
            // anybody (nothing is seen in the holder's hands; the host strips it from every pose it forwards)
            Snip = 20;
        public static bool Secret(byte act) { return act == Pocket || act == Erase || act == Accept; }
        /// <summary>An act held on R (the secret ones and the snip).</summary>
        public static bool OnR(byte act) { return Secret(act) || act == Snip; }
    }

    /// <summary>Host noises (<see cref="RoomFx"/>): a 3D sound for the room and something the bots may turn to.</summary>
    public static class RoomNoise
    {
        public const byte Impact = 1, Squeak = 2, Bell = 3, Printer = 4, Vault = 5, LockClick = 6, MachineDing = 7, Swish = 8, Glug = 9,
            Vend = 10, Coffee = 11, Marker = 12, ChairSpin = 13, Foosball = 14, Seal = 15, Pickup = 16, Feed = 17, CameraTurn = 18,
            BundleThud = 19,
            // Müşteri Teklifi: the keyboard, the split-flap board, the deal bell (Arg 1 = a deal, 0 = the client walks out),
            // the client's sigh (patience lost), a paper put on the desk
            Keys = 20, Flap = 21, DealBell = 22, Sigh = 23, Paper = 24,
            // "Elektrik Kesildi": the makas's ÇAT (at the victim, loud: the whole hall hears it; no actor)
            Snip = 25;
    }

    /// <summary>A command from a person to the host (reliable): pick an item up, put it down, throw it, use a spot; print the
    /// client's contract from my open file (Müşteri Teklifi).</summary>
    public static class RoomCmd
    {
        public const byte PickUp = 1, Drop = 2, Throw = 3, Use = 4, Print = 5;
    }

    /// <summary>One movable thing in a shared room (host-owned): bundles 0..14, paper balls 20.., the rubber duck 30; in a
    /// client room the contract 40 and the coffee cup 41 (at <see cref="Home"/> they do not exist yet: not drawn).</summary>
    public sealed class RoomItem
    {
        public byte Id;
        public byte Kind;
        public byte State;
        /// <summary>Who carries it (-1 nobody).</summary>
        public sbyte Carrier = -1;
        /// <summary>Room-local position (y up) and orientation.</summary>
        public Vector3 Pos;
        public float Yaw, Tilt;
        public const byte KindBundle = 0, KindBall = 1, KindDuck = 2, KindContract = 3, KindCoffee = 4;
        /// <summary>At home (vault shelf, basket, its spot; a contract / coffee not made yet), lying or flying free, carried,
        /// in the counting machine, put down on the client's desk.</summary>
        public const byte Home = 0, Free = 1, Carried = 2, Machine = 3, Placed = 4;
        public const int FirstBall = 20, Balls = 6, Duck = 30, Contract = 40, Cup = 41;
    }

    /// <summary>A swivel chair (host-owned 2D physics: pushed by bodies, spun with E).</summary>
    public struct RoomChair
    {
        public Vector2 Pos, Vel;
        public float Yaw, Spin;
    }

    /// <summary>
    /// The host's state of one shared room (docs/V6_SHARED_ROOMS.md): the vault (open, who holds each lock, how far the joint
    /// turn has come), the safe camera (turned away, who is turning it), the items, the chairs and the toys. Sent at 15 Hz to
    /// the room's members (<see cref="RoomSync"/>); the engine's view says what the machine counted and what the board says.
    /// </summary>
    public sealed class RoomState
    {
        public int Key = -1;
        public bool VaultOpen, CameraTurned;
        public sbyte LockL = -1, LockR = -1, CamHolder = -1;
        /// <summary>0..1: the joint turn of both locks (opens at 1) and the camera's turn.</summary>
        public float LockProgress, CamProgress;
        public byte HoopTally;
        /// <summary>Seconds the printer still prints.</summary>
        public float PrinterLeft;
        /// <summary>Client room: the Analist whose client file is open on the terminal (-1 none); seconds the coffee machine
        /// still brews.</summary>
        public sbyte FileOpenBy = -1;
        public float BrewLeft;
        public readonly List<RoomItem> Items = new List<RoomItem>();
        public RoomChair[] Chairs = new RoomChair[0];

        public RoomItem Item(int id) { foreach (var i in Items) if (i.Id == id) return i; return null; }

        public RoomItem CarriedBy(int slot) { foreach (var i in Items) if (i.Carrier == slot && i.State == RoomItem.Carried) return i; return null; }

        public RoomState Copy()
        {
            var s = new RoomState { Key = Key, VaultOpen = VaultOpen, CameraTurned = CameraTurned, LockL = LockL, LockR = LockR, CamHolder = CamHolder,
                LockProgress = LockProgress, CamProgress = CamProgress, HoopTally = HoopTally, PrinterLeft = PrinterLeft, Chairs = (RoomChair[])Chairs.Clone(),
                FileOpenBy = FileOpenBy, BrewLeft = BrewLeft };
            foreach (var i in Items) s.Items.Add(new RoomItem { Id = i.Id, Kind = i.Kind, State = i.State, Carrier = i.Carrier, Pos = i.Pos, Yaw = i.Yaw, Tilt = i.Tilt });
            return s;
        }
    }

    /// <summary>
    /// Shared rooms networking (docs/V6_SHARED_ROOMS.md), in the style of the meeting room's shared gaze:
    /// <list type="bullet">
    /// <item>Poses (unreliable, 15 Hz): each client sends its own pose (client-authoritative; the host checks bounds and
    /// speed, <see cref="HostRooms"/>), the host sends each person their roommates' poses (with the carried item; a secret
    /// act only to those who see it). Clients draw colleagues 0.15 s in the past, interpolated.</item>
    /// <item>Room state (unreliable, 15 Hz, host → the room's members): <see cref="RoomState"/>.</item>
    /// <item>Noises / effects (reliable, host → the room's members): <see cref="RoomFx"/>.</item>
    /// <item>Commands (reliable, client → host): pick up, put down, throw, use.</item>
    /// </list>
    /// Packets: pose = x, z (int16 cm), yaw (uint16), pitch (int8), flags, say, act, act target, carry (12 bytes);
    /// up = [week] + pose; down = [week, n] + n × [slot, pose].
    /// </summary>
    public static class RoomSync
    {
        public const float Interval = 1f / 15f;
        public const byte FlagMoving = 1, FlagWatch = 2;
        const int PoseBytes = 12;
        const float Delay = 0.15f;

        /// <summary>Client → host (set by NetSession): my pose (unreliable), a command (reliable).</summary>
        public static Action<byte[]> Transport, CommandTransport;
        /// <summary>Host noises heard in my room (sound, the -bot body's reaction).</summary>
        public static event Action<RoomFx> FxReceived;

        static RoomPose _local;
        static bool _hasLocal;
        static float _next, _lastSent = -10f;
        static RoomPose _sent;
        static int _week = -1;

        struct Snap { public float T; public RoomPose P; }
        static readonly List<Snap>[] Buffers = new List<Snap>[LineProtocol.MaxPlayers];
        static readonly float[] Seen = new float[LineProtocol.MaxPlayers];

        /// <summary>The latest room state the host sent me (null before the first), and when it came.</summary>
        public static RoomState State { get; private set; }
        public static float StateAt { get; private set; }

        public static void Clear()
        {
            _hasLocal = false;
            State = null;
            for (int i = 0; i < Buffers.Length; i++) { Buffers[i]?.Clear(); Seen[i] = 0f; }
        }

        // ------------------------------------------------------------------ packing: poses

        static void PutI16(byte[] b, int o, float metres)
        {
            short v = (short)Mathf.Clamp(Mathf.RoundToInt(metres * 100f), short.MinValue, short.MaxValue);
            b[o] = (byte)(v & 0xFF); b[o + 1] = (byte)((v >> 8) & 0xFF);
        }

        static float GetI16(byte[] b, int o) { return (short)(b[o] | (b[o + 1] << 8)) / 100f; }

        static void Put(byte[] b, int o, RoomPose p)
        {
            PutI16(b, o, p.X);
            PutI16(b, o + 2, p.Z);
            ushort yaw = (ushort)Mathf.RoundToInt(Mathf.Repeat(p.Yaw, 360f) / 360f * 65535f);
            b[o + 4] = (byte)(yaw & 0xFF); b[o + 5] = (byte)(yaw >> 8);
            b[o + 6] = unchecked((byte)(sbyte)Mathf.Clamp(Mathf.RoundToInt(p.Pitch), -89, 89));
            b[o + 7] = p.Flags;
            b[o + 8] = unchecked((byte)p.Say);
            b[o + 9] = p.Act;
            b[o + 10] = p.ActTarget;
            b[o + 11] = unchecked((byte)p.Carry);
        }

        static RoomPose Get(byte[] b, int o)
        {
            int yaw = b[o + 4] | (b[o + 5] << 8);
            float y = yaw / 65535f * 360f;
            if (y > 180f) y -= 360f;
            return new RoomPose
            {
                X = GetI16(b, o), Z = GetI16(b, o + 2), Yaw = y, Pitch = unchecked((sbyte)b[o + 6]), Flags = b[o + 7], Say = unchecked((sbyte)b[o + 8]),
                Act = b[o + 9], ActTarget = b[o + 10], Carry = unchecked((sbyte)b[o + 11]),
            };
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

        // ------------------------------------------------------------------ packing: room state

        const int ItemBytes = 11, ChairBytes = 6;

        public static byte[] PackState(int week, RoomState s)
        {
            var b = new byte[16 + s.Items.Count * ItemBytes + 1 + s.Chairs.Length * ChairBytes + 2];
            b[0] = (byte)(week & 0xFF);
            b[1] = (byte)s.Key;
            b[2] = (byte)((s.VaultOpen ? 1 : 0) | (s.CameraTurned ? 2 : 0));
            b[3] = unchecked((byte)s.LockL);
            b[4] = unchecked((byte)s.LockR);
            b[5] = unchecked((byte)s.CamHolder);
            b[6] = (byte)Mathf.RoundToInt(Mathf.Clamp01(s.LockProgress) * 255f);
            b[7] = (byte)Mathf.RoundToInt(Mathf.Clamp01(s.CamProgress) * 255f);
            b[8] = s.HoopTally;
            b[9] = (byte)Mathf.Clamp(Mathf.RoundToInt(s.PrinterLeft * 10f), 0, 255);
            b[10] = (byte)s.Items.Count;
            int o = 11;
            foreach (var i in s.Items)
            {
                b[o] = i.Id; b[o + 1] = i.Kind; b[o + 2] = i.State; b[o + 3] = unchecked((byte)i.Carrier);
                PutI16(b, o + 4, i.Pos.x); PutI16(b, o + 6, i.Pos.y); PutI16(b, o + 8, i.Pos.z);
                b[o + 10] = (byte)Mathf.RoundToInt(Mathf.Repeat(i.Yaw, 360f) / 360f * 255f);
                o += ItemBytes;
            }
            b[o++] = (byte)s.Chairs.Length;
            foreach (var c in s.Chairs)
            {
                PutI16(b, o, c.Pos.x); PutI16(b, o + 2, c.Pos.y);
                ushort yaw = (ushort)Mathf.RoundToInt(Mathf.Repeat(c.Yaw, 360f) / 360f * 65535f);
                b[o + 4] = (byte)(yaw & 0xFF); b[o + 5] = (byte)(yaw >> 8);
                o += ChairBytes;
            }
            // (client room)
            b[o] = unchecked((byte)s.FileOpenBy);
            b[o + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(s.BrewLeft * 10f), 0, 255);
            return b;
        }

        public static RoomState UnpackState(byte[] b)
        {
            if (b == null || b.Length < 12) return null;
            var s = new RoomState
            {
                Key = b[1], VaultOpen = (b[2] & 1) != 0, CameraTurned = (b[2] & 2) != 0, LockL = unchecked((sbyte)b[3]), LockR = unchecked((sbyte)b[4]),
                CamHolder = unchecked((sbyte)b[5]), LockProgress = b[6] / 255f, CamProgress = b[7] / 255f, HoopTally = b[8], PrinterLeft = b[9] / 10f,
            };
            int n = b[10], o = 11;
            if (b.Length < o + n * ItemBytes + 1) return null;
            for (int k = 0; k < n; k++)
            {
                s.Items.Add(new RoomItem
                {
                    Id = b[o], Kind = b[o + 1], State = b[o + 2], Carrier = unchecked((sbyte)b[o + 3]),
                    Pos = new Vector3(GetI16(b, o + 4), GetI16(b, o + 6), GetI16(b, o + 8)), Yaw = b[o + 10] / 255f * 360f,
                });
                o += ItemBytes;
            }
            int c = b[o++];
            if (b.Length < o + c * ChairBytes) return null;
            s.Chairs = new RoomChair[c];
            for (int k = 0; k < c; k++)
            {
                s.Chairs[k] = new RoomChair { Pos = new Vector2(GetI16(b, o), GetI16(b, o + 2)), Yaw = (b[o + 4] | (b[o + 5] << 8)) / 65535f * 360f };
                o += ChairBytes;
            }
            if (b.Length >= o + 2) { s.FileOpenBy = unchecked((sbyte)b[o]); s.BrewLeft = b[o + 1] / 10f; }
            return s;
        }

        // ------------------------------------------------------------------ client

        /// <summary>My own pose this frame (RoomsPresenter, the shared room only).</summary>
        public static void SetLocal(int week, RoomPose p) { _local = p; _hasLocal = true; _week = week; }

        public static bool TryGetLocal(out RoomPose p) { p = _local; return _hasLocal; }

        /// <summary>Sends my pose at 15 Hz (when it changed, or every half second; a running act at the full rate: the host
        /// times holds from it).</summary>
        public static void TickLocal()
        {
            if (Transport == null || !_hasLocal) return;
            float now = Time.unscaledTime;
            if (now < _next) return;
            _next = now + Interval;
            bool same = Mathf.Abs(_local.X - _sent.X) < 0.01f && Mathf.Abs(_local.Z - _sent.Z) < 0.01f && Mathf.Abs(Mathf.DeltaAngle(_local.Yaw, _sent.Yaw)) < 1f
                        && Mathf.Abs(_local.Pitch - _sent.Pitch) < 1f && _local.Flags == _sent.Flags && _local.Say == _sent.Say && _local.Act == _sent.Act
                        && _local.ActTarget == _sent.ActTarget;
            if (same && now - _lastSent < 0.5f && _local.Act == RoomActs.None) return;
            _sent = _local;
            _lastSent = now;
            try { Transport(PackUp(_week, _local)); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>Leaving the room: nothing more is sent until the next one.</summary>
        public static void StopLocal() { _hasLocal = false; }

        /// <summary>A command to the host (pick up / put down / throw / use).</summary>
        public static void SendCommand(byte cmd, int arg, Vector3 point, float yaw, float pitch)
        {
            if (CommandTransport == null) return;
            var b = new byte[11];
            b[0] = (byte)(_week & 0xFF);
            b[1] = cmd;
            b[2] = unchecked((byte)arg);
            PutI16(b, 3, point.x); PutI16(b, 5, point.y); PutI16(b, 7, point.z);
            b[9] = (byte)Mathf.RoundToInt(Mathf.Repeat(yaw, 360f) / 360f * 255f);
            b[10] = unchecked((byte)(sbyte)Mathf.Clamp(Mathf.RoundToInt(pitch), -89, 89));
            try { CommandTransport(b); }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static bool UnpackCommand(byte[] b, out int week, out byte cmd, out int arg, out Vector3 point, out float yaw, out float pitch)
        {
            week = -1; cmd = 0; arg = -1; point = default; yaw = pitch = 0f;
            if (b == null || b.Length < 11) return false;
            week = b[0]; cmd = b[1]; arg = b[2];
            point = new Vector3(GetI16(b, 3), GetI16(b, 5), GetI16(b, 7));
            yaw = b[9] / 255f * 360f;
            pitch = unchecked((sbyte)b[10]);
            return true;
        }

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
                if (list.Count > 16) list.RemoveAt(0);
                Seen[slot] = now;
            }
        }

        /// <summary>Host packet: my room's state.</summary>
        public static void ApplyState(byte[] b)
        {
            var s = UnpackState(b);
            if (s == null) return;
            State = s;
            StateAt = Time.unscaledTime;
        }

        /// <summary>Host packet: a noise in my room.</summary>
        public static void ApplyFx(byte[] b)
        {
            var fx = RoomFx.Unpack(b);
            if (fx.Kind == 0) return;
            try { FxReceived?.Invoke(fx); }
            catch (Exception e) { Debug.LogException(e); }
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

        /// <summary>A UI mock: the room's state as if the host had sent it.</summary>
        public static void SetMockState(RoomState s) { State = s; StateAt = Time.unscaledTime + 3600f; }

        /// <summary>A colleague's pose 0.15 s ago, interpolated; false when nothing arrived for 3 s.</summary>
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

    /// <summary>A noise / effect in a shared room (host → the room's members, reliable): kind (<see cref="RoomNoise"/>), where
    /// (room-local), how loud (0..1: heard within loudness × <see cref="HearRange"/> m), who made it, a detail.</summary>
    public struct RoomFx
    {
        public byte Kind;
        public int Key;
        public Vector3 Pos;
        public float Loudness;
        public int Actor;
        public byte Arg;
        public const float HearRange = 14f;

        public byte[] Pack(int week)
        {
            var b = new byte[12];
            b[0] = (byte)(week & 0xFF);
            b[1] = (byte)Key;
            b[2] = Kind;
            short x = (short)Mathf.Clamp(Mathf.RoundToInt(Pos.x * 100f), short.MinValue, short.MaxValue);
            short y = (short)Mathf.Clamp(Mathf.RoundToInt(Pos.y * 100f), short.MinValue, short.MaxValue);
            short z = (short)Mathf.Clamp(Mathf.RoundToInt(Pos.z * 100f), short.MinValue, short.MaxValue);
            b[3] = (byte)(x & 0xFF); b[4] = (byte)((x >> 8) & 0xFF);
            b[5] = (byte)(y & 0xFF); b[6] = (byte)((y >> 8) & 0xFF);
            b[7] = (byte)(z & 0xFF); b[8] = (byte)((z >> 8) & 0xFF);
            b[9] = (byte)Mathf.RoundToInt(Mathf.Clamp01(Loudness) * 255f);
            b[10] = unchecked((byte)(sbyte)Actor);
            b[11] = Arg;
            return b;
        }

        public static RoomFx Unpack(byte[] b)
        {
            if (b == null || b.Length < 12) return default;
            return new RoomFx
            {
                Key = b[1], Kind = b[2],
                Pos = new Vector3((short)(b[3] | (b[4] << 8)) / 100f, (short)(b[5] | (b[6] << 8)) / 100f, (short)(b[7] | (b[8] << 8)) / 100f),
                Loudness = b[9] / 255f, Actor = unchecked((sbyte)b[10]), Arg = b[11],
            };
        }
    }
}
