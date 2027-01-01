// The round dials of the Wild Vepr: two artificial horizons, the rotor's speed (pilot), the right turbine's speed (gunner).
// Her cockpit mesh has needles that were modelled as fixed pieces. Here these pieces are folded away in a copy of the mesh and stand again as parts of their own that turn.
// Only corners are moved: number and order of corners and triangles stay, because the canopy rule (trim.bin) checks them.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

public class VeprDials : MonoBehaviour
{
    internal static BepInEx.Logging.ManualLogSource Log;
    class Spot { public string Mesh, Kind; public Vector3 O, R, U; public float Rad, Rest; }
    // places from own/cockpit.json; Rest = where the modelled needle stands, degrees clockwise from the top
    static readonly Spot[] Spots =
    {
        new Spot { Mesh = "cpit_R", Kind = "ball", O = new Vector3(-.1895f, -.11554228f, 3.9834436f), R = Vector3.right, U = new Vector3(0, .96591356f, .25886483f), Rad = .0345f },
        new Spot { Mesh = "cpit_R", Kind = "nr", O = new Vector3(.0895f, -.11554228f, 3.9834436f), R = Vector3.right, U = new Vector3(0, .96591356f, .25886483f), Rad = .0345f, Rest = -14f },
        new Spot { Mesh = "cpit_F", Kind = "ball", O = new Vector3(-.38229047f, -.60167383f, 5.36229364f), R = new Vector3(.9627433f, .00374079f, .2703911f), U = new Vector3(-.0595632f, .97828038f, .19854399f), Rad = .035f },
        new Spot { Mesh = "cpit_F", Kind = "ng2", O = new Vector3(.19371808f, -.60132968f, 5.38716962f), R = new Vector3(.9627433f, -.00374079f, -.2703911f), U = new Vector3(.0595632f, .97828038f, .19854399f), Rad = .035f, Rest = -15f },
    };
    const float Glass = 70f, Tape = 240f; // degrees of nose that fill the glass, and that the tape holds
    class Hand { public Transform T; public string Kind; public float Rest, At, Nose, Shown = 999f; public List<Renderer> Looks = new List<Renderer>(); }
    static readonly Dictionary<string, Mesh> made = new Dictionary<string, Mesh>();
    static readonly Dictionary<string, Texture2D> faces = new Dictionary<string, Texture2D>();
    static readonly Dictionary<(Material, string), Material> paints = new Dictionary<(Material, string), Material>();
    static MaterialPropertyBlock block;
    Aircraft aircraft; RotorShaft rotor; TurbineEngine right; readonly List<Hand> hands = new List<Hand>(); bool failed;

    internal static void Add(Aircraft a) { if (a.GetComponent<VeprDials>() == null) a.gameObject.AddComponent<VeprDials>().Setup(a); }

    void Setup(Aircraft a)
    {
        aircraft = a; rotor = a.GetComponentInChildren<RotorShaft>(true); right = a.GetComponentsInChildren<TurbineEngine>(true).FirstOrDefault(e => e.name == "engine_R");
        var all = a.GetComponentsInChildren<MeshFilter>(true); var inside = new List<Renderer>(); var outside = new List<Renderer>();
        foreach (var name in new[] { "cpit_R", "cpit_F" })
        {
            var main = all.FirstOrDefault(f => f.name == "Hind_" + name); var near = all.FirstOrDefault(f => f.name == "Hind_in_" + name); if (main == null) { Log.LogWarning("dials: no " + name); continue; }
            var m0 = main.sharedMesh; if (m0 == null || !m0.isReadable) { Log.LogWarning("dials: " + name + " cannot be read"); continue; }
            if (!made.ContainsKey(name)) Cut(name, m0); var cut = made[name]; if (cut == null) continue;
            main.sharedMesh = cut; if (near != null) near.sharedMesh = cut;
            foreach (var s in Spots.Where(q => q.Mesh == name))
            {
                var n = Vector3.Cross(s.R, s.U); if (n.z > 0) n = -n; // towards the crew
                var hold = new GameObject("Vepr_dial_" + name + "_" + s.Kind).transform; hold.SetParent(main.transform, false); hold.localPosition = s.O; hold.localRotation = Quaternion.LookRotation(-n, s.U);
                var turn = new GameObject("turn").transform; turn.SetParent(hold, false); var h = new Hand { T = turn, Kind = s.Kind, Rest = s.Rest, At = s.Rest }; hands.Add(h);
                foreach (var from in new[] { main, near })
                {
                    if (from == null) continue; var look = from.GetComponent<MeshRenderer>(); var own = look.sharedMaterials[0];
                    void Put(string what, Transform at, Material mat, bool moves)
                    {
                        var g = new GameObject(what) { layer = from.gameObject.layer }; g.transform.SetParent(at, false); g.AddComponent<MeshFilter>().sharedMesh = made[name + s.Kind + what];
                        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.enabled = look.enabled; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; if (near != null) (from == near ? inside : outside).Add(r); if (moves) h.Looks.Add(r);
                    }
                    if (s.Kind == "ball") Put("dome", turn, Paint(own, "ball"), true); else { Put("face", hold, Paint(own, s.Kind == "nr" ? "nr" : "ng"), false); Put("needle", turn, own, true); }
                }
            }
        }
        // the game switches the pilot's surroundings between the view from inside and from outside by these two lists
        foreach (var (list, add) in new[] { ("cockpitRenderers", inside), ("exteriorRenderers", outside) }) { var f = AccessTools.Field(typeof(Aircraft), list); if (f != null && f.GetValue(a) is Renderer[] r) f.SetValue(a, r.Concat(add).ToArray()); }
    }

    // needles and domes out of the big mesh; the new small ones beside it
    static void Cut(string name, Mesh m0)
    {
        made[name] = null; var v = m0.vertices; var nor = m0.normals; var uv = m0.uv; var tan = m0.tangents; var tri = m0.triangles; var spots = Spots.Where(q => q.Mesh == name).ToArray(); var moved = m0.vertices; var gone = new bool[v.Length]; var taken = new bool[tri.Length / 3];
        foreach (var s in spots)
        {
            var n = Vector3.Cross(s.R, s.U); if (n.z > 0) n = -n; var back = Quaternion.Inverse(Quaternion.LookRotation(-n, s.U)); bool ball = s.Kind == "ball"; var pick = new List<int>();
            bool In(int i, bool needle) { var d = v[i] - s.O; float h = Vector3.Dot(d, n), r = new Vector2(Vector3.Dot(d, s.R), Vector3.Dot(d, s.U)).magnitude; return needle ? h > .0030f && h < .0045f && r < .9f * s.Rad : h > .0008f && h < .0070f && r < 1.035f * s.Rad; }
            for (int t = 0; t < tri.Length; t += 3) if (!taken[t / 3] && In(tri[t], !ball) && In(tri[t + 1], !ball) && In(tri[t + 2], !ball)) { pick.Add(t); taken[t / 3] = true; }
            int want = ball ? 60 : 10; if (pick.Count < want) { Log.LogWarning($"dials: {name} {s.Kind} has only {pick.Count} faces, all stay fixed"); return; }
            var old = new List<int>(); // the painted face under the needle goes as well, its print would shine through the new one
            bool Flat(int i) { var d = v[i] - s.O; float h = Vector3.Dot(d, n); return h > .0008f && h < .0016f && new Vector2(Vector3.Dot(d, s.R), Vector3.Dot(d, s.U)).magnitude < 1.035f * s.Rad; }
            if (!ball) for (int t = 0; t < tri.Length; t += 3) if (!taken[t / 3] && Flat(tri[t]) && Flat(tri[t + 1]) && Flat(tri[t + 2])) { old.Add(t); taken[t / 3] = true; }
            foreach (int t in pick.Concat(old)) for (int k = 0; k < 3; k++) { int i = tri[t + k]; gone[i] = true; moved[i] = s.O - n * .0025f; }
            if (ball) made[name + s.Kind + "dome"] = Round(s.Rad, true);
            else
            {
                made[name + s.Kind + "face"] = Round(s.Rad, false); var at = new Dictionary<int, int>(); var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var A = new List<Vector4>(); var T = new List<int>();
                foreach (int t in pick) for (int k = 0; k < 3; k++) { int i = tri[t + k]; if (!at.TryGetValue(i, out int j)) { at[i] = j = V.Count; V.Add(back * (v[i] - s.O)); N.Add(back * nor[i]); U.Add(uv[i]); if (tan.Length > 0) { var q = back * (Vector3)tan[i]; A.Add(new Vector4(q.x, q.y, q.z, tan[i].w)); } } T.Add(j); }
                var nm = new Mesh { name = "vepr_needle_" + s.Kind }; nm.SetVertices(V); nm.SetNormals(N); nm.SetUVs(0, U); if (A.Count == V.Count) nm.SetTangents(A); nm.SetTriangles(T, 0); nm.RecalculateBounds(); made[name + s.Kind + "needle"] = nm;
            }
        }
        for (int t = 0; t < tri.Length; t += 3) if (!taken[t / 3] && (gone[tri[t]] || gone[tri[t + 1]] || gone[tri[t + 2]])) { Log.LogWarning("dials: needles of " + name + " share corners with the panel, all stay fixed"); return; }
        var cut = Instantiate(m0); cut.name = m0.name; cut.vertices = moved; made[name] = cut;
    }

    // flat face, or the low dome of a horizon; z looks away from the crew
    static Mesh Round(float r, bool dome)
    {
        var prof = dome ? new[] { (.0012f, 1.02f), (.0030f, .90f), (.0045f, .74f), (.0055f, .55f), (.0066f, .30f), (.0068f, 0f) } : new[] { (.0014f, 1.02f), (.0014f, 0f) }; const int S = 40; var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var T = new List<int>();
        for (int i = 0; i < prof.Length; i++) for (int k = 0; k < S; k++)
        {
            float a = k * Mathf.PI * 2 / S, q = prof[i].Item2; var p = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * q; V.Add(new Vector3(p.x * r, p.y * r, -prof[i].Item1)); N.Add((Vector3.back + (dome ? .22f * new Vector3(p.x, p.y, 0) : Vector3.zero)).normalized);
            U.Add(dome ? new Vector2(.5f + p.x / 2.04f, .5f + p.y / 2.04f * Glass / Tape) : new Vector2(.5f + p.x / 2.04f, .5f + p.y / 2.04f));
            if (i == 0) continue; int b = (k + 1) % S, o = (i - 1) * S, j = i * S; foreach (int x in new[] { o + k, o + b, j + k, o + b, j + b, j + k }) T.Add(x);
        }
        for (int t = 0; t < T.Count; t += 3) if (Vector3.Cross(V[T[t + 1]] - V[T[t]], V[T[t + 2]] - V[T[t]]).z > 0) (T[t + 1], T[t + 2]) = (T[t + 2], T[t + 1]);
        var m = new Mesh { name = dome ? "vepr_horizon" : "vepr_face" }; m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.SetTriangles(T, 0); m.RecalculateTangents(); m.RecalculateBounds(); return m;
    }

    static Material Paint(Material like, string face)
    {
        if (paints.TryGetValue((like, face), out var m) && m) return m;
        if (!faces.TryGetValue(face, out var t) || !t)
        {
            using (var s = typeof(VeprDials).Assembly.GetManifestResourceStream("dial_" + face + ".png")) { var b = new byte[s.Length]; int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "vepr_dial_" + face, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }; t.LoadImage(b); }
            faces[face] = t;
        }
        m = new Material(like) { name = "vepr_dial_" + face };
        foreach (var p in m.GetTexturePropertyNames()) m.SetTexture(p, null); // no bumps, holes or wear of the big sheet
        foreach (var k in m.shaderKeywords) if (k.Contains("NORMALMAP") || k.Contains("GLOSSMAP") || k.Contains("DETAIL") || k.Contains("OCCLUSION") || k.Contains("EMISSION") || k.Contains("PARALLAX")) m.DisableKeyword(k);
        m.SetTexture("_BaseMap", t); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white); if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", .45f);
        return paints[(like, face)] = m;
    }

    float Value(string k) => k == "nr" ? (rotor == null ? 0f : Mathf.Abs(rotor.GetRPMRatio()) * 100f) : right == null ? 0f : right.GetRPMRatio() * 100f;
    // how far the sky's "up" leans against the craft's own, seen along the nose
    float Lean() { var f = aircraft.transform.forward; return Mathf.Abs(f.y) > .985f ? float.NaN : Vector3.SignedAngle(aircraft.transform.up, Vector3.ProjectOnPlane(Vector3.up, f), f); }
    float Nose() => Mathf.Asin(Mathf.Clamp(aircraft.transform.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

    void LateUpdate()
    {
        if (failed || aircraft == null) return;
        try { bool seen = false; foreach (var h in hands) foreach (var r in h.Looks) if (r != null && r.isVisible) { seen = true; break; } if (seen) Step(1f - Mathf.Exp(-9f * Time.deltaTime)); }
        catch (Exception e) { failed = true; Log.LogWarning("the round dials stand still: " + e); }
    }

    void Step(float part)
    {
        foreach (var h in hands)
        {
            if (h.T == null) continue;
            if (h.Kind != "ball") { h.At = Mathf.Lerp(h.At, -135f + 270f * Mathf.Clamp(Value(h.Kind), 0f, 120f) / 120f, part); h.T.localRotation = Quaternion.AngleAxis(h.Rest - h.At, Vector3.forward); continue; }
            float lean = Lean(); if (!float.IsNaN(lean)) h.At = Mathf.LerpAngle(h.At, lean, part); h.T.localRotation = Quaternion.AngleAxis(h.At, Vector3.forward);
            h.Nose = Mathf.Lerp(h.Nose, Nose(), part); if (Mathf.Abs(h.Nose - h.Shown) < .02f) continue; h.Shown = h.Nose; if (block == null) block = new MaterialPropertyBlock();
            foreach (var r in h.Looks) if (r != null) { r.GetPropertyBlock(block); block.SetVector("_BaseMap_ST", new Vector4(1f, 1f, 0f, h.Nose / Tape)); r.SetPropertyBlock(block); }
        }
    }

    // for the test in the hidden game: sets all at once and tells what each one shows
    public static string Probe(Aircraft a)
    {
        var d = a.GetComponent<VeprDials>(); if (d == null) return "none"; d.Step(1f); var c = System.Globalization.CultureInfo.InvariantCulture;
        return "dials " + d.hands.Count + " looks " + d.hands.Sum(h => h.Looks.Count) + " failed " + d.failed + ": " + string.Join(" ", d.hands.Select(h => h.Kind + "=" + (h.Kind == "ball" ? "lean " + d.Lean().ToString("0.0", c) + " nose " + d.Nose().ToString("0.0", c) + " shows " + h.At.ToString("0.0", c) + "/" + h.Nose.ToString("0.0", c) : d.Value(h.Kind).ToString("0.0", c) + " at " + h.At.ToString("0.0", c))));
    }

    // ---- the power needles on the screen: the scale was the stock gunship's 1500 kW, her turbines give 2200, so they ran past the end
    internal static void FullScale(EngineTelemetry __instance, Aircraft ___aircraft, IEngine ___engineInterface)
    {
        try
        {
            if (___aircraft == null || ___aircraft.definition == null || ___aircraft.definition.jsonKey != "SAH24_WildVepr" || !(___engineInterface is IPowerSource p)) return;
            var g = AccessTools.Field(typeof(EngineTelemetry), "thrustGauge").GetValue(__instance); var f = AccessTools.Field(g.GetType(), "maxValue"); float most = p.GetMaxPower() * .001f; if (most > (float)f.GetValue(g)) f.SetValue(g, most);
        }
        catch (Exception e) { Log.LogWarning("power needles: " + e.Message); }
    }
}
