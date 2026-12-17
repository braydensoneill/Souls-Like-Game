# Player animation audit — Unity 6000.7.0f1

This is the pre-rebuild baseline. The old sprinting dual attacks described here have been retired. For the current full-body attack sets, see [Fivefold](Motion/Kestrel/README.md).

## Using the new assets

- The 26 editable Humanoid clips live under `Assets/Data/Animations/Humanoid/Styles`. They are already wired into the Humanoid controller. No runtime generation or purchased package is required.
- In Play Mode, with the player idle, select a spear **item** in `Assets/Data/Items/Weapons/Melee` (for example `Iron_Spear/Item_Weapon_Melee_Iron_Spear.asset`). Choose **Tools → Spears → Equip Selected Spear (Play Mode)**. This uses the inventory system, not a persistent scene edit. Wooden, Stone, Bronze, Iron, Steel and Elvish each have a model, materials, icon, item and pickup prefab. Stats inherit the tier's greatsword template and need gameplay balancing.
- `StyleClipAuthoring.cs` defines the key poses. **Tools → Combat → Bake Player Styles** in Edit Mode requires the player scene. It overwrites the generated clips in place; duplicate any hand-edited clips before rebaking. **Tools → Spears → Build All Tiers** creates missing items and refreshes animation fields on labeled items; it does not replace existing art.

## Findings and changes

| Area | What caused visible trouble | Current behavior |
| --- | --- | --- |
| Dual swings | Two unrelated one-hand clips plus a runtime shoulder twist. The unused hand did not follow a coordinated arc. | Four paired poses alternate right/left. Spine and chest are baked, not rotated a second time in LateUpdate. The locomotion mask retains the root and legs. |
| Standing dual | An interaction lock removed the half-weight drawn stance. The last legs layer also overwrote it. | A synchronized ready overlay keeps the drawn lower-body pose through attack and recovery, fading with movement. This still borrows the crouch tree; it is not foot locking. |
| Guard → impact → guard | Dual guard used a shield reaction. Dropping guard weight to zero exposed idle for a frame. | Both new styles have a guard and an authored flinch. Gameplay protection ends immediately; the outgoing pose fades under the action. Dual guard attacks normally, never parries. |
| Draw → action | Clearing an interrupted reach made the hand teleport from the back. | Model transfer stays immediate; the cosmetic reach fades underneath the action. The first test intentionally interrupts a draw. |
| Spear | No dedicated poses, preview, combo finisher or two-hand heavy dispatch. | Separate idle, walk, run, sprint, draw, sheathe, three lights, charge, heavy, guard, flinch and parry. The tier models share the same set. A palm constraint corrects retargeting during the two-hand poses. |
| Validation | The old audit reported a missing left-run clip for a valid nested blend tree. Tests only recognized attack states named `_Attack_`. | Audit inspects both children and accounts for mirroring. Contract checks cover all 15 melee attack states, animation events, clips and inventory references. |

## Final validation snapshot

- 72 animation contracts, all C# routing/animation rule suites and 37 Unity inventory assertions passed. Unity startup, controller and running-jump audits passed.
- The nine-loadout Play Mode run finished in 38.5 game seconds. All eight pose columns were captured from both angles. No missing expected states, wrong-hand frames, guard recovery failures or runtime exceptions were reported. The Iron spear exercised all three combo states and the heavy release. The other tiers exercised the first light, guard, flinch, parry and sprint.
- Dual wield maintained sprint in 471/471 sampled running attack frames (minimum 7.00 units/s), alternated four swing variants and recorded no parry window. Blocking a 20-point test hit removed 10 health for dual, spear and greatsword and zero for the shield.
- The spear support palm stayed on the prop axis to the reported 0.001 m precision in 494 sampled non-transition flinch frames across six tiers. This measures the palm mount, not individual finger contact. At interrupted draw the largest adjacent hand change was 0.268 m in 20 ms. Dual's largest change was a 0.197 m foot movement in 5 ms near `Empty`. These are residual visual risks even though gameplay checks pass; frame lengths vary between runs.

## What remains visible or unverified

1. **Highest priority: planted feet and interruptions.** Abrupt direction reversals, return to the empty state and attacking partway through a reach can still move a foot or hand noticeably. Measure consecutive frames, not only endpoint poses. The idle overlay is a compromise; replace it with authored stance-specific lower-body motion or foot contact constraints before adding another corrective layer.
2. **Legacy poses.** The shield can tilt nearly horizontal in its old reaction. Greatsword guard to parry still uses a one-hand parry. These are presentation gaps, not incorrect guard damage. Distinct two-hand parry and shield recoil clips would be the next useful work.
3. **Layer complexity.** The controller has 21 layers. Ready Arms carries gait-dependent arm poses; legs still use shared directional locomotion. Cross-block, shield placement and spear contact still use retargeting corrections. Check a second avatar and short/long props before assuming the same contact quality. Avoid adding a second animation clock for the feet.
4. **Scope.** The controller scan counted 107 direct states and 178 referenced clips, including intentional empty reset states and synchronized layers. No broken direct transition destinations were found. Startup, directional movement, charged locomotion, attack windows and running-jump displacement were checked. Not every state was visually exercised: slopes, low ceilings, rare interruptions, other avatars, spells, pickups and enemies still need dedicated visual review. No standalone player build was tested.

## Repeat the checks

- Run the C# rule suite in `tests/CombatInputRulesTests.csproj` and the Python animation contracts in `tests/test_animation_contracts.py`. The latter inspect asset metadata and source contracts; they do not measure presentation quality.
- In Edit Mode run **Tools → Combat → Validate Animation Setup** and **Validate Running Jump Displacement**. Both mirrored and normal running jump/airborne samples measured 0.149 m planar excursion. Use **Validate Player Startup** in Play Mode.
- Start a fresh Play Mode session with the player idle, on level ground with room to run. Follow the header in `tests/verify-styles.cs` to execute the Unity MCP method body. It simulates mouse/gamepad input, changes runtime equipment, and restores devices and settings on completion. Exit Play Mode after the test; do not save the test scene.
- Review the `styles` session trace for failures, timeouts, missing states or poses, wrong-hand frames and measured changes. `Temp/style-sheet.png` is regenerated locally. Each loadout has a front and an oblique row. Columns: draw/idle, windup, active, recovery, guard, flinch, parry or guarded dual swing, run. Rows: Iron spear, dual, greatsword, shield, then Wooden, Stone, Bronze, Steel and Elvish spears.
- Peaks are maximum adjacent sampled bone changes, not average speed. The first 120 ms after the harness teleports between loadouts are excluded. A high peak warrants viewing that transition; it is not by itself proof of clipping. The ground probe measures foot bones rather than the mesh soles. Sampled stills and frame metrics do not establish that every transition looks smooth.