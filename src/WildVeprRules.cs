// Helper plugin of the SAH-24 Wild Vepr. The game can close a weapon slot only because of another whole slot.
// This adds one rule: with the 75 kW laser in the nose, the cabin bay is closed, because the laser's capacitors stand there.
// It also lets the blow-out caps of the six-tube launchers fly off to the rear when a missile starts.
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

[BepInPlugin("sah24.wildvepr.rules", "SAH-24 Wild Vepr Rules", "1.2.0")]
public class WildVeprRules : BaseUnityPlugin
{
    const string Laser = "SAH24_LaserTurret", Bay = "Cabin Bay";

    static BepInEx.Logging.ManualLogSource Log;

    void Awake()
    {
        Log = Logger;
        Screens();
        Caps();
        try
        {
            var game = AccessTools.Method(typeof(HardpointSet), "BlockedByOtherHardpoint", new[] { typeof(Loadout) });
            if (game == null) { Logger.LogWarning("the game's slot check has changed: the laser will not close the cabin bay"); return; }
            new Harmony("sah24.wildvepr.rules").Patch(game, postfix: new HarmonyMethod(typeof(WildVeprRules), nameof(LaserClosesCabin)));
            Logger.LogInfo("rule active: the nose laser closes the cabin bay");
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
    static void Station(Aircraft a, int i, out string name, out string count, out Sprite icon)
    {
        name = "EMPTY"; count = ""; icon = null;
        List<Weapon> all;
        if (!a.weaponManager.HardpointsIndexes.TryGetValue(i, out all) || all.All(w => w == null || w.info == null))
        {
            var nose = a.weaponManager.hardpointSets.Length > 1 ? a.weaponManager.hardpointSets[0].mount.WeaponMount : null;
            if (i == 1 && nose != null && nose.jsonKey == Laser) name = "CAPACITOR";
            return;
        }
        var info = all.First(w => w != null && w.info != null).info;
        int n = all.Where(w => w != null).Sum(w => w.ammo);
        name = (info.shortName ?? "").Replace("GUN ", "").ToUpperInvariant(); icon = info.weaponIcon;
        count = info.energy ? "READY" : n <= 0 ? "EMPTY" : info.gun || info.troops ? n.ToString() : "x" + n;
    }

    static void Page(PylonIndicator __instance)
    {
        try
        {
            var a = pageAircraft.GetValue(__instance) as Aircraft; if (!Ours(a)) return;
            for (int i = 0; i < Slot.Length; i++)
            {
                var b = __instance.transform.Find("Box_" + i); if (b == null) return;
                string name, count; Sprite icon; Station(a, i, out name, out count, out icon);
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
                string name, count; Sprite icon; Station(a, i, out name, out count, out icon);
                if (name.Length > 13) name = name.Substring(0, 13);
                s.Append('\n').Append(Slot[i].PadRight(9)).Append(name.PadRight(14)).Append(count.PadLeft(5));
            }
            t.text = s.ToString();
        }
        catch (Exception e) { Log.LogWarning("start-up list: " + e.Message); }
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
        if (__result || __instance.name != Bay || loadout == null || loadout.mounts == null) return;
        foreach (var m in loadout.mounts)
            if (m.WeaponMount != null && m.WeaponMount.jsonKey == Laser) { __result = true; return; }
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
