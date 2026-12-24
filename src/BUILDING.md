# Building WildVeprRules.dll

One file, `WildVeprRules.cs`, compiled as a C# library.

References from `Nuclear Option/NuclearOption_Data/Managed`: `mscorlib`, `netstandard`, `System`, `System.Core`, `Assembly-CSharp`, `UnityEngine`, `UnityEngine.CoreModule`, `UnityEngine.PhysicsModule`, `UnityEngine.UI`, `UnityEngine.UIModule`, `UnityEngine.TextRenderingModule`, `Unity.TextMeshPro`, `Mirage`, `UniTask`.

References from `BepInEx/core`: `BepInEx`, `0Harmony`.

What it does:

1. closes the cabin bay when the nose laser is fitted
2. lets the rear caps of the Klyk launchers fly off at launch (visual only)
3. writes the loaded weapons on the cockpit screens
4. closes the two inner pylons when the 105 mm side gun is fitted
5. gives the gun magazine and the cabin fuel tank their effect
6. lets two kinds of round share one gun, and fires mixed belts
