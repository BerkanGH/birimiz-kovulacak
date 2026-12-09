using System;
using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// A bot's body in the hall's blackout (docs/V6_SHARED_ROOMS.md §15, the decisions are <see cref="LineBot"/>'s:
    /// LineBot.Blackout.cs). Everybody walks slower in the dark. A bot going for the makas walks to its glint (a Greedy one
    /// at full pace); the holder walks up to the colleague it hunts and, when its bot holds the snip, stands still facing
    /// it with R held (<see cref="RoomActs.Snip"/>); the others drift about a few steps at a time and step away from a ÇAT they
    /// hear. A toy in the hands is put down. The room tells the bot whether its body stands at the makas, who is in reach
    /// and whether it heard a ÇAT (<see cref="BlackoutSense"/>).
    /// </summary>
    public sealed partial class RoomAgent
    {
        float _walk = 1f, _fleeUntil, _wanderUntil;
        Vector2 _fleeFrom, _wander = new Vector2(float.NaN, float.NaN);
        bool _heardSnip;

        /// <summary>This body heard a ÇAT in this task's blackout.</summary>
        public bool HeardSnip => _heardSnip;

        void ResetDark()
        {
            _walk = 1f;
            _fleeUntil = _wanderUntil = 0f;
            _wander = new Vector2(float.NaN, float.NaN);
            _heardSnip = false;
        }

        /// <summary>A ÇAT: heard (the bot's sense), and a few steps away from it.</summary>
        void HearSnip(RoomFx fx)
        {
            _heardSnip = true;
            _fleeFrom = new Vector2(fx.Pos.x, fx.Pos.z);
            _fleeUntil = _clock + 2.5f + (float)_rng.NextDouble() * 1.5f;
        }

        /// <summary>What the room tells a bot in the dark (the host for its own bots, a -bot client for itself).</summary>
        public static void BlackoutSense(SharedRoom room, LineBlackoutView bo, int me, RoomPose pose, IList<int> members, Func<int, RoomPose?> poseOf,
            LineConfig cfg, bool heard, LineRoomSense sense)
        {
            sense.AtMakas = false;
            sense.Reach = 0;
            sense.HeardSnip = false;
            if (room == null || room.Kind != SharedRoom.KindHall || bo == null || !bo.Dark || bo.Over) return;
            sense.AtMakas = !bo.Taken && room.ToMakas(pose.Pos, bo.Spot) <= SharedRoom.MakasReach - 0.1f;
            float range = cfg != null ? cfg.SnipRange : 1.5f;
            if (members != null && poseOf != null)
                foreach (int o in members)
                {
                    if (o == me || o < 0 || o >= 31) continue;
                    var p = poseOf(o);
                    if (p.HasValue && (p.Value.Pos - pose.Pos).magnitude <= range) sense.Reach |= 1 << o;
                }
            sense.HeardSnip = heard;
        }

        /// <summary>The hall while the lights are out (true: the body's goal for this frame is set here).</summary>
        bool DarkHall(RoomAgentInput c, RoomState st, RoomItem carried, bool play, ref Vector2? goal, ref Vector3? face)
        {
            var bv = c.View.Task.Board;
            var bo = bv != null ? bv.Blackout : null;
            if (!play || bo == null || !bo.Dark || bo.Over) return false;
            var room = c.Room;
            var bot = c.Bot;
            _walk = 0.7f;
            // nobody throws in the dark: a toy in the hands goes down
            if (carried != null && carried.Kind != RoomItem.KindBundle && _clock >= _cmdNext)
            {
                _cmdNext = _clock + 1f;
                c.Command(RoomCmd.Drop, carried.Id, Vector3.zero, Pose.Yaw, Pose.Pitch);
            }
            // the makas: to its glint (a Greedy body hurries)
            if (bot.BlackoutGoal == LineBot.GoalMakas && !bo.Taken)
            {
                var p = room.MakasLocal(bo.Spot);
                var at = new Vector2(p.x, p.z);
                _walk = bot.Policy == LineBotPolicy.Greedy ? 1f : 0.8f;
                if ((Pose.Pos - at).magnitude < SharedRoom.MakasReach - 0.3f) { face = p; return true; }
                goal = room.MakasStand(bo.Spot);
                if (Near(goal.Value, 0.3f)) { goal = at; }
                return true;
            }
            // the holder: up to its target, then still, facing it, R held
            if (bot.BlackoutGoal == LineBot.GoalHunt)
            {
                int t = bot.BlackoutHuntTarget;
                var tp = t >= 0 && c.PoseOf != null ? c.PoseOf(t) : null;
                if (tp.HasValue)
                {
                    Vector2 to = tp.Value.Pos;
                    Vector2 d = Pose.Pos - to;
                    float dist = d.magnitude;
                    face = new Vector3(to.x, SharedRoom.TorsoHeight, to.y);
                    _walk = 0.85f;
                    if (bot.RoomAct == LineBot.ActSnip && bot.RoomActTarget == t && dist < 1.45f) // (inside the snip range 1.5 m)
                    {
                        _act = RoomActs.Snip;
                        _actTarget = (byte)t;
                        return true;
                    }
                    if (dist > 0.8f) goal = room.Resolve(to + (d.sqrMagnitude > 1e-4f ? d.normalized * 0.65f : Vector2.zero));
                    return true;
                }
            }
            // everybody else: a step away from a ÇAT, else a slow drift a few metres at a time
            if (_clock < _fleeUntil)
            {
                Vector2 away = Pose.Pos - _fleeFrom;
                if (away.sqrMagnitude < 1e-4f) away = new Vector2((float)_rng.NextDouble() - 0.5f, (float)_rng.NextDouble() - 0.5f);
                goal = room.Resolve(Pose.Pos + away.normalized * 2.5f);
                return true;
            }
            if (float.IsNaN(_wander.x) || Near(_wander, 0.45f) || _clock >= _wanderUntil)
            {
                float a = (float)_rng.NextDouble() * Mathf.PI * 2f, r = 1f + (float)_rng.NextDouble() * 2.5f;
                _wander = room.Resolve(Pose.Pos + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r);
                _wanderUntil = _clock + 3f + (float)_rng.NextDouble() * 3f;
            }
            goal = _wander;
            return true;
        }
    }
}
