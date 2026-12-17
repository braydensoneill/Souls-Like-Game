# DualWield_Combo

[Gameplay, normal then half speed](DualWield_Combo.mp4) · [Blender source review](DualWield_Combo.blend) · [Unity source](../Assets/MotionPrototype/DualWield_Combo.fbx)

Hold right mouse / LT to cross-block. Once guarding, press left mouse / RT for one parry using the existing main-hand parry animation. The input is consumed, including hold and release. Keep guard held to resume after recovery. Normal dual attacks alternate right and left on accepted starts only. Equipment changes reset to right. Three continuous steps repeat as **01_R → 02_L → 03_R → 01_L → 02_R → 03_L**. No free running or sprinting during committed attacks.

The supplied FBX is a byte-identical renamed copy. Unity imports six named subclips from the one take. Three original sections and their mirrored counterparts avoid duplicating the source model. The Blender review file contains the intact source and three actions with non-destructive ranges; the live source is the FBX, not a Blender re-export. [Rebuild review master](dual_source.py) in a fresh background Blender process only, with no existing destination.

| Source at 60 fps | Range | Active | Link | Original side |
|---|---|---|---|---|
| DualWield_Attack_01 | 25–90 | 62–69 | 78 | R |
| DualWield_Attack_02 | 68–135 | 101–121 | 121 | L |
| DualWield_Attack_03 | 105–215 | 148–166 | 166 | R |

Overlaps provide lead-in and recovery. The 15% trim aligns the second and third entries to frames 78 and 121. The last pose is not a seamless match to the opposite-hand opener. A dedicated 0.20 s crossfade blends that restart; only the negative forward component of the outgoing recoil is excluded during that blend. Unchained recovery remains unchanged. Use body-relative XZ origins to keep each cut from pulling the player back to the start of the take.

In Edit Mode use **Tools → Player → Import Dual Wield Combo** to rebuild the six clips and three rows without rewriting the one-hand sequences. To change the timing edit the slice definitions in [PlayerComboSetup](../Assets/Scripts/Editor/PlayerComboSetup.cs). Run the [flow](../tests/verify-dual-flow.cs), [equipment](../tests/verify-styles.cs) and [movement](../tests/verify-fivefold.cs) tests separately. Set `styles.dualMouseParry` in Unity SessionState for the mouse variant; default is gamepad. The flow report measures the internal links in pelvis space and reports the raw restart mismatch separately from live crossfade motion.