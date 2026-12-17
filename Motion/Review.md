# Current source: [Kestrel](Kestrel/README.md)

The ArcMotion runtime slot map now uses the independent Kestrel rig. The following Arc material is historical. Do not export the old masters into the active FBX directory.

## Previous Arc study

Press Play and equip two one-handed melee items. Draw them, stand or walk, then tap attack repeatedly. Both pairs now use Blender clips. The ready layer presents the arms, not the full walk. To compare with the previous setup, stop Play, uncheck Use Arc Motion on PlayerAttacker, keep Use Player Motions enabled and start Play again. SampleScene also starts with an Iron Spear in the inventory, not equipped.

## Current four-action cycle

[Gameplay, normal then slow](Flow.mp4) · [Unity contact sheet](FlowUnity.png) · [Right](FlowRight.jpg) · [Left](FlowLeft.jpg) · [Right 2](FlowRight_02.jpg) · [Left 2](FlowLeft_02.jpg)

The next active hand is already loading as the previous arm finishes. Match both hands, chest and gaze at 67% outgoing and 15% incoming, including the fourth-to-first wrap. Keep the final recovery moving back toward ready when there is no chain. Mobile Actions owns the spine through hands, not hips or travel. No runtime pose offsets, speed changes or new input routes were added. The original clip seconds and event tracks remain authoritative.

After import, run [verify-dual-flow](../tests/verify-dual-flow.cs) in Play Mode to compare the retargeted contact poses on an isolated copy (3.5 cm and 10° limits). This is not the live blend: also run verify-styles and inspect rear-camera video. In this capture the silhouette still overlaps at some angles. [Inventory](Inventory.tsv) now includes 417 clips. The earlier study below is retained for comparison.

Start with [Gameplay](Gameplay.mp4): actual Unity camera, approximately real time then half speed. The capture used 136 variable-spaced samples (~23.31 Hz); first four equipment-switch frames trimmed. Motion blur and sampling limit single-frame judgement. [Comparison](Comparison.png) shows baseline front/oblique above trial front/oblique. Columns: drawn, windup, active, recovery, guard, reaction, attack from guard, run. These are event landmarks, not frame-synchronized pairs. Full sizes: [before](Before.png), [after](After.png).

Blender: [idle](Idle.jpg), [first right](Right.jpg), [first left](Left.jpg), [walk](Walk.jpg). Rows front, side, back, rear oblique; columns 0/27/41/51/66/82%. Rods are clearance guides, not actual equipment. [Unity walk](UnityWalk.png) is the isolated full Humanoid at eighth cycles, not the gameplay leg layer. [Inventory](Inventory.tsv) records clip metadata and event tracks with the temporary override active (415 clips, 114 references). It is not a visual review of all 415.

## Reproduce

1. Open [DualFlow](DualFlow.blend) in Blender 5.3.1. Select Armature in Action Editor. Six asset-marked actions, 100 fps, frame 1 through 241/101/92/92/97/97. Set preview range to the action; exclude the duplicate last frame for looping. Use wrist/ankle and elbow/knee controls, FK shoulders, hands, hips, spine, neck and head. IK influence is on the lower links; there is no automatic IK/FK matching. Duplicate an action before experimenting. Save the master first; batch export reopens it from disk. Keep the IDs and frame ranges in sync with TAKES.
2. From project root run Blender in background with factory startup, autoexec disabled and [study.py](study.py) as the Python script. Pass `-- export` for six skeleton-only FBXs or `-- review` for PNGs under Review. `-- create` seeds a new master only if absent; never regenerate over hand edits. Export replaces only the six named FBXs, not their metas. Keep manually edited source outside Assets. Tile numbered review PNGs six across by four down. Earlier rejected local drafts and scratch captures are ignored, not inputs.
3. After re-export only: refresh Unity and execute [motion-study](../tests/motion-study.cs) as an MCP method body in Edit Mode. This sets Humanoid import, checks event timing against DualSwingMotion and rebuilds the persistent ArcMotion asset. Running it in Play Mode verifies automatic startup without injecting clips. No script is required for normal play.
4. Run [motion-sheet](../tests/motion-sheet.cs) for full walk, [record-motion](../tests/record-motion.cs) immediately before [verify-styles](../tests/verify-styles.cs) for gameplay. Let the test finish before inspecting SessionState `styles` and the temporary style sheet. Crop the second 512-pixel band for dual. Each camera run gets a timestamped Review directory; inspect the frame log to distinguish Ready Arms from base and Mobile Actions. Run [motion-inventory](../tests/motion-inventory.cs) with trial active to refresh the report.

## Findings

Fixed disconnected import tails, straight elbow singularity, wrist mirroring, stance-side weight transfer and walk seam handles. Re-shot the gait with independent renderers after identical same-frame skinning masked the stride. One Unity on-demand import scheduler error appeared during an earlier broad scan; narrowed inventory scope and reproduced the same counts. Final session reported zero errors.

Final verify-styles finished all nine rows: shield, greatsword, six spears, dual. No failure markers. Dual: 275/275 sprint samples at ≥7, six rapid handoffs, no wrong hand or parry. Both 0.91 s actions retain five events. 80 Python contracts and standalone Mono routing suites passed. No dedicated 30/60/120 gameplay sweep, enemy/preview regression or allocation profiling yet.

**Hold for review.** Bent preparation and a distinct rising left return read better in the Blender angles. In Unity the props overlap the torso in projection, the right action still reads too upright at some landmarks, and rear-camera separation is weak. Check grip orientation and the contribution of Ready Arms before increasing blend time. The isolated retargeted walk has uneven spacing and uncertain foot contact; compare against Blender before promoting any leg motion. Live Ready Arms uses idle/walk, the base still drives legs, and the second pair, guard and sprint are baseline. No production rollout, new combo dispatcher, terrain solver or library regeneration at this gate.