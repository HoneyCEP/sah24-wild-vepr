// Helper plugin of the SAH-24 Wild Vepr. The game can close a weapon slot only because of another whole slot.
// This adds two rules: with the 75 kW laser in the nose, the cabin bay is closed, because the laser's capacitors stand there.
// With the 105 mm recoilless gun in the cabin, the two inner pylons are closed, because of its muzzle blast and back blast.
// It also lets the blow-out caps of the six-tube launchers fly off to the rear when a missile starts.
// It also gives two of the cabin fits their effect: the gun magazine adds as many rounds for the nose gun as fit into its two chests, the cabin tank adds 800 kg of fuel.
// It also lets two kinds of round share one turret: high explosive and armour piercing are two weapons for the game, changed with the normal weapon key.
// It also fires mixed belts: high explosive and armour piercing in turn out of one gun. Without this file such a belt fires high explosive only.
// It also writes the loaded weapons and their ammunition on the Wild Vepr's own cockpit screens. Without this file the screens still work, with plain words.
using System;
using System.Collections.Generic;
using BepInEx;
using HarmonyLib;
using NuclearOption.SavedMission;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[BepInPlugin("sah24.wildvepr.rules", "SAH-24 Wild Vepr Rules", "1.5.0")]
public class WildVeprRules : BaseUnityPlugin
{
    const string Laser = "SAH24_LaserTurret", Bay = "Cabin Bay", SideGun = "SAH24_Recoilless105";

    static BepInEx.Logging.ManualLogSource Log;

    void Awake()
    {
        Log = Logger;
        Screens();
        Caps();
        Cabin();
        Rounds();
        Mixed();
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
            if (t == null || guns.Length == 0 || guns.Select(q => q.info).Distinct().Count() < 2 && !g.GetComponentsInChildren<Transform>(true).Any(q => q.name.StartsWith("round_"))) continue;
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
