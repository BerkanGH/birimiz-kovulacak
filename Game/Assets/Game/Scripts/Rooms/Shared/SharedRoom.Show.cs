using System.Collections.Generic;
using BirimizKovulacak.Core;
using TMPro;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// What a shared room shows (docs/V6_SHARED_ROOMS.md), on the client of a person standing in it: the roommates'
    /// characters (walk, carry, the hands at a lock / the board / the pocket, a name tag just over the head and the line
    /// they say), the items where the host says they are (a carried one in the carrier's hands, mine in front of my
    /// camera), the vault door and its lock lamps, the safe camera and the live picture on its monitor, the counting
    /// machine (bundles waiting in the hopper, counted ones in the out tray, the display "k/N", the beacon), the swivel
    /// chairs, the printer's flying sheets, the hoop's tally and, in the hall, the board with the names in their colours.
    /// Sounds of the host's noises play here too (<see cref="PlayFx"/>).
    /// </summary>
    public sealed partial class SharedRoom
    {
        // parts found in the kit models
        Transform _vault, _door, _wheel, _dial, _camRoot, _camHead, _counter, _beacon, _rollers, _monitorDesk, _printer, _hoop, _net, _bell, _plunger, _board;
        Renderer _lampL, _lampR;
        Material _lampOff, _lampHeld, _lampOpen;
        TextMeshPro _display, _tally, _header, _lockStamp;
        readonly List<TextMeshPro> _rows = new List<TextMeshPro>();
        readonly List<float> _rowFade = new List<float>();
        readonly List<int> _rowSlot = new List<int>();
        Camera _feedCam;
        RenderTexture _feedRt;
        float _feedNext, _doorAngle, _camYaw = float.NaN, _wheelSpin, _beaconT, _netKick, _plungeT;
        readonly List<Transform> _chairs = new List<Transform>();
        readonly Dictionary<int, Transform> _items = new Dictionary<int, Transform>();
        readonly List<Transform> _sheets = new List<Transform>();
        readonly List<Vector3> _sheetVel = new List<Vector3>();
        readonly List<Transform> _bits = new List<Transform>();
        readonly List<Vector3> _bitVel = new List<Vector3>();
        static readonly Color[] Look =
        {
            new Color(0.29f, 0.56f, 0.89f), new Color(0.93f, 0.72f, 0.12f), new Color(0.95f, 0.45f, 0.65f),
            new Color(0.3f, 0.7f, 0.33f), new Color(0.96f, 0.5f, 0.2f), new Color(0.6f, 0.38f, 0.8f),
        };

        public static Color LookColor(int look) { return Look[Mathf.Clamp(look, 0, Look.Length - 1)]; }

        void BuildDynamic()
        {
            _lampOff = Mat("M_RmAlarmOff", new Color(0.54f, 0.16f, 0.13f));
            _lampHeld = Mat("M_RmToonMustard", new Color(0.96f, 0.72f, 0.24f));
            _lampOpen = Mat("M_RmLampGreen", new Color(0.18f, 0.48f, 0.33f));
            if (_vault != null)
            {
                _door = _vault.Find("Door");
                _wheel = _door != null ? _door.Find("Wheel") : null;
                _dial = _door != null ? _door.Find("Dial") : null;
                _lampL = Rend(_vault.Find("LampL"));
                _lampR = Rend(_vault.Find("LampR"));
            }
            if (_counter != null)
            {
                _beacon = _counter.Find("Beacon");
                _rollers = _counter.Find("Rollers");
                var disp = _counter.Find("Display");
                if (disp != null)
                {
                    _display = Label(disp, new Vector3(0f, 0f, -0.004f), new Vector2(0.3f, 0.1f), "0/0", 0.9f, new Color(0.55f, 1f, 0.6f));
                    _display.name = "DisplayText";
                }
            }
            if (_hoop != null)
            {
                _net = _hoop.Find("Net");
                _tally = Label(_hoop, new Vector3(0f, 1.82f, 0.3f), new Vector2(0.5f, 0.2f), "", 1.6f, new Color(0.96f, 0.45f, 0.12f));
                _tally.transform.localRotation = Quaternion.identity;
            }
            if (_bell != null) _plunger = _bell.Find("Plunger");
            if (_board != null) BuildBoardText();
            if (_monitorDesk != null) BuildFeed();
            if (Kind == KindClient) BuildClientDynamic();
            // the swivel chairs (moved by the host: pushed by bodies, spun with E)
            foreach (var c in ChairHome)
            {
                var go = Put("KitChair", new Vector3(c.x, 0f, c.y), c.z);
                _chairs.Add(go.transform);
            }
        }

        static Renderer Rend(Transform t) { return t != null ? t.GetComponentInChildren<Renderer>(true) : null; }

        // ------------------------------------------------------------------ the monitor's live picture

        void BuildFeed()
        {
            var screen = _monitorDesk.Find("Screen");
            var r = Rend(screen);
            if (r == null) return;
            _feedRt = new RenderTexture(320, 240, 16) { name = "SafeCamFeed" };
            var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetTexture("_BaseMap", _feedRt);
            mat.SetColor("_BaseColor", new Color(0.82f, 1f, 0.86f));
            r.sharedMaterial = mat;
            var go = new GameObject("SafeCamFeed");
            go.transform.SetParent(transform, false);
            _feedCam = go.AddComponent<Camera>();
            _feedCam.targetTexture = _feedRt;
            _feedCam.fieldOfView = CamHalfV * 2f;
            _feedCam.nearClipPlane = 0.15f;
            _feedCam.farClipPlane = 22f;
            _feedCam.clearFlags = CameraClearFlags.SolidColor;
            _feedCam.backgroundColor = new Color(0.05f, 0.08f, 0.06f);
            _feedCam.cullingMask = ~(1 << 5);
            _feedCam.enabled = false;
        }

        void TickFeed(float yaw)
        {
            if (_feedCam == null) return;
            bool on = Shown;
            if (!on) { _feedCam.enabled = false; return; }
            var rot = Quaternion.Euler(CamPitch, yaw, 0f);
            _feedCam.transform.localPosition = new Vector3(-6.73f, 2.69f, 1.15f) + rot * Vector3.forward * 0.14f;
            _feedCam.transform.localRotation = rot;
            // ~12 pictures a second (a security feed, and cheap)
            float now = Time.unscaledTime;
            if (now >= _feedNext) { _feedNext = now + 1f / 12f; _feedCam.enabled = true; }
            else _feedCam.enabled = false;
        }

        // ------------------------------------------------------------------ the board (hall)

        const int BoardCols = 2, BoardRows = 4;
        static readonly float[] RowY = { 2.0f, 1.66f, 1.32f, 0.98f };
        static readonly float[] ColX = { -0.78f, 0.78f };

        void BuildBoardText()
        {
            var header = _board.Find("Header");
            _header = Label(_board, (header != null ? header.localPosition : new Vector3(0f, 2.38f, -0.032f)) + new Vector3(0f, 0f, -0.01f), new Vector2(3.1f, 0.3f), "", 2.2f, Color.white);
            _header.name = "Header";
            var hand = HandFont();
            for (int i = 0; i < BoardCols * BoardRows; i++)
            {
                int col = i / BoardRows, row = i % BoardRows;
                var t = Label(_board, new Vector3(ColX[col], RowY[row], -0.045f), new Vector2(1.45f, 0.3f), "", 3.2f, Color.black, hand, false);
                t.name = "Name" + i;
                t.transform.localRotation = Quaternion.Euler(0f, 0f, (i * 37 % 7 - 3) * 0.8f);
                _rows.Add(t);
                _rowFade.Add(0f);
                _rowSlot.Add(-1);
            }
            _lockStamp = Label(_board, new Vector3(0.9f, 1.25f, -0.06f), new Vector2(1.5f, 0.4f), "", 3.2f, new Color(0.85f, 0.12f, 0.1f));
            _lockStamp.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            _lockStamp.gameObject.SetActive(false);
        }

        /// <summary>The middle of a board cell in the world (mocks aim at it).</summary>
        public Vector3 BoardCellWorld(int cell)
        {
            if (_board == null) return World(new Vector3(0f, 1.5f, 6.9f));
            int col = Mathf.Clamp(cell, 0, BoardCols * BoardRows - 1) / BoardRows, row = Mathf.Clamp(cell, 0, BoardCols * BoardRows - 1) % BoardRows;
            return _board.TransformPoint(new Vector3(ColX[col], RowY[row], -0.05f));
        }

        /// <summary>Board cell under a ray: its index on the board (-1 none) and whether the ray is on the board at all.</summary>
        public bool BoardHit(Ray ray, out int cell)
        {
            cell = -1;
            if (_board == null) return false;
            var plane = new Plane(_board.forward * -1f, _board.TransformPoint(new Vector3(0f, 0f, -0.04f)));
            float d;
            if (!plane.Raycast(ray, out d) || d > 4f) return false;
            Vector3 p = _board.InverseTransformPoint(ray.GetPoint(d));
            if (Mathf.Abs(p.x) > 1.65f || p.y < 0.8f || p.y > 2.6f) return false;
            for (int i = 0; i < BoardCols * BoardRows; i++)
            {
                int col = i / BoardRows, row = i % BoardRows;
                if (Mathf.Abs(p.x - ColX[col]) < 0.75f && Mathf.Abs(p.y - RowY[row]) < 0.165f) { cell = i; break; }
            }
            return true;
        }

        /// <summary>Whose name is written in a board cell right now (-1: empty or being wiped).</summary>
        public int BoardSlotAt(int cell) { return cell >= 0 && cell < _rowSlot.Count ? _rowSlot[cell] : -1; }

        /// <summary>The names on the board in their colours. A name keeps the cell it was written in (a new one takes the
        /// first free cell), so a wiped name leaves a grey smear in its own place instead of the list jumping up.</summary>
        public void ShowBoard(LineBoardView b, System.Func<int, string> nameOf, System.Func<int, int> lookOf, float dt)
        {
            if (_board == null || b == null) return;
            string head = F2("v5.board.header", b.Needed);
            if (_header.text != head) _header.text = head;
            // names that left: a grey smear for a moment
            for (int i = 0; i < _rows.Count; i++)
            {
                if (_rowSlot[i] >= 0 && b.Names.Contains(_rowSlot[i])) continue;
                if (_rowSlot[i] < 0 && _rowFade[i] <= 0f) continue;
                _rowFade[i] = Mathf.Max(0f, (_rowSlot[i] >= 0 ? 0.6f : _rowFade[i]) - dt * 0.35f);
                _rowSlot[i] = -1;
                _rows[i].color = new Color(0.55f, 0.55f, 0.58f, _rowFade[i]);
                if (_rowFade[i] <= 0f) _rows[i].text = "";
            }
            // names that came: the first free cell (a clean one first, else one still smeared)
            for (int n = 0; n < b.Names.Count; n++)
            {
                int slot = b.Names[n];
                if (_rowSlot.Contains(slot)) continue;
                int at = -1;
                for (int i = 0; i < _rows.Count && at < 0; i++) if (_rowSlot[i] < 0 && _rowFade[i] <= 0f) at = i;
                for (int i = 0; i < _rows.Count && at < 0; i++) if (_rowSlot[i] < 0) at = i;
                if (at < 0) break;
                _rowSlot[at] = slot;
                _rowFade[at] = 1f;
                _rows[at].text = nameOf(slot);
                var c = LookColor(lookOf(slot));
                _rows[at].color = new Color(c.r * 0.85f, c.g * 0.85f, c.b * 0.85f, 1f);
            }
            // "Elektrik Kesildi": too dark to read the names
            for (int i = 0; i < _rows.Count; i++) if (_rows[i].gameObject.activeSelf == _dark) _rows[i].gameObject.SetActive(!_dark);
            bool locked = b.Locked;
            if (_lockStamp.gameObject.activeSelf != locked)
            {
                _lockStamp.gameObject.SetActive(locked);
                _lockStamp.text = Loc.T("v5.board.stamp");
            }
        }

        static string F2(string key, params object[] a) { return string.Format(Loc.T(key), a); }

        // ------------------------------------------------------------------ the room's moving parts

        /// <summary>One frame of the room from the host's state and my view: vault, camera, monitor, machine, chairs, hoop,
        /// printer; the items (<paramref name="hand"/> says where a carrier's hands are; my own item goes in front of
        /// <paramref name="cam"/>).</summary>
        public void ShowState(RoomState s, LineCountView cv, int me, Camera cam, float dt, double now)
        {
            if (s == null) s = _empty;
            // the vault door (1.6 s), its wheel and dial, the lock lamps
            // (hinged on the right: it opens to −90°, away from the left lock)
            float want = s.VaultOpen ? -90f : 0f;
            _doorAngle = Mathf.MoveTowards(_doorAngle, want, 65f * dt);
            if (_door != null) _door.localRotation = Quaternion.Euler(0f, _doorAngle, 0f);
            bool turning = s.VaultOpen && _doorAngle > -89f || s.LockProgress > 0.02f;
            _wheelSpin += (turning ? 260f : 0f) * dt;
            if (_wheel != null) _wheel.localRotation = Quaternion.Euler(0f, 0f, _wheelSpin);
            if (_dial != null) _dial.localRotation = Quaternion.Euler(0f, 0f, -_wheelSpin * 1.7f);
            SetDoorBlock(s.VaultOpen);
            if (_lampL != null) _lampL.sharedMaterial = s.VaultOpen ? _lampOpen : s.LockL >= 0 ? _lampHeld : _lampOff;
            if (_lampR != null) _lampR.sharedMaterial = s.VaultOpen ? _lampOpen : s.LockR >= 0 ? _lampHeld : _lampOff;
            // the camera: watching, looking at whoever turns it, or at the wall
            float camWant = CameraYaw;
            if (s.CameraTurned) camWant = CameraWallYaw;
            RoomPose holder;
            if (s.CamHolder >= 0 && TryPose(s.CamHolder, me, out holder))
            {
                var d = new Vector2(holder.X - CameraPos.x, holder.Z - CameraPos.z);
                float toHolder = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
                camWant = Mathf.LerpAngle(toHolder, s.CameraTurned ? CameraYaw : CameraWallYaw, Mathf.Clamp01(s.CamProgress - 0.15f) * 0.6f);
            }
            if (float.IsNaN(_camYaw)) _camYaw = camWant;
            _camYaw = Mathf.MoveTowardsAngle(_camYaw, camWant, 120f * dt);
            if (_camHead != null) _camHead.localRotation = Quaternion.Euler(0f, _camYaw - 90f, 0f);
            TickFeed(_camYaw);
            // the machine: counting → rollers turn and the beacon spins; sealed → green, still
            int counted = 0, total = cv != null ? cv.RoomBundles : 0;
            bool busy = false;
            if (cv != null)
                foreach (var b in cv.Bundles)
                {
                    if (b == null) continue;
                    if (b.State == LineBundle.Counted || b.State == LineBundle.Machine && b.DoneAt <= now) counted++;
                    else if (b.State == LineBundle.Machine) busy = true;
                }
            if (cv != null && cv.Counted > counted) counted = cv.Counted;
            if (_display != null)
            {
                string txt = cv != null && cv.Sealed ? total + "/" + total + "  OK" : counted + "/" + total;
                if (_display.text != txt) _display.text = txt;
                _display.color = cv != null && cv.Sealed ? new Color(0.5f, 1f, 0.55f) : busy ? new Color(1f, 0.85f, 0.35f) : new Color(0.55f, 1f, 0.6f);
            }
            _beaconT += dt * (busy ? 1f : 0f);
            if (_beacon != null) _beacon.localRotation = Quaternion.Euler(0f, _beaconT * 400f, 0f);
            if (_rollers != null && busy) _rollers.localRotation *= Quaternion.Euler(-720f * dt, 0f, 0f);
            // the hoop's tally and the net's swish
            if (_tally != null)
            {
                string tally = s.HoopTally > 0 ? s.HoopTally.ToString() : "";
                if (_tally.text != tally) _tally.text = tally;
                if (cam != null) Billboard(_tally.transform, cam);
            }
            _netKick = Mathf.Max(0f, _netKick - dt * 2.5f);
            if (_net != null) _net.localScale = new Vector3(1f + _netKick * 0.25f, 1f - _netKick * 0.3f, 1f + _netKick * 0.25f);
            _plungeT = Mathf.Max(0f, _plungeT - dt * 6f);
            if (_plunger != null) _plunger.localPosition = new Vector3(_plunger.localPosition.x, 0.0715f - 0.012f * _plungeT, _plunger.localPosition.z);
            // chairs
            for (int i = 0; i < _chairs.Count && i < s.Chairs.Length; i++)
            {
                var c = s.Chairs[i];
                var t = _chairs[i];
                var target = new Vector3(c.Pos.x, 0f, c.Pos.y);
                t.localPosition = Vector3.Lerp(t.localPosition, target, 1f - Mathf.Exp(-14f * dt));
                t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(0f, c.Yaw, 0f), 1f - Mathf.Exp(-14f * dt));
            }
            ShowItems(s, cv, me, cam, now);
            TickBits(dt);
            if (s.PrinterLeft > 0.05f && Shown) Sheets(dt);
        }

        static readonly RoomState _empty = new RoomState();

        /// <summary>Where a colleague (or I, in the mocks) stands now.</summary>
        bool TryPose(int slot, int me, out RoomPose p)
        {
            if (slot == me && RoomSync.TryGetLocal(out p)) return true;
            return RoomSync.TryGet(slot, out p);
        }

        // ------------------------------------------------------------------ items

        Transform ItemVisual(RoomItem it)
        {
            Transform t;
            if (_items.TryGetValue(it.Id, out t) && t != null) return t;
            if (it.Kind == RoomItem.KindContract) t = Contract();
            else
            {
                string model = it.Kind == RoomItem.KindBundle ? "KitBundle" : it.Kind == RoomItem.KindBall ? "KitPaperBall" : it.Kind == RoomItem.KindCoffee ? "Mug" : "RubberDuck";
                t = Put(model, Vector3.zero, 0f).transform;
            }
            t.name = "Item" + it.Id;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _items[it.Id] = t;
            return t;
        }

        void ShowItems(RoomState s, LineCountView cv, int me, Camera cam, double now)
        {
            var seen = _seenItems;
            seen.Clear();
            int queue = 0, outs = 0;
            foreach (var it in s.Items)
            {
                var t = ItemVisual(it);
                seen.Add(it.Id);
                Vector3 pos = it.Pos;
                Quaternion rot = Quaternion.Euler(it.Tilt, it.Yaw, 0f);
                bool show = true;
                // a bundle the machine took: waiting in the hopper, then out in the tray
                LineBundleView bv = null;
                if (it.Kind == RoomItem.KindBundle && cv != null)
                    foreach (var b in cv.Bundles) if (b != null && b.Id == it.Id) { bv = b; break; }
                if (bv != null && bv.State != LineBundle.Pool)
                {
                    bool done = bv.State == LineBundle.Counted || bv.DoneAt <= now;
                    if (done) { pos = MachineOut + new Vector3(0.03f * (outs % 2), 0.085f * (outs / 2 % 5), 0.12f * (outs / 10)); rot = Quaternion.Euler(0f, 90f, 0f); outs++; }
                    else { pos = MachineIn + new Vector3(0f, 0.085f * queue, 0f); rot = Quaternion.Euler(0f, 0f, 0f); queue++; }
                }
                else if (it.State == RoomItem.Carried && it.Carrier >= 0)
                {
                    if (it.Carrier == me && cam != null && !RoomsPresenter.MockThirdPerson)
                    {
                        // mine: in front of my camera, lower right
                        var ct = cam.transform;
                        Vector3 w = ct.position + ct.forward * 0.5f + ct.right * 0.17f - ct.up * 0.24f;
                        t.position = w;
                        t.rotation = ct.rotation * Quaternion.Euler(it.Kind == RoomItem.KindContract ? -62f : -12f, it.Kind == RoomItem.KindBundle ? 70f : 20f, 0f);
                        t.gameObject.SetActive(true);
                        continue;
                    }
                    var a = AvatarOf(it.Carrier);
                    if (a == null || a.Bean == null || !a.Bean.gameObject.activeSelf) show = false;
                    else
                    {
                        var bt = a.Bean.transform;
                        t.position = bt.TransformPoint(new Vector3(0f, a.HandY, 0.36f));
                        t.rotation = bt.rotation * Quaternion.Euler(0f, it.Kind == RoomItem.KindBundle ? 90f : 0f, 0f);
                        t.gameObject.SetActive(true);
                        continue;
                    }
                }
                else if (it.State == RoomItem.Home && it.Kind == RoomItem.KindBall) show = false; // (in the basket's heap)
                else if (it.State == RoomItem.Home && (it.Kind == RoomItem.KindContract || it.Kind == RoomItem.KindCoffee)) show = false; // (not made yet)
                if (t.gameObject.activeSelf != show) t.gameObject.SetActive(show);
                if (!show) continue;
                Vector3 world = World(pos);
                // interpolate between the host's 15 Hz updates
                t.position = (t.position - world).sqrMagnitude < 1.5f ? Vector3.Lerp(t.position, world, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime)) : world;
                t.rotation = Quaternion.Slerp(t.rotation, transform.rotation * rot, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }
            foreach (var kv in _items) if (!seen.Contains(kv.Key) && kv.Value != null && kv.Value.gameObject.activeSelf) kv.Value.gameObject.SetActive(false);
        }

        readonly HashSet<int> _seenItems = new HashSet<int>();

        /// <summary>The item visual a ray points at (for picking up): id, or -1.</summary>
        public int HoverItem(Ray ray, float reach, RoomState s, int me)
        {
            if (s == null) return -1;
            int best = -1;
            float bd = reach;
            foreach (var it in s.Items)
            {
                if (it.State == RoomItem.Carried || it.State == RoomItem.Machine) continue;
                if (it.Kind == RoomItem.KindBall && it.State == RoomItem.Home) continue;
                if (it.Kind == RoomItem.KindBundle && it.State == RoomItem.Home && !s.VaultOpen) continue;
                if ((it.Kind == RoomItem.KindContract || it.Kind == RoomItem.KindCoffee) && it.State == RoomItem.Home) continue;
                if (it.Kind == RoomItem.KindCoffee && it.State == RoomItem.Placed) continue;
                Transform t;
                if (!_items.TryGetValue(it.Id, out t) || t == null || !t.gameObject.activeSelf) continue;
                Vector3 c = t.position + Vector3.up * (it.Kind == RoomItem.KindBall ? 0f : 0.05f);
                float r = it.Kind == RoomItem.KindBundle ? 0.17f : 0.13f;
                Vector3 oc = c - ray.origin;
                float along = Vector3.Dot(oc, ray.direction);
                if (along < 0f || along > bd) continue;
                float off = (oc - ray.direction * along).magnitude;
                if (off > r) continue;
                bd = along;
                best = it.Id;
            }
            return best;
        }

        /// <summary>Müşteri Teklifi's contract: a sheet with a red seal and a few lines of print.</summary>
        Transform Contract()
        {
            var root = new GameObject("Contract").transform;
            root.SetParent(_art, false);
            var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(paper.GetComponent<Collider>());
            paper.transform.SetParent(root, false);
            paper.transform.localScale = new Vector3(0.21f, 0.004f, 0.297f);
            paper.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            paper.GetComponent<Renderer>().sharedMaterial = Mat("M_RmBillPaper", new Color(0.97f, 0.96f, 0.92f));
            for (int i = 0; i < 5; i++)
            {
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(line.GetComponent<Collider>());
                line.transform.SetParent(root, false);
                line.transform.localScale = new Vector3(i == 0 ? 0.12f : 0.16f, 0.001f, 0.008f);
                line.transform.localPosition = new Vector3(0f, 0.0045f, 0.1f - i * 0.03f);
                line.GetComponent<Renderer>().sharedMaterial = Mat("M_RmGraphite", new Color(0.25f, 0.25f, 0.28f));
            }
            var seal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(seal.GetComponent<Collider>());
            seal.transform.SetParent(root, false);
            seal.transform.localScale = new Vector3(0.05f, 0.002f, 0.05f);
            seal.transform.localPosition = new Vector3(0.05f, 0.005f, -0.1f);
            seal.GetComponent<Renderer>().sharedMaterial = Mat("M_RmSeal", new Color(0.75f, 0.1f, 0.1f));
            return root;
        }

        public Vector3 ItemWorld(int id) { Transform t; return _items.TryGetValue(id, out t) && t != null ? t.position : World(Vector3.zero); }

        // ------------------------------------------------------------------ effects

        /// <summary>A host noise heard in this room: its sound (3D) and its picture (sheets, a swish, a plunger).</summary>
        public void PlayFx(RoomFx fx)
        {
            Vector3 at = World(fx.Pos);
            float vol = Mathf.Clamp01(0.35f + fx.Loudness * 0.65f);
            switch (fx.Kind)
            {
                case RoomNoise.Impact: Sfx.PlayAt("thud", at, vol * 0.8f, Random.Range(0.9f, 1.25f)); break;
                case RoomNoise.BundleThud: Sfx.PlayAt("box_drop", at, vol * 0.7f, Random.Range(0.95f, 1.1f)); break;
                case RoomNoise.Squeak: Sfx.PlayAt("squeak", at, vol, Random.Range(0.9f, 1.15f)); break;
                case RoomNoise.Bell: Sfx.PlayAt("ding", at, vol); _plungeT = 1f; break;
                case RoomNoise.Printer: Sfx.PlayAt("print", at, vol); break;
                case RoomNoise.Vault: Sfx.PlayAt("vault_open", at, vol); Burst(World(new Vector3(-4.6f, 2.3f, 4.6f)), 26); break;
                case RoomNoise.LockClick: Sfx.PlayAt("lock_click", at, vol); break;
                case RoomNoise.MachineDing: Sfx.PlayAt("machine_ding", at, vol); break;
                case RoomNoise.Swish: Sfx.PlayAt("swish", at, vol); _netKick = 1f; Burst(World(HoopRim + Vector3.up * 0.3f), 10); break;
                case RoomNoise.Glug: Sfx.PlayAt("glug", at, vol); break;
                case RoomNoise.Vend: Sfx.PlayAt("vend_drop", at, vol); break;
                case RoomNoise.Coffee: Sfx.PlayAt("brew", at, vol); break;
                case RoomNoise.Marker: Sfx.PlayAt("marker", at, vol); break;
                case RoomNoise.ChairSpin: Sfx.PlayAt("chair_spin", at, vol); break;
                case RoomNoise.Foosball: Sfx.PlayAt("foos", at, vol); break;
                case RoomNoise.Seal: Sfx.PlayAt("seal", at, 1f); Burst(World(MachineOut + Vector3.up * 0.6f), 40); break;
                case RoomNoise.Pickup: Sfx.PlayAt("pickup", at, vol * 0.6f); break;
                case RoomNoise.Feed: Sfx.PlayAt("machine_whirr", at, vol); break;
                case RoomNoise.CameraTurn: Sfx.PlayAt("servo", at, vol); break;
                case RoomNoise.Keys: Sfx.PlayAt("click", at, vol * 0.7f, Random.Range(0.9f, 1.2f)); break;
                case RoomNoise.Flap: Sfx.PlayAt("drawer_thunk", at, vol * 0.6f, 1.6f); _flapT = 1f; break;
                case RoomNoise.DealBell: Sfx.PlayAt("ding", at, 1f); Sfx.PlayAt(fx.Arg != 0 ? "complete" : "deny", at, 0.8f); _plungeT = 1f; break;
                case RoomNoise.Sigh: Sfx.PlayAt("deny", at, vol * 0.45f, 0.7f); if (_client != null) _client.React(MeetingReaction.Slump, 1.2f); break;
                case RoomNoise.Paper: Sfx.PlayAt("prank_paper", at, vol * 0.7f); break;
                // "Elektrik Kesildi": the makas's ÇAT (loud: the whole hall hears where it came from)
                case RoomNoise.Snip: Sfx.PlayAt("snip", at, 1f, Random.Range(0.95f, 1.06f)); break;
            }
        }

        void Sheets(float dt)
        {
            if (_printer == null) return;
            if (Random.value < dt * 7f)
            {
                Transform t = null;
                int idx = -1;
                for (int i = 0; i < _sheets.Count; i++) if (!_sheets[i].gameObject.activeSelf) { t = _sheets[i]; idx = i; break; }
                if (t == null)
                {
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(q.GetComponent<Collider>());
                    q.name = "Sheet";
                    q.transform.SetParent(_art, false);
                    q.transform.localScale = new Vector3(0.21f, 0.297f, 1f);
                    q.GetComponent<Renderer>().sharedMaterial = Mat("M_RmCanvas", Color.white);
                    t = q.transform;
                    _sheets.Add(t);
                    _sheetVel.Add(Vector3.zero);
                    idx = _sheets.Count - 1;
                }
                t.position = _printer.TransformPoint(new Vector3(0f, 1.0f, -0.5f));
                t.rotation = Random.rotation;
                _sheetVel[idx] = _printer.TransformDirection(new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(1.4f, 2.4f), Random.Range(-2.4f, -1.2f)));
                t.gameObject.SetActive(true);
            }
        }

        /// <summary>Confetti: a burst of little bright paper bits from a world point.</summary>
        public void Burst(Vector3 at, int n)
        {
            if (!Shown) return;
            for (int k = 0; k < n; k++)
            {
                Transform t = null;
                int idx = -1;
                for (int i = 0; i < _bits.Count; i++) if (!_bits[i].gameObject.activeSelf) { t = _bits[i]; idx = i; break; }
                if (t == null)
                {
                    if (_bits.Count > 120) return;
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Destroy(q.GetComponent<Collider>());
                    q.name = "Bit";
                    q.transform.SetParent(_art, false);
                    q.transform.localScale = Vector3.one * 0.05f;
                    string[] mats = { "M_RmToonMustard", "M_RmToonTeal", "M_RmCherry", "M_RmToonCream", "M_RmBillGreen" };
                    q.GetComponent<Renderer>().sharedMaterial = Mat(mats[_bits.Count % mats.Length], Color.yellow);
                    t = q.transform;
                    _bits.Add(t);
                    _bitVel.Add(Vector3.zero);
                    idx = _bits.Count - 1;
                }
                t.position = at;
                t.rotation = Random.rotation;
                _bitVel[idx] = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(1.5f, 3.6f), Random.Range(-1.6f, 1.6f));
                t.gameObject.SetActive(true);
            }
        }

        void TickBits(float dt)
        {
            Step(_bits, _bitVel, dt, 0.35f);
            Step(_sheets, _sheetVel, dt, 0.9f);
        }

        void Step(List<Transform> list, List<Vector3> vel, float dt, float drag)
        {
            float floor = transform.position.y + 0.01f;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (!t.gameObject.activeSelf) continue;
                var v = vel[i];
                v += Vector3.down * 9.81f * dt * (drag > 0.5f ? 0.35f : 0.6f);
                v *= Mathf.Exp(-drag * dt);
                t.position += v * dt;
                t.rotation *= Quaternion.Euler(240f * dt, 160f * dt, 0f);
                vel[i] = v;
                if (t.position.y <= floor) { t.position = new Vector3(t.position.x, floor, t.position.z); vel[i] = Vector3.zero; t.gameObject.SetActive(false); }
            }
        }

        static void Billboard(Transform t, Camera cam)
        {
            Vector3 d = t.position - cam.transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 1e-4f) t.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        // ------------------------------------------------------------------ the roommates' characters

        public sealed class Avatar
        {
            public int Slot;
            public SeatedBean Bean;
            public TextMeshPro Tag, Say;
            public Transform Bill;
            public Vector2 Pos;
            public float Speed, ActT, HandY = 1.0f, Height = 1.7f;
            public int State;
            public byte Act;
        }

        readonly Dictionary<int, Avatar> _avatars = new Dictionary<int, Avatar>();

        public IEnumerable<Avatar> Avatars => _avatars.Values;

        public Avatar AvatarOf(int slot) { Avatar a; return _avatars.TryGetValue(slot, out a) ? a : null; }

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        /// <summary>The name tag over the head bone (the bean's crown is about 0.6 m above it, a bun a little more: the tag clears it).</summary>
        const float TagOverHead = 0.8f;
        static readonly int LocoHash = Animator.StringToHash("Locomotion");
        static readonly int CarryHash = Animator.StringToHash("CarryLoco");

        /// <summary>Makes sure exactly these colleagues have a character here (look = their colour).</summary>
        public void SyncAvatars(IList<int> slots, System.Func<int, int> lookOf, System.Func<int, string> nameOf)
        {
            var drop = new List<int>();
            foreach (var kv in _avatars) if (!slots.Contains(kv.Key)) drop.Add(kv.Key);
            foreach (int s in drop) { var a = _avatars[s]; if (a.Bean != null) Destroy(a.Bean.gameObject); _avatars.Remove(s); }
            foreach (int s in slots)
            {
                if (_avatars.ContainsKey(s)) continue;
                var a = new Avatar { Slot = s };
                var prefabs = _meeting != null ? _meeting.BeanPrefabs : null;
                int look = lookOf(s);
                if (prefabs != null && prefabs.Length > 0)
                {
                    // instantiated under an inactive holder so its idle state can be set before it wakes up
                    var holder = new GameObject("Holder");
                    holder.SetActive(false);
                    var bean = Instantiate(prefabs[Mathf.Clamp(look, 0, prefabs.Length - 1)], holder.transform);
                    bean.IdleState = "Locomotion";
                    bean.TalkState = "Locomotion";
                    bean.transform.SetParent(_art, false);
                    Destroy(holder);
                    foreach (var t in bean.GetComponentsInChildren<RoomTarget>(true)) Destroy(t);
                    foreach (var c in bean.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    bean.gameObject.name = "Colleague_" + s;
                    bean.gameObject.SetActive(true);
                    a.Bean = bean;
                    // the name tag sits just over the head, the spoken line just above it (they follow the head bone: Pose)
                    float top = bean.Head != null ? Mathf.Clamp(bean.Head.position.y - bean.transform.position.y + TagOverHead, 1.1f, 2.0f) : 1.6f;
                    a.Height = top;
                    a.HandY = Mathf.Clamp(top * 0.56f, 0.8f, 1.1f);
                    a.Tag = AvatarLabel(bean.transform, "NameTag", new Vector3(0f, top + 0.16f, 0f), nameOf(s), 1.5f, LookColor(look));
                    a.Say = AvatarLabel(bean.transform, "Say", new Vector3(0f, top + 0.42f, 0f), "", 1.1f, new Color(0.13f, 0.13f, 0.18f));
                    var bill = Put("RmBill", Vector3.zero, 0f, bean.transform);
                    a.Bill = bill.transform;
                    a.Bill.gameObject.SetActive(false);
                }
                _avatars[s] = a;
                // (somebody coming in while the lights are out is as grey as the rest)
                if (_dark) DarkLook(a, true);
            }
        }

        TextMeshPro AvatarLabel(Transform parent, string name, Vector3 at, string text, float size, Color color)
        {
            var tmp = Label(parent, at, new Vector2(2.4f, 0.32f), text, size, color);
            tmp.name = name;
            tmp.enableAutoSizing = false;
            tmp.fontSize = size;
            tmp.outlineWidth = 0.2f;
            tmp.outlineColor = new Color32(255, 255, 255, 220);
            return tmp;
        }

        static int ActState(byte act)
        {
            switch (act)
            {
                case RoomActs.Lock: return Animator.StringToHash("Fiddling");
                case RoomActs.Camera: return Animator.StringToHash("ReachUp");
                case RoomActs.Write: return Animator.StringToHash("Fiddling");
                case RoomActs.Wipe:
                case RoomActs.Erase: return Animator.StringToHash("Cleaning");
                case RoomActs.Pocket: return Animator.StringToHash("Fiddling");
                case RoomActs.Use: return Animator.StringToHash("Plugging");
                case RoomActs.Drink: return Animator.StringToHash("Drinking");
                case RoomActs.Feed: return Animator.StringToHash("Placing");
                case RoomActs.Throw: return Animator.StringToHash("Point");
                case RoomActs.Cheer: return Animator.StringToHash("Cheer");
                case RoomActs.Spin: return Animator.StringToHash("Wave");
                case RoomActs.Brew: return Animator.StringToHash("Brewing");
                default: return 0;
            }
        }

        /// <summary>One frame of a colleague's character from its (interpolated) pose.</summary>
        public void Pose(int slot, RoomPose p, string sayText, Camera cam, float dt, float pocketHold, float speech)
        {
            var a = AvatarOf(slot);
            if (a == null || a.Bean == null) return;
            var pos = p.Pos;
            float moved = dt > 0f ? (pos - a.Pos).magnitude / dt : 0f;
            a.Speed = Mathf.Lerp(a.Speed, (p.Flags & RoomSync.FlagMoving) != 0 ? Mathf.Min(moved, 2.4f) : 0f, 1f - Mathf.Exp(-10f * dt));
            a.Pos = pos;
            var tr = a.Bean.transform;
            tr.localPosition = new Vector3(pos.x, 0f, pos.y);
            tr.localRotation = Quaternion.Euler(0f, p.Yaw, 0f);
            a.Bean.SetGaze(0f, p.Pitch * 0.8f);
            int state = p.Act != RoomActs.None && p.Act != RoomActs.Monitor ? ActState(p.Act) : p.Carry >= 0 ? CarryHash : LocoHash;
            if (state == 0 || a.Bean.Anim != null && !a.Bean.Anim.HasState(0, state)) state = p.Carry >= 0 ? CarryHash : LocoHash;
            if (a.Bean.Anim != null && !a.Bean.Anim.HasState(0, state)) state = LocoHash;
            if (state != a.State) { a.State = state; a.Bean.SetBodyState(state); }
            if (a.Bean.Anim != null) a.Bean.Anim.SetFloat(SpeedHash, a.Speed);
            a.Bean.SetTalking(speech > 0.05f, speech);
            // the pocket: a bill from the bundle in the hands to the hip, over the hold
            bool pocket = p.Act == RoomActs.Pocket;
            a.ActT = pocket ? Mathf.Min(1f, a.ActT + dt / Mathf.Max(0.2f, pocketHold)) : 0f;
            if (a.Bill != null)
            {
                if (a.Bill.gameObject.activeSelf != pocket) a.Bill.gameObject.SetActive(pocket);
                if (pocket)
                {
                    float t = a.ActT;
                    a.Bill.localPosition = Vector3.Lerp(new Vector3(0.02f, a.HandY + 0.05f, 0.34f), new Vector3(0.26f, a.HandY - 0.2f, 0.02f), t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.08f;
                    a.Bill.localRotation = Quaternion.Euler(70f * t, 20f, 15f * t);
                }
            }
            a.Act = p.Act;
            // name and words ride on the head (it leans, bends, ducks), never a metre over it
            if (a.Bean.Head != null)
            {
                Vector3 head = a.Bean.Head.position;
                float floor = tr.position.y + 1.0f;
                if (a.Tag != null) a.Tag.transform.position = new Vector3(head.x, Mathf.Max(floor, head.y + TagOverHead), head.z);
                if (a.Say != null) a.Say.transform.position = new Vector3(head.x, Mathf.Max(floor, head.y + TagOverHead) + 0.27f, head.z);
            }
            if (a.Tag != null && cam != null) { Billboard(a.Tag.transform, cam); Near(a.Tag, cam); }
            if (a.Say != null)
            {
                string want = sayText ?? "";
                if (a.Say.text != want) a.Say.text = want;
                if (cam != null) { Billboard(a.Say.transform, cam); Near(a.Say, cam); }
            }
        }

        /// <summary>Someone right next to me: the name and the words shrink (same size on screen under 3 m) and fade out
        /// under a metre, so a shoulder in my face is not a wall of letters.</summary>
        static void Near(TextMeshPro t, Camera cam)
        {
            float d = Vector3.Distance(t.transform.position, cam.transform.position);
            float k = Mathf.Clamp(d / 3f, 0.35f, 1f);
            if (Mathf.Abs(t.transform.localScale.x - k) > 0.005f) t.transform.localScale = new Vector3(k, k, k);
            float alpha = Mathf.Clamp01((d - 0.8f) / 0.6f);
            if (Mathf.Abs(t.alpha - alpha) > 0.01f) t.alpha = alpha;
        }

        public void HideAvatar(int slot)
        {
            var a = AvatarOf(slot);
            if (a != null && a.Bean != null && a.Bean.gameObject.activeSelf) a.Bean.gameObject.SetActive(false);
        }

        public void ShowAvatar(int slot)
        {
            var a = AvatarOf(slot);
            if (a != null && a.Bean != null && !a.Bean.gameObject.activeSelf) a.Bean.gameObject.SetActive(true);
        }
    }
}
