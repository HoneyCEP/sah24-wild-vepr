// Helper plugin of the SAH-24 Wild Vepr. The game can close a weapon slot only because of another whole slot.
// This adds two rules: with the 75 kW laser in the nose, the cabin bay is closed, because the laser's capacitors stand there.
// With the 105 mm recoilless gun in the cabin, the two inner pylons are closed, because of its muzzle blast and back blast.
// It also lets the blow-out caps of the six-tube launchers fly off to the rear when a missile starts.
// It also gives two of the cabin fits their effect: the gun magazine adds as many rounds for the nose gun as fit into its two chests, the cabin tank adds 800 kg of fuel.
// It also lets two kinds of round share one turret: high explosive and armour piercing are two weapons for the game, changed with the normal weapon key.
// It also fires mixed belts: high explosive and armour piercing in turn out of one gun. Without this file such a belt fires high explosive only.
// In multiplayer a joined player's gun reports its hits to the host; the armour-piercing ones are reported as what they are.
// It also keeps every barrel of a turret silent until the turret is on the target. The game does that for one barrel only.
// It also lets the gunner get out on the other side than the pilot, so that both have room, and lets the canopy's fittings and the intake filter boxes above the pilot leave with the canopy.
// It also makes explosions reach the hull: the game aims at places where our parts are not, so missiles did next to nothing. She still feels every warhead as a smaller one and stays a tough craft.
// It also gives the landing legs dampers that fit her weight.
// It also lets the needles of the four round dials move and gives the power needles on the screen the full scale of her turbines (VeprDials.cs).
// It also writes the loaded weapons and their ammunition on the Wild Vepr's own cockpit screens. Without this file the screens still work, with plain words.
using System;
using System.Collections.Generic;
using BepInEx;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using NuclearOption.SavedMission;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// what Windows shows under Properties > Details; the version comes from Ver in the plugin class
[assembly: System.Reflection.AssemblyTitle("SAH-24 Wild Vepr Rules")]
[assembly: System.Reflection.AssemblyProduct("SAH-24 Wild Vepr")]
[assembly: System.Reflection.AssemblyCompany("HoneySelect")]
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 HoneySelect")]
[assembly: System.Reflection.AssemblyDescription("Helper of the SAH-24 Wild Vepr, a helicopter mod for Nuclear Option (BepInEx plugin). Source: https://github.com/HoneyCEP/sah24-wild-vepr")]
[assembly: System.Reflection.AssemblyVersion(WildVeprRules.Ver)]
[assembly: System.Reflection.AssemblyFileVersion(WildVeprRules.Ver)]

[BepInPlugin("sah24.wildvepr.rules", "SAH-24 Wild Vepr Rules", WildVeprRules.Ver)]
public class WildVeprRules : BaseUnityPlugin
{
    internal const string Ver = "1.14.0";
    const string Laser = "SAH24_LaserTurret", Bay = "Cabin Bay", SideGun = "SAH24_Recoilless105";

    static BepInEx.Logging.ManualLogSource Log;

    void Awake()
    {
        Log = Logger;
        try { VeprDroop.On(new Harmony("sah24.wildvepr.droop")); Logger.LogInfo("blades have a droop stop"); } catch (Exception e) { Logger.LogWarning("no droop stop: " + e.Message); }
        try {
            new Harmony("sah24.wildvepr.cockpit").Patch(AccessTools.Method(typeof(LiveryBehaviour), "SetLivery"),
                postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(CockpitPaint)));
        } catch(Exception e) { Logger.LogWarning("Cockpit colour unavailable: " + e.Message); }
        Screens();
        Caps();
        Cabin();
        Rounds();
        Mixed();
        Fans();
        Dials();
        WayOut();
        Blasts();
        Legs();
        try { Packs(); } catch (Exception e) { Logger.LogWarning("weapons of other packs not active: " + e.Message); }
        try
        {
            var game = AccessTools.Method(typeof(HardpointSet), "BlockedByOtherHardpoint", new[] { typeof(Loadout) });
            if (game == null) { Logger.LogWarning("the game's slot check has changed: the laser will not close the cabin bay, the side gun not the inner pylons"); return; }
            new Harmony("sah24.wildvepr.rules").Patch(game, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(LaserClosesCabin)));
            Logger.LogInfo("rules active: the nose laser closes the cabin bay, the side gun closes the inner pylons");
#if TEST
            Test();
#endif
        }
        catch (Exception e) { Logger.LogWarning("rule not active: " + e.Message); }
    }

    // ---- getting out: pilot to the left, gunner to the right; everything that sits on the canopy or in the way of the seat leaves with the canopy
    class Split { public int Vertices, Triangles, Order; public byte[] Bits; }
    static readonly Dictionary<string, Split> splits = new Dictionary<string, Split>();
    const string Loose = "ReleasedTrim";
    static void CockpitPaint(Aircraft ___aircraft, LiveryData __0)
    {
        if (!IsVepr(___aircraft) || !__0 || !__0.Texture) return;
        ApplyCockpit(___aircraft.gameObject, __0.Texture.name);
    }

    // Only the renderer instance changes. The inactive detail slot holds the alternate sheet.
    static void ApplyCockpit(GameObject root, string skin)
    {
        bool teal = skin == "hind_skin_b_field01" || skin == "hind_skin_b_field02" || skin == "hind_skin_b_field03";
        var block = new MaterialPropertyBlock();
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; ++i)
            {
                var m = mats[i];
                if (!m || !m.HasProperty("_BaseMap") || !m.HasProperty("_DetailAlbedoMap")) continue;
                var normal = m.GetTexture("_BaseMap");
                var alt = m.GetTexture("_DetailAlbedoMap");
                if (!normal || normal.name != "hind_parts_b" || !alt || alt.name != "hind_parts_teal") continue;
                r.GetPropertyBlock(block, i);
                if (block.isEmpty) r.GetPropertyBlock(block);
                block.SetTexture("_BaseMap", teal ? alt : normal);
                r.SetPropertyBlock(block, i);
            }
        }
    }

    static bool IsVepr(Aircraft a) => a != null && a.definition != null && a.definition.jsonKey == "SAH24_WildVepr";

    // ---- explosions. The game sends one line of splinters to transform.position of every hull part and does harm only when that line meets the part itself.
    // The parts kept the places of the stock skeleton while their shapes lie elsewhere, so most lines missed. Here the line goes to the middle of the part's own shape.
    // With every line meeting its part one missile would bring her down, as it does the stock gunship. Part of her charm is that she takes about three, measured in the game before the change.
    // So one blast can take only so many of a part's 100 points: Bite x cube root of the charge in kg, 3 kg = 40, 11 kg = 62, 20 kg = 76, from 46 kg everything. Parts she can lose and fly on take twice as much.
    internal static float Bite = 28f, Push = .1f; // Push: share of the pressure wave that tears at the joints
    static float blastNow; // cube root of the charge while the game works out one line on a Wild Vepr, else 0
    static readonly HashSet<string> vital = new HashSet<string> { "SuperHind2082", "cockpit_R", "cockpit_F", "engine_L", "engine_R", "rotorhub", "tail_F", "tail_R", "tailrotor" };
    static readonly Dictionary<Mesh, Vector3> middles = new Dictionary<Mesh, Vector3>();
    void Blasts()
    {
        try
        {
            var m = AccessTools.Method(typeof(DamageEffects), "FragTrace"); if (m == null) { Logger.LogWarning("the game has changed: explosions harm the Wild Vepr less than they should"); return; }
            var hurt = AccessTools.Method(typeof(UnitPart), "TakeDamage"); var push = AccessTools.Method(typeof(AeroPart), "TakeShockwave"); if (hurt == null || push == null) { Logger.LogWarning("the game's damage has changed: explosions stay as they were on the Wild Vepr"); return; }
            var h = new Harmony("sah24.wildvepr.blasts"); h.Patch(hurt, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(LimitBlast))); h.Patch(push, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(LimitPush)));
            h.Patch(m, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(AimBlast)), finalizer: new HarmonyMethod(typeof(WildVeprRules), nameof(BlastDone)));
        }
        catch (Exception e) { Logger.LogWarning("explosions not corrected: " + e.Message); }
    }
    static void AimBlast(Vector3 origin, ref Vector3 fragVector, float blastPower, Collider fragTarget)
    {
        try
        {
            if (!(fragTarget is MeshCollider c) || c.sharedMesh == null || !c.TryGetComponent<UnitPart>(out var p) || !(p.parentUnit is Aircraft a) || !IsVepr(a)) return;
            var to = c.transform.TransformPoint(MiddleOf(c.sharedMesh)) - origin; if (to.sqrMagnitude > 1e-6f) fragVector = to.normalized * fragVector.magnitude;
            blastNow = blastPower;
        }
        catch (Exception) { } // then the game's own line
    }
    static void BlastDone() => blastNow = 0;
    static void LimitPush(ref float overpressure) { if (blastNow > 0) overpressure *= Push; }
    static void LimitBlast(UnitPart __instance, ref float blastDamage, float amountAffected)
    {
        if (blastNow <= 0 || blastDamage <= 0 || amountAffected <= 0) return; var armour = __instance.GetArmorProperties(); if (armour == null) return;
        float most = Bite * blastNow * (vital.Contains(__instance.name) ? 1 : 2); blastDamage = Mathf.Min(blastDamage, most * Mathf.Max(armour.blastTolerance, .01f) / amountAffected);
    }
    static Vector3 MiddleOf(Mesh m) // mean of the corners
    {
        if (middles.TryGetValue(m, out var v)) return v; v = m.bounds.center;
        if (m.isReadable) { var q = m.vertices; if (q.Length > 0) { v = Vector3.zero; foreach (var w in q) v += w; v /= q.Length; } }
        return middles[m] = v;
    }

    // ---- landing legs: the dampers were too weak for her weight. From 5 m/s down the legs broke, she fell on her belly and blew up; the stock gunship stands 8 m/s.
    static readonly System.Reflection.FieldInfo damping = AccessTools.Field(typeof(LandingGear), "dampingRate");
    void Legs()
    {
        try
        {
            var born = AccessTools.Method(typeof(Aircraft), "Awake"); if (born == null || damping == null) { Logger.LogWarning("the game's landing legs have changed: hard landings break the Wild Vepr sooner"); return; }
            new Harmony("sah24.wildvepr.legs").Patch(born, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(StiffLegs)));
        }
        catch (Exception e) { Logger.LogWarning("landing legs not corrected: " + e.Message); }
    }
    static void StiffLegs(Aircraft __instance)
    {
        try { if (IsVepr(__instance)) foreach (var g in __instance.GetComponentsInChildren<LandingGear>(true)) damping.SetValue(g, Mathf.Max((float)damping.GetValue(g), g.name == "attackHelo1_gear_R" ? 35000f : 57500f)); } // that one is the nose leg; the springs stay, so she stands as before
        catch (Exception e) { Log.LogWarning("landing legs: " + e.Message); }
    }

    static void LoadSplits()
    {
        // trim.bin: for each mesh its name, size, a check number and one bit per triangle (1 = leaves with the canopy)
        using (var stream = typeof(WildVeprRules).Assembly.GetManifestResourceStream("trim.bin"))
        using (var file = new System.IO.BinaryReader(stream))
            while (stream.Position < stream.Length)
            {
                var name = file.ReadString();
                var s = new Split { Vertices = file.ReadInt32(), Triangles = file.ReadInt32(), Order = file.ReadInt32() };
                s.Bits = file.ReadBytes((s.Triangles + 7) / 8);
                splits.Add(name, s);
            }
    }

    void WayOut()
    {
        try
        {
            LoadSplits();
            var seat = AccessTools.Method(typeof(Pilot), "Pilot_OnInitialize"); var canopy = AccessTools.Method(typeof(Canopy), "Eject");
            if (seat == null || canopy == null) { Logger.LogWarning("the game's ejection has changed: crew and canopy leave the plain way"); return; }
            var h = new Harmony("sah24.wildvepr.exit");
            h.Patch(seat, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(GunnerRight)));
            h.Patch(canopy, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(CanopyOff)) { priority = Priority.High });
            Logger.LogInfo("rules active: the crew leaves on both sides, the canopy takes its fittings and the filter boxes along");
        }
        catch (Exception e) { Logger.LogWarning("way out not active: " + e.Message); }
    }

    static void GunnerRight(Pilot __instance)
    {
        var a = __instance.aircraft;
        if (IsVepr(a) && a.pilots.Length == 2 && a.pilots[1] == __instance) __instance.exitDirection = Pilot.ExitDirection.Right;
    }

    static void CanopyOff(Canopy __instance)
    {
        try
        {
            var a = __instance.attachedPart != null ? __instance.attachedPart.parentUnit as Aircraft : null;
            var roof = __instance.ejectionTransform;
            if (!IsVepr(a) || !roof || roof.Find(Loose)) return;
            // the game may already have taken parts of the aircraft off its tree, so ask the parts too
            var all = new HashSet<MeshFilter>(a.GetComponentsInChildren<MeshFilter>(true));
            foreach (var part in a.partLookup) if (part && !part.IsDetached()) all.UnionWith(part.GetComponentsInChildren<MeshFilter>(true));
            int done = 0;
            foreach (var f in all)
            {
                if (!f || f.GetComponent<OwnMesh>()) continue;
                Split s; var m = f.sharedMesh;
                if (!splits.TryGetValue(f.name == "Hind_in_cpit_R" ? "Hind_cpit_R" : f.name, out s)) continue;
                int order = 17, count = 0; int[][] tris = null;
                if (m && m.isReadable && m.vertexCount == s.Vertices)
                {
                    tris = new int[m.subMeshCount][];
                    for (int i = 0; i < tris.Length; i++) { tris[i] = m.GetTriangles(i); count += tris[i].Length; foreach (int v in tris[i]) order = unchecked(order * 31 + v); }
                }
                if (tris == null || count != 3 * s.Triangles || order != s.Order) { Log.LogWarning("canopy fittings: " + f.name + " is another version, left as it is"); continue; }
                // the far versions only lose the fittings; the near one also gives a copy that flies along
                var stays = Instantiate(m); var goes = f.name == "Hind_in_cpit_R" || f.name.Contains("_lod") ? null : Instantiate(m);
                for (int i = 0, t = 0; i < tris.Length; i++)
                {
                    var here = new List<int>(); var away = new List<int>(); var x = tris[i];
                    for (int k = 0; k < x.Length; k += 3, t++)
                    {
                        var to = (s.Bits[t / 8] & 1 << t % 8) != 0 ? away : here;
                        to.Add(x[k]); to.Add(x[k + 1]); to.Add(x[k + 2]);
                    }
                    stays.SetTriangles(here, i, false); if (goes) goes.SetTriangles(away, i, false);
                }
                var look = f.GetComponent<MeshRenderer>();
                if (goes && look)
                {
                    var g = new GameObject(Loose) { layer = f.gameObject.layer };
                    g.transform.SetParent(f.transform, false); g.transform.SetParent(roof, true);
                    g.AddComponent<MeshFilter>().sharedMesh = goes; g.AddComponent<MeshRenderer>().sharedMaterials = look.sharedMaterials;
                    g.AddComponent<OwnMesh>().Mine = goes;
                }
                f.gameObject.AddComponent<OwnMesh>().Mine = stays; f.sharedMesh = stays; done++;
            }
            // the pilot's fan hangs on the canopy frame; the gunner's stands on the dash and stays
            foreach (var f in all) if (f) for (var q = f.transform; q; q = q.parent) if (q.name == "cabinfan_P") { if (!q.IsChildOf(roof)) q.SetParent(roof, true); break; }
            Log.LogInfo("canopy off, " + done + " meshes gave their fittings");
        }
        catch (Exception e) { Log.LogWarning("canopy fittings: " + e.Message); }
    }

    // ---- weapons of other packs: if a pack is installed, those of its weapons that are made for helicopters hang on the Vepr too
    // letters: I inner, M middle, O outer pylons, T wingtips; tried one by one against the Vepr with its landing gear in all positions
    static readonly string[] Guests =
    {
        "AGM_scanner1_hangball_double_compact IMO",
        "Aryx_ExternalTargetingPod IMO",
        "Aryx_HeavyRocket1_x1 IMO",
        "Aryx_HeavyRocket1_x2 MO",
        "Aryx_HeavyRocket1_x3 M",
        "Aryx_HeavyRocket1_x4 M",
        "MeridianAGM33L_single IM",
        "MeridianAGM57L_single M",
        "MeridianJackal_quad MO",
        "MeridianJackal_single IMOT",
        "MeridianJackal_triple MO",
        "MeridianJackal_x2 MO",
        "MeridianSRM8_single IMOT",
        "aim_9m_sidewinder_single_exterior IMO",
        "aim_9x_sidewinder_double MO",
        "aim_9x_sidewinder_single IMO",
        "aim_9x_sidewinder_wingtip T",
        "aim_9z_double MO",
        "aim_9z_single IMO",
        "aim_9z_wingtip T",
        "baanish_agk4_lance_4pod IM",
        "brimstone_triple IMO",
        "dani_largebomb500_jdam_double M",
        "dani_largebomb500_jdam_single IM",
        "iris_t_wingtip T",
        "irist_double_e MO",
        "irist_single_e IMO",
        "kp_rocket_single IMO",
        "kp_rocket_triple M",
        "kp_rocketx2 M",
        "projectovermatch_agr32_chicane_nc M",
        "stryker_LCM1_double M",
        "stryker_LCM1_quad M",
        "stryker_LCM1_single IMO",
        "Aryx_Wep_ARM2_single M",
    };
    static BepInEx.Configuration.ConfigEntry<bool> guests;

    void Packs()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (a, b) => { try { Higher(); } catch (Exception e) { Log.LogWarning("height of computer pilots: " + e.Message); } };
        guests = Config.Bind("Weapons of other packs", "Enabled", true, "Offer helicopter weapons of other installed weapon packs on the Wild Vepr. In multiplayer everybody needs the same setting.");
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (a, b) => { try { if (guests.Value) Hang(); } catch (Exception e) { Log.LogWarning("weapons of other packs: " + e.Message); } };
        Logger.LogInfo("weapons of other packs: " + (guests.Value ? "on" : "switched off"));
    }

    const float LowestFlight = 60f; // metres; at the 20 of the stock gunship computer pilots flew into the 50 m airport buildings. Changes only the Vepr's own numbers
    static void Higher() { if (Encyclopedia.i == null || Encyclopedia.i.aircraft == null) return; foreach (var a in Encyclopedia.i.aircraft) if (a != null && a.jsonKey == Key && a.aircraftParameters != null && a.aircraftParameters.minimumRadarAlt < LowestFlight) { a.aircraftParameters.minimumRadarAlt = LowestFlight; Log.LogInfo("computer pilots of the Wild Vepr fly at " + LowestFlight + " m or higher"); } }

    internal static int Hang()
    {
        var all = Encyclopedia.WeaponLookup; if (all == null || Encyclopedia.i == null || Encyclopedia.i.aircraft == null) return 0;
        AircraftDefinition d = null; foreach (var a in Encyclopedia.i.aircraft) if (a != null && a.jsonKey == Key) d = a;
        var w = d == null || d.unitPrefab == null ? null : d.unitPrefab.GetComponentInChildren<WeaponManager>(true); if (w == null || w.hardpointSets == null || w.hardpointSets.Length < 10) return 0;
        int n = 0;
        foreach (var g in Guests)
        {
            int q = g.IndexOf(' '); WeaponMount m; if (!all.TryGetValue(g.Substring(0, q), out m) || m == null) continue;
            foreach (var c in g.Substring(q + 1)) { int s = c == 'I' ? 2 : c == 'M' ? 4 : c == 'O' ? 6 : 8; for (int k = s; k < s + 2; k++) { var o = w.hardpointSets[k].weaponOptions; if (!o.Contains(m)) { o.Add(m); n++; } } }
        }
        if (n > 0) Log.LogInfo("weapons of other packs: " + n + " places");
        return n;
    }

    // ---- cockpit screens
    const string Key = "SAH24_WildVepr";
    static readonly string[] Slot = { "NOSE", "CABIN", "L.INNER", "R.INNER", "L.MID", "R.MID", "L.OUTER", "R.OUTER", "L.TIP", "R.TIP" };
    static System.Reflection.FieldInfo pageAircraft, bootAircraft;

    void Screens()
    {
        try
        {
            pageAircraft = AccessTools.Field(typeof(PylonIndicator), "attachedAircraft");
            bootAircraft = AccessTools.Field(typeof(BootHandler), "aircraft");
            var page = AccessTools.Method(typeof(PylonIndicator), "UpdateImages");
            var boot = AccessTools.Method(typeof(BootHandler), "OnThrottleInit");
            if (pageAircraft == null || bootAircraft == null || page == null || boot == null) { Logger.LogWarning("the game's screens have changed: weapon names will not be shown"); return; }
            var h = new Harmony("sah24.wildvepr.screens");
            h.Patch(page, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(Page)));
            h.Patch(boot, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(Boot)));
            Logger.LogInfo("cockpit screens show the loaded weapons");
        }
        catch (Exception e) { Logger.LogWarning("screens not active: " + e.Message); }
    }

    static bool Ours(Aircraft a) { return a != null && a.definition != null && a.definition.jsonKey == Key && a.weaponManager != null; }

    // what hangs on one station: short name, how many are left, picture
    // both = every kind of round together, else the one that is selected
    static void Station(Aircraft a, int i, bool both, out string name, out string count, out Sprite icon)
    {
        name = "EMPTY"; count = ""; icon = null;
        List<Weapon> all;
        if (!a.weaponManager.HardpointsIndexes.TryGetValue(i, out all) || all.All(w => w == null || w.info == null))
        {
            var nose = a.weaponManager.hardpointSets.Length > 1 ? a.weaponManager.hardpointSets[0].mount.WeaponMount : null;
            if (i == 1 && nose != null && nose.jsonKey == Laser) name = "CAPACITOR";
            var cabin = i == 1 ? Cabinet(a) : null;
            if (cabin == Magazine) { name = "GUN AMMO"; int own, more; count = Extra(a, out own, out more) ? "+" + more : ""; }
            if (cabin == Tank) { name = "FUEL TANK"; count = "+" + (int)TankFuel; }
            if (cabin == "KZ_GP30_Drum") { name = "GP-30 DRUM"; int fed = a.weaponManager.hardpointSets.Skip(2).Take(2).Count(q => q.mount.WeaponMount != null && q.mount.WeaponMount.jsonKey == "KZ_GP30_pod"); count = fed > 0 ? "+" + 700 * fed : "NO GUN"; } // belt drum of the Kuznia Arsenal pack
            return;
        }
        var first = all.First(w => w != null && w.info != null); var info = first.info; var pick = first.GetComponentInParent<RoundSelector>();
        if (pick != null && !both && pick.Chosen != null) info = pick.Chosen;
        int n = all.Where(w => w != null && (pick == null || both || w.info == info)).Sum(w => w.ammo);
        name = (info.shortName ?? "").Replace("GUN ", "").ToUpperInvariant(); icon = info.weaponIcon;
        if (pick != null && both && all.Where(w => w != null).Select(w => w.info).Distinct().Count() > 1 && name.LastIndexOf(' ') > 0) name = name.Substring(0, name.LastIndexOf(' '));
        count = info.energy || all.Any(w => w is JammingPod) ? "READY" : n <= 0 ? "EMPTY" : info.gun || info.troops ? n.ToString() : "x" + n;
    }

    static void Page(PylonIndicator __instance)
    {
        try
        {
            var a = pageAircraft.GetValue(__instance) as Aircraft; if (!Ours(a)) return;
            for (int i = 0; i < Slot.Length; i++)
            {
                var b = __instance.transform.Find("Box_" + i); if (b == null) return;
                string name, count; Sprite icon; Station(a, i, false, out name, out count, out icon);
                b.Find("WPN").GetComponent<TextMeshProUGUI>().text = name; b.Find("Value").GetComponent<TextMeshProUGUI>().text = count;
                var im = b.Find("Icon").GetComponent<Image>(); im.sprite = icon; im.enabled = icon != null;
            }
        }
        catch (Exception e) { Log.LogWarning("weapon page: " + e.Message); }
    }

    static void Boot(BootHandler __instance)
    {
        try
        {
            var a = bootAircraft.GetValue(__instance) as Aircraft; if (!Ours(a)) return;
            var t = __instance.transform.root.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(q => q.name == "BootStores"); if (t == null) return;
            var s = new StringBuilder("<b>ARMAMENT</b>");
            for (int i = 0; i < Slot.Length; i++)
            {
                string name, count; Sprite icon; Station(a, i, true, out name, out count, out icon);
                if (name.Length > 13) name = name.Substring(0, 13);
                s.Append('\n').Append(Slot[i].PadRight(9)).Append(name.PadRight(14)).Append(count.PadLeft(5));
            }
            t.text = s.ToString();
        }
        catch (Exception e) { Log.LogWarning("start-up list: " + e.Message); }
    }

    // ---- cabin fits that carry no weapon of their own
    const string Magazine = "SAH24_GunMagazine", Tank = "SAH24_CabinTank";
    const float TankFuel = 800f;
    // the chests hold .98 m3; belts, trays and feed openings leave about 65 % for rounds. Rounds with link: 30 mm .69 l, 20 mm .19 l (held to four times its own load). The straight 40 mm cases lie side by side without links, .84 l each
    static readonly Dictionary<string, int> Chests = new Dictionary<string, int> { { "SAH24_Gun30", 925 }, { "SAH24_Gun40CT", 755 }, { "SAH24_Gun20Twin", 2520 } };

    // rounds of the nose gun by itself and what the magazine adds
    static bool Extra(Aircraft a, out int own, out int more)
    {
        own = more = 0; var m = a.weaponManager.hardpointSets[0].mount.WeaponMount; if (m == null || m.prefab == null) return false;
        own = m.prefab.GetComponentsInChildren<Gun>(true).Sum(g => g.GetFullAmmo()); if (own <= 0) return false;
        more = own; // each gun comes in several loads: "<gun>_HE", "<gun>_AP", "<gun>_LIGHT"
        if (m.jsonKey != null) foreach (var c in Chests) if (m.jsonKey.StartsWith(c.Key, StringComparison.Ordinal)) more = c.Value;
        return true;
    }
    static AccessTools.FieldRef<Gun, int> gunRounds;
    static AccessTools.FieldRef<FuelTank, float> tankSize;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FuelTank, object> withCabinTank = new System.Runtime.CompilerServices.ConditionalWeakTable<FuelTank, object>(); // main tanks that count the cabin tank in

    static void Bind() { gunRounds = AccessTools.FieldRefAccess<Gun, int>("magazineCapacity"); tankSize = AccessTools.FieldRefAccess<FuelTank, float>("fuelCapacity"); }

    void Cabin()
    {
        try
        {
            var load = AccessTools.Method(typeof(WeaponManager), "OrganizeWeaponStations");
            if (load == null || AccessTools.Field(typeof(Gun), "magazineCapacity") == null || AccessTools.Field(typeof(FuelTank), "fuelCapacity") == null)
            { Logger.LogWarning("the game's weapon loading has changed: gun magazine and cabin tank have no effect"); return; }
            Bind();
            new Harmony("sah24.wildvepr.cabin").Patch(load, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(CabinLoad)));
            Logger.LogInfo("gun magazine and cabin tank active");
        }
        catch (Exception e) { Logger.LogWarning("gun magazine and cabin tank not active: " + e.Message); }
    }

    // key of what stands in the cabin
    static string Cabinet(Aircraft a)
    {
        var s = a.weaponManager.hardpointSets; if (s == null || s.Length < 2 || s[1].name != Bay) return null;
        var m = s[1].mount.WeaponMount; return m == null ? null : m.jsonKey;
    }

    // runs after the game has hung up a whole new loadout and before it counts the ammunition. Every weapon is a fresh copy at this point.
    static void CabinLoad(WeaponManager __instance, Aircraft ___aircraft)
    {
        try
        {
            var a = ___aircraft; if (a == null || a.definition == null || a.definition.jsonKey != Key) return;
            string cabin = Cabinet(a);
            MixBelts(__instance);
            ShareTurrets(__instance, a);
            int own, more;
            if (cabin == Magazine && Extra(a, out own, out more))
                foreach (var h in __instance.hardpointSets[0].hardpoints)
                {
                    var g = h.GetSpawnedPrefab(); if (g == null) continue;
                    foreach (var gun in g.GetComponentsInChildren<Gun>()) { gunRounds(gun) = Mathf.RoundToInt(gunRounds(gun) * (own + more) / (float)own); gun.SetAmmoLevel(1f); }
                }
            var tank = a.GetFuelTanks().FirstOrDefault(t => t != null && t.transform == a.transform); if (tank == null) return;
            object mark; bool has = withCabinTank.TryGetValue(tank, out mark), want = cabin == Tank;
            if (has == want) return;
            // the new tank comes filled as far as the fuel slider says; taken out, it takes its share of the fuel along
            float now = tank.GetLevel(), size = tank.GetCapacity(), next = want ? size + TankFuel : size - TankFuel;
            float fuel = want ? now + TankFuel * a.fuelLevel : now * next / size;
            tankSize(tank) = next; if (want) withCabinTank.Add(tank, Tank); else withCabinTank.Remove(tank);
            tank.Refuel(Mathf.Clamp01(fuel / next)); a.RecalcFuelCapacity();
        }
        catch (Exception e) { Log.LogWarning("cabin fit: " + e.Message); }
    }

    // ---- two kinds of round for one gun. Each kind is a weapon of its own for the game, so changing, counting, rearming and multiplayer are the game's own; only the turret has to answer to both
    void Rounds()
    {
        try
        {
            var set = AccessTools.Method(typeof(WeaponManager), "SetActiveStation", new[] { typeof(byte) });
            if (set == null || AccessTools.Field(typeof(Turret), "weaponStations") == null || AccessTools.Field(typeof(Weapon), "lastFired") == null || AccessTools.Field(typeof(Gun), "fireRate") == null)
            { Logger.LogWarning("the game's turrets have changed: only the first kind of round is aimed by the turret"); return; }
            RoundSelector.Bind();
            new Harmony("sah24.wildvepr.rounds").Patch(set, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(RoundPicked)));
            Logger.LogInfo("ammunition selector active");
        }
        catch (Exception e) { Logger.LogWarning("ammunition selector not active: " + e.Message); }
    }

    static void ShareTurrets(WeaponManager wm, Aircraft a)
    {
        if (!RoundSelector.Ready) return;
        foreach (var set in wm.hardpointSets) foreach (var h in set.hardpoints)
        {
            var g = h.GetSpawnedPrefab(); if (g == null) continue;
            var guns = g.GetComponentsInChildren<Gun>(true).Where(q => q.name != MixName).ToArray(); var t = g.GetComponentInChildren<Turret>(true);
            // one barrel with one kind of round and no rack to show: the game does all of it
            if (t == null || guns.Length == 0 || guns.Length < 2 && !g.GetComponentsInChildren<Transform>(true).Any(q => q.name.StartsWith("round_"))) continue;
            var pick = g.GetComponent<RoundSelector>(); if (pick == null) pick = g.AddComponent<RoundSelector>(); pick.Setup(a, guns, t);
        }
    }

    // ---- mixed belts. A sleeping child "belt_ap" of the gun holds the armour-piercing round; every second shot is fired with its data.
    // One gun, one counter, one trigger for the game. Bullets are kept in a separate simulator per round, because the game asks that one for the damage.
    const string MixName = "belt_ap";
    class Belt { public WeaponInfo Ap; public BulletSim Sim; public bool Next; }
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Gun, Belt> belts = new System.Runtime.CompilerServices.ConditionalWeakTable<Gun, Belt>();
    static AccessTools.FieldRef<Gun, BulletSim> simOf; static AccessTools.FieldRef<Gun, Unit> fuseTarget;
    struct Kept { public Belt Belt; public WeaponInfo Info; public BulletSim Sim; public Unit Target; }

    void Mixed()
    {
        try
        {
            var shot = AccessTools.Method(typeof(Gun), "SpawnBullet", new[] { typeof(float) });
            if (shot == null || AccessTools.Field(typeof(Gun), "bulletSim") == null || AccessTools.Field(typeof(Gun), "proximityFuseTarget") == null)
            { Logger.LogWarning("the game's guns have changed: mixed belts fire high explosive only"); return; }
            BindMix();
            new Harmony("sah24.wildvepr.mixed").Patch(shot, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(BeforeShot)), finalizer: new HarmonyMethod(typeof(WildVeprRules), nameof(AfterShot)));
            Logger.LogInfo("mixed belts active");
            Claims();
        }
        catch (Exception e) { Logger.LogWarning("mixed belts not active: " + e.Message); }
    }
    static void BindMix() { simOf = AccessTools.FieldRefAccess<Gun, BulletSim>("bulletSim"); fuseTarget = AccessTools.FieldRefAccess<Gun, Unit>("proximityFuseTarget"); }

    static void MixBelts(WeaponManager wm)
    {
        if (simOf == null) return;
        foreach (var h in wm.hardpointSets[0].hardpoints)
        {
            var g = h.GetSpawnedPrefab(); if (g == null) continue;
            foreach (var gun in g.GetComponentsInChildren<Gun>())
            {
                var c = gun.transform.Find(MixName); var ap = c == null ? null : c.GetComponent<Gun>(); if (ap == null || ap.info == null) continue;
                Belt b; if (!belts.TryGetValue(gun, out b)) belts.Add(gun, b = new Belt()); b.Ap = ap.info; b.Next = false;
            }
        }
    }

    static void BeforeShot(Gun __instance, out Kept __state)
    {
        __state = default(Kept); Belt b; if (!belts.TryGetValue(__instance, out b)) return;
        bool ap = b.Next; b.Next = !ap; if (!ap) return;
        __state = new Kept { Belt = b, Info = __instance.info, Sim = simOf(__instance), Target = fuseTarget(__instance) };
        __instance.info = b.Ap; simOf(__instance) = b.Sim; fuseTarget(__instance) = null; // a dart has no fuse
    }
    // runs even if the shot failed, so the gun never keeps the wrong round
    static void AfterShot(Gun __instance, Kept __state)
    {
        if (__state.Belt == null) return;
        __state.Belt.Sim = simOf(__instance); __instance.info = __state.Info; simOf(__instance) = __state.Sim; fuseTarget(__instance) = __state.Target;
    }

    // ---- hits of a mixed belt in multiplayer. A joined player's game reports a hit to the host as "hit with weapon number N". The armour-piercing round of a
    // mixed belt has no number of its own, so the game would drop the report. It goes out under the number of the gun, and the last bits of the reported bullet speed
    // (at most 4 m/s of about 1000) say which round it was. A host without this file does not notice and counts a high-explosive hit.
    static int reported; // while a hit is being reported: 1 high explosive, 2 armour piercing out of a mixed belt
    static readonly int[] Sign = { 2, 1, 3 };

    void Claims()
    {
        try
        {
            var hit = AccessTools.Method(typeof(Unit), "RegisterHit", new[] { typeof(Unit), typeof(Vector3), typeof(Vector3), typeof(WeaponInfo) });
            var send = AccessTools.Method(typeof(Unit), "CmdClaimHit", new[] { typeof(PersistentID), typeof(Vector3Compressed), typeof(Vector3Compressed), typeof(byte) });
            var count = AccessTools.Method(typeof(Unit), "HitOnPhysicsFrame", new[] { typeof(Unit), typeof(Vector3), typeof(Vector3), typeof(byte) });
            if (hit == null || send == null || count == null || count.ReturnType != typeof(UniTask)) { Logger.LogWarning("the game's hit reports have changed: in games of other players only the high-explosive half of a mixed belt does damage"); return; }
            var h = new Harmony("sah24.wildvepr.claims");
            h.Patch(count, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(CountHit)));
            h.Patch(send, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(SendHit)));
            h.Patch(hit, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(ReportHit)), finalizer: new HarmonyMethod(typeof(WildVeprRules), nameof(Reported)));
            Logger.LogInfo("mixed belts count in multiplayer");
        }
        catch (Exception e) { Logger.LogWarning("mixed belts in multiplayer not active: " + e.Message); }
    }

    // the belt of a weapon station, null if it fires one kind of round
    static Belt BeltOf(WeaponStation s)
    {
        Belt b; foreach (var w in s.Weapons) { var g = w as Gun; if (g != null && belts.TryGetValue(g, out b)) return b; }
        return null;
    }

    // joined player: the armour-piercing round goes under the number of its gun
    static void ReportHit(Unit __instance, ref WeaponInfo weaponInfo)
    {
        reported = 0; var a = __instance as Aircraft; if (a == null || a.IsServer || !Ours(a)) return;
        reported = Round(a, ref weaponInfo);
    }
    static int Round(Aircraft a, ref WeaponInfo info)
    {
        foreach (var s in a.weaponStations)
        {
            var b = BeltOf(s); if (b == null) continue;
            if (b.Ap == info) { info = s.WeaponInfo; return 2; }
            if (s.WeaponInfo == info) return 1;
        }
        return 0;
    }
    static void Reported() { reported = 0; }
    static void SendHit(ref Vector3Compressed bulletVelocityCompressed) { if (reported != 0) bulletVelocityCompressed = Mark(bulletVelocityCompressed, reported == 2); }

    static Vector3Compressed Mark(Vector3Compressed v, bool ap)
    {
        if (ap) { v.x.Value = Low(v.x.Value, Sign[0]); v.y.Value = Low(v.y.Value, Sign[1]); v.z.Value = Low(v.z.Value, Sign[2]); }
        else if ((v.x.Value & 3) == Sign[0]) v.x.Value ^= 1; // never the sign by chance
        return v;
    }
    static ushort Low(ushort v, int bits) { return (ushort)(v & ~3 | bits); }
    static bool Marked(Vector3 v) { return (Mathf.FloatToHalf(v.x) & 3) == Sign[0] && (Mathf.FloatToHalf(v.y) & 3) == Sign[1] && (Mathf.FloatToHalf(v.z) & 3) == Sign[2]; }

    // host: a hit with the sign is counted with the armour-piercing round, checked the same way as the game checks every hit
    static bool CountHit(Unit __instance, Unit hitUnit, Vector3 relativePos, Vector3 hitVelocity, byte weaponStationIndex, ref UniTask __result)
    {
        try
        {
            var a = __instance as Aircraft; if (a == null || !Ours(a) || weaponStationIndex >= a.weaponStations.Count || !Marked(hitVelocity)) return true;
            var b = BeltOf(a.weaponStations[weaponStationIndex]); if (b == null) return true;
            __result = CountAp(a, hitUnit, relativePos, hitVelocity, b.Ap); return false;
        }
        catch (Exception e) { Log.LogWarning("hit report: " + e.Message); return true; }
    }
    static async UniTask CountAp(Aircraft a, Unit hitUnit, Vector3 relativePos, Vector3 hitVelocity, WeaponInfo ap)
    {
        await UniTask.WaitForFixedUpdate();
        var at = hitUnit.transform.TransformPoint(relativePos); if (!HitValidator.HitValidated(a, at - Datum.origin.position, hitVelocity)) return;
        DamageEffects.ArmorPenetrate(at, Vector3.ClampMagnitude(hitVelocity, ap.muzzleVelocity * 1.5f), ap.muzzleVelocity, ap.pierceDamage, ap.blastDamage, a.persistentID);
    }

    // the game switches every station's turret in turn, so a shared one would be left as the last station wants it
    static void RoundPicked(WeaponManager __instance, byte stationIndex, Aircraft ___aircraft)
    {
        try
        {
            var a = ___aircraft; if (!Ours(a) || stationIndex >= a.weaponStations.Count) return;
            var st = a.weaponStations[stationIndex]; if (st.Turrets == null) return;
            foreach (var t in st.Turrets)
            {
                var pick = t == null ? null : t.GetComponentInParent<RoundSelector>(); if (pick == null) continue;
                t.SetManual(a.Player != null); pick.Pick(st.WeaponInfo);
                if (GameManager.GetLocalAircraft(out var mine) && mine == a) __instance.InvokeOnStationFired(); // redraws the counters
            }
        }
        catch (Exception e) { Log.LogWarning("ammunition selector: " + e.Message); }
    }

    // ---- blow-out caps of the six-tube launchers (own children "cap_1".."cap_6" of the launcher)
    void Caps()
    {
        try
        {
            var go = AccessTools.Method(typeof(MountedMissile), "RailLaunch", new[] { typeof(Unit), typeof(Unit) });
            var back = AccessTools.Method(typeof(MountedMissile), "Rearm", new[] { typeof(int), typeof(WeaponStation) });
            if (go == null || back == null) { Logger.LogWarning("the game's missile launch has changed: the rear caps stay on"); return; }
            var h = new Harmony("sah24.wildvepr.caps");
            h.Patch(go, prefix: new HarmonyMethod(typeof(WildVeprRules), nameof(CapOff)));
            h.Patch(back, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(CapOn)));
            Logger.LogInfo("rear caps of the six-tube launchers blow out at launch");
        }
        catch (Exception e) { Logger.LogWarning("rear caps not active: " + e.Message); }
    }

    // ---- the crew's two fans turn softly while an engine runs
    void Fans()
    {
        try
        {
            var born = AccessTools.Method(typeof(Aircraft), "Awake");
            if (born == null) { Logger.LogWarning("the game's aircraft start has changed: the cockpit fans stand still"); return; }
            new Harmony("sah24.wildvepr.fans").Patch(born, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(AddFans)));
            Logger.LogInfo("cockpit fans turn while an engine runs");
        }
        catch (Exception e) { Logger.LogWarning("cockpit fans not active: " + e.Message); }
    }

    // ---- round dials with needles that move, and the full scale for the power needles on the screen: VeprDials.cs
    void Dials()
    {
        VeprDials.Log = Logger;
        try
        {
            var born = AccessTools.Method(typeof(Aircraft), "Awake"); var screen = AccessTools.Method(typeof(EngineTelemetry), "Start");
            if (born == null || screen == null) { Logger.LogWarning("the game has changed: the round dials stand still"); return; }
            var h = new Harmony("sah24.wildvepr.dials"); h.Patch(born, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(AddDials))); h.Patch(screen, postfix: new HarmonyMethod(typeof(VeprDials), "FullScale"));
            Logger.LogInfo("round dials follow rotor, turbine and horizon");
        }
        catch (Exception e) { Logger.LogWarning("round dials not active: " + e.Message); }
    }
    static void AddDials(Aircraft __instance)
    {
        try { if (IsVepr(__instance)) VeprDials.Add(__instance); } catch (Exception e) { Log.LogWarning("round dials: " + e); }
    }

    static void AddFans(Aircraft __instance)
    {
        try
        {
            var a = __instance; if (a == null || a.definition == null || a.definition.jsonKey != Key || a.GetComponent<CrewFans>() != null) return;
            var t = a.GetComponentsInChildren<Transform>(true).Where(q => q.name.StartsWith("cabinfan_") && q.name.EndsWith("_turn")).ToArray();
            if (t.Length > 0) a.gameObject.AddComponent<CrewFans>().Setup(a, t);
        }
        catch (Exception e) { Log.LogWarning("cockpit fans: " + e.Message); }
    }

    // the cap behind this missile: the one closest to its tube, seen along the launcher
    static Transform CapOf(MountedMissile m)
    {
        var pod = m.transform.parent; while (pod != null && !pod.name.StartsWith("SAH24_AT")) pod = pod.parent;
        if (pod == null) return null;
        Vector3 a = pod.InverseTransformPoint(m.transform.position); Transform best = null; float d = .05f;
        foreach (Transform c in pod)
        {
            if (!c.name.StartsWith("cap_")) continue;
            float e = Vector2.Distance(a, c.localPosition); if (e < d) { d = e; best = c; }
        }
        return best;
    }

    static void CapOff(MountedMissile __instance, Unit owner)
    {
        try
        {
            var c = CapOf(__instance); if (c == null || !c.gameObject.activeSelf) return;
            if (!Application.isBatchMode && Datum.origin != null && owner != null && owner.rb != null)
            {
                var f = Instantiate(c.gameObject, c.position, c.rotation, Datum.origin); f.name = "SAH24_blown_cap"; f.transform.localScale = c.lossyScale;
                Vector3 way = -c.forward + c.right * UnityEngine.Random.Range(-.10f, .10f) - c.up * UnityEngine.Random.Range(.02f, .14f);
                f.AddComponent<BlownCap>().Go(owner.rb.GetPointVelocity(c.position) + way.normalized * UnityEngine.Random.Range(19f, 25f), owner.transform);
            }
            c.gameObject.SetActive(false);
        }
        catch (Exception e) { Log.LogWarning("rear cap: " + e.Message); }
    }

    static void CapOn(MountedMissile __instance)
    {
        try { var c = CapOf(__instance); if (c != null) c.gameObject.SetActive(true); }
        catch (Exception e) { Log.LogWarning("rear cap: " + e.Message); }
    }

    static void LaserClosesCabin(HardpointSet __instance, Loadout loadout, ref bool __result)
    {
        if (__result || loadout == null || loadout.mounts == null) return;
        string closedBy = __instance.name == Bay ? Laser : __instance.name == "Left Inner Wing Pylon" || __instance.name == "Right Inner Wing Pylon" ? SideGun : null;
        if (closedBy == null) return;
        foreach (var m in loadout.mounts)
            if (m.WeaponMount != null && m.WeaponMount.jsonKey != null && m.WeaponMount.jsonKey.StartsWith(closedBy, StringComparison.Ordinal)) { __result = true; return; }
    }

#if TEST
    void Test()
    {
        bool Closed(string slot, string key)
        {
            var w = UnityEngine.ScriptableObject.CreateInstance<WeaponMount>(); w.jsonKey = key;
            var l = new Loadout(); l.mounts.Add(new Loadout.Mount(w));
            bool r = new HardpointSet { name = slot, precludingHardpointSets = new List<byte>() }.BlockedByOtherHardpoint(l);
            Destroy(w); return r;
        }
        Logger.LogInfo("self-test: cabin with laser " + Closed(Bay, Laser) + " (True), cabin with gun " + Closed(Bay, "SAH24_Gun30") + " (False), wing with laser " + Closed("Left Inner Wing Pylon", Laser) + " (False)");
    }
#endif
}

// sits on a mount whose guns fire different rounds from one turret
public class RoundSelector : MonoBehaviour
{
    static AccessTools.FieldRef<Turret, WeaponStation[]> stationsOf; static AccessTools.FieldRef<Weapon, float> lastFired; static AccessTools.FieldRef<Gun, float> rate;
    public static bool Ready { get { return stationsOf != null; } }
    public static void Bind() { lastFired = AccessTools.FieldRefAccess<Weapon, float>("lastFired"); rate = AccessTools.FieldRefAccess<Gun, float>("fireRate"); stationsOf = AccessTools.FieldRefAccess<Turret, WeaponStation[]>("weaponStations"); }

    public WeaponInfo Chosen { get; private set; }
    Gun[] guns; Turret turret; bool slow; float next;
    class Rack { public WeaponStation Station; public GameObject[] Rounds; }
    readonly List<Rack> racks = new List<Rack>();

    public void Setup(Aircraft a, Gun[] all, Turret t)
    {
        guns = all; turret = t; Chosen = all[0].info; slow = all.All(g => rate(g) < 60f); racks.Clear();
        var st = a.weaponStations.Where(s => s.Weapons.Any(w => w != null && Array.IndexOf(all, w) >= 0)).ToArray(); if (st.Length == 0) return;
        if (st.Length > 1)
        {
            foreach (var s in st) if (s.Turrets == null || !s.Turrets.Contains(t)) s.AssignTurret(t);
            stationsOf(t) = st;
        }
        // loose rounds beside the gun: "round_<name>_<number>", the highest number goes into the gun first
        var loose = GetComponentsInChildren<Transform>(true).Where(q => q.name.StartsWith("round_") && !q.name.Contains("_lod")).ToArray();
        foreach (var s in st)
        {
            string tag = s.WeaponInfo.shortName.ToUpperInvariant().Contains("HEAT") ? "round_heat_" : "round_he_";
            var r = loose.Where(q => q.name.StartsWith(tag)).OrderBy(q => q.name, StringComparer.Ordinal).Select(q => q.gameObject).ToArray();
            if (r.Length > 0) racks.Add(new Rack { Station = s, Rounds = r });
        }
    }

    public void Pick(WeaponInfo info) { Chosen = info; }

    void FixedUpdate()
    {
        if (guns == null || turret == null) return;
        // no firing before the turret is on the target, whichever round is in
        var aimed = turret.GetWeapon(); if (aimed != null) foreach (var g in guns) if (g != null && g != aimed) g.Safety = aimed.Safety;
        // a gun loaded by hand needs its time after every shot, also when the next round is of the other kind
        if (slow) { float last = guns.Max(g => g == null ? 0f : lastFired(g)); foreach (var g in guns) if (g != null) lastFired(g) = last; }
    }

    void Update()
    {
        if (racks.Count == 0 || Time.time < next) return; next = Time.time + .25f; Show();
    }

    // the rack empties shot by shot and is full again after rearming
    public void Show()
    {
        foreach (var r in racks) for (int i = 0; i < r.Rounds.Length; i++) { bool there = i < r.Station.Ammo; if (r.Rounds[i] != null && r.Rounds[i].activeSelf != there) r.Rounds[i].SetActive(there); }
    }
}

// a mesh made while flying: gone together with the thing that shows it
public class OwnMesh : MonoBehaviour
{
    public Mesh Mine;
    void OnDestroy() { if (Mine) Destroy(Mine); }
}

// a loose cap: a light disc that tumbles, is braked hard by the air, falls and stays where it lands for a while. Only for the eye, it hits nothing.
public class BlownCap : MonoBehaviour
{
    const float Drag = .034f, Life = 12f; // about .6 kg and 20 cm across
    Vector3 v, spin; Transform from; float age; bool lying;

    public void Go(Vector3 velocity, Transform aircraft)
    {
        v = velocity; from = aircraft; Vector3 a = UnityEngine.Random.onUnitSphere; a.z *= .3f;
        spin = a.normalized * UnityEngine.Random.Range(500f, 1100f); Destroy(gameObject, Life);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .05f); age += dt; if (lying || dt <= 0f) return;
        v = v / (1f + Drag * v.magnitude * dt) + Physics.gravity * dt;
        Vector3 p = transform.position, q = p + v * dt; RaycastHit h;
        if (age > .3f && Physics.Linecast(p, q, out h, ~(int)PhysicsLayers.ExclusionZonesMask, QueryTriggerInteraction.Ignore) && (from == null || !h.collider.transform.IsChildOf(from)))
        {
            if (h.rigidbody != null || h.point.y < Datum.LocalSeaY + .05f) { Destroy(gameObject); return; }
            v = Vector3.Reflect(v, h.normal) * .3f; spin *= .4f; transform.position = h.point + h.normal * .02f;
            if (v.magnitude < 1.5f) { lying = true; transform.rotation = Quaternion.LookRotation(h.normal, transform.up); }
            return;
        }
        if (q.y < Datum.LocalSeaY) { Destroy(gameObject); return; }
        transform.position = q; transform.Rotate(spin * dt, Space.Self);
    }
}

// rubber fans on the windscreen frames: they start with the engines, run gently and coast down slowly. Only for the eye.
public class CrewFans : MonoBehaviour
{
    const float Full = 620f, Up = 5f, Down = 9f; // degrees a second at full speed, seconds to get there and to stop
    Aircraft aircraft; Transform[] fans; float[] speed;

    public void Setup(Aircraft a, Transform[] t) { aircraft = a; fans = t; speed = new float[t.Length]; }

    bool Running()
    {
        if (aircraft == null || aircraft.disabled) return false;
        foreach (var e in aircraft.engineStates) { var o = e as UnityEngine.Object; if (o != null && e.GetRPMRatio() > .3f) return true; }
        return false;
    }

    void Update() { if (fans != null) Step(Running(), Time.deltaTime); }

    public void Step(bool on, float dt)
    {
        for (int i = 0; i < fans.Length; i++)
        {
            speed[i] = Mathf.MoveTowards(speed[i], on ? 1f : 0f, dt / (on ? Up : Down) * (i == 0 ? 1f : .8f)); // the two never run quite alike
            if (speed[i] <= 0f || fans[i] == null) continue;
            fans[i].Rotate(0f, 0f, -Full * (i == 0 ? 1f : .92f) * Mathf.SmoothStep(0f, 1f, speed[i]) * dt, Space.Self);
        }
    }
}
