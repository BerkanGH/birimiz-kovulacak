using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// Building a shared room at runtime from the room kit (docs/V6_SHARED_ROOMS.md): the shell (floor, walls with the door,
    /// a teal / mustard wainscot, trims, ceiling with lamps), then the furniture. Every prop's footprint blocks walking, the
    /// tall ones (shelves, the partition, columns, big plants, the vault) also block sight, and flying items bounce off all
    /// of them. Props come from Resources/RoomKit.asset (fronts face −z, pivots at the bottom centre; wall props on the wall
    /// plane). The layouts are below: <see cref="BuildVault"/> and <see cref="BuildHall"/>; the client room is in SharedRoom.Client.cs.
    /// </summary>
    public sealed partial class SharedRoom
    {
        const int Walk = 1, Sight = 2, Solid = 4, All = 7;

        RoomKit _kit;
        MeetingRoom _meeting;
        TMP_FontAsset _font, _hand;
        readonly List<Light> _lights = new List<Light>();
        ReflectionProbe _probe;
        bool _shown = true, _probed;

        public static SharedRoom Build(MeetingRoom meeting, int key, int kind, Vector3 origin, Transform parent)
        {
            var go = new GameObject(kind == KindHall ? "SharedHall" : kind == KindClient ? "SharedClient_" + key : "SharedRoom_" + key);
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            go.transform.rotation = Quaternion.identity;
            var room = go.AddComponent<SharedRoom>();
            room.Key = key;
            room.Kind = kind;
            room._meeting = meeting;
            room._kit = RoomKit.Get();
            room._font = meeting != null && meeting.BallotLabel != null ? meeting.BallotLabel.font : null;
            room._art = new GameObject("Art").transform;
            room._art.SetParent(go.transform, false);
            room._phys = new GameObject("Phys").transform;
            room._phys.SetParent(go.transform, false);
            room._targets = new GameObject("Targets").transform;
            room._targets.SetParent(go.transform, false);
            if (kind == KindHall) room.BuildHall(); else if (kind == KindClient) room.BuildClient(); else room.BuildVault();
            room.BuildDynamic();
            Physics.SyncTransforms();
            return room;
        }

        /// <summary>Draw (and light) this room or keep only its colliders.</summary>
        public void SetShown(bool on)
        {
            if (_art != null && _art.gameObject.activeSelf != on) _art.gameObject.SetActive(on);
            _shown = on;
            if (on && !_probed && _probe != null) { _probed = true; _probe.RenderProbe(); }
        }

        public bool Shown => _shown && _art != null && _art.gameObject.activeSelf;

        // ------------------------------------------------------------------ helpers

        static void Tint(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        Material Mat(string name, Color fallback)
        {
            var m = _kit != null ? _kit.Mat(name) : null;
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name + "_fallback";
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", fallback);
            return m;
        }

        /// <summary>A kit model placed in the room (room-local, yaw about y); its colliders and room targets stripped.</summary>
        GameObject Put(string model, Vector3 pos, float yaw, Transform parent = null, float scale = 1f)
        {
            var src = _kit != null ? _kit.Model(model) : null;
            GameObject go;
            if (src != null)
            {
                go = Instantiate(src, parent != null ? parent : _art, false);
                go.name = model;
                // (the kit's own models come in with their axis conversion on the root node: moved into the parts here)
                var fix = KitFix(src);
                if (fix != Quaternion.identity) foreach (Transform c in go.transform) Rebase(c, fix);
            }
            else
            {
                // (a missing model must not break the room: a small marker box)
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(go.GetComponent<Collider>());
                go.name = model + "_missing";
                go.transform.SetParent(parent != null ? parent : _art, false);
                go.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
                pos.y += 0.2f;
            }
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (scale != 1f) go.transform.localScale = go.transform.localScale * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var t in go.GetComponentsInChildren<RoomTarget>(true)) Destroy(t);
            go.SetActive(true);
            return go;
        }

        // ------------------------------------------------------------------ the kit's axes

        static readonly Dictionary<Mesh, Mesh> Rebased = new Dictionary<Mesh, Mesh>();
        static bool _kitChecked;
        static Quaternion _kitTurn = Quaternion.identity;

        /// <summary>
        /// The rotation that turns a model's parts into the room's axes (y up, front −z). The Room props carry none (identity
        /// root); the kit's models (Models/Kit, Blender 5.2) keep the FBX axis conversion on their root node, so the parts below
        /// it are z-up. Their root rotation, plus a half turn when the vault's door would face +z (checked once on KitVault),
        /// is moved into every part and mesh (<see cref="Rebase"/>) so the room code can turn doors, wheels and heads about y.
        /// </summary>
        Quaternion KitFix(GameObject src)
        {
            var r = src.transform.localRotation;
            if (Quaternion.Angle(r, Quaternion.identity) < 0.5f) return Quaternion.identity;
            if (!_kitChecked)
            {
                _kitChecked = true;
                var vault = _kit != null ? _kit.Model("KitVault") : null;
                var door = vault != null ? vault.transform.Find("Door") : null;
                var lockL = vault != null ? vault.transform.Find("LockL") : null;
                if (door != null)
                {
                    var vr = vault.transform.localRotation;
                    Vector3 d = vr * door.localPosition;
                    if (d.z > 0f) _kitTurn = Quaternion.Euler(0f, 180f, 0f);
                    Vector3 l = lockL != null ? _kitTurn * (vr * lockL.localPosition) : Vector3.zero;
                    Debug.Log(string.Format("[Rooms] kit axes: root {0} door {1} lockL {2} turn {3}", vr.eulerAngles, _kitTurn * d, l, _kitTurn.eulerAngles));
                }
            }
            return _kitTurn * r;
        }

        /// <summary>One part of a model expressed in new parent axes (old → new = <paramref name="r"/>): its position, its
        /// rotation (the same turn about the new axes), its mesh (a rotated copy, made once), its parts.</summary>
        static void Rebase(Transform t, Quaternion r)
        {
            t.localPosition = r * t.localPosition;
            t.localRotation = r * t.localRotation * Quaternion.Inverse(r);
            Vector3 s = r * t.localScale;
            t.localScale = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
            var mf = t.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Mesh m;
                if (!Rebased.TryGetValue(mf.sharedMesh, out m) || m == null)
                {
                    m = Object.Instantiate(mf.sharedMesh);
                    m.name = mf.sharedMesh.name + "_y";
                    var v = m.vertices;
                    for (int i = 0; i < v.Length; i++) v[i] = r * v[i];
                    m.vertices = v;
                    var n = m.normals;
                    if (n != null && n.Length == v.Length) { for (int i = 0; i < n.Length; i++) n[i] = r * n[i]; m.normals = n; }
                    var tg = m.tangents;
                    if (tg != null && tg.Length == v.Length)
                    {
                        for (int i = 0; i < tg.Length; i++) { Vector3 a = r * new Vector3(tg[i].x, tg[i].y, tg[i].z); tg[i] = new Vector4(a.x, a.y, a.z, tg[i].w); }
                        m.tangents = tg;
                    }
                    m.RecalculateBounds();
                    Rebased[mf.sharedMesh] = m;
                }
                mf.sharedMesh = m;
            }
            foreach (Transform c in t) Rebase(c, r);
        }

        /// <summary>Room-local bounds of everything a model draws.</summary>
        Bounds LocalBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            bool any = false;
            var b = new Bounds(Local(go.transform.position), Vector3.zero);
            foreach (var r in rs)
            {
                if (r is ParticleSystemRenderer) continue;
                var wb = r.bounds;
                var lb = new Bounds(Local(wb.center), wb.size);
                if (!any) { b = lb; any = true; } else b.Encapsulate(lb);
            }
            return b;
        }

        /// <summary>A prop that blocks walking (its footprint), sight (a box collider) and / or flying items.</summary>
        GameObject Prop(string model, float x, float z, float yaw, int flags, float y = 0f, float scale = 1f, float footShrink = 0f)
        {
            var go = Put(model, new Vector3(x, y, z), yaw, null, scale);
            Block(LocalBounds(go), flags, footShrink);
            return go;
        }

        void Block(Bounds b, int flags, float footShrink = 0f)
        {
            // never past the walls (wall props reach into them)
            Vector3 mn = b.min, mx = b.max;
            mn.x = Mathf.Max(mn.x, Min.x); mx.x = Mathf.Min(mx.x, Max.x);
            mn.z = Mathf.Max(mn.z, Min.y); mx.z = Mathf.Min(mx.z, Max.y);
            if (mx.x <= mn.x || mx.z <= mn.z) return;
            var c = (mn + mx) * 0.5f;
            var s = mx - mn;
            if ((flags & Walk) != 0)
                Rects.Add(new Vector4(c.x, c.z, Mathf.Max(0.05f, s.x * 0.5f - footShrink), Mathf.Max(0.05f, s.z * 0.5f - footShrink)));
            if ((flags & Solid) != 0) Solids.Add(new Bounds(c, s));
            if ((flags & Sight) != 0) Collider(c, s);
        }

        BoxCollider Collider(Vector3 centre, Vector3 size)
        {
            var go = new GameObject("Block");
            go.transform.SetParent(_phys, false);
            go.transform.localPosition = centre;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            return bc;
        }

        RoomSpotInfo AddSpot(int id, Vector3 point, Vector2 stand, float yaw, Vector3 targetSize, float reach = 2.3f, Vector3? targetCentre = null)
        {
            var s = new RoomSpotInfo { Id = id, Point = point, Stand = stand, Yaw = yaw, Reach = reach };
            var go = new GameObject("Spot" + id);
            go.transform.SetParent(_targets, false);
            go.transform.localPosition = targetCentre ?? point;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = targetSize;
            bc.isTrigger = true;
            s.Target = bc;
            Spots[id] = s;
            return s;
        }

        // a box with world-scaled UVs (1 UV unit = 1 m), cached by size
        static readonly Dictionary<Vector3, Mesh> BoxMeshes = new Dictionary<Vector3, Mesh>();
        static readonly Dictionary<Vector4, Mesh> OffsetMeshes = new Dictionary<Vector4, Mesh>();

        static Mesh BoxMesh(Vector3 size) { return BoxMesh(size, Vector2.zero); }

        /// <summary>A box mesh; <paramref name="uvTop"/> offsets the top and bottom faces' UVs (metres), so the chunks of a
        /// split floor or ceiling continue the texture across their seams.</summary>
        static Mesh BoxMesh(Vector3 size, Vector2 uvTop)
        {
            Mesh m;
            var key = new Vector4(size.x, size.y, size.z, uvTop.x * 1000f + uvTop.y);
            if (uvTop == Vector2.zero && BoxMeshes.TryGetValue(size, out m) && m != null) return m;
            if (uvTop != Vector2.zero && OffsetMeshes.TryGetValue(key, out m) && m != null) return m;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            Vector3 h = size * 0.5f;
            void Face(Vector3 normal, Vector3 u, Vector3 w, float su, float sw, Vector2 o)
            {
                int i0 = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 du = u * (su * 0.5f), dw = w * (sw * 0.5f);
                v.Add(c - du - dw); v.Add(c + du - dw); v.Add(c + du + dw); v.Add(c - du + dw);
                for (int k = 0; k < 4; k++) n.Add(normal);
                uv.Add(o + new Vector2(0f, 0f)); uv.Add(o + new Vector2(su, 0f)); uv.Add(o + new Vector2(su, sw)); uv.Add(o + new Vector2(0f, sw));
                t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 1); t.Add(i0); t.Add(i0 + 3); t.Add(i0 + 2);
            }
            // (top: u along +x, w along −z; bottom: w along +z; uvTop = the chunk's min corner, x and z)
            Face(Vector3.up, Vector3.right, Vector3.back, size.x, size.z, new Vector2(uvTop.x, -uvTop.y - size.z));
            Face(Vector3.down, Vector3.right, Vector3.forward, size.x, size.z, uvTop);
            Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y, Vector2.zero);
            Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y, Vector2.zero);
            Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y, Vector2.zero);
            Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y, Vector2.zero);
            m = new Mesh { name = "SharedBox" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            if (uvTop == Vector2.zero) BoxMeshes[size] = m; else OffsetMeshes[key] = m;
            return m;
        }

        /// <summary>A plain box of the shell (room-local centre and size), split into chunks of at most 3.6 m so the
        /// per-object light limit never darkens a long wall.</summary>
        void Slab(string name, Vector3 centre, Vector3 size, Material mat, bool shadows = true, bool split = true)
        {
            int nx = split ? Mathf.Max(1, Mathf.CeilToInt(size.x / 3.6f)) : 1, nz = split ? Mathf.Max(1, Mathf.CeilToInt(size.z / 3.6f)) : 1;
            Vector3 part = new Vector3(size.x / nx, size.y, size.z / nz);
            for (int i = 0; i < nx; i++)
                for (int k = 0; k < nz; k++)
                {
                    var go = new GameObject(name);
                    go.transform.SetParent(_art, false);
                    go.transform.localPosition = centre + new Vector3((i + 0.5f) * part.x - size.x * 0.5f, 0f, (k + 0.5f) * part.z - size.z * 0.5f);
                    // (a split floor / ceiling: each chunk's top and bottom UVs continue from its corner)
                    Vector2 corner = nx * nz > 1 && size.y < 0.5f ? new Vector2(i * part.x, k * part.z) : Vector2.zero;
                    go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(part, corner);
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
        }

        struct Seg { public float A, B, Y0, Y1; public Seg(float a, float b, float y0, float y1) { A = a; B = b; Y0 = y0; Y1 = y1; } }

        Material _wallMat, _wainMat, _trimMat;

        /// <summary>One wall along x (north / south: <paramref name="along"/> = x) or z (east / west) made of segments
        /// (spans [A, B] from Y0 to Y1); the wainscot and the baseboard follow the segments that stand on the floor.</summary>
        void Wall(bool alongX, float at, float inward, List<Seg> segs, float wainscot)
        {
            const float T = 0.2f;
            foreach (var s in segs)
            {
                float len = s.B - s.A, mid = (s.A + s.B) * 0.5f, hgt = s.Y1 - s.Y0;
                Vector3 c = alongX ? new Vector3(mid, s.Y0 + hgt * 0.5f, at - inward * T * 0.5f) : new Vector3(at - inward * T * 0.5f, s.Y0 + hgt * 0.5f, mid);
                Vector3 size = alongX ? new Vector3(len, hgt, T) : new Vector3(T, hgt, len);
                Slab("Wall", c, size, _wallMat);
                Collider(c, size);
                if (s.Y0 > 0.01f) continue;
                float wh = Mathf.Min(wainscot, hgt);
                Vector3 wc = alongX ? new Vector3(mid, wh * 0.5f, at + inward * 0.012f) : new Vector3(at + inward * 0.012f, wh * 0.5f, mid);
                Slab("Wainscot", wc, alongX ? new Vector3(len, wh, 0.024f) : new Vector3(0.024f, wh, len), _wainMat, false);
                if (hgt > wainscot + 0.05f)
                {
                    Vector3 rc = alongX ? new Vector3(mid, wainscot, at + inward * 0.03f) : new Vector3(at + inward * 0.03f, wainscot, mid);
                    Slab("Rail", rc, alongX ? new Vector3(len, 0.06f, 0.06f) : new Vector3(0.06f, 0.06f, len), _trimMat, false);
                }
                Vector3 bc = alongX ? new Vector3(mid, 0.06f, at + inward * 0.035f) : new Vector3(at + inward * 0.035f, 0.06f, mid);
                Slab("Base", bc, alongX ? new Vector3(len, 0.12f, 0.03f) : new Vector3(0.03f, 0.12f, len), _trimMat, false);
            }
        }

        /// <summary>Floor, ceiling with glowing panels, the four walls (door gap on the south wall at
        /// [<paramref name="doorA"/>, <paramref name="doorB"/>], an optional hole in the north wall), the door, lights.</summary>
        void Shell(string floorMat, string wainMat, float doorA, float doorB, Seg? northHole, int lightsX, int lightsZ)
        {
            _wallMat = Mat("M_RmWallWarm", new Color(0.95f, 0.9f, 0.82f));
            _wainMat = Mat(wainMat, new Color(0.12f, 0.64f, 0.61f));
            _trimMat = Mat("M_RmTrim", new Color(0.48f, 0.3f, 0.2f));
            float w = Max.x - Min.x, d = Max.y - Min.y;
            var centre = new Vector3((Min.x + Max.x) * 0.5f, 0f, (Min.y + Max.y) * 0.5f);
            // (floor and ceiling in one piece each: Forward+ has no per-object light limit, and chunk seams showed as dark
            // lines across the floor)
            Slab("Floor", centre + new Vector3(0f, -0.05f, 0f), new Vector3(w + 0.4f, 0.1f, d + 0.4f), Mat(floorMat, new Color(0.69f, 0.49f, 0.32f)), false, false);
            Collider(centre + new Vector3(0f, -0.05f, 0f), new Vector3(w + 0.4f, 0.1f, d + 0.4f));
            // the ceiling: a mid-tone tile field (its own copy of the office ceiling, a shade darker) in an aluminium T-bar
            // grid; the lights hang just under it and shine down, so the ceiling only gets the room's ambient and reads as
            // a ceiling instead of a white glare
            var ceil = new Material(Mat("M_RmCeiling", new Color(0.95f, 0.93f, 0.89f))) { name = "M_RmCeiling_shared" };
            Tint(ceil, new Color(0.72f, 0.7f, 0.66f));
            Slab("Ceiling", centre + new Vector3(0f, Ceiling + 0.05f, 0f), new Vector3(w + 0.4f, 0.1f, d + 0.4f), ceil, false, false);
            var tbar = new Material(Mat("M_PanelFrame", new Color(0.6f, 0.61f, 0.63f))) { name = "M_CeilingGrid_shared" };
            Tint(tbar, new Color(0.86f, 0.86f, 0.84f));
            // (a plain painted rail: the frame texture's grain reads as dirt on a thin ceiling bar)
            if (tbar.HasProperty("_BaseMap")) tbar.SetTexture("_BaseMap", null);
            if (tbar.HasProperty("_MainTex")) tbar.SetTexture("_MainTex", null);
            for (float gx = Min.x + 1.2f; gx < Max.x - 0.3f; gx += 1.2f)
                Slab("CeilingGrid", new Vector3(gx, Ceiling - 0.012f, centre.z), new Vector3(0.04f, 0.024f, d), tbar, false);
            for (float gz = Min.y + 1.2f; gz < Max.y - 0.3f; gz += 1.2f)
                Slab("CeilingGrid", new Vector3(centre.x, Ceiling - 0.012f, gz), new Vector3(w, 0.024f, 0.04f), tbar, false);
            const float wain = 1.05f;
            // north: an optional hole (the vault)
            var north = new List<Seg>();
            if (northHole.HasValue)
            {
                var h = northHole.Value;
                north.Add(new Seg(Min.x, h.A, 0f, Ceiling));
                north.Add(new Seg(h.B, Max.x, 0f, Ceiling));
                north.Add(new Seg(h.A, h.B, 0f, h.Y0));
                north.Add(new Seg(h.A, h.B, h.Y1, Ceiling));
            }
            else north.Add(new Seg(Min.x, Max.x, 0f, Ceiling));
            Wall(true, Max.y, -1f, north, wain);
            const float doorH = 2.25f;
            Wall(true, Min.y, 1f, new List<Seg> { new Seg(Min.x, doorA, 0f, Ceiling), new Seg(doorB, Max.x, 0f, Ceiling), new Seg(doorA, doorB, doorH, Ceiling) }, wain);
            Wall(false, Max.x, -1f, new List<Seg> { new Seg(Min.y, Max.y, 0f, Ceiling) }, wain);
            Wall(false, Min.x, 1f, new List<Seg> { new Seg(Min.y, Max.y, 0f, Ceiling) }, wain);
            // crown trim
            Slab("Crown", new Vector3(centre.x, Ceiling - 0.04f, Max.y - 0.03f), new Vector3(w, 0.08f, 0.06f), _trimMat, false);
            Slab("Crown", new Vector3(centre.x, Ceiling - 0.04f, Min.y + 0.03f), new Vector3(w, 0.08f, 0.06f), _trimMat, false);
            Slab("Crown", new Vector3(Max.x - 0.03f, Ceiling - 0.04f, centre.z), new Vector3(0.06f, 0.08f, d), _trimMat, false);
            Slab("Crown", new Vector3(Min.x + 0.03f, Ceiling - 0.04f, centre.z), new Vector3(0.06f, 0.08f, d), _trimMat, false);
            // the door (closed behind us) in a chunky frame
            float dm = (doorA + doorB) * 0.5f, dw = doorB - doorA;
            Slab("Door", new Vector3(dm, doorH * 0.5f, Min.y - 0.06f), new Vector3(dw, doorH, 0.06f), Mat("M_RmPanelWood", new Color(0.54f, 0.35f, 0.23f)));
            Slab("DoorFrame", new Vector3(doorA - 0.05f, doorH * 0.5f, Min.y + 0.02f), new Vector3(0.1f, doorH, 0.08f), _trimMat);
            Slab("DoorFrame", new Vector3(doorB + 0.05f, doorH * 0.5f, Min.y + 0.02f), new Vector3(0.1f, doorH, 0.08f), _trimMat);
            Slab("DoorFrame", new Vector3(dm, doorH + 0.05f, Min.y + 0.02f), new Vector3(dw + 0.2f, 0.1f, 0.08f), _trimMat);
            Slab("Handle", new Vector3(doorB - 0.14f, 1.02f, Min.y - 0.015f), new Vector3(0.14f, 0.03f, 0.04f), Mat("M_RmBrass", new Color(0.79f, 0.6f, 0.25f)), false);
            // light fixtures: a dark housing round a softly glowing diffuser (its own copy of the glow, dimmer: no bloom
            // halo), each with a downlight (a wide spot: walls and floor, not the ceiling)
            var glow = new Material(Mat("M_RmCeilingGlow", new Color(1f, 0.95f, 0.84f))) { name = "M_RmCeilingGlow_shared" };
            if (glow.HasProperty("_EmissionColor")) glow.SetColor("_EmissionColor", new Color(1f, 0.93f, 0.8f) * 1.15f);
            _glow = glow;
            _glowBase = new Color(1f, 0.93f, 0.8f) * 1.15f;
            var housing = tbar;
            for (int i = 0; i < lightsX; i++)
                for (int k = 0; k < lightsZ; k++)
                {
                    float x = Mathf.Lerp(Min.x, Max.x, (i + 0.5f) / lightsX), z = Mathf.Lerp(Min.y, Max.y, (k + 0.5f) / lightsZ);
                    Slab("CeilingLamp", new Vector3(x, Ceiling - 0.015f, z), new Vector3(1.44f, 0.03f, 0.84f), housing, false);
                    Slab("CeilingPanel", new Vector3(x, Ceiling - 0.034f, z), new Vector3(1.3f, 0.012f, 0.7f), glow, false);
                    var l = new GameObject("Light").AddComponent<Light>();
                    l.transform.SetParent(_art, false);
                    l.transform.localPosition = new Vector3(x, Ceiling - 0.2f, z);
                    l.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    l.type = LightType.Spot;
                    l.spotAngle = 150f;
                    l.innerSpotAngle = 95f;
                    l.color = new Color(1f, 0.9f, 0.76f);
                    l.range = 9f;
                    l.intensity = 1.8f;
                    l.shadows = LightShadows.None;
                    _lights.Add(l);
                }
            _probe = new GameObject("Probe").AddComponent<ReflectionProbe>();
            _probe.transform.SetParent(_art, false);
            _probe.transform.localPosition = centre + Vector3.up * 1.5f;
            _probe.size = new Vector3(w, Ceiling, d);
            _probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            _probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            _probe.resolution = 64;
            _probe.intensity = 0.8f;
        }

        /// <summary>A text on a model's quad (signs, the board's header), in front of it along its −z.</summary>
        TextMeshPro Label(Transform parent, Vector3 local, Vector2 size, string text, float fontSize, Color color, TMP_FontAsset font = null, bool bold = true)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.identity;
            var tmp = go.AddComponent<TextMeshPro>();
            if (font != null) tmp.font = font; else if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = fontSize * 0.4f;
            tmp.fontSizeMax = fontSize;
            tmp.rectTransform.sizeDelta = size;
            return tmp;
        }

        TMP_FontAsset HandFont()
        {
            if (_hand != null) return _hand;
            var f = Resources.Load<Font>("ui/fonts/PatrickHand-Regular");
            if (f != null)
            {
                try
                {
                    _hand = TMP_FontAsset.CreateFontAsset(f);
                    if (_hand != null && _font != null) _hand.fallbackFontAssetTable = new List<TMP_FontAsset> { _font };
                }
                catch (System.Exception e) { Debug.LogWarning("[SharedRoom] hand font: " + e.Message); _hand = null; }
            }
            return _hand ?? _font;
        }

        void Sign(Vector3 at, float yaw, string key)
        {
            var go = Put("KitSign", at, yaw);
            var face = go.transform.Find("Face");
            var lbl = Label(go.transform, (face != null ? face.localPosition : new Vector3(0f, 0.175f, -0.057f)) + new Vector3(0f, 0f, -0.006f), new Vector2(1.42f, 0.21f),
                Loc.T(key), 1.6f, new Color(0.14f, 0.12f, 0.1f));
            lbl.name = "SignText";
        }

        // ------------------------------------------------------------------ Kasa Odası (14 × 10 m)

        void BuildVault()
        {
            Min = new Vector2(-7f, -5f);
            Max = new Vector2(7f, 5f);
            Spawn = new Vector2(1.5f, -4.2f);
            SpawnYaw = -10f;
            Shell("M_RmFloorOak", "M_RmToonTeal", 0.9f, 2.1f, new Seg(-5.4f, -3.8f, 0.44f, 2.06f), 3, 2);

            // the vault in the north wall (alcove NW behind the partition), its two locks 2.2 m apart
            var vault = Put("KitVault", new Vector3(-4.6f, 0f, 5f), 0f);
            _vault = vault.transform;
            Block(new Bounds(new Vector3(-4.6f, 1.25f, 4.82f), new Vector3(2.15f, 2.5f, 0.36f)), All);
            Block(new Bounds(new Vector3(-3.05f, 1.25f, 4.95f), new Vector3(0.36f, 0.6f, 0.1f)), Walk | Solid);
            // the open door's leaf (hinge x −3.82, on the right: it swings 90° into the room, away from the left lock, and
            // comes to rest between the opening and the right lock's wall plate: x −3.82 .. −3.38, z 3.08 .. 4.64)
            _doorRect = Rects.Count;
            Rects.Add(new Vector4(-3.6f, 3.86f, -0.22f, -0.78f));
            _doorOpen = false;
            AddSpot(RoomSpot.LockL, new Vector3(-5.48f, 1.25f, 4.62f), new Vector2(-5.48f, 3.92f), 0f, new Vector3(0.3f, 0.42f, 0.2f), 2.2f);
            AddSpot(RoomSpot.LockR, new Vector3(-3.05f, 1.25f, 4.93f), new Vector2(-3.0f, 4.2f), 0f, new Vector3(0.32f, 0.42f, 0.2f), 2.2f);
            AddSpot(RoomSpot.Vault, new Vector3(-4.6f, 1.2f, 5.25f), new Vector2(-4.62f, 3.95f), 0f, new Vector3(1.4f, 1.3f, 0.5f), 2.6f, new Vector3(-4.6f, 1.25f, 4.95f));
            // bundles on the shelves (tops 1.0 and 1.45; a second layer on the lower one)
            float[] xs = { -0.5f, -0.3f, -0.1f, 0.1f, 0.3f, 0.5f };
            foreach (var y in new[] { 1.0f, 1.45f, 1.085f })
                foreach (var x in xs) BundleHome.Add(new Vector3(-4.6f + x, y + 0.005f, 5.32f));

            // the partition making the alcove (sight cover), the safe camera on the west wall watching vault → machine
            Prop("KitPartition", -2.6f, 4.0f, 90f, All);
            Prop("KitPartition", -2.6f, 2.0f, 90f, All);
            var cam = Put("KitCamera", new Vector3(-7f, 2.75f, 1.15f), -90f);
            _camRoot = cam.transform;
            _camHead = cam.transform.Find("Head");
            CameraPos = new Vector3(-6.62f, 2.68f, 1.15f);
            CameraYaw = 56f;
            CameraWallYaw = -90f;
            AddSpot(RoomSpot.Camera, new Vector3(-6.75f, 2.68f, 1.15f), new Vector2(-6.15f, 1.15f), -90f, new Vector3(0.5f, 0.45f, 0.55f), 2.3f);
            // the counting machine in the middle (its front and display face south)
            var counter = Prop("KitCounter", -0.6f, 1.4f, 0f, All);
            _counter = counter.transform;
            MachineIn = new Vector3(-0.97f, 1.25f, 1.33f);
            MachineOut = new Vector3(0.08f, 0.9f, 1.38f);
            AddSpot(RoomSpot.Machine, new Vector3(-0.7f, 1.15f, 1.15f), new Vector2(-0.75f, 0.42f), 0f, new Vector3(1.7f, 0.7f, 0.85f), 2.3f, new Vector3(-0.6f, 1.0f, 1.4f));
            // the camera's monitor on the east side (its screen faces west: the watcher turns their back on the room)
            var desk = Prop("KitMonitorDesk", 5.65f, 1.0f, 90f, All);
            _monitorDesk = desk.transform;
            MonitorPos = new Vector3(5.65f - 0.2135f, 1.05f, 1.0f);
            MonitorNormal = Vector3.left;
            AddSpot(RoomSpot.Monitor, MonitorPos, new Vector2(4.75f, 1.0f), 90f, new Vector3(0.12f, 0.36f, 0.5f), 3.2f);
            Chair(4.35f, -0.2f, 70f);
            // shelves (north wall) and a free-standing one (cover in the south half), a column
            Prop("KitShelfUnit", 0.6f, 4.77f, 0f, All);
            Prop("KitShelfUnit", 2.2f, 4.77f, 0f, All);
            Prop("KitShelfUnit", 2.8f, -1.2f, 90f, All);
            Prop("KitColumn", -0.9f, -1.7f, 0f, All);
            // printer corner NE, file cabinet, corkboard
            var printer = Prop("Printer", 6.62f, 3.65f, 90f, All);
            _printer = printer.transform;
            AddSpot(RoomSpot.Printer, new Vector3(6.3f, 1.0f, 3.65f), new Vector2(5.65f, 3.65f), 90f, new Vector3(0.7f, 0.5f, 1.0f), 2.3f, new Vector3(6.62f, 0.6f, 3.65f));
            Prop("FileCabinet", 6.72f, 2.45f, 90f, All);
            Put("Corkboard", new Vector3(4.2f, 1.45f, 5f), 0f);
            Prop("ArchiveBoxes", -6.68f, 2.4f, -90f, Walk | Solid);
            // the fun corner SE: paper basket + trash-bin hoop
            var basket = Prop("KitPaperBasket", 5.05f, -4.35f, 0f, Walk | Solid);
            BallHome = new Vector3(5.05f, 0.5f, -4.35f);
            AddSpot(RoomSpot.Basket, new Vector3(5.05f, 0.45f, -4.35f), new Vector2(5.05f, -3.6f), 180f, new Vector3(0.5f, 0.6f, 0.5f), 2.4f, new Vector3(5.05f, 0.25f, -4.35f));
            var hoop = Prop("KitHoop", 6.64f, -2.6f, 90f, Walk);
            _hoop = hoop.transform;
            HoopRim = new Vector3(6.64f, 1.45f, -2.6f);
            Solids.Add(new Bounds(new Vector3(6.64f, 0.25f, -2.6f), new Vector3(0.4f, 0.5f, 0.4f)));
            Solids.Add(new Bounds(new Vector3(6.95f, 1.7f, -2.6f), new Vector3(0.08f, 0.6f, 0.7f)));
            AddSpot(RoomSpot.Hoop, HoopRim, new Vector2(4.2f, -2.6f), 90f, new Vector3(0.5f, 0.3f, 0.5f), 1.2f);
            // the water cooler SW, the swivel chairs round a small table
            var cooler = Prop("WaterCooler", -6.78f, -3.6f, -90f, All);
            AddSpot(RoomSpot.Cooler, new Vector3(-6.55f, 0.85f, -3.6f), new Vector2(-6.0f, -3.6f), -90f, new Vector3(0.45f, 1.4f, 0.45f), 2.2f, new Vector3(-6.78f, 0.75f, -3.6f));
            Prop("KitchenTable", -3.1f, -3.0f, 0f, Walk | Solid, 0f, 1f, 0.15f);
            Chair(-3.1f, -2.05f, 180f);
            Chair(-4.05f, -3.5f, 62f);
            Chair(-2.15f, -3.5f, -62f);
            // the desk bell and the rubber duck on a side table by the door
            var side = Prop("CoffeeTableSmall", 3.55f, -4.45f, 0f, Walk | Solid);
            float top = LocalBounds(side).max.y;
            var bell = Put("KitBell", new Vector3(3.4f, top, -4.4f), 20f);
            _bell = bell.transform;
            AddSpot(RoomSpot.Bell, new Vector3(3.4f, top + 0.05f, -4.4f), new Vector2(3.4f, -3.7f), 180f, new Vector3(0.3f, 0.25f, 0.3f), 2.2f);
            DuckHome = new Vector3(3.75f, top, -4.5f);
            // big plants (cover), a rug, decor
            Prop("KitPlantBig", -6.3f, -1.3f, 30f, Walk | Sight, 0f, 1f, 0.38f);
            Prop("KitPlantBig", 6.35f, -0.9f, -40f, Walk | Sight, 0f, 1f, 0.38f);
            Prop("KitPlantBig", -1.95f, 4.35f, 10f, Walk | Sight, 0f, 1f, 0.38f);
            Put("RmRug", new Vector3(1.2f, 0.005f, -1.6f), 90f, null, 1.25f);
            Put("WallClock", new Vector3(-3.0f, 2.35f, -5f), 180f);
            Put("FireExtinguisher", new Vector3(-0.6f, 0f, -5f), 180f);
            Prop("Wastebasket", 5.9f, 0.3f, 0f, Walk | Solid);
            Prop("SmallPlant", 6.75f, 0.0f, 0f, 0, 0f);
            Put("Cactus", new Vector3(5.85f, 0.74f, 1.35f), 0f);
            Sign(new Vector3(1.5f, 2.42f, -5f), 180f, "v5.room.sign.vault");
            Sign(new Vector3(-4.6f, 2.62f, 5f), 0f, "v5.room.sign.vault_door");

            // a quiet place or two (bots: off the camera, behind cover)
            Corners.Add(new Vector2(-0.9f, -2.55f));
            Corners.Add(new Vector2(3.5f, -1.2f));
            Corners.Add(new Vector2(-5.9f, -4.3f));
            Corners.Add(new Vector2(5.6f, -3.3f));
        }

        void Chair(float x, float z, float yaw)
        {
            ChairHome.Add(new Vector3(x, z, yaw));
            int id = RoomSpot.Chair0 + ChairHome.Count - 1;
            AddSpot(id, new Vector3(x, 0.6f, z), new Vector2(x, z), yaw, new Vector3(0.6f, 0.9f, 0.6f), 2.2f, new Vector3(x, 0.55f, z));
        }

        // ------------------------------------------------------------------ Ortak Salon (18 × 14 m)

        void BuildHall()
        {
            Min = new Vector2(-9f, -7f);
            Max = new Vector2(9f, 7f);
            Spawn = new Vector2(-3f, -6.2f);
            SpawnYaw = 10f;
            Shell("M_RmFloorOak", "M_RmToonMustard", -3.6f, -2.4f, null, 3, 3);

            // the board on the north wall (the whole team's roster)
            var board = Put("KitBoard", new Vector3(0f, 0f, 7f), 0f);
            _board = board.transform;
            // a matte writing surface: the glossy whiteboard material glares under the hall's lamps
            foreach (var br in board.GetComponentsInChildren<Renderer>())
                if (br.sharedMaterial != null && br.sharedMaterial.name.StartsWith("M_RmWhiteboard") && br.sharedMaterial.HasProperty("_Smoothness"))
                {
                    var matte = new Material(br.sharedMaterial) { name = "M_RmWhiteboardMatte" };
                    matte.SetFloat("_Smoothness", 0.25f);
                    br.sharedMaterial = matte;
                }
            Block(new Bounds(new Vector3(0f, 1.7f, 6.95f), new Vector3(3.4f, 1.9f, 0.1f)), Solid);
            AddSpot(RoomSpot.Board, new Vector3(0f, 1.51f, 6.95f), new Vector2(0f, 5.9f), 0f, new Vector3(3.3f, 1.9f, 0.12f), 3.0f, new Vector3(0f, 1.7f, 6.94f));
            foreach (var x in new[] { -1.1f, 1.1f, -0.35f, 0.35f, -1.6f, 1.6f }) BoardStands.Add(new Vector2(x, 5.85f));
            Prop("KitShelfUnit", -5.3f, 6.77f, 0f, All);
            Prop("GamesShelf", -3.4f, 6.8f, 0f, All);
            Prop("KitPlantBig", -2.35f, 6.25f, 15f, Walk | Sight, 0f, 1f, 0.38f);
            Prop("KitPlantBig", 2.45f, 6.25f, -25f, Walk | Sight, 0f, 1f, 0.38f);
            // two columns
            Prop("KitColumn", -4.5f, 1.0f, 0f, All);
            Prop("KitColumn", 4.5f, 1.0f, 0f, All);
            // the coffee corner NE: counters, the machine, the fridge, the vending machine
            var c1 = Prop("CounterModule", 5.9f, 6.69f, 0f, All);
            Prop("CounterModule", 6.9f, 6.69f, 0f, All);
            float ctop = LocalBounds(c1).max.y;
            ctop = Mathf.Min(ctop, 0.95f);
            var coffee = Put("CoffeeMachine", new Vector3(6.95f, ctop, 6.75f), 0f);
            AddSpot(RoomSpot.Coffee, new Vector3(6.95f, ctop + 0.3f, 6.6f), new Vector2(6.95f, 5.85f), 0f, new Vector3(0.6f, 0.7f, 0.6f), 2.2f);
            Put("Microwave", new Vector3(5.7f, ctop, 6.78f), 0f);
            Put("MugShelf", new Vector3(6.35f, ctop, 6.85f), 0f);
            Put("Kettle", new Vector3(6.25f, ctop, 6.62f), 20f);
            Put("UpperCabinet", new Vector3(6.4f, 1.95f, 7f), 0f);
            var bell = Put("KitBell", new Vector3(5.45f, ctop, 6.55f), -15f);
            _bell = bell.transform;
            AddSpot(RoomSpot.Bell, new Vector3(5.45f, ctop + 0.05f, 6.55f), new Vector2(5.45f, 5.85f), 0f, new Vector3(0.3f, 0.25f, 0.3f), 2.2f);
            Prop("Fridge", 8.62f, 5.6f, 90f, All);
            var vend = Prop("VendingMachine", 8.58f, 3.0f, 90f, All);
            AddSpot(RoomSpot.Vending, new Vector3(8.15f, 1.15f, 3.0f), new Vector2(7.35f, 3.0f), 90f, new Vector3(0.3f, 1.8f, 0.95f), 2.4f);
            // the water cooler and the lounge W: sofas, coffee table, bean bags, the TV
            Prop("WaterCooler", -8.78f, 4.0f, -90f, All);
            AddSpot(RoomSpot.Cooler, new Vector3(-8.55f, 0.85f, 4.0f), new Vector2(-8.0f, 4.0f), -90f, new Vector3(0.45f, 1.4f, 0.45f), 2.2f, new Vector3(-8.78f, 0.75f, 4.0f));
            Prop("LeatherSofa", -8.45f, -1.2f, -90f, Walk | Solid);
            Prop("Sofa", -6.0f, -4.05f, 180f, Walk | Solid);
            var table = Prop("CoffeeTable", -6.3f, -1.4f, 90f, Walk | Solid);
            DuckHome = new Vector3(-6.2f, LocalBounds(table).max.y, -1.2f);
            Prop("BeanBag", -4.9f, -0.2f, 0f, Walk | Solid);
            Prop("BeanBag", -4.6f, -2.3f, 0f, Walk | Solid);
            Prop("Armchair", -7.4f, 1.3f, -140f, Walk | Solid);
            var tv = Put("WallTv", new Vector3(-9f, 1.75f, -1.2f), -90f);
            // (its screen goes black when the power is cut: SharedRoom.Dark.cs)
            foreach (var r in tv.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("TvScreen")) { _tvScreen = r; _tvOn = r.sharedMaterial; }
            Put("RmRug", new Vector3(-6.4f, 0.005f, -1.6f), 0f, null, 1.4f);
            Prop("FloorLamp", -8.5f, -3.1f, 0f, Walk);
            // games SE: the hoop with its paper basket, the foosball table
            var hoop = Prop("KitHoop", 8.64f, -4.0f, 90f, Walk);
            _hoop = hoop.transform;
            HoopRim = new Vector3(8.64f, 1.45f, -4.0f);
            Solids.Add(new Bounds(new Vector3(8.64f, 0.25f, -4.0f), new Vector3(0.4f, 0.5f, 0.4f)));
            Solids.Add(new Bounds(new Vector3(8.95f, 1.7f, -4.0f), new Vector3(0.08f, 0.6f, 0.7f)));
            AddSpot(RoomSpot.Hoop, HoopRim, new Vector2(5.8f, -4.0f), 90f, new Vector3(0.5f, 0.3f, 0.5f), 1.2f);
            Prop("KitPaperBasket", 7.1f, -6.45f, 0f, Walk | Solid);
            BallHome = new Vector3(7.1f, 0.5f, -6.45f);
            AddSpot(RoomSpot.Basket, new Vector3(7.1f, 0.45f, -6.45f), new Vector2(7.1f, -5.7f), 180f, new Vector3(0.5f, 0.6f, 0.5f), 2.4f, new Vector3(7.1f, 0.25f, -6.45f));
            Prop("Foosball", 3.6f, -3.6f, 0f, All);
            AddSpot(RoomSpot.Foosball, new Vector3(3.6f, 0.9f, -3.6f), new Vector2(3.6f, -4.55f), 0f, new Vector3(1.5f, 0.5f, 0.9f), 2.3f);
            Prop("TrophyShelf", 1.2f, -6.8f, 180f, All);
            Prop("CoatRack", -1.6f, -6.55f, 0f, Walk);
            Prop("RecycleBin", 6.0f, -6.6f, 180f, Walk | Solid);
            // the lunch table with its swivel chairs
            var lunch = Prop("KitchenTable", -0.6f, -2.2f, 0f, Walk | Solid, 0f, 1f, 0.15f);
            Chair(-0.6f, -1.25f, 180f);
            Chair(-0.6f, -3.15f, 0f);
            Chair(-1.55f, -2.2f, 90f);
            Chair(0.35f, -2.2f, -90f);
            // plants and decor
            Prop("KitPlantBig", -8.25f, -6.25f, 60f, Walk | Sight, 0f, 1f, 0.38f);
            Prop("KitPlantBig", -8.25f, 6.25f, -20f, Walk | Sight, 0f, 1f, 0.38f);
            Prop("KitPlantBig", 8.3f, -0.6f, 45f, Walk | Sight, 0f, 1f, 0.38f);
            Prop("Planter", 3.0f, 2.6f, 0f, Walk | Solid);
            Prop("Planter", -3.0f, 2.6f, 0f, Walk | Solid);
            Put("RmRug", new Vector3(0.0f, 0.005f, 2.8f), 90f, null, 1.5f);
            Put("WallClock", new Vector3(9f, 2.25f, 0.6f), 90f);
            Put("Corkboard", new Vector3(4.5f, 1.45f, -7f), 180f);
            Put("Dartboard", new Vector3(-9f, 1.7f, 2.2f), -90f);
            Sign(new Vector3(-3f, 2.42f, -7f), 180f, "v5.room.sign.hall");
            Corners.Add(new Vector2(-6.6f, -2.6f));
            Corners.Add(new Vector2(6.9f, 5.6f));
            Corners.Add(new Vector2(7.0f, -4.0f));
            Corners.Add(new Vector2(3.6f, -4.6f));
            Corners.Add(new Vector2(-7.6f, 4.0f));
            Corners.Add(new Vector2(-0.6f, -0.4f));
            // "Elektrik Kesildi": the makas's spots, the exit signs, the high windows (SharedRoom.Dark.cs)
            BuildDark(DuckHome.y, new Vector3(-6.3f, DuckHome.y, -1.4f), Mathf.Min(LocalBounds(lunch).max.y, 0.95f));
        }
    }
}
