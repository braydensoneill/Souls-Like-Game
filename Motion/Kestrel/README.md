# Kestrel — original animation prototype

## Cadence — current one-handed attacks, archived dual attacks

Dual wield now uses [DualWield_Combo](../DualWield.md). The older dual poses, timing and recordings below are comparison material only. Import Fivefold Combos now updates one-handed profiles only.

[Unity gameplay](Cadence.mp4) · [Dual, side and rear](CadenceDW.jpg) · [One-hand, side and rear](CadenceOH.jpg) · [Editable Blender master](CadenceMaster.blend) · [Authoring data](cadence.py)

This is a Blender Python key-pose pass, not a motion-capture take. The rig, action IDs, durations, event phases and runtime contracts are shared with the previous bank. Cadence replaces the pose data. The legs change lead between hits, the pelvis leads the ribcage, the gaze counters the turn and the wrists follow through. On the fifth shield beat the front foot stays on the same side so the loop can reopen without a last-instant half-turn. The fifth attack travels less than in Fivefold to avoid overextending the planted leg. The Blender mannequin uses hand markers, not live gear; use the gameplay video to evaluate the shield and the second hand.

For this revision, edit **CadenceMaster.blend** and save before `-- combo-export`. `-- combo-build` creates only a missing Cadence master. Do not overwrite manual refinements. The previous Fivefold master and preview below are for comparison only. The Unity menu and existing FBX slot identifiers retain the Fivefold name. Import height is calibrated for Art_Player, not arbitrary avatars. Review the lowest steps and transitions from sprint in-game; flat-ground samples are not a slope or foot-lock test.

Previous pass: [Play Mode comparison](Fivefold.mp4) · [Dual poses](FiveDW.jpg) · [One-hand poses](FiveOH.jpg) · [Editable bank](Fivefold.blend) · [Pose definitions](combos.py)

The active one-handed clips are the ten `K_OH_` actions: five stages with right and left variants. The other arm stays forward for a shield. Heavier pacing is visual, not a new damage multiplier. The `K_DW_` clips are no longer selected by the player combo library.

In Blender background mode use author.py with `-- combo-export` to bake this bank, `-- combo-review` for source contact sheets, or `-- combo-build` only to initialize a missing bank. The latter refuses to overwrite edits. In Unity Edit Mode use **Tools → Player → Import Fivefold Combos** to refresh the two one-hand sequences only. Use **Build Player Combos** instead for custom Inspector sequences. The one-hand clips match the 64% close pose to the 15% trimmed entry. Their first event is at 34%, and the combo closes at 94%. For dual import and timing use [DualWield_Combo](../DualWield.md).

Run [fivefold replay](../../tests/verify-fivefold.cs) from idle with room to move. Check `five.result` after `five.active` clears. Repeat the [hand boundary test](../../tests/verify-dual-flow.cs) and [style matrix](../../tests/verify-styles.cs) separately. Review the clip handoff, lateral travel and abrupt turns in actual gameplay, not only synthetic pose samples.

The sprint replay uses lateral input to expose sideways drift. `launch.tsv` records the six openers (row, time, normalized phase, transition, X/Z displacement, raw animator delta X/Z and facing X). Light openers fade from the outgoing stride without first snapping it to idle. The motor ignores blended travel while Empty still contributes to that entry, not during attack-to-attack links. Set Unity SessionState `five.capture` to true for gameplay camera frames and `frames.tsv`, then reset it after testing. The preview shows right-hand, left-hand, then dual, stitched at the mean capture rate; it is not frame-accurate timing evidence.

## Guard backstep

[Unity gameplay frames](BackstepUnity.jpg)

[Backstep poses](Backstep.jpg) show compression, push-off, suspension, rear-foot contact, absorption and recovery. The seventh action runs from frame 1 to 94. Use `-- backstep` to export and render only this action. Unity extracts planar travel while baking vertical motion and rotation into the pose. Guard + jump at neutral or with backward-dominant input retreats without turning; other guard directions and unguarded crouch retain their roll. [Input verification](../../tests/verify-backstep.cs) runs on level ground with a shield in Play Mode. Read `step.report` after `step.active` clears.

## Earlier prototype (superseded swing studies)

[Gameplay, normal then half speed](Gameplay.mp4) · [Unity landmarks](Unity.png) · [Isolated Unity walk](UnityWalk.png) · [Coverage](Checklist.md)

[Ready](Idle.jpg) · [Walk](Walk.jpg) · [Scoop](Right.jpg) · [Fold](Left.jpg) · [Fan](Right_02.jpg) · [Return](Left_02.jpg). Rows: front, side, back, rear three-quarter. Columns: 15%, 29%, 40%, 50%, 67%, 84%. Gold and teal mark opposite hands. The silhouettes deliberately alternate high and low instead of mirroring one action. The gameplay video uses a variable sample interval encoded at its mean rate.

## Source of truth

[KestrelRig.blend](KestrelRig.blend) starts from an empty scene. [author.py](author.py) constructs the mannequin, T-pose hierarchy, 52 deformation bones, eight IK targets/poles, controls and seven actions. No mesh, armature, pose or animation is imported. Unity retargets the resulting motion onto the existing skinned player; no extra rig or procedural corrections run in the game.

In Blender select Kestrel, Pose Mode, then the action in the Action Editor. Use blue/red palm, elbow, knee and heel controls. Hips, spine, chest, upper chest, head, wrists and feet are keyed separately. Actions run at 100 fps from frame 1 through duration × 100 + 1. Adjust both sides of a shared boundary if hand editing: 67% outgoing to 15% incoming. Save before exporting. Rig controls and mannequin volumes are never exported.

From the project root use Blender background mode with factory startup, autoexec disabled and author.py as the script. Pass `-- review` for review PNGs, `-- export` to bake all seven active FBXs, or `-- build` **only** to seed a missing master. Build refuses to overwrite edits. Never run the previous Arc exporter against the active folder. Preserve the FBX metas. For a different source hierarchy, discard stale avatar mappings on the prototype imports only before regenerating Humanoid mappings.

Refresh Unity; run [import validation](../../tests/motion-study.cs) in Edit Mode, then again after entering Play Mode to verify actual startup. Check the [four joins](../../tests/verify-dual-flow.cs), [full walk](../../tests/motion-sheet.cs), and [camera recorder](../../tests/record-motion.cs) immediately before [equipment tests](../../tests/verify-styles.cs). [Inventory](../../tests/motion-inventory.cs) refreshes the player checklist in Play Mode. The controller still uses the ArcMotion asset name. Disable Use Arc Motion before Play to compare against the legacy fallback, not the preceding Blender draft.

## Approval boundary

The new ready and walk are presented through the existing equipment layer. The gameplay gait and lower body still come from base locomotion. Full-body walk is reviewed separately; verify planted contacts in movement before promotion. The revised trailing arm sits lower but some elevated poses still overlap the head in projection. The second Unity trial passed nine equipment rows and four isolated joins. Unity also logged a scheduler diagnostic during domain reload; no claim of a clean editor log. No wider library rollout until visual approval.