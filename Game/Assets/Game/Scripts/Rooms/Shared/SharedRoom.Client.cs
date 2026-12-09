using System.Collections.Generic;
using BirimizKovulacak.Core;
using TMPro;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// "Müşteri Odası", the client room of Müşteri Teklifi (docs/V6_SHARED_ROOMS.md): the vault room's shell dressed as a
    /// client meeting room. The client (a manager bean in a suit) sits at a desk with the deal bell on it, a patience
    /// bubble over its head; the split-flap price board stands at the desk, the note board ("Bütçe: N") hangs on the wall
    /// behind it; the terminal with the client's file is on the far west side behind a shelf, the printer beside it; the
    /// coffee machine is on the counter NE; the hoop, the paper basket, the water cooler, two swivel chairs and the duck are
    /// the toys. What the screen shows comes from my own view only (my file, or what I read over an Analist's shoulder).
    /// </summary>
    public sealed partial class SharedRoom
    {
        Transform _terminal, _priceBoard, _flap, _noteBoard, _patienceFill, _bubble, _clientDesk;
        SeatedBean _client;
        TextMeshPro _screenText, _priceText, _priceHead, _noteText, _noteBy, _bubbleText;
        Renderer _screenRend, _fillRend;
        Material _screenOff, _screenOn, _fillGood, _fillMid, _fillBad;
        Vector3 _clientSeat;
        float _patience = 1f, _flapT, _walkT = -1f, _dealT = -1f;
        int _priceShown = -1, _lostShown = -1, _claimShown = -1;
        string _screenSig, _noteSig;
        bool _dealShown;
        /// <summary>Where the Satışçı stands to price and ring (the first of <see cref="ClientStands"/>), the note board's
        /// stand, the terminal's stand (the Analist) and the place behind it for reading over the shoulder.</summary>
        public Vector2 NoteStand, TerminalStand, ShoulderStand;

        // ------------------------------------------------------------------ building (14 × 10 m, the vault room's shell)

        void BuildClient()
        {
            Min = new Vector2(-7f, -5f);
            Max = new Vector2(7f, 5f);
            Spawn = new Vector2(1.5f, -4.2f);
            SpawnYaw = -10f;
            Shell("M_RmFloorOak", "M_RmCherry", 0.9f, 2.1f, null, 3, 2);

            // the client's desk (north middle), its chair, the deal bell, the places for the contract and the coffee
            // (a built desk: the kit's tables are round and small for the bell, the contract and the coffee)
            float top = 0.76f;
            var desk = new GameObject("ClientDesk").transform;
            desk.SetParent(_art, false);
            desk.localPosition = new Vector3(0.4f, 0f, 2.55f);
            _clientDesk = desk;
            var deskTop = Mat("M_RmPanelWood", new Color(0.54f, 0.35f, 0.23f));
            var deskBody = Mat("M_RmWalnutDark", new Color(0.25f, 0.16f, 0.1f));
            Part("Top", desk, new Vector3(0f, top - 0.025f, 0f), new Vector3(1.9f, 0.05f, 0.9f), deskTop);
            Part("Front", desk, new Vector3(0f, 0.38f, -0.4f), new Vector3(1.8f, 0.66f, 0.03f), deskBody);
            Part("SideL", desk, new Vector3(-0.9f, 0.37f, 0f), new Vector3(0.05f, 0.74f, 0.86f), deskBody);
            Part("SideR", desk, new Vector3(0.9f, 0.37f, 0f), new Vector3(0.05f, 0.74f, 0.86f), deskBody);
            Part("Trim", desk, new Vector3(0f, top - 0.06f, -0.43f), new Vector3(1.86f, 0.03f, 0.03f), Mat("M_RmBrass", new Color(0.79f, 0.6f, 0.25f)));
            Block(new Bounds(new Vector3(0.4f, 0.4f, 2.55f), new Vector3(1.9f, 0.8f, 0.9f)), Walk | Solid);
            Put("KitChair", new Vector3(0.4f, 0f, 3.45f), 180f);
            Block(new Bounds(new Vector3(0.4f, 0.5f, 3.45f), new Vector3(0.6f, 1f, 0.6f)), Walk);
            _clientSeat = new Vector3(0.4f, 0f, 3.45f);
            ClientHead = new Vector3(0.4f, 1.3f, 3.4f);
            ContractSpot = new Vector3(0.35f, top + 0.004f, 2.35f);
            CoffeeSpot = new Vector3(1.0f, top, 2.45f);
            var bell = Put("KitBell", new Vector3(-0.2f, top, 2.3f), 15f);
            _bell = bell.transform;
            AddSpot(RoomSpot.DealBell, new Vector3(-0.2f, top + 0.05f, 2.3f), new Vector2(-0.2f, 1.55f), 0f, new Vector3(0.3f, 0.25f, 0.3f), 2.3f);
            AddSpot(RoomSpot.ClientDesk, new Vector3(0.55f, top + 0.05f, 2.4f), new Vector2(0.6f, 1.55f), 0f, new Vector3(1.2f, 0.2f, 0.6f), 2.4f, new Vector3(0.6f, top + 0.05f, 2.5f));
            ClientStands.Add(new Vector2(1.3f, 1.55f));
            ClientStands.Add(new Vector2(-0.6f, 1.5f));
            ClientStands.Add(new Vector2(2.6f, 1.45f));
            Put("RmRug", new Vector3(0.6f, 0.005f, 2.0f), 0f, null, 1.3f);
            Put("Magazines", new Vector3(-0.3f, top, 2.75f), 70f);

            // the split-flap price board at the desk's right (faces the room), its two knobs
            BuildPriceBoard(new Vector3(2.35f, 0f, 2.75f));
            // the note board on the wall behind the client ("Bütçe: N")
            BuildNoteBoard(new Vector3(-2.3f, 0f, 5f));

            // the terminal far west, behind a shelf; the printer beside it
            var term = Prop("KitMonitorDesk", -6.25f, -0.6f, -90f, All);
            _terminal = term.transform;
            ScreenPos = new Vector3(-6.25f + 0.2135f, 1.05f, -0.6f);
            ScreenNormal = Vector3.right;
            TerminalStand = new Vector2(-5.4f, -0.6f);
            ShoulderStand = new Vector2(-4.5f, -1.55f);
            AddSpot(RoomSpot.Terminal, ScreenPos, TerminalStand, -90f, new Vector3(0.12f, 0.4f, 0.55f), 2.4f);
            Prop("KitShelfUnit", -5.0f, 1.45f, -90f, All);
            Prop("KitPlantBig", -4.4f, -2.7f, 20f, Walk | Sight, 0f, 1f, 0.38f);
            var printer = Prop("Printer", -6.62f, -3.4f, -90f, All);
            _printer = printer.transform;
            PrintTray = Local(_printer.TransformPoint(new Vector3(0f, 0f, -0.42f)));
            PrintTray.y = Mathf.Min(LocalBounds(printer).max.y, 1.1f) * 0.62f;
            AddSpot(RoomSpot.Printer, new Vector3(-6.3f, 1.0f, -3.4f), new Vector2(-5.6f, -3.4f), -90f, new Vector3(0.7f, 0.5f, 1.0f), 2.3f, new Vector3(-6.62f, 0.6f, -3.4f));
            Prop("FileCabinet", -6.72f, -2.2f, -90f, All);
            Sign(new Vector3(-7f, 2.42f, -0.6f), -90f, "v5.room.sign.terminal");

            // the coffee corner NE
            var c1 = Prop("CounterModule", 5.6f, 4.69f, 0f, All);
            Prop("CounterModule", 6.6f, 4.69f, 0f, All);
            float ctop = Mathf.Min(LocalBounds(c1).max.y, 0.95f);
            Put("CoffeeMachine", new Vector3(6.55f, ctop, 4.75f), 0f);
            AddSpot(RoomSpot.Coffee, new Vector3(6.55f, ctop + 0.3f, 4.6f), new Vector2(6.55f, 3.85f), 0f, new Vector3(0.6f, 0.7f, 0.6f), 2.2f);
            CoffeeTray = new Vector3(6.0f, ctop, 4.55f);
            Put("MugShelf", new Vector3(5.4f, ctop, 4.85f), 0f);
            Put("UpperCabinet", new Vector3(6.1f, 1.95f, 5f), 0f);
            var cooler = Prop("WaterCooler", 6.78f, 1.6f, 90f, All);
            AddSpot(RoomSpot.Cooler, new Vector3(6.55f, 0.85f, 1.6f), new Vector2(6.0f, 1.6f), 90f, new Vector3(0.45f, 1.4f, 0.45f), 2.2f, new Vector3(6.78f, 0.75f, 1.6f));

            // the fun corner SE: paper basket + hoop
            Prop("KitPaperBasket", 5.05f, -4.35f, 0f, Walk | Solid);
            BallHome = new Vector3(5.05f, 0.5f, -4.35f);
            AddSpot(RoomSpot.Basket, new Vector3(5.05f, 0.45f, -4.35f), new Vector2(5.05f, -3.6f), 180f, new Vector3(0.5f, 0.6f, 0.5f), 2.4f, new Vector3(5.05f, 0.25f, -4.35f));
            var hoop = Prop("KitHoop", 6.64f, -2.6f, 90f, Walk);
            _hoop = hoop.transform;
            HoopRim = new Vector3(6.64f, 1.45f, -2.6f);
            Solids.Add(new Bounds(new Vector3(6.64f, 0.25f, -2.6f), new Vector3(0.4f, 0.5f, 0.4f)));
            Solids.Add(new Bounds(new Vector3(6.95f, 1.7f, -2.6f), new Vector3(0.08f, 0.6f, 0.7f)));
            AddSpot(RoomSpot.Hoop, HoopRim, new Vector2(4.2f, -2.6f), 90f, new Vector3(0.5f, 0.3f, 0.5f), 1.2f);

            // the waiting corner SW: two swivel chairs round a small table with the duck
            var side = Prop("CoffeeTableSmall", -2.4f, -3.9f, 0f, Walk | Solid);
            DuckHome = new Vector3(-2.3f, LocalBounds(side).max.y, -3.85f);
            Chair(-3.35f, -3.55f, 60f);
            Chair(-1.45f, -3.55f, -60f);
            Prop("KitPlantBig", 6.35f, -0.6f, -40f, Walk | Sight, 0f, 1f, 0.38f);
            Prop("KitPlantBig", -6.3f, 4.3f, 30f, Walk | Sight, 0f, 1f, 0.38f);
            Put("WallClock", new Vector3(3.6f, 2.35f, 5f), 0f);
            Put("FireExtinguisher", new Vector3(-0.6f, 0f, -5f), 180f);
            Prop("Wastebasket", 3.4f, 2.9f, 0f, Walk | Solid);
            Put("Corkboard", new Vector3(3.8f, 1.45f, -5f), 180f);
            Sign(new Vector3(1.5f, 2.42f, -5f), 180f, "v5.room.sign.client");

            Corners.Add(new Vector2(-2.6f, -2.4f));
            Corners.Add(new Vector2(3.6f, -1.2f));
            Corners.Add(new Vector2(4.8f, 3.0f));
            Corners.Add(new Vector2(-5.6f, 3.6f));
        }

        Material Unlit(string name, Color c)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
            m.SetColor("_BaseColor", c);
            return m;
        }

        Transform Part(string name, Transform parent, Vector3 local, Vector3 size, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go.transform;
        }

        void BuildPriceBoard(Vector3 at)
        {
            var root = new GameObject("PriceBoard").transform;
            root.SetParent(_art, false);
            root.localPosition = at;
            _priceBoard = root;
            var frame = Mat("M_RmWalnutDark", new Color(0.25f, 0.16f, 0.1f));
            var black = Mat("M_RmBlack", new Color(0.08f, 0.08f, 0.09f));
            var brass = Mat("M_RmBrass", new Color(0.79f, 0.6f, 0.25f));
            Part("Leg", root, new Vector3(-0.38f, 0.55f, 0.05f), new Vector3(0.06f, 1.1f, 0.06f), frame);
            Part("Leg", root, new Vector3(0.38f, 0.55f, 0.05f), new Vector3(0.06f, 1.1f, 0.06f), frame);
            Part("Foot", root, new Vector3(0f, 0.03f, 0.05f), new Vector3(0.95f, 0.06f, 0.36f), frame);
            Part("Panel", root, new Vector3(0f, 1.5f, 0.05f), new Vector3(1.0f, 0.86f, 0.08f), frame);
            Part("Face", root, new Vector3(-0.1f, 1.43f, 0f), new Vector3(0.5f, 0.56f, 0.02f), black);
            _flap = Part("Flap", root, new Vector3(-0.1f, 1.43f, -0.015f), new Vector3(0.4f, 0.48f, 0.02f), Unlit("M_FlapTile", new Color(0.12f, 0.12f, 0.13f)));
            Part("Split", root, new Vector3(-0.1f, 1.43f, -0.027f), new Vector3(0.42f, 0.008f, 0.004f), black);
            var up = Part("KnobUp", root, new Vector3(0.32f, 1.6f, -0.01f), new Vector3(0.16f, 0.14f, 0.06f), brass);
            var down = Part("KnobDown", root, new Vector3(0.32f, 1.3f, -0.01f), new Vector3(0.16f, 0.14f, 0.06f), brass);
            var arrow = new Color(0.2f, 0.12f, 0.05f);
            Label(up, new Vector3(0f, 0.005f, -0.034f), new Vector2(0.14f, 0.13f), "+", 2.4f, arrow);
            Label(down, new Vector3(0f, 0.01f, -0.034f), new Vector2(0.14f, 0.13f), "−", 2.4f, arrow);
            _priceText = Label(_flap, new Vector3(0f, 0f, -0.012f), new Vector2(0.38f, 0.46f), "?", 5.5f, new Color(1f, 0.93f, 0.7f));
            _priceText.name = "Price";
            _priceHead = Label(root, new Vector3(0f, 1.83f, -0.01f), new Vector2(0.92f, 0.14f), "", 1.3f, new Color(1f, 0.9f, 0.6f));
            _priceHead.name = "Header";
            Block(new Bounds(at + new Vector3(0f, 0.9f, 0.05f), new Vector3(1.0f, 1.8f, 0.36f)), Walk | Solid);
            Vector3 w(Vector3 l) { return at + l; }
            AddSpot(RoomSpot.PriceUp, w(new Vector3(0.32f, 1.6f, -0.04f)), new Vector2(at.x - 0.5f, 1.55f), 20f, new Vector3(0.2f, 0.16f, 0.1f), 2.4f);
            AddSpot(RoomSpot.PriceDown, w(new Vector3(0.32f, 1.3f, -0.04f)), new Vector2(at.x - 0.5f, 1.55f), 20f, new Vector3(0.2f, 0.16f, 0.1f), 2.4f);
        }

        void BuildNoteBoard(Vector3 wallAt)
        {
            var root = new GameObject("NoteBoard").transform;
            root.SetParent(_art, false);
            root.localPosition = new Vector3(wallAt.x, 0f, wallAt.z);
            _noteBoard = root;
            var white = new Material(Mat("M_RmWhiteboard", Color.white)) { name = "M_RmWhiteboardMatte_note" };
            if (white.HasProperty("_Smoothness")) white.SetFloat("_Smoothness", 0.2f);
            Part("Frame", root, new Vector3(0f, 1.55f, -0.02f), new Vector3(1.7f, 1.1f, 0.04f), Mat("M_RmTrim", new Color(0.48f, 0.3f, 0.2f)));
            Part("Surface", root, new Vector3(0f, 1.55f, -0.045f), new Vector3(1.6f, 1.0f, 0.02f), white);
            Part("Tray", root, new Vector3(0f, 0.98f, -0.08f), new Vector3(1.2f, 0.03f, 0.08f), Mat("M_RmTrim", new Color(0.48f, 0.3f, 0.2f)));
            var hand = HandFont();
            _noteText = Label(root, new Vector3(0f, 1.62f, -0.06f), new Vector2(1.5f, 0.5f), "", 5f, new Color(0.1f, 0.25f, 0.7f), hand, false);
            _noteText.name = "Claim";
            _noteBy = Label(root, new Vector3(0.2f, 1.2f, -0.06f), new Vector2(1.2f, 0.18f), "", 1.6f, new Color(0.3f, 0.3f, 0.35f), hand, false);
            _noteBy.name = "By";
            Block(new Bounds(new Vector3(wallAt.x, 1.55f, wallAt.z - 0.05f), new Vector3(1.7f, 1.1f, 0.1f)), Solid);
            NoteStand = new Vector2(wallAt.x, wallAt.z - 1.1f);
            AddSpot(RoomSpot.NoteBoard, new Vector3(wallAt.x, 1.5f, wallAt.z - 0.06f), NoteStand, 0f, new Vector3(1.6f, 1.0f, 0.1f), 3.0f);
        }

        // ------------------------------------------------------------------ the client and the live parts

        void BuildClientDynamic()
        {
            _screenOff = Unlit("M_TerminalOff", new Color(0.05f, 0.09f, 0.12f));
            _screenOn = Unlit("M_TerminalOn", new Color(0.06f, 0.2f, 0.26f));
            _fillGood = Unlit("M_PatienceGood", new Color(0.3f, 0.78f, 0.36f));
            _fillMid = Unlit("M_PatienceMid", new Color(0.97f, 0.74f, 0.2f));
            _fillBad = Unlit("M_PatienceBad", new Color(0.9f, 0.28f, 0.22f));
            if (_terminal != null)
            {
                var screen = _terminal.Find("Screen");
                _screenRend = Rend(screen);
                if (_screenRend != null) _screenRend.sharedMaterial = _screenOff;
                Vector3 at = screen != null ? screen.localPosition : new Vector3(0f, 1.05f, -0.2135f);
                // (the glass is 0.40 × 0.31 with rounded corners and a sticky note on its top-left: the text sits below it)
                _screenText = Label(_terminal, at + new Vector3(0f, 0.005f, -0.012f), new Vector2(0.34f, 0.23f), "", 0.26f, new Color(0.75f, 1f, 0.85f), null, false);
                _screenText.name = "ScreenText";
                _screenText.alignment = TextAlignmentOptions.Top;
                _screenText.textWrappingMode = TextWrappingModes.Normal;
                _screenText.fontSizeMin = 0.08f;
                _screenText.margin = new Vector4(0.008f, 0.004f, 0.008f, 0.004f);
            }
            // the client: a manager bean in the chair (faces the room)
            var prefabs = _meeting != null ? _meeting.BossPrefabs : null;
            if (prefabs != null && prefabs.Length > 0)
            {
                var src = prefabs[Mathf.Abs(Key * 7 + 3) % prefabs.Length];
                if (src != null)
                {
                    var holder = new GameObject("Holder");
                    holder.SetActive(false);
                    var bean = Instantiate(src, holder.transform);
                    bean.transform.SetParent(_art, false);
                    Destroy(holder);
                    foreach (var t in bean.GetComponentsInChildren<RoomTarget>(true)) Destroy(t);
                    foreach (var c in bean.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    bean.gameObject.name = "Client";
                    bean.transform.localPosition = _clientSeat;
                    bean.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    bean.RestFace = BeanFace.Cheerful;
                    bean.gameObject.SetActive(true);
                    _client = bean;
                    if (bean.Head != null) ClientHead = Local(bean.Head.position);
                }
            }
            // the patience bubble over the client's head
            _bubble = new GameObject("Patience").transform;
            _bubble.SetParent(_art, false);
            _bubble.localPosition = new Vector3(ClientHead.x, ClientHead.y + 0.75f, ClientHead.z);
            Part("Back", _bubble, new Vector3(0f, 0f, 0.01f), new Vector3(0.72f, 0.3f, 0.01f), Unlit("M_BubbleEdge", new Color(0.15f, 0.13f, 0.12f)));
            Part("Face", _bubble, new Vector3(0f, 0f, 0f), new Vector3(0.68f, 0.26f, 0.01f), Unlit("M_BubbleFace", new Color(1f, 0.98f, 0.93f)));
            Part("Track", _bubble, new Vector3(0f, -0.04f, -0.008f), new Vector3(0.58f, 0.06f, 0.004f), Unlit("M_BubbleTrack", new Color(0.82f, 0.8f, 0.76f)));
            var fillRoot = new GameObject("FillRoot").transform;
            fillRoot.SetParent(_bubble, false);
            fillRoot.localPosition = new Vector3(-0.29f, -0.04f, -0.012f);
            _fillRend = Part("Fill", fillRoot, new Vector3(0.29f, 0f, 0f), new Vector3(0.58f, 0.06f, 0.004f), _fillGood).GetComponent<Renderer>();
            _patienceFill = fillRoot;
            Part("Tail", _bubble, new Vector3(0f, -0.17f, 0f), new Vector3(0.06f, 0.06f, 0.01f), Unlit("M_BubbleFace2", new Color(1f, 0.98f, 0.93f)));
            _bubbleText = Label(_bubble, new Vector3(0f, 0.065f, -0.01f), new Vector2(0.64f, 0.1f), "", 0.75f, new Color(0.2f, 0.17f, 0.15f));
            _bubbleText.name = "PatienceText";
        }

        /// <summary>The client's file as I may see it now (my own as an Analist, else my latest reading of the open one);
        /// null when I see nothing of it.</summary>
        static string FileText(LineOfferView ov, int openBy, int me, out bool readable)
        {
            readable = false;
            if (ov == null || openBy < 0) return null;
            int budget, threshold, lost, coffee;
            bool accepted;
            if (openBy == me && ov.Role == LineOffer.RoleAnalyst && ov.LoggedIn && ov.Budget >= 0)
            {
                budget = ov.Budget; threshold = ov.Offered == 1 ? ov.Threshold : -1; accepted = ov.Accepted; lost = ov.Lost; coffee = ov.Coffee ? 1 : 0;
            }
            else
            {
                LineOfferSeenView s = null;
                foreach (var x in ov.Seen) if (x != null && x.Analyst == openBy && (s == null || x.Time > s.Time)) s = x;
                if (s == null) return null;
                budget = s.Budget; threshold = s.Threshold; accepted = s.Accepted; lost = s.Lost; coffee = s.Coffee;
            }
            readable = true;
            int live = Mathf.Max(1, budget + coffee * ov.CoffeeBonus - lost);
            var sb = new System.Text.StringBuilder();
            sb.Append("<b>").Append(Loc.T("v5.offer.file.title")).Append("</b>\n");
            sb.Append(F2("v5.offer.file.budget", live)).Append('\n');
            if (lost > 0 || coffee > 0) sb.Append("<size=75%>").Append(F2("v5.offer.file.base", budget, lost, coffee * ov.CoffeeBonus)).Append("</size>\n");
            if (threshold >= 0)
            {
                sb.Append("<color=#FFD36B>").Append(F2("v5.offer.file.commission", threshold, ov.Commission)).Append("</color>");
                if (accepted) sb.Append("\n<color=#FF8A7A><b>").Append(Loc.T("v5.offer.file.accepted")).Append("</b></color>");
            }
            else sb.Append("<size=80%>").Append(Loc.T("v5.offer.file.no_commission")).Append("</size>");
            return sb.ToString();
        }

        /// <summary>One frame of the client room from the host's state and my view: the terminal's screen, the price board's
        /// flaps, the note board, the client's patience and face, the deal (signed: a cheer and confetti; over the budget:
        /// the client gets up and walks out).</summary>
        public void ShowOffer(LineOfferView ov, RoomState s, int me, Camera cam, float dt, double now, System.Func<int, string> nameOf, System.Func<int, int> lookOf)
        {
            if (Kind != KindClient || ov == null) return;
            if (s == null) s = _empty;
            // the terminal
            bool readable;
            string file = FileText(ov, s.FileOpenBy, me, out readable);
            string screen = s.FileOpenBy < 0 ? "<b>" + Loc.T("v5.offer.file.title") + "</b>\n" + Loc.T("v5.offer.file.closed")
                : readable ? file : "<b>" + Loc.T("v5.offer.file.title") + "</b>\n" + F2("v5.offer.file.open_by", nameOf(s.FileOpenBy)) + "\n<size=140%>• • • • •</size>";
            if (_screenText != null && screen != _screenSig)
            {
                _screenSig = screen;
                _screenText.text = screen;
                if (_screenRend != null) _screenRend.sharedMaterial = s.FileOpenBy >= 0 ? _screenOn : _screenOff;
            }
            // the price board: a flip when the number changes
            int price = ov.Price;
            if (_priceText != null && price != _priceShown)
            {
                if (_priceShown >= 0) _flapT = 1f;
                _priceShown = price;
                _priceText.text = price > 0 ? price.ToString() : "?";
                if (_priceHead != null) _priceHead.text = Loc.T("v5.offer.board.price");
            }
            _flapT = Mathf.Max(0f, _flapT - dt * 4f);
            if (_flap != null) _flap.localRotation = Quaternion.Euler(Mathf.Sin(_flapT * Mathf.PI) * 80f, 0f, 0f);
            // the note board: the last claim
            LineOfferClaimView last = ov.Claims.Count > 0 ? ov.Claims[ov.Claims.Count - 1] : null;
            string note = last != null ? last.By + ":" + last.Value + ":" + ov.Claims.Count : "-";
            if (_noteText != null && note != _noteSig)
            {
                _noteSig = note;
                _noteText.text = last != null ? F2("v5.offer.note.claim", last.Value) : F2("v5.offer.note.empty");
                _noteText.color = last != null ? new Color(0.1f, 0.25f, 0.7f) : new Color(0.6f, 0.62f, 0.68f);
                _noteBy.text = last != null ? "— " + nameOf(last.By) : "";
                if (last != null) { var c = LookColor(lookOf(last.By)); _noteBy.color = new Color(c.r * 0.8f, c.g * 0.8f, c.b * 0.8f); }
            }
            // the client's patience: full while a Satışçı is near (or in the grace), draining towards the next lost point
            bool calm = ov.Attended || now < ov.GraceEnd || ov.Rung;
            if (ov.Lost != _lostShown) { if (_lostShown >= 0 && ov.Lost > _lostShown) _patience = 1f; _lostShown = ov.Lost; }
            if (calm) _patience = Mathf.MoveTowards(_patience, 1f, dt * 2f);
            else _patience = Mathf.Max(0.02f, _patience - dt / Mathf.Max(1f, ov.PatienceSeconds));
            if (ov.Rung) _patience = ov.Deal ? 1f : 0.02f; // signed: full; walked out: empty
            if (_patienceFill != null) _patienceFill.localScale = new Vector3(_patience, 1f, 1f);
            if (_fillRend != null) _fillRend.sharedMaterial = _patience > 0.6f ? _fillGood : _patience > 0.3f ? _fillMid : _fillBad;
            if (_bubbleText != null)
            {
                string bt = ov.Rung ? (ov.Deal ? Loc.T("v5.offer.bubble.deal") : Loc.T("v5.offer.bubble.walkout"))
                    : ov.Lost > 0 ? F2("v5.offer.bubble.lost", ov.Lost) + (ov.Coffee ? "  " + Loc.T("v5.offer.bubble.coffee") : "")
                    : ov.Coffee ? Loc.T("v5.offer.bubble.coffee") : Loc.T("v5.offer.bubble.waiting");
                if (_bubbleText.text != bt) _bubbleText.text = bt;
                _bubbleText.color = ov.Lost > 0 && !ov.Rung ? new Color(0.78f, 0.18f, 0.12f) : new Color(0.2f, 0.17f, 0.15f);
            }
            if (_bubble != null && cam != null) Billboard(_bubble, cam);
            if (_client != null && !ov.Rung)
                _client.RestFace = ov.Coffee && ov.Lost == 0 ? BeanFace.Cheerful : ov.Lost >= 2 ? BeanFace.Angry : !calm && _patience < 0.35f || ov.Lost == 1 ? BeanFace.Nervous : BeanFace.Neutral;
            // the deal: signed or the walk-out
            if (ov.Rung && !_dealShown)
            {
                _dealShown = true;
                if (ov.Deal)
                {
                    _dealT = 0f;
                    if (_client != null) { _client.RestFace = BeanFace.Cheerful; _client.React(MeetingReaction.Pleased, 2.5f); }
                    Burst(World(ContractSpot + Vector3.up * 0.4f), 36);
                }
                else
                {
                    _walkT = 0f;
                    if (_client != null) { _client.RestFace = BeanFace.Angry; _client.React(MeetingReaction.Angry, 1.2f); }
                }
            }
            if (!ov.Rung && _dealShown) { _dealShown = false; _walkT = _dealT = -1f; if (_client != null) { _client.gameObject.SetActive(true); _client.transform.localPosition = _clientSeat; _client.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); } }
            if (_walkT >= 0f && _client != null) WalkOut(dt);
            if (_dealT >= 0f) _dealT += dt;
        }

        // the walk-out: up, round the desk's west end, out of the door
        static readonly Vector3[] WalkPath = { new Vector3(0.4f, 0f, 3.45f), new Vector3(-1.6f, 0f, 3.35f), new Vector3(-1.6f, 0f, 1.0f), new Vector3(1.0f, 0f, -3.6f), new Vector3(1.5f, 0f, -4.9f) };

        void WalkOut(float dt)
        {
            _walkT += dt;
            float t = Mathf.Max(0f, _walkT - 1.2f) * 1.6f; // metres walked (after the angry second)
            var tr = _client.transform;
            float acc = 0f;
            for (int i = 0; i < WalkPath.Length - 1; i++)
            {
                float seg = (WalkPath[i + 1] - WalkPath[i]).magnitude;
                if (t <= acc + seg || i == WalkPath.Length - 2)
                {
                    float k = Mathf.Clamp01((t - acc) / seg);
                    Vector3 p = Vector3.Lerp(WalkPath[i], WalkPath[i + 1], k);
                    p.y = Mathf.Abs(Mathf.Sin(_walkT * 9f)) * 0.05f * (t > 0f ? 1f : 0f);
                    tr.localPosition = p;
                    Vector3 d = WalkPath[i + 1] - WalkPath[i];
                    if (t > 0f) tr.localRotation = Quaternion.Slerp(tr.localRotation, Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f), 1f - Mathf.Exp(-10f * dt));
                    if (k >= 1f && i == WalkPath.Length - 2 && tr.gameObject.activeSelf) tr.gameObject.SetActive(false);
                    break;
                }
                acc += seg;
            }
            if (_bubble != null) _bubble.localPosition = new Vector3(tr.localPosition.x, ClientHead.y + 1.0f, tr.localPosition.z);
            if (_bubble != null && !tr.gameObject.activeSelf) _bubble.gameObject.SetActive(false);
        }

        /// <summary>The note board and the price board in the world (mocks aim at them).</summary>
        public Vector3 NoteBoardWorld => _noteBoard != null ? _noteBoard.TransformPoint(new Vector3(0f, 1.55f, -0.05f)) : World(new Vector3(-2.3f, 1.55f, 4.95f));
        public Vector3 PriceBoardWorld => _priceBoard != null ? _priceBoard.TransformPoint(new Vector3(0f, 1.5f, 0f)) : World(new Vector3(2.35f, 1.5f, 2.75f));
        public Vector3 ClientWorld => World(ClientHead);
    }
}
