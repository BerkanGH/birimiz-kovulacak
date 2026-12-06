using BirimizKovulacak.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static BirimizKovulacak.Game.PlayKit;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Card table (docs/V6_CARD_TABLE.md): a small name tent in front of every colleague, at the edge of the table: their
    /// name in their colour, their public suç as black marks with the number, ADAY / KOVULDU, and "telefonda" while they are
    /// on a call (public line board). Nothing private: the whiteboards keep the full suç tahtası.
    /// </summary>
    public sealed class TableSeats
    {
        const int Slots = 8;
        readonly VisualElement[] _tag = new VisualElement[Slots];
        readonly Label[] _name = new Label[Slots], _marks = new Label[Slots];
        readonly string[] _sig = new string[Slots];

        public TableSeats(VisualElement parent)
        {
            for (int i = 0; i < Slots; i++)
            {
                var t = Box("tb-seat").NoPick().AddTo(parent);
                _name[i] = Bold("", "tb-seat-name").NoPick().AddTo(t);
                _marks[i] = Bold("", "tb-seat-marks").NoPick().AddTo(t);
                t.Show(false);
                _tag[i] = t;
            }
        }

        public void Tick(LineClient lc, LineView v, VisualElement root, bool hidden)
        {
            var rooms = RoomsPresenter.Instance;
            var cam = rooms != null ? rooms.PovCamera : null;
            var room = rooms != null && rooms.InMeeting ? rooms.Meeting : null;
            var panel = root.panel;
            int me = lc != null ? lc.MySlot : -1;
            for (int i = 0; i < Slots; i++)
            {
                var p = lc != null && v != null ? lc.Player(i) : null;
                var anchor = room != null ? room.SeatAnchorOfSlot(i) : null;
                // (the colleague under the crosshair has the big name tag instead)
                if (hidden || p == null || i == me || i == Rooms.HoveredSeat || anchor == null || cam == null || panel == null) { _tag[i].Show(false); continue; }
                Vector3 fwd = Vector3.ProjectOnPlane(anchor.forward, Vector3.up).normalized;
                var sp = cam.WorldToScreenPoint(anchor.position + fwd * 0.4f + Vector3.up * 0.88f);
                float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
                if (sp.z < 0.2f || sp.x < sw * 0.03f || sp.x > sw * 0.97f || sp.y < sh * 0.2f || sp.y > sh * 0.97f) { _tag[i].Show(false); continue; }
                var size = panel.visualTree.layout.size;
                _tag[i].style.left = sp.x * size.x / sw;
                _tag[i].style.top = (sh - sp.y) * size.y / sh;
                _tag[i].Show(true);
                bool phone = InCall(v, p.Id);
                string sig = Loc.Language + p.Name + p.ColorIndex + p.Blame + p.Candidate + p.Fired + phone + p.Connected;
                if (sig == _sig[i]) continue;
                _sig[i] = sig;
                _name[i].SetText(p.Name);
                _name[i].style.color = Color.Lerp(PlayerColor(p.ColorIndex), Color.white, 0.3f);
                var sb = new System.Text.StringBuilder();
                for (int k = 0; k < Mathf.Min(p.Blame, 8); k++) sb.Append('•');
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(F("table.seat.blame", p.Blame));
                if (p.Fired) sb.Append(" · ").Append(T("players.fired"));
                else if (p.Candidate) sb.Append(" · ").Append(T("players.candidate"));
                if (phone) sb.Append(" · ").Append(T("table.name.on_phone"));
                _marks[i].SetText(sb.ToString());
                _tag[i].EnableInClassList("tb-seat-zero", p.Blame == 0);
                _tag[i].EnableInClassList("tb-seat-cand", p.Candidate || p.Fired);
            }
        }
    }
}
