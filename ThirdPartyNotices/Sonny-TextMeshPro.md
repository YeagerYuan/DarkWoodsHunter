# TextMesh Pro assets for Sonny

The project uses a subset of TMP Essential Resources shipped with Unity's `com.unity.ugui` 2.0.0. The source package contains `Package Resources/TMP Essential Resources.unitypackage`.

- `TMP Settings.asset` uses the included line breaking tables. Unused stock font, style and sprite references are cleared. Sonny creates a dynamic atlas from the game's existing Noto Sans CJK SC.
- `LineBreaking Leading Characters.txt`, `LineBreaking Following Characters.txt`, `TMP_SDF-Mobile.shader` and `TMPro_Properties.cginc` come from the package.
- `SonnyInk.shader` derives from `TMP_SDF-Mobile Overlay.shader`. It has a dedicated shader name and always enables outline and underlay in runtime builds.

## Package license

uGUI Copyright © 2015-2020 Unity Technologies ApS ("**_Unity_**")

Licensed under the Unity Companion License for Unity-dependent projects (see https://unity3d.com/legal/licenses/unity_companion_license).

_Unless expressly provided otherwise, the Software under this license is made available strictly on an “AS IS” BASIS WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED. Please review the license for details on these and other terms and conditions.
