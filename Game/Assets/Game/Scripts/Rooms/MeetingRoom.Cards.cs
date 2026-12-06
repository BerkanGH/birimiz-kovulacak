using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Card table (docs/V6_CARD_TABLE.md): the task cards on the meeting table. A card lies face down in front of every seat
    /// whose player has played (public), turns over at the reveal for the viewer's own group (the face is green for sharing /
    /// leaving the cash / taking the shift, red otherwise) and slides to the middle of the table and away when it is taken
    /// back unturned. Built in code from primitives (no new asset); local presentation only, LineWorldDriver decides the states.
    /// </summary>
    public sealed partial class MeetingRoom
    {
        public enum TableCard : byte { None, Down, Up }

        sealed class CardProp
        {
            public Transform T;
            public TableCard State;
            public bool Bad, Leaving;
            public float Born, FlipStart = -1f, LeaveStart = -1f;
            public Renderer Face;
        }

        const float CardW = 0.1f, CardH = 0.14f, CardThick = 0.004f;
        readonly CardProp[] _cards = new CardProp[MaxSlots];
        Material _cardBack, _cardMark, _cardEdge, _cardGood, _cardBad;
        Mesh _quad, _cube;

        void InitCards()
        {
            if (_cardBack != null) return;
            _cardBack = Tint(new Color(0.14f, 0.2f, 0.36f), 0.25f);
            _cardMark = Tint(new Color(1f, 0.85f, 0.35f), 0.2f);
            _cardEdge = Tint(new Color(0.96f, 0.94f, 0.88f), 0.1f);
            _cardGood = Tint(new Color(0.24f, 0.64f, 0.4f), 0.2f);
            _cardBad = Tint(new Color(0.84f, 0.22f, 0.18f), 0.2f);
            _quad = PrimitiveMesh(PrimitiveType.Quad);
            _cube = PrimitiveMesh(PrimitiveType.Cube);
        }

        /// <summary>The card in front of <paramref name="slot"/>'s seat: none, face down, or turned over (<paramref name="bad"/>:
        /// the red face). A card that goes away while it is still face down is taken away unturned.</summary>
        public void SetTableCard(int slot, TableCard state, bool bad = false)
        {
            if (slot < 0 || slot >= MaxSlots) return;
            var c = _cards[slot];
            if (state == TableCard.None)
            {
                if (c != null && !c.Leaving) { c.Leaving = true; c.LeaveStart = Time.time; }
                return;
            }
            if (c == null || c.Leaving)
            {
                if (c != null && c.T != null) Destroy(c.T.gameObject);
                c = _cards[slot] = MakeCard(slot);
                if (c == null) return;
            }
            if (state == TableCard.Up && c.State != TableCard.Up)
            {
                c.Bad = bad;
                if (c.Face != null) c.Face.sharedMaterial = bad ? _cardBad : _cardGood;
                c.FlipStart = Mathf.Max(Time.time, c.Born + 0.3f);
            }
            c.State = state;
        }

        public void ClearTableCards()
        {
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] != null && _cards[i].T != null) Destroy(_cards[i].T.gameObject);
                _cards[i] = null;
            }
        }

        /// <summary>Where a seat's card lies: on the ballot spot, beside the folder on the side toward the middle of the table
        /// (the ballot paper only lies there during a vote, never during a task).</summary>
        bool CardPose(int slot, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero; rot = Quaternion.identity;
            int s = slot >= 0 && slot < MaxSlots ? _seatOfSlot[slot] : -1;
            if (s < 0 || s >= Seats.Length || Seats[s].Anchor == null) return false;
            var a = Seats[s].Anchor;
            Vector3 fwd = Vector3.ProjectOnPlane(a.forward, Vector3.up).normalized;
            Vector3 spot = Seats[s].BallotSpot != null ? Seats[s].BallotSpot.position : a.position + fwd * 0.62f + Vector3.up * 0.755f;
            pos = spot + fwd * 0.02f + Vector3.up * (CardThick * 0.5f + 0.002f);
            float tilt = ((slot * 37) % 15) - 7f;
            rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, tilt, 0f);
            return true;
        }

        CardProp MakeCard(int slot)
        {
            InitCards();
            Vector3 pos; Quaternion rot;
            if (!CardPose(slot, out pos, out rot) || _quad == null || _cube == null) return null;
            var root = new GameObject("TableCard" + slot).transform;
            root.SetParent(transform, true);
            root.SetPositionAndRotation(pos, rot);
            Part(root, "Body", _cube, _cardEdge, Vector3.zero, Quaternion.identity, new Vector3(CardW, CardThick, CardH));
            // the back faces up while the card is down; the face is under it until the card turns over
            Part(root, "Back", _quad, _cardBack, new Vector3(0f, CardThick * 0.5f + 0.0006f, 0f), Quaternion.Euler(90f, 0f, 0f), new Vector3(CardW * 0.9f, CardH * 0.92f, 1f));
            Part(root, "Mark", _quad, _cardMark, new Vector3(0f, CardThick * 0.5f + 0.0011f, 0f), Quaternion.Euler(90f, 45f, 0f), new Vector3(CardW * 0.32f, CardW * 0.32f, 1f));
            var face = Part(root, "Face", _quad, _cardGood, new Vector3(0f, -CardThick * 0.5f - 0.0006f, 0f), Quaternion.Euler(-90f, 0f, 0f), new Vector3(CardW * 0.9f, CardH * 0.92f, 1f));
            return new CardProp { T = root, Born = Time.time, Face = face };
        }

        static Renderer Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Quaternion localRot, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// <summary>Played (slides in from the seat's edge), turned over (lifts and rolls 180° about its long side), taken away
        /// (slides to the middle of the table and shrinks).</summary>
        void TickCards(float now)
        {
            Vector3 centre = transform.TransformPoint(new Vector3(0f, 0.76f, -0.15f));
            for (int i = 0; i < _cards.Length; i++)
            {
                var c = _cards[i];
                if (c == null) continue;
                if (c.T == null) { _cards[i] = null; continue; }
                Vector3 pos; Quaternion rot;
                if (!CardPose(i, out pos, out rot)) continue;
                Vector3 fwd = rot * Vector3.forward;
                float k = Ease(Mathf.Clamp01((now - c.Born) / 0.28f));
                Vector3 p = Vector3.Lerp(pos - fwd * 0.16f + Vector3.up * 0.05f, pos, k);
                float roll = 0f;
                if (c.FlipStart >= 0f)
                {
                    float f = Ease(Mathf.Clamp01((now - c.FlipStart) / 0.45f));
                    roll = 180f * f;
                    p += Vector3.up * (0.07f * Mathf.Sin(f * Mathf.PI));
                }
                float scale = 1f;
                if (c.Leaving)
                {
                    float l = Ease(Mathf.Clamp01((now - c.LeaveStart) / 0.4f));
                    p = Vector3.Lerp(p, Vector3.Lerp(p, centre, 0.45f) + Vector3.up * 0.02f, l);
                    scale = 1f - l;
                    if (l >= 1f) { Destroy(c.T.gameObject); _cards[i] = null; continue; }
                }
                c.T.SetPositionAndRotation(p, rot * Quaternion.AngleAxis(roll, Vector3.forward));
                c.T.localScale = Vector3.one * Mathf.Max(0.001f, scale);
            }
        }
    }
}
