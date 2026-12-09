using System.Collections.Generic;
using BirimizKovulacak.Core;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>The things in a shared room a person (or a bot) can use (docs/V6_SHARED_ROOMS.md). The same ids on the host
    /// and on every client; commands and holds name them.</summary>
    public static class RoomSpot
    {
        public const int None = 0, LockL = 1, LockR = 2, Camera = 3, Machine = 4, Vault = 5, Monitor = 6, Bell = 7, Printer = 8, Cooler = 9,
            Basket = 10, Hoop = 11, Chair0 = 20, Board = 30, Coffee = 31, Vending = 32, Foosball = 33;
        /// <summary>Müşteri Teklifi's client room: the terminal (the client's file), the price board's two knobs, the note board,
        /// the client's desk (put the contract / the coffee down), the deal bell on it, the client.</summary>
        public const int Terminal = 40, PriceUp = 41, PriceDown = 42, NoteBoard = 43, ClientDesk = 44, DealBell = 45, Client = 46;
        public static bool IsChair(int id) { return id >= Chair0 && id < Chair0 + 8; }
    }

    /// <summary>What the crosshair is on in a shared room: a spot (<see cref="RoomSpot"/>), an item (id, -1 none), the board
    /// (and the name cell under it, -1 none). The default value means nothing.</summary>
    public struct RoomAim
    {
        public int Spot;
        int _item1, _cell1;
        public bool OnBoard;
        public int Item { get { return _item1 - 1; } set { _item1 = value + 1; } }
        public int BoardCell { get { return _cell1 - 1; } set { _cell1 = value + 1; } }
        public bool Any => Spot != 0 || Item >= 0 || OnBoard;
    }

    /// <summary>One usable spot: the point the crosshair aims at (room-local), where a bot stands to use it and the yaw it
    /// faces there, how far from the eye it can be used, its look-at collider.</summary>
    public sealed class RoomSpotInfo
    {
        public int Id;
        public Vector3 Point;
        public Vector2 Stand;
        public float Yaw;
        public float Reach = 2.3f;
        public Collider Target;
    }

    /// <summary>
    /// A shared room (docs/V6_SHARED_ROOMS.md), built at runtime from the room kit (Resources/RoomKit.asset): the "Kasa Odası"
    /// a Kasa Sayımı group shares (about 14 × 10 m: the vault with its two locks and the safe camera, the counting machine,
    /// the camera's monitor, shelves, a partition and a column to hide behind, a printer, a paper basket and a hoop, a water
    /// cooler, swivel chairs, a desk bell and a rubber duck) or the "Ortak Salon" hall of the whole team for Nöbet Panosu
    /// (about 18 × 14 m: the board, coffee, vending, sofas, a hoop, foosball), or the "Müşteri Odası" a Müşteri Teklifi group
    /// shares (the vault room's shell: the client at a desk with the deal bell, the terminal with the client's file, the
    /// printer, the coffee machine, the split-flap price board, the note board). Every room is a separate place far from the
    /// others (<see cref="SharedRooms"/>), so nobody hears or sees another room.
    /// The room knows its walls and furniture (walking: <see cref="Resolve"/>; flying items: <see cref="Solids"/>), its
    /// usable spots (<see cref="Spots"/>), and who sees what (<see cref="Sees"/>, the camera's view <see cref="CameraSees"/>,
    /// a person watching the monitor <see cref="WatchesMonitor"/>). What it shows (the colleagues, the items, the vault door,
    /// the machine, the board) lives in SharedRoom.Show.cs. Room-local coordinates: x right, z north, y up from the floor.
    /// </summary>
    public sealed partial class SharedRoom : MonoBehaviour
    {
        public const int KindVault = 0, KindHall = 1, KindClient = 2;
        public const float BodyRadius = 0.28f, EyeHeight = 1.56f, TorsoHeight = 1.05f, Ceiling = 3.0f;
        /// <summary>The safe camera's view: half angles (horizontal, vertical) and range.</summary>
        public const float CamHalfH = 42f, CamHalfV = 32f, CamRange = 15f, CamPitch = 24f;

        public int Key = -1;
        public int Kind;
        /// <summary>The walls' inner faces (x0, z0) .. (x1, z1).</summary>
        public Vector2 Min, Max;
        /// <summary>Where you come in (inside the door) and the yaw looking into the room.</summary>
        public Vector2 Spawn;
        public float SpawnYaw;
        /// <summary>Walking blockers: centre x, z, half width, half depth (axis-aligned).</summary>
        public readonly List<Vector4> Rects = new List<Vector4>();
        /// <summary>Boxes flying items bounce off (room-local, axis-aligned).</summary>
        public readonly List<Bounds> Solids = new List<Bounds>();
        public readonly Dictionary<int, RoomSpotInfo> Spots = new Dictionary<int, RoomSpotInfo>();
        /// <summary>Kasa: the bundles' places on the vault's shelves (room-local), by bundle id.</summary>
        public readonly List<Vector3> BundleHome = new List<Vector3>();
        public Vector3 BallHome, DuckHome;
        /// <summary>The swivel chairs' places: x, z and yaw (their seats face yaw).</summary>
        public readonly List<Vector3> ChairHome = new List<Vector3>();
        /// <summary>Kasa: the safe camera (lens, room-local), its yaw watching the vault and turned to the wall.</summary>
        public Vector3 CameraPos;
        public float CameraYaw, CameraWallYaw;
        /// <summary>Kasa: the monitor's screen centre and the way it faces (room-local, horizontal).</summary>
        public Vector3 MonitorPos;
        public Vector3 MonitorNormal = Vector3.back;
        /// <summary>The hoop's rim centre and radius (room-local).</summary>
        public Vector3 HoopRim;
        public float HoopRadius = 0.21f;
        /// <summary>Kasa: where a fed bundle goes in, where a counted one comes out.</summary>
        public Vector3 MachineIn, MachineOut;
        /// <summary>Places out of the way (bots: a quiet corner; a pocket wants one nobody looks at).</summary>
        public readonly List<Vector2> Corners = new List<Vector2>();
        /// <summary>Hall: points along the board where people stand to write (bots spread out).</summary>
        public readonly List<Vector2> BoardStands = new List<Vector2>();
        /// <summary>Client room: the client's head (seated), the places on the desk for the contract and the coffee, the
        /// terminal's screen centre and the way it faces, where the Satışçı stands by the client (bots spread out).</summary>
        public Vector3 ClientHead, ContractSpot, CoffeeSpot, ScreenPos;
        public Vector3 ScreenNormal = Vector3.back;
        public readonly List<Vector2> ClientStands = new List<Vector2>();
        /// <summary>Client room: where a printed contract comes out, where a brewed coffee stands.</summary>
        public Vector3 PrintTray, CoffeeTray;

        Transform _art, _phys, _targets;
        int _doorRect = -1;
        bool _doorOpen;

        public Transform Art => _art;

        public Vector3 World(Vector2 local, float y) { return transform.TransformPoint(new Vector3(local.x, y, local.y)); }
        public Vector3 World(Vector3 local) { return transform.TransformPoint(local); }
        public Vector3 Local(Vector3 world) { return transform.InverseTransformPoint(world); }

        public RoomSpotInfo Spot(int id) { RoomSpotInfo s; return Spots.TryGetValue(id, out s) ? s : null; }

        // ------------------------------------------------------------------ walking (no physics: push-out passes)

        /// <summary>A body at <paramref name="p"/> pushed out of the furniture and kept inside the walls.</summary>
        public Vector2 Resolve(Vector2 p) { return Resolve(p, BodyRadius); }

        public Vector2 Resolve(Vector2 p, float r)
        {
            for (int pass = 0; pass < 5; pass++)
            {
                bool moved = false;
                for (int i = 0; i < Rects.Count; i++)
                {
                    var rc = Rects[i];
                    if (rc.z <= 0f) continue;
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
                        p = dx < dz ? new Vector2(c.x + Mathf.Sign(d.x == 0f ? 1f : d.x) * (half.x + r), p.y) : new Vector2(p.x, c.y + Mathf.Sign(d.y == 0f ? 1f : d.y) * (half.y + r));
                    }
                    moved = true;
                }
                var clamped = new Vector2(Mathf.Clamp(p.x, Min.x + r, Max.x - r), Mathf.Clamp(p.y, Min.y + r, Max.y - r));
                if (clamped != p) { p = clamped; moved = true; }
                if (!moved) break;
            }
            return p;
        }

        /// <summary>The point is inside furniture (inflated by <paramref name="r"/>) or outside the walls.</summary>
        public bool Blocked(Vector2 p, float r)
        {
            if (p.x < Min.x + r || p.x > Max.x - r || p.y < Min.y + r || p.y > Max.y - r) return true;
            foreach (var rc in Rects)
                if (rc.z > 0f && Mathf.Abs(p.x - rc.x) < rc.z + r && Mathf.Abs(p.y - rc.y) < rc.w + r) return true;
            return false;
        }

        /// <summary>The vault door swings into the room when it opens: its leaf blocks walking there.</summary>
        public void SetDoorBlock(bool open)
        {
            if (_doorRect < 0 || _doorOpen == open) return;
            _doorOpen = open;
            var r = Rects[_doorRect];
            Rects[_doorRect] = open ? new Vector4(r.x, r.y, Mathf.Abs(r.z), Mathf.Abs(r.w)) : new Vector4(r.x, r.y, -Mathf.Abs(r.z), -Mathf.Abs(r.w));
            NavDirty = true;
        }

        // ------------------------------------------------------------------ who sees what

        readonly RaycastHit[] _hits = new RaycastHit[16];

        /// <summary>Nothing of this room's furniture or walls between the two room-local points.</summary>
        public bool Clear(Vector3 from, Vector3 to)
        {
            Vector3 a = World(from), b = World(to);
            Vector3 d = b - a;
            float dist = d.magnitude;
            if (dist < 0.05f) return true;
            int n = Physics.RaycastNonAlloc(a, d / dist, _hits, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = _hits[i].collider;
                if (col != null && _phys != null && col.transform.IsChildOf(_phys)) return false;
            }
            return true;
        }

        /// <summary>The observer (room-local x, z, looking along yaw / pitch) sees the target's torso: in the view cone, in
        /// range (<see cref="LineConfig"/>), and nothing of the room (walls, shelves, the partition, a column, a big plant)
        /// in between. People never block.</summary>
        public bool Sees(Vector2 eye, float yaw, float pitch, Vector2 target, LineConfig c)
        {
            if (c == null) c = Defaults;
            if (!LineRoomSight.InCone(eye.x, EyeHeight, eye.y, yaw, pitch, target.x, TorsoHeight, target.y, c.RoomSightHalfAngle, c.RoomSightRange)) return false;
            // the head and the chest both count: a shelf hiding the torso does not hide the face
            return Clear(new Vector3(eye.x, EyeHeight, eye.y), new Vector3(target.x, TorsoHeight, target.y))
                   || Clear(new Vector3(eye.x, EyeHeight, eye.y), new Vector3(target.x, EyeHeight - 0.05f, target.y));
        }

        static LineConfig _defaults;
        static LineConfig Defaults => _defaults ?? (_defaults = LineConfig.CreateDefault());

        /// <summary>Kasa: the safe camera (watching the vault, not turned to the wall) has the body at <paramref name="target"/> in its frame.</summary>
        public bool CameraSees(Vector2 target, bool turned)
        {
            if (Kind != KindVault || turned) return false;
            var t = new Vector3(target.x, TorsoHeight, target.y);
            Vector3 d = t - CameraPos;
            float dist = d.magnitude;
            if (dist > CamRange || dist < 0.2f) return false;
            float yawTo = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float pitchTo = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            if (Mathf.Abs(Mathf.DeltaAngle(yawTo, CameraYaw)) > CamHalfH || Mathf.Abs(pitchTo - CamPitch) > CamHalfV) return false;
            return Clear(CameraPos + d.normalized * 0.3f, t) || Clear(CameraPos + d.normalized * 0.3f, new Vector3(target.x, EyeHeight - 0.05f, target.y));
        }

        /// <summary>Kasa: the observer watches the camera's monitor: close to it (<see cref="LineConfig.RoomMonitorRange"/>),
        /// in front of the screen, the screen in the view cone and nothing in between.</summary>
        public bool WatchesMonitor(Vector2 eye, float yaw, float pitch, LineConfig c)
        {
            if (Kind != KindVault) return false;
            if (c == null) c = Defaults;
            var e = new Vector3(eye.x, EyeHeight, eye.y);
            Vector3 d = MonitorPos - e;
            if (new Vector2(d.x, d.z).magnitude > c.RoomMonitorRange) return false;
            if (Vector3.Dot(-d, MonitorNormal) <= 0.05f) return false;
            if (!LineRoomSight.InCone(e.x, e.y, e.z, yaw, pitch, MonitorPos.x, MonitorPos.y, MonitorPos.z, c.RoomSightHalfAngle, c.RoomSightRange)) return false;
            return Clear(e, MonitorPos + MonitorNormal * 0.12f);
        }

        /// <summary>Client room: the observer can read the terminal's screen: close to it (<see cref="LineConfig.OfferScreenRange"/>),
        /// in front of it, the screen in the view cone and nothing of the room in between (people never block).</summary>
        public bool ReadsScreen(Vector2 eye, float yaw, float pitch, LineConfig c)
        {
            if (Kind != KindClient) return false;
            if (c == null) c = Defaults;
            var e = new Vector3(eye.x, EyeHeight, eye.y);
            Vector3 d = ScreenPos - e;
            if (new Vector2(d.x, d.z).magnitude > c.OfferScreenRange) return false;
            if (Vector3.Dot(-d, ScreenNormal) <= 0.05f) return false;
            if (!LineRoomSight.InCone(e.x, e.y, e.z, yaw, pitch, ScreenPos.x, ScreenPos.y, ScreenPos.z, c.RoomSightHalfAngle, c.RoomSightRange)) return false;
            return Clear(e, ScreenPos + ScreenNormal * 0.12f);
        }

        /// <summary>Client room: a body near the client (a Satışçı there keeps the client patient).</summary>
        public bool NearClient(Vector2 p, LineConfig c)
        {
            if (Kind != KindClient) return false;
            if (c == null) c = Defaults;
            return new Vector2(p.x - ClientHead.x, p.y - ClientHead.z).magnitude <= c.OfferNearRange;
        }

        /// <summary>Kasa: the point is in the vault alcove (behind the partition, in the safe camera's frame).</summary>
        public bool InVaultAlcove(Vector2 p) { return Kind == KindVault && p.x < -2.75f && p.y > 1.0f; }

        /// <summary>The observer sees the actor now: directly, or (Kasa) on the monitor while the camera has the actor in frame.
        /// Returns the way (<see cref="LineWitness"/>) or -1.</summary>
        public int Witness(RoomPose observer, Vector2 actor, bool cameraTurned, LineConfig c)
        {
            if (Sees(observer.Pos, observer.Yaw, observer.Pitch, actor, c)) return LineWitness.Direct;
            if (Kind == KindVault && !cameraTurned && WatchesMonitor(observer.Pos, observer.Yaw, observer.Pitch, c) && CameraSees(actor, false)) return LineWitness.Monitor;
            return -1;
        }

        // ------------------------------------------------------------------ what the crosshair is on

        /// <summary>The usable spot under the ray (room spots only; items and board rows are tested by the caller), within its
        /// reach of the eye; 0 for none. <paramref name="distance"/> is the hit distance.</summary>
        public int HoverSpot(Ray ray, Vector3 eyeWorld, out float distance)
        {
            distance = float.MaxValue;
            int best = 0;
            foreach (var kv in Spots)
            {
                var s = kv.Value;
                if (s.Target == null || !s.Target.enabled) continue;
                RaycastHit hit;
                if (!s.Target.Raycast(ray, out hit, s.Reach + 0.6f)) continue;
                if ((World(s.Point) - eyeWorld).magnitude > s.Reach + 0.35f && hit.distance > s.Reach) continue;
                if (hit.distance < distance) { distance = hit.distance; best = s.Id; }
            }
            return best;
        }

        // ------------------------------------------------------------------ bots: a grid path through the room

        /// <summary>The walkable grid changed (the vault door): paths are planned again.</summary>
        public bool NavDirty = true;
        const float Cell = 0.25f;
        bool[] _free;
        int _gw, _gh;

        void BuildGrid()
        {
            NavDirty = false;
            _gw = Mathf.CeilToInt((Max.x - Min.x) / Cell);
            _gh = Mathf.CeilToInt((Max.y - Min.y) / Cell);
            _free = new bool[_gw * _gh];
            for (int y = 0; y < _gh; y++)
                for (int x = 0; x < _gw; x++)
                    _free[y * _gw + x] = !Blocked(CellCentre(x, y), BodyRadius + 0.06f);
        }

        Vector2 CellCentre(int x, int y) { return new Vector2(Min.x + (x + 0.5f) * Cell, Min.y + (y + 0.5f) * Cell); }

        bool CellOf(Vector2 p, out int x, out int y)
        {
            x = Mathf.Clamp(Mathf.FloorToInt((p.x - Min.x) / Cell), 0, _gw - 1);
            y = Mathf.Clamp(Mathf.FloorToInt((p.y - Min.y) / Cell), 0, _gh - 1);
            return _free[y * _gw + x];
        }

        bool NearestFree(ref int x, ref int y)
        {
            if (_free[y * _gw + x]) return true;
            for (int r = 1; r < 12; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= _gw || ny >= _gh || !_free[ny * _gw + nx]) continue;
                        x = nx; y = ny;
                        return true;
                    }
            return false;
        }

        bool LineFree(Vector2 a, Vector2 b)
        {
            float len = (b - a).magnitude;
            int steps = Mathf.CeilToInt(len / (Cell * 0.5f));
            for (int i = 1; i < steps; i++)
            {
                var p = Vector2.Lerp(a, b, i / (float)steps);
                if (Blocked(p, BodyRadius + 0.02f)) return false;
            }
            return true;
        }

        readonly List<Vector2> _pathTmp = new List<Vector2>();

        /// <summary>A walkable path from <paramref name="from"/> to <paramref name="to"/> (A* on a 25 cm grid, then shortened);
        /// the last point is the goal itself when it is free, else the nearest free cell.</summary>
        public void FindPath(Vector2 from, Vector2 to, List<Vector2> path)
        {
            path.Clear();
            if (_free == null || NavDirty) BuildGrid();
            if (LineFree(from, to) && !Blocked(to, BodyRadius)) { path.Add(to); return; }
            int sx, sy, gx, gy;
            CellOf(from, out sx, out sy);
            CellOf(to, out gx, out gy);
            if (!NearestFree(ref sx, ref sy) || !NearestFree(ref gx, ref gy)) { path.Add(to); return; }
            int n = _gw * _gh;
            var g = new float[n];
            var came = new int[n];
            var closed = new bool[n];
            for (int i = 0; i < n; i++) { g[i] = float.MaxValue; came[i] = -1; }
            var open = new List<int>();
            int start = sy * _gw + sx, goal = gy * _gw + gx;
            g[start] = 0f;
            open.Add(start);
            int found = -1, guard = 0;
            while (open.Count > 0 && guard++ < 6000)
            {
                int bi = 0;
                float bf = float.MaxValue;
                for (int i = 0; i < open.Count; i++)
                {
                    int c = open[i];
                    float h = Mathf.Abs(c % _gw - gx) + Mathf.Abs(c / _gw - gy);
                    float f = g[c] + h * 0.95f;
                    if (f < bf) { bf = f; bi = i; }
                }
                int cur = open[bi];
                open.RemoveAt(bi);
                if (cur == goal) { found = cur; break; }
                closed[cur] = true;
                int cx = cur % _gw, cy = cur / _gw;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = cx + dx, ny = cy + dy;
                        if (nx < 0 || ny < 0 || nx >= _gw || ny >= _gh) continue;
                        int ni = ny * _gw + nx;
                        if (!_free[ni] || closed[ni]) continue;
                        if (dx != 0 && dy != 0 && (!_free[cy * _gw + nx] || !_free[ny * _gw + cx])) continue;
                        float ng = g[cur] + (dx != 0 && dy != 0 ? 1.414f : 1f);
                        if (ng >= g[ni]) continue;
                        if (g[ni] == float.MaxValue) open.Add(ni);
                        g[ni] = ng;
                        came[ni] = cur;
                    }
            }
            if (found < 0) { path.Add(to); return; }
            _pathTmp.Clear();
            for (int c = found; c >= 0 && c != start; c = came[c]) _pathTmp.Add(CellCentre(c % _gw, c / _gw));
            _pathTmp.Reverse();
            if (!Blocked(to, BodyRadius)) _pathTmp.Add(to);
            // string pulling: skip every point the body can walk past in a straight line
            Vector2 at = from;
            int k = 0;
            while (k < _pathTmp.Count)
            {
                int far = k;
                for (int j = _pathTmp.Count - 1; j > k; j--) if (LineFree(at, _pathTmp[j])) { far = j; break; }
                path.Add(_pathTmp[far]);
                at = _pathTmp[far];
                k = far + 1;
            }
        }
    }

    /// <summary>
    /// The shared rooms of a match, built on demand (each client builds the one it plays in; the host builds every room with
    /// players for its sight tests). A Kasa Sayımı group's room key is its lowest seat (0..5); a Müşteri Teklifi group's
    /// <see cref="ClientKey0"/> + its lowest seat; the hall's key is <see cref="HallKey"/>. Every client finds the same room without knowing the other groups; the rooms stand far apart
    /// (no voice or sight across them).
    /// </summary>
    public static class SharedRooms
    {
        public const float Spacing = 45f;
        public const int HallKey = 10, ClientKey0 = 20;
        static readonly Vector3 Base = new Vector3(70f, 0f, -20f);
        static readonly Vector3 ClientBase = new Vector3(70f, 0f, -70f);
        static readonly Vector3 HallAt = new Vector3(70f, 0f, 50f);
        static readonly Dictionary<int, SharedRoom> Rooms = new Dictionary<int, SharedRoom>();

        public static int KeyOf(IList<int> group)
        {
            int key = int.MaxValue;
            if (group != null) foreach (int id in group) key = Mathf.Min(key, id);
            return key == int.MaxValue ? -1 : key;
        }

        public static Vector3 Origin(int key)
        {
            if (key == HallKey) return HallAt;
            if (key >= ClientKey0) return ClientBase + new Vector3(Spacing * (key - ClientKey0), 0f, 0f);
            return Base + new Vector3(Spacing * key, 0f, 0f);
        }

        public static int KindOf(int key) { return key == HallKey ? SharedRoom.KindHall : key >= ClientKey0 ? SharedRoom.KindClient : SharedRoom.KindVault; }

        public static SharedRoom Get(int key)
        {
            if (key < 0) return null;
            SharedRoom room;
            if (Rooms.TryGetValue(key, out room) && room != null) return room;
            var rp = RoomsPresenter.Instance;
            if (rp == null) return null;
            room = SharedRoom.Build(rp.Meeting, key, KindOf(key), Origin(key), rp.transform);
            Rooms[key] = room;
            return room;
        }

        public static bool TryGet(int key, out SharedRoom room) { return Rooms.TryGetValue(key, out room) && room != null; }

        /// <summary>Only the room on my screen draws (and lights) itself; the others keep their colliders for the host's sight tests.</summary>
        public static void ShowOnly(int key)
        {
            foreach (var kv in Rooms) if (kv.Value != null) kv.Value.SetShown(kv.Key == key);
        }
    }
}
