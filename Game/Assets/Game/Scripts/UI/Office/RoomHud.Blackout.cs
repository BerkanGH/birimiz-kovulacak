using System;
using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// "Elektrik Kesildi" on screen (docs/V6_SHARED_ROOMS.md §15): while the hall's lights are out the HUD shows only
    /// "ELEKTRİK KESİLDİ" and the countdown to the lights (and "Makas sende" to the holder); every panel, card and toast with
    /// a name on it is hidden (<see cref="DarkNow"/> tells the office layer: the strip, the call pill, the ring card, the mic
    /// chip, the toasts, the bot card; the phone and the computer stay shut). The hands: E at the makas's glint picks it up;
    /// the holder holds R on the colleague in front within reach (no name: "Kes"), a red ring. The notices: the makas is
    /// mine; a snip on me ("Karanlıkta biri primini kesti: −2.", never who); my snip (no name in the dark, the colour once the
    /// lights are back); "Işıklar geldi." with the count for everyone.
    /// </summary>
    public sealed partial class RoomHud
    {
        VisualElement _dk;
        Label _dkTitle, _dkCount, _dkMakas;
        LineBlackoutView _bo;
        int _dkKey = -1, _dkCut, _dkMine, _dkPhase;
        bool _dkHolding, _darkGrab;
        float _grabAt = -10f;
        double _dkStart = -1;

        /// <summary>The lights are out in my hall right now: nothing with a name or a colour on screen.</summary>
        public static bool DarkNow { get; private set; }

        void BuildDark(VisualElement root)
        {
            _dk = Box("dk-box").NoPick().AddTo(root);
            _dkTitle = Bold(T("dark.hud.title"), "dk-title").NoPick().AddTo(_dk);
            _dkCount = Title("", "dk-count").NoPick().AddTo(_dk);
            _dkMakas = Bold("", "dk-makas").NoPick().AddTo(_dk);
            _dkMakas.Show(false);
            _dk.Show(false);
        }

        void DarkReset()
        {
            DarkNow = false;
            _bo = null;
            _darkGrab = false;
            if (_dk != null) _dk.Show(false);
            _notice.RemoveFromClassList("dk-notice");
        }

        /// <summary>The blackout's part of the frame (true: the lights are out in my hall).</summary>
        bool DarkTick(LineClient lc, LineView v, LineBoardView bv, int key, bool play, float now)
        {
            var world = RoomsPresenter.Instance;
            var room = world != null ? world.Shared : null;
            bool hall = room != null && room.Kind == SharedRoom.KindHall;
            var bo = hall && bv != null ? bv.Blackout : null;
            _bo = bo;
            // (a new task, or another blackout: the UI mocks show several in one task)
            if (_dkKey != key || bo != null && System.Math.Abs(bo.Start - _dkStart) > 0.01)
            {
                _dkKey = key; _dkCut = _dkMine = _dkPhase = 0; _dkHolding = false;
                _dkStart = bo != null ? bo.Start : -1;
            }
            bool dark = play && bo != null && bo.Dark && !bo.Over;
            DarkNow = dark;
            if (dark != _dk.IsShown())
            {
                _dk.Show(dark);
                if (dark) UiMotion.FadeIn(_dk, 0.5f);
            }
            if (bo == null) return false;
            if (dark)
            {
                if (_dkPhase == 0)
                {
                    // whatever was on screen may carry a name: gone with the lights
                    _dkPhase = 1;
                    _notice.Show(false); _banner.Show(false); _intro.Show(false); _reveal.Show(false);
                }
                double left = Math.Max(0, bo.End - lc.Now);
                _dkCount.SetText(UiKit.Clock(left));
                int snipsLeft = Math.Max(0, bo.SnipMax - bo.Mine.Count);
                if (bo.Holding != _dkMakas.IsShown()) _dkMakas.Show(bo.Holding);
                if (bo.Holding) _dkMakas.SetText(snipsLeft > 0 ? F("dark.hud.makas", snipsLeft) : T("dark.hud.makas_done"));
                if (bo.Holding && !_dkHolding)
                {
                    _dkHolding = true;
                    DarkNotice(T("dark.grab.kicker"), T("dark.grab.text"), F("dark.grab.sub", OfficeText.Key(GameInput.Record), bo.SnipMax), now, 5f);
                    Sfx.Play("pickup", 0.45f);
                }
            }
            // a snip on me: how much, never who
            if (bo.Cut.Count > _dkCut)
            {
                var s = bo.Cut[bo.Cut.Count - 1];
                _dkCut = bo.Cut.Count;
                DarkNotice(T("dark.cut.kicker"), F("dark.cut.text", s.Amount), T("dark.cut.sub"), now, 6f);
            }
            // my snip: in the dark without the name (the holder knows whom it faced, not the colour)
            if (bo.Mine.Count > _dkMine)
            {
                var s = bo.Mine[bo.Mine.Count - 1];
                _dkMine = bo.Mine.Count;
                if (dark) DarkNotice(T("dark.snip.kicker"), F("dark.snip.text_dark", s.Amount), T("dark.snip.sub_dark"), now, 4f);
            }
            // the lights are back: everyone hears the count; the holder sees whom it snipped
            if (bo.Over && _dkPhase < 2)
            {
                _dkPhase = 2;
                DarkNow = false;
                _bannerTitle.SetText(T("dark.back.title"));
                _bannerBody.SetText(bo.Snips > 0 ? F("dark.back.snips", bo.Snips) : T("dark.back.none"));
                _banner.EnableInClassList("cnt-banner-bad", false);
                _banner.Show(true);
                UiMotion.PopIn(_banner, 0.25f, 0f, 0.8f);
                _bannerUntil = now + 4.5f;
                if (bo.Mine.Count > 0)
                {
                    var a = bo.Mine[0];
                    string first = F("dark.snip.text", Name(a.Victim), a.Amount);
                    string second = bo.Mine.Count > 1 ? F("dark.snip.text", Name(bo.Mine[1].Victim), bo.Mine[1].Amount) : T("dark.snip.sub");
                    DarkNotice(T("dark.snip.kicker"), first, second, now, 7f);
                    _notice.RemoveFromClassList("dk-notice");
                }
            }
            return dark;
        }

        void DarkNotice(string kicker, string text, string sub, float now, float seconds)
        {
            _noticeKicker.SetText(kicker);
            _noticeText.SetText(text);
            _noticeSub.SetText(sub);
            _notice.AddToClassList("dk-notice");
            _notice.Show(true);
            UiMotion.PopIn(_notice, 0.3f, 0f, 0.86f);
            _noticeUntil = now + seconds;
        }

        /// <summary>E and R in the dark: the makas's glint (E), the snip on the colleague in front within reach (R, no name),
        /// the board too dark to read. True when E's prompt is set here.</summary>
        bool DarkAim(LineView v, SharedRoom room, RoomAim aim, int me, bool play,
            ref string eText, ref byte rHold, ref int rTarget, ref string rText, ref float rSeconds)
        {
            _darkGrab = false;
            var bo = _bo;
            if (!DarkNow || bo == null || !play) return false;
            var my = MyPose();
            if (bo.Holding && bo.Mine.Count < bo.SnipMax)
            {
                float range = bo.SnipRange > 0 ? bo.SnipRange : 1.5f;
                float y = my.Yaw * Mathf.Deg2Rad;
                var fwd = new Vector2(Mathf.Sin(y), Mathf.Cos(y));
                int best = -1;
                float bestScore = float.MaxValue;
                foreach (int id in v.Task.Group)
                {
                    if (id == me || id < 0 || id >= 31) continue;
                    bool done = false;
                    foreach (var s in bo.Mine) if (s.Victim == id) done = true;
                    if (done || !RoomSync.TryGet(id, out var p)) continue;
                    Vector2 d = p.Pos - my.Pos;
                    float dist = d.magnitude;
                    if (dist > range) continue;
                    float angle = dist > 0.25f ? Vector2.Angle(fwd, d) : 0f;
                    if (angle > 60f) continue;
                    float score = dist + angle * 0.02f;
                    if (score < bestScore) { bestScore = score; best = id; }
                }
                // a hold already running stays on its colleague while it is in reach
                if (_holdStart >= 0f && _holdAct == RoomActs.Snip && RoomSync.TryGet(_holdTarget, out var held) && (held.Pos - my.Pos).magnitude <= range + 0.2f)
                    best = _holdTarget;
                if (best >= 0)
                {
                    rHold = RoomActs.Snip; rTarget = best; rText = T("dark.prompt.snip");
                    rSeconds = Mathf.Max(0.2f, bo.SnipHold);
                }
            }
            if (!bo.Taken && room.ToMakas(my.Pos, bo.Spot) <= SharedRoom.MakasReach)
            {
                _darkGrab = true;
                eText = T("dark.prompt.grab");
                return true;
            }
            if (aim.OnBoard) { eText = T("dark.prompt.board"); return true; }
            return false;
        }

        /// <summary>E at the glint: the makas is mine if nobody was quicker (the engine decides).</summary>
        bool DarkTap(LineClient lc, float now)
        {
            if (!_darkGrab) return false;
            if (now - _grabAt > 1f)
            {
                _grabAt = now;
                lc.Send(LineVerb.Blackout, a: LineBlackout.Grab);
            }
            return true;
        }
    }
}
