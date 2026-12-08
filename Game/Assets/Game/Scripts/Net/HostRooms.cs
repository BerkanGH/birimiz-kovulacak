using System;
using System.Collections.Generic;
using System.Globalization;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Host side of the shared rooms (docs/V6_SHARED_ROOMS.md) while Kasa Sayımı plays (its TaskPlay and TaskReveal):
    /// the rooms (a group's room key is its lowest seat), everyone's pose (people: their own, checked here; the host's
    /// bots: a <see cref="RoomBody"/>), the bots' sense (at the station, seen by a roommate), the roommates' poses sent to
    /// each person at 8 Hz, and "who saw what": while a pocket's hold runs, every roommate who sees the thief
    /// (<see cref="CountRoom.Sees"/>) is noted, and when the pocket is accepted each of them is reported to the engine
    /// (<see cref="ILineEngine.ReportSeen"/>, host-only). The witnesses are written to the log only at the results.
    /// </summary>
    public sealed class HostRooms
    {
        const int N = LineProtocol.MaxPlayers;
        const float MaxSpeed = 3.2f;

        readonly RoomPose[] _pose = new RoomPose[N];
        readonly bool[] _has = new bool[N];
        readonly float[] _poseAt = new float[N];
        readonly double[] _holdSince = new double[N], _holdLast = new double[N], _pocketAt = new double[N];
        readonly HashSet<int>[] _pocketSeen = new HashSet<int>[N];
        /// <summary>Seconds after a pocket in which a roommate who turns and sees the thief still counts: their screen shows
        /// the colleague 0.2 s late, so the hand they see going to the pocket must not slip away on the host's clock.</summary>
        const double PocketGrace = 0.35;
        readonly HashSet<int>[] _holdSeen = new HashSet<int>[N];
        readonly RoomBody[] _bodies = new RoomBody[N];
        readonly int[] _key = new int[N], _station = new int[N];
        readonly List<int>[] _rooms = new List<int>[N];
        readonly List<string> _log = new List<string>();
        int _week = -1, _task = -1;
        float _next;
        bool _active;
        LineConfig _config;

        public HostRooms()
        {
            for (int i = 0; i < N; i++) { _holdSeen[i] = new HashSet<int>(); _pocketSeen[i] = new HashSet<int>(); _key[i] = _station[i] = -1; _holdSince[i] = -1; _pocketAt[i] = double.NegativeInfinity; }
        }

        /// <summary>Kasa Sayımı is being played in the rooms right now.</summary>
        public bool Active => _active;
        public int KeyOf(int slot) { return slot >= 0 && slot < N ? _key[slot] : -1; }

        public void Reset()
        {
            _active = false;
            _week = _task = -1;
            _log.Clear();
            for (int i = 0; i < N; i++) { _has[i] = false; _key[i] = _station[i] = -1; _holdSince[i] = -1; _holdSeen[i].Clear(); _pocketSeen[i].Clear(); _pocketAt[i] = double.NegativeInfinity; _bodies[i]?.Reset(); _rooms[i] = null; }
        }

        static bool CountPhase(ILineEngine e, out LineView v0)
        {
            v0 = null;
            return e != null && (e.Phase == LinePhase.TaskPlay || e.Phase == LinePhase.TaskReveal);
        }

        /// <summary>Learns the groups when Kasa Sayımı starts (every seat's own view names its group).</summary>
        void Refresh(ILineEngine e, HostLineController.Slot[] slots, double now)
        {
            LineView v0;
            if (!CountPhase(e, out v0)) { _active = false; return; }
            int first = -1;
            foreach (var p in e.Setup.Players) { first = p.Id; break; }
            if (first < 0) { _active = false; return; }
            var v = e.BuildView(first, now);
            if (v.Task == null || v.Task.Kind != TaskKind.CashCount) { _active = false; return; }
            _config = e.Config;
            if (_active && _week == v.WeekId && _task == v.Task.Number) return;
            _week = v.WeekId; _task = v.Task.Number;
            for (int i = 0; i < N; i++) { _key[i] = _station[i] = -1; _rooms[i] = null; _has[i] = false; _holdSince[i] = -1; _holdSeen[i].Clear(); _pocketSeen[i].Clear(); _pocketAt[i] = double.NegativeInfinity; _bodies[i]?.Reset(); }
            foreach (var p in e.Setup.Players)
            {
                var g = new List<int>(e.BuildView(p.Id, now).Mine.Group);
                g.Sort();
                int key = CountRooms.KeyOf(g);
                _key[p.Id] = key;
                _station[p.Id] = g.IndexOf(p.Id);
                if (key >= 0) { _rooms[key] = g; CountRooms.Get(key); }
            }
            _active = true;
        }

        // ------------------------------------------------------------------ people

        /// <summary>A person's pose: kept inside their room and no faster than a brisk walk since the last one.</summary>
        public void OnPose(int slot, byte[] packet, int weekId)
        {
            int week;
            RoomPose p;
            if (!_active || slot < 0 || slot >= N || _key[slot] < 0 || !RoomSync.UnpackUp(packet, out week, out p) || week != (weekId & 0xFF)) return;
            CountRoom room;
            if (!CountRooms.TryGet(_key[slot], out room)) return;
            float now = Time.unscaledTime;
            Vector2 want = room.Resolve(new Vector2(Mathf.Clamp(p.X, room.Min.x, room.Max.x), Mathf.Clamp(p.Z, room.Min.y, room.Max.y)));
            if (_has[slot])
            {
                float dt = Mathf.Max(0.05f, now - _poseAt[slot]);
                Vector2 from = _pose[slot].Pos;
                float max = MaxSpeed * dt + 0.3f;
                if ((want - from).magnitude > max) want = room.Resolve(from + (want - from).normalized * max);
            }
            p.X = want.x; p.Z = want.y;
            p.Pitch = Mathf.Clamp(p.Pitch, -80f, 80f);
            if (p.Say >= LineBot.SayLines) p.Say = -1;
            _pose[slot] = p;
            _has[slot] = true;
            _poseAt[slot] = now;
            NoteHold(slot, (p.Flags & RoomSync.FlagHold) != 0, HostNow());
        }

        static double HostNow() { var h = HostLineController.Current; return h != null ? h.Now : Time.realtimeSinceStartupAsDouble; }

        void NoteHold(int slot, bool hold, double now)
        {
            // a late pose packet of a hold that already ended in a pocket does not start a new one
            if (hold && now - _pocketAt[slot] < PocketGrace) return;
            if (hold)
            {
                if (_holdSince[slot] < 0) { _holdSince[slot] = now; _holdSeen[slot].Clear(); }
                _holdLast[slot] = now;
            }
            else if (_holdSince[slot] >= 0 && now - _holdLast[slot] > 1.0)
            {
                // a hold given up (R released early): nothing was taken, nothing was seen
                _holdSince[slot] = -1;
                _holdSeen[slot].Clear();
            }
        }

        /// <summary>A person's pocket needs the held R: the host saw the hold running for most of its time.</summary>
        public bool AllowAction(int slot, LineAction a, double now)
        {
            if (a == null || a.Verb != LineVerb.Count || a.A != LineCount.Pocket || !_active) return true;
            if (slot < 0 || slot >= N || _holdSince[slot] < 0) return false;
            float hold = _config != null ? _config.CountPocketHold : 1.5f;
            return now - _holdSince[slot] >= hold * 0.5 && now - _holdLast[slot] < 1.0;
        }

        /// <summary>After any accepted action: a pocket's witnesses go to the engine; a bot's bill plays its reach.</summary>
        public void AfterAction(ILineEngine e, int slot, LineAction a, LineActionResult r, double now)
        {
            if (!_active || a == null || r == null || !r.Accepted || a.Verb != LineVerb.Count || slot < 0 || slot >= N) return;
            if (a.A == LineCount.Bill && _bodies[slot] != null) _bodies[slot].Bill(Time.unscaledTime, _config != null ? _config.CountBillSeconds : 0.6f);
            if (a.A != LineCount.Pocket) return;
            CollectWitnesses(slot);
            foreach (int w in _holdSeen[slot])
            {
                bool ok = e.ReportSeen(w, slot, now);
                _log.Add(string.Format(CultureInfo.InvariantCulture, "host: count seen thief={0} witness={1} t={2:0.0} accepted={3}", slot, w, now, ok ? "yes" : "no"));
            }
            _log.Add(string.Format(CultureInfo.InvariantCulture, "host: count pocket thief={0} seen_by={1} t={2:0.0}", slot, _holdSeen[slot].Count, now));
            _pocketSeen[slot].Clear();
            _pocketSeen[slot].UnionWith(_holdSeen[slot]);
            _pocketAt[slot] = now;
            _holdSeen[slot].Clear();
            _holdSince[slot] = -1;
            // (the hand on the colleagues' screens is still going to the pocket for a moment: no ghost hold after it)
            _pose[slot].Flags = (byte)(_pose[slot].Flags & ~RoomSync.FlagHold);
        }

        // ------------------------------------------------------------------ the host's bots

        /// <summary>Before a bot decides: where its body stands and whether a roommate sees it.</summary>
        public void Sense(HostLineController.Slot s)
        {
            if (s == null || s.Bot == null) return;
            if (!_active || _key[s.Index] < 0) { s.Bot.SetRoomSense(false, false); return; }
            var b = _bodies[s.Index];
            s.Bot.SetRoomSense(b != null && b.AtStation, Watched(s.Index));
        }

        bool Watched(int slot)
        {
            CountRoom room;
            if (!_has[slot] || !CountRooms.TryGet(_key[slot], out room)) return false;
            var g = _rooms[_key[slot]];
            if (g == null) return false;
            foreach (int o in g) if (o != slot && _has[o] && room.Sees(_pose[o].Pos, _pose[o].Yaw, _pose[o].Pitch, _pose[slot].Pos, _config)) return true;
            return false;
        }

        void LateWitnesses(ILineEngine e, int thief, double now)
        {
            CountRoom room;
            if (_key[thief] < 0 || !_has[thief] || !CountRooms.TryGet(_key[thief], out room)) return;
            var g = _rooms[_key[thief]];
            if (g == null) return;
            foreach (int o in g)
            {
                if (o == thief || !_has[o] || _pocketSeen[thief].Contains(o)) continue;
                if (!room.Sees(_pose[o].Pos, _pose[o].Yaw, _pose[o].Pitch, _pose[thief].Pos, _config)) continue;
                _pocketSeen[thief].Add(o);
                bool ok = e.ReportSeen(o, thief, now);
                _log.Add(string.Format(CultureInfo.InvariantCulture, "host: count seen thief={0} witness={1} t={2:0.0} accepted={3}", thief, o, now, ok ? "yes" : "no"));
                _log.Add(string.Format(CultureInfo.InvariantCulture, "host: count late thief={0} witness={1} t={2:0.0}", thief, o, now));
            }
        }

        void CollectWitnesses(int thief)
        {
            CountRoom room;
            if (_key[thief] < 0 || !_has[thief] || !CountRooms.TryGet(_key[thief], out room)) return;
            var g = _rooms[_key[thief]];
            if (g == null) return;
            foreach (int o in g)
                if (o != thief && _has[o] && room.Sees(_pose[o].Pos, _pose[o].Yaw, _pose[o].Pitch, _pose[thief].Pos, _config)) _holdSeen[thief].Add(o);
        }

        // ------------------------------------------------------------------ per frame (8 Hz)

        public void Update(ILineEngine e, HostLineController.Slot[] slots, NetSession session, double now)
        {
            float t = Time.unscaledTime;
            if (t < _next) return;
            float dt = _next > 0f ? Mathf.Clamp(t - (_next - RoomSync.Interval), 0.02f, 0.5f) : RoomSync.Interval;
            _next = t + RoomSync.Interval;
            bool was = _active;
            Refresh(e, slots, now);
            if (!_active) return;
            bool play = e.Phase == LinePhase.TaskPlay;
            // the host's bots walk, turn and show their hands
            foreach (var s in slots)
            {
                if (!s.Occupied || !s.Virtual || s.Bot == null || _key[s.Index] < 0) continue;
                CountRoom room;
                if (!CountRooms.TryGet(_key[s.Index], out room)) continue;
                var body = _bodies[s.Index] ?? (_bodies[s.Index] = new RoomBody());
                Vector2? partner = null;
                foreach (int o in _rooms[_key[s.Index]]) if (o != s.Index && _has[o]) { partner = _pose[o].Pos; break; }
                body.Tick(room, _key[s.Index] * 100 + _task, _station[s.Index], s.Bot, now, t, dt, partner);
                _pose[s.Index] = body.Pose;
                _has[s.Index] = true;
                _poseAt[s.Index] = t;
                NoteHold(s.Index, (body.Pose.Flags & RoomSync.FlagHold) != 0, now);
            }
            // who sees a pocket while its hold runs, and who turns just in time to see its end (PocketGrace)
            if (play)
                for (int i = 0; i < N; i++)
                {
                    if (_has[i] && _holdSince[i] >= 0 && (_pose[i].Flags & RoomSync.FlagHold) != 0) CollectWitnesses(i);
                    if (now - _pocketAt[i] < PocketGrace) LateWitnesses(e, i, now);
                }
            if (session == null) return;
            // each person gets their roommates (a pocket's hold only when they see the thief right now)
            var ids = new List<int>();
            var poses = new List<RoomPose>();
            foreach (var s in slots)
            {
                if (!s.Occupied || s.Virtual || !s.Connected || _key[s.Index] < 0) continue;
                var g = _rooms[_key[s.Index]];
                CountRoom room;
                if (g == null || !CountRooms.TryGet(_key[s.Index], out room)) continue;
                ids.Clear(); poses.Clear();
                foreach (int o in g)
                {
                    if (o == s.Index || !_has[o]) continue;
                    var p = _pose[o];
                    if ((p.Flags & RoomSync.FlagHold) != 0 && !(_has[s.Index] && room.Sees(_pose[s.Index].Pos, _pose[s.Index].Yaw, _pose[s.Index].Pitch, p.Pos, _config)))
                        p.Flags = (byte)(p.Flags & ~RoomSync.FlagHold);
                    ids.Add(o); poses.Add(p);
                }
                if (ids.Count == 0) continue;
                try { session.SendRoomPoses(s.ClientId, RoomSync.PackDown(_week, ids, poses)); }
                catch (Exception ex) { Debug.LogException(ex); }
            }
        }

        // ------------------------------------------------------------------ voice and the log

        /// <summary>Room voice: a person's mouth in the world (rooms stand far apart: nobody hears another room).</summary>
        public bool TryWorldPosition(int slot, out Vector3 world)
        {
            world = default;
            if (!_active || slot < 0 || slot >= N || !_has[slot] || _key[slot] < 0) return false;
            world = CountRooms.Origin(_key[slot]) + new Vector3(_pose[slot].X, 0f, _pose[slot].Z);
            return true;
        }

        /// <summary>At the results (the secrets are public then): every pocket and every witness.</summary>
        public void WriteLog(Action<string> write)
        {
            foreach (var l in _log) write(l);
            _log.Clear();
        }
    }
}
