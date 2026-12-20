# Plane Image Plugin (fixed)

**LordAshes' Plane Image Plugin**, which puts images and videos on the board as flat planes, fixed for the current
TaleSpire. All the work is his: this is his release 2.0.1 with two fixes, published because the release on
Thunderstore no longer works with the game. It is CC0, as his is. If LordAshes publishes a fixed release of his own,
use that one.

## What is fixed (2.0.2)

- **Adding and replacing images works again.** TaleSpire's text prompt gained a "minimum length" argument, so the
  plugin's add (F10) and replace (F11) prompts failed with "String cannot be converted to Int32" and never appeared.
- **Planes no longer vanish.** Every plane's culling box was pinned to a 2-tile cube at the board's origin, so a plane
  was only drawn while that spot was on screen: big planes, and planes away from the origin, disappeared as the camera
  moved.

Nothing else changes. The plugin keeps its own id (`org.lordashes.plugins.planeimage`), so its settings file and the
planes already placed on boards carry over from his release.

## Install

With r2modman (or another Thunderstore mod manager): install **PlaneImagePluginFixed**. Its dependencies (LordAshes'
AssetData, FileAccess, Logging and Reflection plugins) come with it. **Uninstall LordAshes' PlaneImagePlugin** if you
have it: both are the same plugin, and BepInEx loads only one of them. Every player who should see the planes needs it.

Using it is exactly as before; see LordAshes' README below.

## How it is made

The fix is made to LordAshes' compiled plugin with Mono.Cecil (`patcher/`), at the few places that no longer match
the game; nothing is recompiled. `python3 package.py` downloads his 2.0.1 from Thunderstore, checks it is the release
the fix was made for, patches it, checks the result is the build that was tested in game, and packages it with his
files. `./publish.sh` uploads it.

## Credits

Plane Image Plugin by **LordAshes** (CC0). Fixes by Chibi (CC0 too; see `LICENSE`).
