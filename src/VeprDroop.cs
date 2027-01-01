// Droop stop of the Wild Vepr: with the lever low and the stick hard over the long blades could swing down onto her own cockpit roof and intakes; two touches and the game cuts the rotor from the engines.
// A stop at the blade root holds them, as on the real one. Touches no other aircraft.
using System.Collections.Generic; using HarmonyLib; using UnityEngine;
public static class VeprDroop
{
    public const float Stop = 9.5f; // degrees below level, about 2 above her own hull
    public static readonly HashSet<Aircraft> NoLimit = new HashSet<Aircraft>(); // only the hidden test puts something in here, to compare
    static AccessTools.FieldRef<SwashRotor, float> flap, fall; static AccessTools.FieldRef<SwashRotor, Transform> span; static AccessTools.FieldRef<SwashRotor, Aircraft> craft;
    public static void On(Harmony h)
    {
        flap = AccessTools.FieldRefAccess<SwashRotor, float>("flapAngle"); fall = AccessTools.FieldRefAccess<SwashRotor, float>("flapAngularVelocity"); span = AccessTools.FieldRefAccess<SwashRotor, Transform>("span"); craft = AccessTools.FieldRefAccess<SwashRotor, Aircraft>("aircraft");
        h.Patch(AccessTools.Method(typeof(SwashRotor), "SampleForces"), postfix: new HarmonyMethod(typeof(VeprDroop), nameof(Hold)));
    }
    static void Hold(SwashRotor __instance) // for every blade in the game: the first line sends nearly all of them away
    {
        ref float f = ref flap(__instance); const float low = -Stop * Mathf.Deg2Rad; if (f >= low) return;
        var a = craft(__instance); if (a == null || a.definition == null || a.definition.jsonKey != "SAH24_WildVepr" || NoLimit.Count > 0 && NoLimit.Contains(a)) return;
        f = low; ref float v = ref fall(__instance); if (v < 0f) v = 0f; var s = span(__instance); var e = s.localEulerAngles; e.x = Stop; s.localEulerAngles = e;
    }
}
