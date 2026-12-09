using System.Collections.Generic;
using BirimizKovulacak.Core;
using TMPro;
using UnityEngine;

namespace BirimizKovulacak.Game
{
    /// <summary>
    /// "Elektrik Kesildi" in the hall (docs/V6_SHARED_ROOMS.md §15), on the client of a person standing in it: the lights go
    /// out with a flicker (the ceiling lamps and their panels off, a cold night ambient, the fog and the exposure down:
    /// <see cref="RoomLighting.SetBlackout"/>), only the red exit signs and the moonlight through the high windows on the west
    /// wall stay; every colleague turns the same grey (one grey body, no accessories, one height, no name tag; the face and
    /// the voice stay); the board is too dark to read; the makas lies at its spot (<see cref="MakasPoints"/>, the engine's
    /// index) with a faint glint until somebody picks it up. When the lights come back everything is as before.
    /// The makas spots and the window / sign places are built with the hall (<see cref="BuildDark"/>), the same on the host
    /// and on every client.
    /// </summary>
    public sealed partial class SharedRoom
    {
        /// <summary>Hall: where the makas can lie (by <see cref="LineBlackoutView.Spot"/>, <see cref="LineBlackout.Spots"/> of
        /// them; room-local, on the floor or a table top) and where a body stands to pick it up.</summary>
        public readonly List<Vector3> MakasPoints = new List<Vector3>();
        public readonly List<Vector2> MakasStands = new List<Vector2>();
        /// <summary>A body this close (flat, to the makas) can pick it up (the host allows a little more).</summary>
        public const float MakasReach = 1.3f;

        Transform _darkRoot, _makas, _glint;
        Light _glintLight;
        Material _glow, _glintMat, _moonMat, _grey, _tvOn, _tvOff;
        Renderer _tvScreen;
        Color _glowBase;
        readonly List<Light> _exitLights = new List<Light>(), _moonLights = new List<Light>();
        readonly List<float> _lightBase = new List<float>();
        float _darkK, _darkFrom = -10f, _lightFrom = -10f, _probeBase = -1f;
        bool _dark, _darkBuilt;
        int _makasAt = -1;

        /// <summary>The lights are out in this room right now (as this client shows it).</summary>
        public bool Dark => _dark;
        /// <summary>0 = lit .. 1 = dark (the fade and the flicker included).</summary>
        public float DarkAmount => _darkK;

        public Vector3 MakasLocal(int spot) { return MakasPoints.Count > 0 ? MakasPoints[Mathf.Clamp(spot, 0, MakasPoints.Count - 1)] : Vector3.zero; }
        public Vector2 MakasStand(int spot) { return MakasStands.Count > 0 ? MakasStands[Mathf.Clamp(spot, 0, MakasStands.Count - 1)] : Spawn; }
        public Vector3 MakasWorld(int spot) { return World(MakasLocal(spot)); }

        /// <summary>Flat distance from a body to the makas at <paramref name="spot"/>.</summary>
        public float ToMakas(Vector2 body, int spot) { var p = MakasLocal(spot); return (body - new Vector2(p.x, p.z)).magnitude; }

        // ------------------------------------------------------------------ building (the hall)

        /// <summary>The makas's spots, the exit signs, the high windows and the makas itself (hidden until the lights go out).</summary>
        void BuildDark(float coffeeTop, Vector3 coffeeTable, float lunchTop)
        {
            // the makas's spots (8: the engine's LineBlackout.Spots): two table tops, six places on the floor
            AddMakas(new Vector3(coffeeTable.x, coffeeTop + 0.012f, coffeeTable.z - 0.35f), new Vector2(-5.45f, -1.6f));
            AddMakas(new Vector3(-0.15f, lunchTop + 0.012f, -2.45f), new Vector2(1.25f, -2.6f));
            foreach (var f in new[] { new Vector2(2.4f, -4.6f), new Vector2(-2.6f, -4.9f), new Vector2(4.0f, 3.4f), new Vector2(-7.3f, 5.4f), new Vector2(4.6f, 5.3f), new Vector2(7.3f, 0.9f) })
            {
                var at = Resolve(f);
                AddMakas(new Vector3(at.x, 0.012f, at.y), Resolve(at + new Vector2(0f, -0.5f)));
            }
            _darkRoot = new GameObject("Blackout").transform;
            _darkRoot.SetParent(_art, false);
            // the exit signs: red, lit from inside (their light only in the dark)
            var exitMat = Unlit("M_RmExitSign", new Color(0.85f, 0.08f, 0.06f));
            ExitSign(new Vector3(-1.1f, 2.5f, Min.y + 0.04f), 180f, exitMat);
            ExitSign(new Vector3(Max.x - 0.04f, 2.5f, -1.8f), 90f, exitMat);
            ExitSign(new Vector3(Min.x + 0.04f, 2.5f, -5.7f), -90f, exitMat);
            // high windows on the west wall: daylight glass by day, the moon's cold light in the dark
            _moonMat = Unlit("M_RmMoonGlass", new Color(0.72f, 0.8f, 0.9f));
            _tvOff = Unlit("M_RmTvOff", new Color(0.025f, 0.03f, 0.04f));
            foreach (float z in new[] { -3.6f, 1.2f, 5.4f }) MoonWindow(z);
            // the makas: two steel blades, red handles, a glint
            _makas = new GameObject("Makas").transform;
            _makas.SetParent(_darkRoot, false);
            var steel = new Material(Mat("M_RmBrass", new Color(0.75f, 0.76f, 0.8f))) { name = "M_RmMakasSteel" };
            Tint(steel, new Color(0.78f, 0.8f, 0.84f));
            if (steel.HasProperty("_Metallic")) steel.SetFloat("_Metallic", 1f);
            if (steel.HasProperty("_Smoothness")) steel.SetFloat("_Smoothness", 0.85f);
            var handle = Mat("M_RmCherry", new Color(0.75f, 0.12f, 0.1f));
            Part(_makas, PrimitiveType.Cube, new Vector3(0.03f, 0.004f, 0.06f), new Vector3(0.16f, 0.004f, 0.016f), -11f, steel);
            Part(_makas, PrimitiveType.Cube, new Vector3(0.03f, 0.009f, 0.06f), new Vector3(0.16f, 0.004f, 0.016f), 11f, steel);
            Part(_makas, PrimitiveType.Cylinder, new Vector3(-0.07f, 0.006f, 0.035f), new Vector3(0.055f, 0.004f, 0.055f), 0f, handle);
            Part(_makas, PrimitiveType.Cylinder, new Vector3(-0.07f, 0.006f, -0.035f), new Vector3(0.055f, 0.004f, 0.055f), 0f, handle);
            _glintMat = Unlit("M_RmGlint", new Color(1f, 0.97f, 0.86f));
            _glint = new GameObject("Glint").transform;
            _glint.SetParent(_makas, false);
            _glint.localPosition = new Vector3(0.09f, 0.03f, 0f);
            Part(_glint, PrimitiveType.Quad, Vector3.zero, new Vector3(0.14f, 0.012f, 1f), 0f, _glintMat, false);
            Part(_glint, PrimitiveType.Quad, Vector3.zero, new Vector3(0.012f, 0.14f, 1f), 0f, _glintMat, false);
            _glintLight = new GameObject("GlintLight").AddComponent<Light>();
            _glintLight.transform.SetParent(_makas, false);
            _glintLight.transform.localPosition = new Vector3(0.05f, 0.25f, 0f);
            _glintLight.type = LightType.Point;
            _glintLight.range = 1.1f;
            _glintLight.color = new Color(1f, 0.95f, 0.82f);
            _glintLight.shadows = LightShadows.None;
            _makas.gameObject.SetActive(false);
            _darkBuilt = true;
            SetDarkParts(0f);
        }

        void AddMakas(Vector3 point, Vector2 stand) { MakasPoints.Add(point); MakasStands.Add(Resolve(stand)); }

        Transform Part(Transform parent, PrimitiveType type, Vector3 local, Vector3 scale, float yaw, Material mat, bool lying = true)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void ExitSign(Vector3 at, float yaw, Material mat)
        {
            var root = new GameObject("ExitSign").transform;
            root.SetParent(_darkRoot, false);
            root.localPosition = at;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.52f, 0.2f, 0.05f), 0f, mat);
            var lbl = Label(root, new Vector3(0f, 0f, -0.03f), new Vector2(0.5f, 0.18f), Loc.T("v5.room.exit"), 1.1f, new Color(1f, 0.95f, 0.92f));
            lbl.name = "ExitText";
            lbl.transform.localRotation = Quaternion.identity;
            var l = new GameObject("ExitLight").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0f, -0.1f, -0.35f);
            l.type = LightType.Point;
            l.range = 4.2f;
            l.color = new Color(1f, 0.18f, 0.12f);
            l.shadows = LightShadows.None;
            _exitLights.Add(l);
        }

        void MoonWindow(float z)
        {
            var root = new GameObject("HighWindow").transform;
            root.SetParent(_darkRoot, false);
            root.localPosition = new Vector3(Min.x + 0.02f, 2.52f, z);
            root.localRotation = Quaternion.Euler(0f, -90f, 0f);
            Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(1.3f, 0.56f, 0.03f), 0f, _trimMat != null ? _trimMat : Mat("M_RmTrim", new Color(0.48f, 0.3f, 0.2f)));
            var glass = Part(root, PrimitiveType.Quad, new Vector3(0f, 0f, -0.02f), new Vector3(1.18f, 0.44f, 1f), 0f, _moonMat, false);
            glass.localRotation = Quaternion.identity;
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0f, -0.025f), new Vector3(0.03f, 0.44f, 0.02f), 0f, _trimMat != null ? _trimMat : _moonMat);
            var l = new GameObject("Moonlight").AddComponent<Light>();
            l.transform.SetParent(_darkRoot, false);
            l.transform.localPosition = new Vector3(Min.x + 0.4f, 2.6f, z);
            l.transform.localRotation = Quaternion.Euler(38f, 90f, 0f);
            l.type = LightType.Spot;
            l.spotAngle = 75f;
            l.innerSpotAngle = 30f;
            l.range = 11f;
            l.color = new Color(0.55f, 0.66f, 1f);
            l.shadows = LightShadows.None;
            _moonLights.Add(l);
        }

        // ------------------------------------------------------------------ per frame

        /// <summary>
        /// One frame of the blackout as my view tells it (null / lights on: the room as always). The lights go out over 0.7 s
        /// with a flicker and come back over 0.6 s; the makas shows at its spot while nobody holds it.
        /// </summary>
        public void ShowBlackout(LineBlackoutView bo, float dt)
        {
            if (!_darkBuilt) return;
            bool dark = bo != null && bo.Dark && !bo.Over;
            float t = Time.unscaledTime;
            if (dark != _dark)
            {
                _dark = dark;
                if (dark) _darkFrom = t; else _lightFrom = t;
                foreach (var a in _avatars.Values) DarkLook(a, dark);
                if (Shown) Sfx.Play(dark ? "power_down" : "power_up", dark ? 0.85f : 0.7f);
            }
            float k;
            if (_dark)
            {
                float u = t - _darkFrom;
                // a dying tube's flicker, then dark
                k = u < 0.12f ? 0.55f : u < 0.22f ? 0.15f : u < 0.36f ? 0.8f : u < 0.44f ? 0.4f : Mathf.Clamp01(0.85f + (u - 0.44f) * 0.6f);
            }
            else
            {
                float u = t - _lightFrom;
                k = u < 0.1f ? 0.35f : u < 0.2f ? 0.9f : u < 0.3f ? 0.1f : u < 0.4f ? 0.6f : Mathf.Clamp01(0.6f - (u - 0.4f) * 3f);
                if (_lightFrom < 0f || u > 1f) k = 0f;
            }
            if (Mathf.Abs(k - _darkK) > 1e-3f) SetDarkParts(k);
            // the makas: at its spot while it lies there, a slow glint now and then
            bool makas = dark && bo != null && !bo.Taken;
            if (_makas.gameObject.activeSelf != makas) _makas.gameObject.SetActive(makas);
            if (makas)
            {
                if (_makasAt != bo.Spot)
                {
                    _makasAt = bo.Spot;
                    _makas.localPosition = MakasLocal(bo.Spot);
                    _makas.localRotation = Quaternion.Euler(0f, 37f * bo.Spot + 20f, 0f);
                }
                float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2.4f)), 6f);
                _glint.localScale = Vector3.one * (0.35f + 0.9f * pulse);
                _glint.rotation = Quaternion.LookRotation((_glint.position - (Camera.main != null ? Camera.main.transform.position : _glint.position + Vector3.back)).normalized + new Vector3(0f, 0.001f, 0f));
                _glintLight.intensity = 0.25f + 1.3f * pulse;
            }
        }

        /// <summary>Back to the lit room at once (leaving the hall, a new task).</summary>
        public void ClearDark()
        {
            if (!_darkBuilt) return;
            _dark = false;
            _lightFrom = -10f;
            foreach (var a in _avatars.Values) DarkLook(a, false);
            SetDarkParts(0f);
            if (_makas != null) _makas.gameObject.SetActive(false);
            _makasAt = -1;
        }

        void SetDarkParts(float k)
        {
            _darkK = k;
            if (_lightBase.Count != _lights.Count) { _lightBase.Clear(); foreach (var l in _lights) _lightBase.Add(l != null ? l.intensity : 0f); }
            for (int i = 0; i < _lights.Count; i++)
                if (_lights[i] != null)
                {
                    _lights[i].intensity = _lightBase[i] * (1f - k);
                    _lights[i].enabled = k < 0.999f;
                }
            if (_glow != null && _glow.HasProperty("_EmissionColor")) _glow.SetColor("_EmissionColor", _glowBase * (1f - k));
            if (_glow != null) Tint(_glow, Color.Lerp(new Color(1f, 0.95f, 0.84f), new Color(0.08f, 0.08f, 0.09f), k));
            if (_probe != null) { if (_probeBase < 0f) _probeBase = _probe.intensity; _probe.intensity = Mathf.Lerp(_probeBase, 0.04f, k); }
            foreach (var l in _exitLights) { l.enabled = k > 0.01f; l.intensity = 0.9f * k; }
            foreach (var l in _moonLights) { l.enabled = k > 0.01f; l.intensity = 1.6f * k; }
            // (no power, no picture)
            if (_tvScreen != null && _tvOff != null) { var tv = k > 0.5f ? _tvOff : _tvOn; if (_tvScreen.sharedMaterial != tv) _tvScreen.sharedMaterial = tv; }
            if (_moonMat != null) Tint(_moonMat, Color.Lerp(new Color(0.72f, 0.8f, 0.9f), new Color(0.26f, 0.34f, 0.55f), k));
            var rooms = RoomsPresenter.Instance;
            if (rooms != null && rooms.Lighting != null && Shown) rooms.Lighting.SetBlackout(k);
        }

        // ------------------------------------------------------------------ the grey colleagues

        sealed class Greyed
        {
            public SeatedBean Bean;
            public Renderer[] Rends;
            public Material[][] Orig;
            public readonly List<Renderer> Accs = new List<Renderer>();
            public Transform Model;
            public Vector3 Scale;
            public bool Grey;
        }

        readonly Dictionary<int, Greyed> _looks = new Dictionary<int, Greyed>();

        /// <summary>A colleague in the dark: the same grey body as everybody (no accessory, one height), no name tag; back to
        /// their own look when the lights come back.</summary>
        void DarkLook(Avatar a, bool grey)
        {
            if (a == null || a.Bean == null) return;
            Greyed l;
            if (!_looks.TryGetValue(a.Slot, out l) || l.Bean != a.Bean)
            {
                if (!grey) { if (a.Tag != null && !a.Tag.gameObject.activeSelf) a.Tag.gameObject.SetActive(true); return; }
                l = new Greyed { Bean = a.Bean };
                l.Model = a.Bean.ModelRoot != null ? a.Bean.ModelRoot : a.Bean.transform;
                l.Scale = l.Model.localScale;
                var rends = new List<Renderer>();
                foreach (var r in l.Model.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == a.Bean.Eyes || r == a.Bean.Mouth || r is ParticleSystemRenderer) continue;
                    if (r.GetComponent<TextMeshPro>() != null) continue;
                    if (r.name.StartsWith("Acc_")) { l.Accs.Add(r); continue; }
                    rends.Add(r);
                }
                l.Rends = rends.ToArray();
                l.Orig = new Material[l.Rends.Length][];
                for (int i = 0; i < l.Rends.Length; i++) l.Orig[i] = l.Rends[i].sharedMaterials;
                _looks[a.Slot] = l;
            }
            if (l.Grey != grey)
            {
                l.Grey = grey;
                for (int i = 0; i < l.Rends.Length; i++)
                {
                    var r = l.Rends[i];
                    if (r == null) continue;
                    if (!grey) { r.sharedMaterials = l.Orig[i]; continue; }
                    var mats = (Material[])l.Orig[i].Clone();
                    for (int k = 0; k < mats.Length; k++)
                        if (mats[k] != null && mats[k] != a.Bean.Outline && mats[k] != a.Bean.OutlineHover) mats[k] = GreyMat(mats[k]);
                    r.sharedMaterials = mats;
                }
                foreach (var r in l.Accs) if (r != null) r.enabled = !grey;
                l.Model.localScale = grey ? Vector3.one : l.Scale;
            }
            if (a.Tag != null && a.Tag.gameObject.activeSelf == grey) a.Tag.gameObject.SetActive(!grey);
        }

        /// <summary>The one grey everybody wears in the dark (a copy of a body material, its colour and texture gone).</summary>
        Material GreyMat(Material from)
        {
            if (_grey != null) return _grey;
            _grey = new Material(from) { name = "M_BeanDark" };
            Tint(_grey, new Color(0.5f, 0.51f, 0.54f));
            if (_grey.HasProperty("_BaseMap")) _grey.SetTexture("_BaseMap", null);
            if (_grey.HasProperty("_MainTex")) _grey.SetTexture("_MainTex", null);
            if (_grey.HasProperty("_EmissionColor")) _grey.SetColor("_EmissionColor", Color.black);
            return _grey;
        }
    }
}
