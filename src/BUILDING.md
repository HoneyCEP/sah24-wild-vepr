# Building WildVeprRules.dll

Three files, `WildVeprRules.cs`, `VeprDials.cs` and `VeprDroop.cs`, compiled as a C# library with `trim.bin`, `dial_nr.png`, `dial_ng.png` and `dial_ball.png` embedded (`-resource:trim.bin,trim.bin` and so on).

References from `Nuclear Option/NuclearOption_Data/Managed`: `mscorlib`, `netstandard`, `System`, `System.Core`, `Assembly-CSharp`, `UnityEngine`, `UnityEngine.CoreModule`, `UnityEngine.PhysicsModule`, `UnityEngine.ImageConversionModule`, `UnityEngine.UI`, `UnityEngine.UIModule`, `UnityEngine.TextRenderingModule`, `Unity.TextMeshPro`, `Mirage`, `UniTask`.

References from `BepInEx/core`: `BepInEx`, `0Harmony`.

What it does:

1. closes the cabin bay when the nose laser is fitted
2. lets the rear caps of the Klyk launchers fly off at launch (visual only)
3. writes the loaded weapons on the cockpit screens
4. closes the two inner pylons when the 105 mm side gun is fitted
5. gives the gun magazine and the cabin fuel tank their effect
6. lets two kinds of round share one gun, and fires mixed belts
7. reports the armour-piercing hits of a joined player to the host as what they are
8. keeps every barrel of a turret silent until the turret is on the target
9. offers the helicopter weapons of other installed weapon packs on the pylons
10. turns the two cockpit fans while an engine runs
11. lets the gunner get out on the other side than the pilot
12. lets the canopy fittings, the pilot's fan and the intake filter boxes leave with the canopy
13. lets every blast reach the hull, with a limit for each blast, and makes the landing legs hold harder landings
14. moves the round dials and gives the power needles the right scale
15. keeps computer pilots 60 m above the ground
16. stops the main blades before they can swing down onto the hull

`trim.bin` tells which triangles of the Wild Vepr's own meshes leave with the canopy (one bit per triangle). It only fits the `.nobp` it was made for; with another version the plugin leaves the mesh as it is.
