using System.Collections.Generic;
using BirimizKovulacak.Core;
using TMPro;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Shared rooms (docs/V6_SHARED_ROOMS.md): one room a task group shares for "Kasa Sayımı". About 6 × 4.6 m, built at
    /// runtime from the meeting room's own art (its shell with the door and windows, plants, sideboards, pendant lights)
    /// so no scene change is needed; each room is a separate place far from the others (<see cref="CountRooms"/>).
    /// Holds the counting stations (a counter against the wall with a tray of bills and the company envelope; two face
    /// away from each other on opposite walls, a trio's third one under the windows), the roommates' characters (walk /
    /// idle / reach / fiddle animation, name tag, a speech line, a bill that travels to the pocket) and the sight test
    /// ("who saw what": the cone of <see cref="LineRoomSight"/> plus a raycast against the room's furniture).
    /// Coordinates in packets and on the host are room-local (x, z); y is up from the floor.
    /// </summary>
    public sealed class CountRoom : MonoBehaviour
    {
        public sealed class Station
        {
            public Transform Root, Tray, Envelope, Seal;
            /// <summary>Where the counter's player stands (room-local x, z) and the yaw that faces the counter.</summary>
            public Vector2 Stand;
            public float Yaw;
            public readonly List<Transform> Bills = new List<Transform>();
            public int Shown = -1;
            public bool SealShown;
            public BoxCollider TrayTarget, EnvelopeTarget;
        }

        public sealed class Avatar
        {
            public int Slot;
            public SeatedBean Bean;
            public TextMeshPro Tag, Say;
            public Transform PocketBill;
            public Vector2 Pos;
            public float Yaw, Speed, HoldT;
            public int State;
            public bool Visible;
        }

        /// <summary>Room-local walkable box (x0, z0) .. (x1, z1) and the body radius.</summary>
        public Vector2 Min = new Vector2(-2.3f, -3.0f), Max = new Vector2(2.3f, 3.0f);
        public const float BodyRadius = 0.26f, EyeHeight = 1.56f, TorsoHeight = 1.05f;
        /// <summary>Where you come in (next to the door).</summary>
        public Vector2 Spawn = new Vector2(1.3f, -2.2f);
        public readonly List<Station> Stations = new List<Station>();
        /// <summary>Furniture footprints (centre x, z, half width, half depth), axis-aligned.</summary>
        public readonly List<Vector4> Rects = new List<Vector4>();
        public int Key = -1;

        readonly Dictionary<int, Avatar> _avatars = new Dictionary<int, Avatar>();
        MeetingRoom _meeting;
        GameObject _billTemplate;
        Material _envelopeMat, _sealMat, _trayMat;
        TMP_FontAsset _font;
        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int LocoHash = Animator.StringToHash("Locomotion");
        static readonly int PlaceHash = Animator.StringToHash("Placing");
        static readonly int FiddleHash = Animator.StringToHash("Fiddling");

        // ------------------------------------------------------------------ building

        static readonly string[] Decor = { "sideplant", "plant1", "plant2", "plant3", "pendant1", "pendant2", "clock", "whiteboard2" };
        static readonly string[] Lights = { "Light_Pendant1", "Light_Pendant2", "Light_WindowFill" };

        /// <summary>Station layout (room-local): counter centre x, z and the yaw its back faces (the wall; the player at it
        /// faces the same way).</summary>
        static readonly Vector4[] Layout =
        {
            new Vector4(0.35f, 2.62f, 0f, 0f),     // north wall, facing +z
            new Vector4(-0.75f, -2.62f, 180f, 0f), // south wall (the door's wall), facing -z
            new Vector4(-1.97f, 0.35f, -90f, 0f),  // west wall under the windows (a trio's third), facing -x
        };

        public static CountRoom Build(MeetingRoom meeting, OfficeRoom office, int key, Vector3 origin, Transform parent)
        {
            var go = new GameObject("CountRoom_" + key);
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            var room = go.AddComponent<CountRoom>();
            room.Key = key;
            room._meeting = meeting;
            room.BuildArt(meeting, office);
            return room;
        }

        static GameObject Clone(Transform from, string child, Transform to)
        {
            var src = from != null ? from.Find(child) : null;
            if (src == null) return null;
            var copy = Instantiate(src.gameObject, to, false);
            copy.name = child;
            copy.transform.localPosition = src.localPosition;
            copy.transform.localRotation = src.localRotation;
            copy.transform.localScale = src.localScale;
            // the room's own clicks and hover outlines do not come along
            foreach (var t in copy.GetComponentsInChildren<RoomTarget>(true)) Destroy(t);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
            copy.SetActive(true);
            return copy;
        }

        void BuildArt(MeetingRoom meeting, OfficeRoom office)
        {
            var mt = meeting != null ? meeting.transform : null;
            Clone(mt, "Shell", transform);
            foreach (var id in Decor) Clone(mt, id, transform);
            var lighting = mt != null ? mt.Find("Lighting") : null;
            var lroot = new GameObject("Lighting").transform;
            lroot.SetParent(transform, false);
            foreach (var l in Lights) Clone(lighting, l, lroot);
            var probe = mt != null ? mt.Find("ReflectionProbe") : null;
            if (probe != null)
            {
                var p = Clone(mt, "ReflectionProbe", transform);
                var rp = p != null ? p.GetComponent<ReflectionProbe>() : null;
                if (rp != null) rp.RenderProbe();
            }
            _billTemplate = office != null && office.BillTemplate != null ? office.BillTemplate : meeting != null ? meeting.BillTemplate : null;
            _font = meeting != null && meeting.BallotLabel != null ? meeting.BallotLabel.font : null;
            var baseMat = _billTemplate != null ? _billTemplate.GetComponentInChildren<Renderer>(true)?.sharedMaterial : null;
            _envelopeMat = Tint(baseMat, new Color(0.86f, 0.74f, 0.52f));
            _sealMat = Tint(baseMat, new Color(0.72f, 0.08f, 0.07f));
            _trayMat = Tint(baseMat, new Color(0.16f, 0.18f, 0.22f));
            var sideboard = mt != null ? mt.Find("sideboard") : null;
            var cashbox = office != null ? office.transform.Find("cashbox") : null;
            for (int i = 0; i < Layout.Length; i++)
            {
                var l = Layout[i];
                var st = new Station();
                st.Root = new GameObject("Station" + i).transform;
                st.Root.SetParent(transform, false);
                st.Root.localPosition = new Vector3(l.x, 0f, l.y);
                st.Root.localRotation = Quaternion.Euler(0f, l.z, 0f);
                // the counter (the meeting room's sideboard: its back to the wall, its top at 0.76 m)
                if (sideboard != null)
                {
                    var counter = Instantiate(sideboard.gameObject, st.Root, false);
                    counter.name = "Counter";
                    counter.transform.localPosition = Vector3.zero;
                    counter.transform.localRotation = Quaternion.identity; // its back (local +z) to the wall
                    foreach (var t in counter.GetComponentsInChildren<RoomTarget>(true)) Destroy(t);
                    foreach (var c in counter.GetComponentsInChildren<Collider>(true)) Destroy(c);
                }
                var block = new GameObject("Block").AddComponent<BoxCollider>();
                block.transform.SetParent(st.Root, false);
                block.center = new Vector3(0f, 0.4f, 0f);
                block.size = new Vector3(1.5f, 0.8f, 0.5f);
                // the tray (a flat dark board) with the bills fanned out on it, the company envelope, the box as decoration
                var trayGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(trayGo.GetComponent<Collider>());
                trayGo.name = "Tray";
                trayGo.transform.SetParent(st.Root, false);
                trayGo.transform.localPosition = new Vector3(-0.3f, 0.768f, 0.0f);
                trayGo.transform.localScale = new Vector3(0.42f, 0.012f, 0.26f);
                trayGo.GetComponent<Renderer>().sharedMaterial = _trayMat;
                st.Tray = new GameObject("Bills").transform;
                st.Tray.SetParent(st.Root, false);
                st.Tray.localPosition = new Vector3(-0.3f, 0.776f, 0.0f);
                if (cashbox != null)
                {
                    var box = Instantiate(cashbox.gameObject, st.Root, false);
                    box.name = "Box";
                    box.transform.localPosition = new Vector3(0.58f, 0.77f, 0.05f);
                    box.transform.localRotation = Quaternion.Euler(0f, 160f, 0f);
                    foreach (var c in box.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    foreach (var t in box.GetComponentsInChildren<RoomTarget>(true)) Destroy(t);
                }
                var env = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(env.GetComponent<Collider>());
                env.name = "Envelope";
                env.transform.SetParent(st.Root, false);
                env.transform.localPosition = new Vector3(0.15f, 0.775f, -0.02f);
                env.transform.localScale = new Vector3(0.23f, 0.012f, 0.12f);
                env.GetComponent<Renderer>().sharedMaterial = _envelopeMat;
                st.Envelope = env.transform;
                var seal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(seal.GetComponent<Collider>());
                seal.name = "Seal";
                seal.transform.SetParent(st.Root, false);
                seal.transform.localPosition = new Vector3(0.15f, 0.785f, -0.02f);
                seal.transform.localScale = new Vector3(0.05f, 0.004f, 0.05f);
                seal.GetComponent<Renderer>().sharedMaterial = _sealMat;
                seal.SetActive(false);
                st.Seal = seal.transform;
                st.TrayTarget = Target(st.Root, "TrayTarget", new Vector3(-0.3f, 0.8f, 0f), new Vector3(0.46f, 0.12f, 0.3f));
                st.EnvelopeTarget = Target(st.Root, "EnvelopeTarget", new Vector3(0.15f, 0.8f, -0.02f), new Vector3(0.3f, 0.1f, 0.2f));
                // the player stands 0.62 m in front of the counter (on the room side), facing it and the wall
                Vector3 stand = st.Root.localPosition + st.Root.localRotation * new Vector3(0f, 0f, -0.62f);
                st.Stand = new Vector2(stand.x, stand.z);
                st.Yaw = l.z;
                Stations.Add(st);
                Vector3 half = st.Root.localRotation * new Vector3(0.75f, 0f, 0.25f);
                Rects.Add(new Vector4(l.x, l.y, Mathf.Abs(half.x), Mathf.Abs(half.z)));
            }
            // the corners' plants
            Rects.Add(new Vector4(-1.9f, 2.55f, 0.25f, 0.25f));
            Rects.Add(new Vector4(1.9f, 2.55f, 0.25f, 0.25f));
            Rects.Add(new Vector4(1.95f, -2.6f, 0.25f, 0.25f));
        }

        static BoxCollider Target(Transform parent, string name, Vector3 at, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            bc.isTrigger = true;
            return bc;
        }

        static Material Tint(Material from, Color c)
        {
            var m = from != null ? new Material(from) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        // ------------------------------------------------------------------ walking (no physics: push-out passes)

        public Vector2 Resolve(Vector2 p)
        {
            float r = BodyRadius;
            for (int pass = 0; pass < 4; pass++)
            {
                bool moved = false;
                foreach (var rc in Rects)
                {
                    var c = new Vector2(rc.x, rc.y);
                    var half = new Vector2(rc.z, rc.w);
                    Vector2 d = p - c;
                    var q = new Vector2(Mathf.Clamp(d.x, -half.x, half.x), Mathf.Clamp(d.y, -half.y, half.y));
                    Vector2 diff = d - q;
                    float m = diff.sqrMagnitude;
                    if (m >= r * r) continue;
                    if (m > 1e-8f) p = c + q + diff / Mathf.Sqrt(m) * r;
                    else
                    {
                        float dx = half.x - Mathf.Abs(d.x), dz = half.y - Mathf.Abs(d.y);
                        p = dx < dz ? new Vector2(c.x + Mathf.Sign(d.x) * (half.x + r), p.y) : new Vector2(p.x, c.y + Mathf.Sign(d.y) * (half.y + r));
                    }
                    moved = true;
                }
                var clamped = new Vector2(Mathf.Clamp(p.x, Min.x + r, Max.x - r), Mathf.Clamp(p.y, Min.y + r, Max.y - r));
                if (clamped != p) { p = clamped; moved = true; }
                if (!moved) break;
            }
            return p;
        }

        public Vector3 World(Vector2 local, float y) { return transform.TransformPoint(new Vector3(local.x, y, local.y)); }

        // ------------------------------------------------------------------ who saw what

        readonly RaycastHit[] _hits = new RaycastHit[12];

        /// <summary>The observer (room-local x, z, looking along yaw / pitch) sees the target's torso: in the view cone, in
        /// range (<see cref="LineConfig"/>), and no piece of this room's furniture in between (characters never block).</summary>
        public bool Sees(Vector2 eye, float yaw, float pitch, Vector2 target, LineConfig c)
        {
            if (c == null) c = LineConfig.CreateDefault();
            if (!LineRoomSight.InCone(eye.x, EyeHeight, eye.y, yaw, pitch, target.x, TorsoHeight, target.y, c.RoomSightHalfAngle, c.RoomSightRange)) return false;
            Vector3 from = World(eye, EyeHeight), to = World(target, TorsoHeight);
            Vector3 d = to - from;
            float dist = d.magnitude;
            if (dist < 0.3f) return true;
            int n = Physics.RaycastNonAlloc(from, d / dist, _hits, dist - 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col == null || col.GetComponentInParent<SeatedBean>() != null) continue;
                if (col.transform.IsChildOf(transform)) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ stations

        /// <summary>Bills in the tray and the seal, as the room sees them.</summary>
        public void ShowStation(int index, int tray, bool sealed_)
        {
            if (index < 0 || index >= Stations.Count) return;
            var st = Stations[index];
            if (st.Shown != tray)
            {
                st.Shown = tray;
                while (st.Bills.Count < tray && _billTemplate != null)
                {
                    var b = Instantiate(_billTemplate, st.Tray, false).transform;
                    foreach (var c in b.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    // fanned out so every bill can be counted at a glance (and from across the room)
                    int k = st.Bills.Count;
                    b.localPosition = new Vector3(-0.13f + 0.065f * k, 0.002f + 0.003f * k, 0.012f * (k % 2));
                    b.localRotation = Quaternion.Euler(0f, -14f + 7f * k, 0f);
                    b.gameObject.SetActive(true);
                    st.Bills.Add(b);
                }
                for (int i = 0; i < st.Bills.Count; i++) st.Bills[i].gameObject.SetActive(i < tray);
                // the envelope fattens as bills go in
                if (st.Envelope != null) st.Envelope.localScale = new Vector3(0.23f, 0.012f + 0.0025f * Mathf.Max(0, st.Bills.Count - tray), 0.12f);
            }
            if (st.SealShown != sealed_)
            {
                st.SealShown = sealed_;
                if (st.Seal != null)
                {
                    st.Seal.gameObject.SetActive(sealed_);
                    if (st.Envelope != null) st.Seal.localPosition = new Vector3(st.Envelope.localPosition.x, st.Envelope.localPosition.y + st.Envelope.localScale.y * 0.5f + 0.003f, st.Envelope.localPosition.z);
                }
            }
        }

        /// <summary>What a ray from the camera hits: my tray (bills), my envelope, or nothing.</summary>
        public int Hover(Ray ray, int myStation, float reach)
        {
            if (myStation < 0 || myStation >= Stations.Count) return 0;
            var st = Stations[myStation];
            RaycastHit hit;
            float best = reach;
            int what = 0;
            if (st.TrayTarget != null && st.TrayTarget.Raycast(ray, out hit, reach) && hit.distance < best) { best = hit.distance; what = 1; }
            if (st.EnvelopeTarget != null && st.EnvelopeTarget.Raycast(ray, out hit, reach) && hit.distance < best) { what = 2; }
            return what;
        }

        // ------------------------------------------------------------------ the roommates' characters

        public IEnumerable<Avatar> Avatars => _avatars.Values;

        public Avatar AvatarOf(int slot) { Avatar a; return _avatars.TryGetValue(slot, out a) ? a : null; }

        /// <summary>Makes sure exactly these colleagues have a character here (colour index = their look).</summary>
        public void SyncAvatars(IList<int> slots, System.Func<int, int> colorOf, System.Func<int, string> nameOf)
        {
            var drop = new List<int>();
            foreach (var kv in _avatars) if (!slots.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (int s in drop) { var a = _avatars[s]; if (a.Bean != null) Destroy(a.Bean.gameObject); _avatars.Remove(s); }
            foreach (int s in slots)
            {
                if (_avatars.ContainsKey(s)) continue;
                var a = new Avatar { Slot = s };
                var prefabs = _meeting != null ? _meeting.BeanPrefabs : null;
                int look = colorOf(s);
                if (prefabs != null && prefabs.Length > 0)
                {
                    // instantiated under an inactive holder so its idle state can be set before it wakes up
                    var holder = new GameObject("Holder");
                    holder.SetActive(false);
                    var bean = Instantiate(prefabs[Mathf.Clamp(look, 0, prefabs.Length - 1)], holder.transform);
                    bean.IdleState = "Locomotion";
                    bean.TalkState = "Locomotion";
                    bean.transform.SetParent(transform, false);
                    Destroy(holder);
                    foreach (var t in bean.GetComponentsInChildren<RoomTarget>(true)) Destroy(t);
                    bean.gameObject.name = "Colleague_" + s;
                    bean.gameObject.SetActive(true);
                    a.Bean = bean;
                    a.Tag = Label(bean.transform, "NameTag", new Vector3(0f, 1.98f, 0f), nameOf(s), 0.15f, PlayerColor(look));
                    a.Say = Label(bean.transform, "Say", new Vector3(0f, 2.2f, 0f), "", 0.11f, new Color(0.15f, 0.15f, 0.2f));
                    if (_billTemplate != null)
                    {
                        a.PocketBill = Instantiate(_billTemplate, bean.transform, false).transform;
                        foreach (var c in a.PocketBill.GetComponentsInChildren<Collider>(true)) Destroy(c);
                        a.PocketBill.gameObject.SetActive(false);
                    }
                }
                _avatars[s] = a;
            }
        }

        static Color PlayerColor(int look)
        {
            Color[] c =
            {
                new Color(0.2f, 0.45f, 0.95f), new Color(0.95f, 0.78f, 0.1f), new Color(0.95f, 0.45f, 0.7f),
                new Color(0.2f, 0.72f, 0.35f), new Color(0.98f, 0.55f, 0.15f), new Color(0.6f, 0.35f, 0.85f),
            };
            return c[Mathf.Clamp(look, 0, c.Length - 1)];
        }

        TextMeshPro Label(Transform parent, string name, Vector3 at, string text, float size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var tmp = go.AddComponent<TextMeshPro>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size * 10f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.outlineWidth = 0.18f;
            tmp.outlineColor = new Color32(255, 255, 255, 200);
            tmp.rectTransform.sizeDelta = new Vector2(2.2f, 0.4f);
            return tmp;
        }

        /// <summary>One frame of a colleague's character from its (interpolated) pose.</summary>
        public void Pose(int slot, Vector2 pos, float yaw, float pitch, byte flags, int say, string sayText, Camera cam, float dt, float holdSeconds)
        {
            var a = AvatarOf(slot);
            if (a == null || a.Bean == null) return;
            float moved = dt > 0f ? (pos - a.Pos).magnitude / dt : 0f;
            a.Speed = Mathf.Lerp(a.Speed, (flags & RoomSync.FlagMoving) != 0 ? Mathf.Min(moved, 2.2f) : 0f, 1f - Mathf.Exp(-10f * dt));
            a.Pos = pos;
            a.Yaw = yaw;
            var tr = a.Bean.transform;
            tr.localPosition = new Vector3(pos.x, 0f, pos.y);
            tr.localRotation = Quaternion.Euler(0f, yaw, 0f);
            a.Bean.SetGaze(0f, pitch * 0.8f);
            bool hold = (flags & RoomSync.FlagHold) != 0;
            bool bill = (flags & RoomSync.FlagBill) != 0;
            int state = hold ? FiddleHash : bill ? PlaceHash : LocoHash;
            if (state != a.State) { a.State = state; a.Bean.SetBodyState(state); }
            if (a.Bean.Anim != null) a.Bean.Anim.SetFloat(SpeedHash, a.Speed);
            a.Bean.SetTalking(VoiceSystem.Instance != null && VoiceSystem.Instance.GetSpeechLevel(slot) > 0.05f, VoiceSystem.Instance != null ? VoiceSystem.Instance.GetSpeechLevel(slot) : 0f);
            // the pocketed bill: from the counter in front to the hip, over the hold
            a.HoldT = hold ? Mathf.Min(1f, a.HoldT + dt / Mathf.Max(0.2f, holdSeconds)) : 0f;
            if (a.PocketBill != null)
            {
                a.PocketBill.gameObject.SetActive(hold);
                if (hold)
                {
                    float t = a.HoldT;
                    a.PocketBill.localPosition = Vector3.Lerp(new Vector3(0.05f, 0.95f, 0.42f), new Vector3(0.24f, 0.78f, 0.02f), t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.08f;
                    a.PocketBill.localRotation = Quaternion.Euler(70f * t, 20f, 15f * t);
                }
            }
            if (a.Tag != null && cam != null) Billboard(a.Tag.transform, cam);
            if (a.Say != null)
            {
                string want = say >= 0 ? sayText : "";
                if (a.Say.text != want) a.Say.text = want;
                if (cam != null) Billboard(a.Say.transform, cam);
            }
        }

        static void Billboard(Transform t, Camera cam)
        {
            Vector3 d = t.position - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }
    }

    /// <summary>
    /// The shared rooms of a match, built on demand (each client builds the one it plays in; the host builds every
    /// room with players for its sight test). A group's room key is its lowest seat (0..5), so every client finds the
    /// same room without knowing the other groups; the rooms stand far apart (no voice or sight across them).
    /// </summary>
    public static class CountRooms
    {
        public const float Spacing = 45f;
        static readonly Vector3 Base = new Vector3(70f, 0f, -20f);
        static readonly Dictionary<int, CountRoom> Rooms = new Dictionary<int, CountRoom>();

        public static int KeyOf(IList<int> group)
        {
            int key = int.MaxValue;
            if (group != null) foreach (int id in group) key = Mathf.Min(key, id);
            return key == int.MaxValue ? -1 : key;
        }

        public static Vector3 Origin(int key) { return Base + new Vector3(Spacing * key, 0f, 0f); }

        public static CountRoom Get(int key)
        {
            if (key < 0) return null;
            CountRoom room;
            if (Rooms.TryGetValue(key, out room) && room != null) return room;
            var rp = RoomsPresenter.Instance;
            if (rp == null) return null;
            room = CountRoom.Build(rp.Meeting, rp.Office, key, Origin(key), rp.transform);
            Rooms[key] = room;
            return room;
        }

        public static bool TryGet(int key, out CountRoom room) { return Rooms.TryGetValue(key, out room) && room != null; }
    }
}
