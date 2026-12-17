"""Serialized-asset/source regression checks; not a substitute for Unity Play Mode."""
from pathlib import Path
import json
import math
import re
import unittest

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"
CONTROLLER = ASSETS / "Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller"


def field(block, name):
    """Read one serialized field without depending on indentation or file IDs."""
    match = re.search(rf"^\s*{re.escape(name)}:[ \t]*(.*)$", block, re.M)
    if match is None:
        raise AssertionError(f"Missing serialized field: {name}")
    return match[1].strip()


def method(source, name):
    """Isolate these simple C# methods; comments cannot satisfy source contracts."""
    source = re.sub(r"//[^\n]*|/\*.*?\*/", "", source, flags=re.S)
    match = re.search(rf"\b(?:public|private)\s+(?:static\s+)?\w+\s+{name}\s*\([^)]*\)\s*\{{", source)
    if match is None:
        raise AssertionError(f"Missing method: {name}")
    depth = 1
    for end in range(match.end(), len(source)):
        depth += (source[end] == "{") - (source[end] == "}")
        if depth == 0:
            return " ".join(source[match.end():end].split())
    raise AssertionError(f"Unterminated method: {name}")


class AnimationContracts(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.text = CONTROLLER.read_text()
        cls.blocks = dict(re.findall(r"^--- !u!\d+ &(-?\d+)\n(.*?)(?=^---|\Z)", cls.text, re.M | re.S))
        cls.tree = next(b for b in cls.blocks.values() if "m_Name: Blend Tree\n" in b)
        cls.states = [cls.blocks[i] for i in re.findall(r"m_State: \{fileID: (-?\d+)\}", cls.blocks["-142685527776795787"])]
        library = (ASSETS / 'Resources/PlayerCombos.asset').read_text()
        combo_guids = set(re.findall(r'fileID: -?\d+, guid: (\w+)', library.split('  sequences:', 1)[1]))
        cls.attacks = [s for s in cls.states if re.search(r"m_Name: (?:.*_Attack_|DW_(?:Right|Left)|K_DW_[RL]\d+|SP_(?:Light_|Heavy))", s)
                   or any(guid in field(s, 'm_Motion') for guid in combo_guids)]
        cls.meta = {re.search(r"^guid: (\w+)", p.read_text(), re.M)[1]: p for p in (ASSETS / "Data/Animations").rglob("*.meta") if re.search(r"^guid: (\w+)", p.read_text(), re.M)}
        for p in (ASSETS / 'MotionPrototype').rglob('*.fbx.meta'):
            cls.meta[field(p.read_text(), 'guid')] = p
        cls.dual_meta = (ASSETS / 'MotionPrototype/DualWield_Combo.fbx.meta').read_text()
        cls.dual_takes = {field(part, 'internalID'): part for part in cls.dual_meta.split('    - serializedVersion: 16')[1:]
                          if 'name: DualWield_Attack_' in part}

    def test_directional_tree_has_complete_circular_rings(self):
        self.assertIn("m_BlendType: 2", self.tree)
        points = [tuple(map(float, p)) for p in re.findall(r"m_Position: \{x: ([-\d.]+), y: ([-\d.]+)\}", self.tree)]
        self.assertEqual(len(points), 18)
        for radius in (0.5, 1):
            ring = [p for p in points if abs(math.hypot(*p) - radius) < 1e-6]
            self.assertEqual(len(ring), 8)
            self.assertEqual(len({round(math.degrees(math.atan2(y, x)) / 45) for x, y in ring}), 8)
        self.assertIn((0, 0), points)
        self.assertIn((0, 2), points)

    def test_locomotion_clip_references_resolve(self):
        for file_id, guid in re.findall(r"m_Motion: \{fileID: (-?\d+), guid: (\w+)", self.tree):
            self.assertIn(guid, self.meta)
            meta = self.meta[guid]
            self.assertTrue(Path(str(meta)[:-5]).exists())
            if file_id != "7400000":
                self.assertIn("74: " + file_id, meta.read_text())

    def test_diagonals_use_the_named_direction(self):
        for child in self.tree.split("  - serializedVersion: 2")[1:]:
            motion = re.search(r"m_Motion: \{fileID: (-?\d+), guid: (\w+)", child)
            x, y = map(float, re.search(r"m_Position: \{x: ([-\d.]+), y: ([-\d.]+)\}", child).groups())
            if not x or not y: continue
            meta = self.meta[motion[2]].read_text()
            name = re.search(r"74: " + motion[1] + r"\n\s+second: (\w+)", meta)[1]
            self.assertIn(("F" if y > 0 else "B") + ("L" if x < 0 else "R"), name)

    def test_charged_left_run_keeps_lateral_stride_and_normal_default(self):
        runs = {field(child, 'm_Position'): child for child in self.tree.split('  - serializedVersion: 2')[1:]}
        left = field(runs['{x: -1, y: 0}'], 'm_Motion')
        gait = self.blocks[re.search(r'fileID: (-?\d+)', left)[1]]
        self.assertEqual(field(gait, 'm_BlendParameter'), 'ChargeGaitWeight')
        normal, charged = gait.split('  - serializedVersion: 2')[1:]
        self.assertEqual(field(normal, 'm_Threshold'), '0')
        self.assertEqual(field(normal, 'm_Mirror'), '0')
        self.assertEqual(field(charged, 'm_Threshold'), '1')
        self.assertEqual(field(charged, 'm_Motion'), field(runs['{x: 1, y: 0}'], 'm_Motion'))
        self.assertEqual(field(charged, 'm_Mirror'), '1')
        self.assertEqual(float(field(charged, 'm_CycleOffset')), .5)

    def test_speed_parameter_only_affects_reachable_melee_states(self):
        self.assertGreaterEqual(len(self.attacks), 15)
        self.assertRegex(self.text, r"m_Name: AttackSpeed\n\s+m_Type: 1\n\s+m_DefaultFloat: 1")
        for state in self.states:
            if state in self.attacks:
                self.assertIn("m_SpeedParameterActive: 1", state)
                self.assertIn("m_SpeedParameter: AttackSpeed", state)
            else:
                self.assertNotIn("m_SpeedParameter: AttackSpeed", state)

    def test_attack_trim_hit_close_and_exit_order(self):
        for state in self.attacks:
            guid = re.search(r"m_Motion: \{fileID: -?\d+, guid: (\w+)", state)[1]
            imported = self.meta[guid].name.endswith('.fbx.meta')
            clip = self.meta[guid].read_text() if imported else Path(str(self.meta[guid])[:-5]).read_text()
            if imported:
                frame_rate = 100
                if self.meta[guid].name == 'DualWield_Combo.fbx.meta':
                    clip = self.dual_takes[re.search(r'm_Motion: \{fileID: (-?\d+)', state)[1]]
                    self.assertEqual(field(clip, 'name'), field(state, 'm_Name'))
                    frame_rate = 60
                self.assertEqual(field(clip, 'loopBlendPositionXZ'), '0')
                length = (float(field(clip, 'lastFrame')) - float(field(clip, 'firstFrame'))) / frame_rate
            else:
                length = float(re.search(r"m_StopTime: ([\d.]+)", clip)[1])
                frame_rate = float(re.search(r"m_SampleRate: ([\d.]+)", clip)[1])
            events = {name: float(t) for t, name in re.findall(r"- time: ([\d.]+)\n\s+functionName: (\w+)", clip)}
            if imported:
                events = {name:t*length for name,t in events.items()}
                if self.meta[guid].name == 'DualWield_Combo.fbx.meta':
                    self.assertEqual(field(clip,'keepOriginalPositionXZ'), '0')
                    self.assertEqual(clip.count('functionName: OpenDamageCollider'),1)
                    self.assertEqual(clip.count('functionName: CloseDamageCollider'),1)
                    self.assertEqual(clip.count('functionName: DrainStaminaLightAttack'),1)
                    self.assertLessEqual(events['CloseDamageCollider'],events['EnableCombo'])
                    if '_01_' in field(clip,'name'):
                        self.assertAlmostEqual(events['EnableCombo']-events['CloseDamageCollider'],9/60,places=5)
                    else:
                        self.assertEqual(events['CloseDamageCollider'],events['EnableCombo'])
                else:
                    self.assertEqual(events['CloseDamageCollider'], events['EnableCombo'])
                self.assertLess(events['EnableCombo'], events['DisableCombo'])
            trim = min(length * 0.15, max(0, min(events.values()) - (0.07 * 1.5 + 1 / frame_rate)))
            self.assertLess(trim, min(events.values()))
            self.assertGreaterEqual((min(events.values()) - trim) / 1.5, 0.07)
            self.assertLess(events["OpenDamageCollider"], events["CloseDamageCollider"])
            # Old cost events remain harmless compatibility callbacks, not resources.
            transition_id = re.search(r"m_Transitions:\n\s+- \{fileID: (-?\d+)\}", state)[1]
            transition = self.blocks[transition_id]
            exit_time = float(re.search(r"m_ExitTime: ([\d.]+)", transition)[1]) * length
            self.assertGreater(exit_time, events["CloseDamageCollider"])

    def test_no_player_global_speed_writes_or_axis_quantization(self):
        attacker = (ASSETS / "Scripts/Character/Player/PlayerAttacker.cs").read_text()
        self.assertNotRegex(attacker, r"_animator\.speed\s*=")
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        self.assertNotIn("verticalMovement > 0.55", handler)
        locomotion = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        self.assertIn("InverseTransformDirection(GetMovementInput())", locomotion)
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        self.assertEqual(manager.count("UpdateLocomotionAnimation();"), 1)
        self.assertLess(manager.index("TickAttackState();"), manager.index("TickInput(delta);"))

    def test_held_triggers_are_separate_from_press_flags(self):
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        for name, held in (("RT", "_rightTriggerHeld"), ("LT", "_leftTriggerHeld")):
            self.assertIn(f"{name}.canceled += i => {held} = false", source)
            self.assertIn(f"input_{name} = true; {held} = true", source)
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        self.assertNotIn("_rightTriggerHeld", manager)
        self.assertNotIn("_leftTriggerHeld", manager)

    def test_melee_movement_has_one_owner_and_preserves_other_action_locks(self):
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        movement = motor.split("public void HandleMovement(float delta)")[1].split("public void UpdateLocomotionAnimation()")[0]
        self.assertIn('if (playerManager.isAirborne)', movement)
        self.assertRegex(movement, r'if \(playerAttacker.AttackControlsMovement\)\s*\{\s*rigidbody.linearVelocity = _pendingAttackMotion / delta;\s*_pendingAttackMotion = Vector3.zero;\s*return;')
        self.assertIn('_pendingAttackMotion += planarDelta;', method(motor, 'QueueAttackMotion'))
        self.assertIn('if (playerAttacker.IsLocomotionHandoff) return;', method(motor, 'QueueAttackMotion'))
        attacker = (ASSETS / 'Scripts/Character/Player/PlayerAttacker.cs').read_text()
        self.assertIn('IsLocomotionHandoff => PreserveEntryPose ||', attacker)
        self.assertIn('if (!playerAttacker.PreserveEntryPose)', method((ASSETS / 'Scripts/Character/Player/PlayerAnimatorHandler.cs').read_text(), 'StopLocomotionAnimation'))
        self.assertIn('_pendingAttackMotion = Vector3.zero;', method(motor, 'StopForAttack'))
        self.assertIn('if (playerAnimatorHandler.animator.GetBool("isInteracting"))', movement)
        self.assertNotIn('IsMobileAttack', motor)
        self.assertLess(movement.index('if (playerManager.isAirborne)'), movement.index('if (playerAttacker.AttackControlsMovement)'))
        self.assertIn('if (playerStats.isDead)', movement)
        self.assertIn('GetMovementInput().normalized * GetGroundSpeed()', movement)
        self.assertIn('Vector3.ProjectOnPlane(moveDirection, _normalVector)', movement)
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        root = handler.split("private void OnAnimatorMove()")[1]
        self.assertRegex(root, r"if \(playerAttacker != null && playerAttacker.IsAttacking\)\s*\{\s*playerLocomotion.QueueAttackMotion\(_deltaPosition\);\s*return;")
        self.assertLess(root.index('animator.deltaPosition'), root.index('_deltaPosition.y = 0'))
        self.assertLess(root.index('_deltaPosition.y = 0'), root.index('QueueAttackMotion'))
        self.assertNotIn('IsMobileAttack', root)
        self.assertNotIn('animator.deltaRotation', root)
        self.assertIn('playerLocomotion.GetActionRootMotionVelocity(_deltaPosition, _delta)', root)
        self.assertIn('playerLocomotion.rigidbody.linearVelocity = _velocity', root)

    def test_melee_bindings_and_dual_movement(self):
        inputs = ASSETS / 'Scripts/Input'
        asset = json.loads((inputs / 'PlayerControls.inputactions').read_text())
        wrapper = (inputs / 'PlayerControls.cs').read_text()
        for action, paths in [('RB', {'<Mouse>/leftButton', '<Gamepad>/rightTrigger'}),
                      ('LB', {'<Mouse>/rightButton', '<Gamepad>/leftTrigger'})]:
            actual = {b['path'] for group in asset['maps'] for b in group['bindings'] if b['action'] == action}
            self.assertEqual(actual, paths)
            for path in paths:
                self.assertRegex(wrapper.replace('""', '"'), rf'"path": "{re.escape(path)}",[^{{}}]*"action": "{action}"')
        layer = self.layer('Mobile Actions')
        self.assertIn('m_SyncedLayerIndex: -1', layer)
        self.assertIn('m_DefaultWeight: 0', layer)
        guid = re.search(r'm_Mask: \{fileID: 31900000, guid: (\w+)', layer)[1]
        mask = Path(str(self.meta[guid])[:-5]).read_text()
        channels = bytes.fromhex(re.search(r'm_Mask: ([0-9a-fA-F]+)', mask)[1])
        # Legacy overlay remains dormant; no current player attack may use it.
        self.assertEqual(list(channels[::4]), [0, 1, 1, 0, 0, 1, 1, 1, 1, 0, 0, 1, 1])
        attacker = (ASSETS / 'Scripts/Character/Player/PlayerAttacker.cs').read_text()
        play = method(attacker, 'PlayAttack')
        self.assertIn('playerLocomotion.EnterStrafeMode();', play)
        self.assertIn('playerLocomotion.StopForAttack();', play)
        self.assertIn('AttackControlsMovement => IsAttacking;', attacker)
        routing = (inputs / 'InputManager.cs').read_text()
        self.assertIn('public bool input_LB { get; set; }', routing)
        self.assertIn('input_RB || _rightTriggerHeld);', routing)
        self.assertNotIn('!dual && (input_RB', routing)
        handler = (ASSETS / 'Scripts/Character/Player/PlayerAnimatorHandler.cs').read_text()
        self.assertIn('PlaceCrossGuard(true);', method(handler, 'LateUpdate'))
        self.assertIn('PlaceCrossGuard(false);', method(handler, 'LateUpdate'))
        self.assertLess(play.index('CrossFadeInFixedTime'), play.index('_nextDualLeft = !isLeft;'))
        self.assertIn('int layer = _overrideLayerIndex;', play)
        self.assertNotIn('Mobile Actions', attacker)
        self.assertNotIn('_dualLegsLayer', attacker)

    def test_committed_swings_release_idle_stance(self):
        handler = (ASSETS / 'Scripts/Character/Player/PlayerAnimatorHandler.cs').read_text()
        pose = method(handler, 'UpdateCrouchPresentation')
        self.assertNotIn('mobileSwing', pose)
        self.assertIn('animator.GetBool("isInteracting")) targetWeight = 0f;', pose)
        self.assertIn('idleReady ? .5f : 0f', pose)
        self.assertNotIn('_dualReadyLayer', handler)

    def test_experimental_motion_overrides_are_distinct_and_complete(self):
        asset = (ASSETS / 'Data/Animations/Humanoid/PlayerMotion/Experimental.overrideController').read_text()
        mappings = re.findall(r'm_OriginalClip: \{fileID: (-?\d+), guid: (\w+), type: \d+\}\s+m_OverrideClip: \{fileID: 7400000, guid: (\w+)', asset)
        self.assertGreaterEqual(len(mappings), 114)
        self.assertEqual(len({(file_id, src) for file_id, src, _ in mappings}), len(mappings))
        self.assertEqual(len({dst for _, _, dst in mappings}), len(mappings))
        for _, source, output in mappings:
            self.assertNotEqual(source, output)
            self.assertIn(source, self.meta)
            path = Path(str(self.meta[output])[:-5])
            self.assertTrue(path.is_file(), path)
            self.assertEqual(path.parent.name, 'PlayerMotion')
    def test_sample_inventory_contains_one_iron_spear(self):
        scene = (ASSETS / 'Scenes/SampleScene.unity').read_text()
        spear = ASSETS / 'Data/Items/Weapons/Melee/Iron_Spear/Item_Weapon_Melee_Iron_Spear.asset.meta'
        guid = field(spear.read_text(), 'guid')
        size = int(re.search(r'weaponsInventory.Array.size\s+value: (\d+)', scene)[1])
        slots = re.findall(r"weaponsInventory.Array.data\[(\d+)\]'\s+value:\s+objectReference: \{fileID: 11400000, guid: (\w+)", scene)
        self.assertEqual(sum(int(i) < size and item == guid for i, item in slots), 1)

    def test_arc_only_replaces_dual_presentation_both_swing_pairs_and_backstep(self):
        asset = (ASSETS / 'Resources/ArcMotion.overrideController').read_text()
        entries = re.findall(r'm_OriginalClip: .*?guid: (\w+),.*?\n\s+m_OverrideClip: .*?guid: (\w+),', asset)
        self.assertEqual(len(entries), 7)
        expected = {'DW_Idle', 'DW_Walk', 'DW_Right', 'DW_Left', 'DW_Right_02', 'DW_Left_02', 'Backstep'}
        self.assertEqual({self.meta[src].name.split('.')[0] for src, _ in entries}, expected)
        for src, dst in entries:
            original = Path(str(self.meta[src])[:-5])
            self.assertEqual(original.parent.name, 'Movement' if original.stem == 'Backstep' else 'Styles')
            target = ASSETS / 'MotionPrototype' / (original.stem + '.fbx')
            self.assertEqual(field(Path(str(target) + '.meta').read_text(), 'guid'), dst)
        attacker = (ASSETS / 'Scripts/Character/Player/PlayerAttacker.cs').read_text()
        self.assertIn('_useArcMotion = true', attacker)
        self.assertIn('Resources.Load<AnimatorOverrideController>("ArcMotion")', method(attacker, 'Awake'))

    def test_live_overrides_never_replace_idle_gaits_or_full_body_actions(self):
        asset = (ASSETS / 'Resources/DualSwingMotion.overrideController').read_text()
        entries = re.findall(r'm_OriginalClip: .*?guid: (\w+),.*?\n\s+m_OverrideClip: .*?guid: (\w+),', asset)
        self.assertEqual(len(entries), 4)
        names = set()
        for source, target in entries:
            path = Path(str(self.meta[source])[:-5])
            replacement = Path(str(self.meta[target])[:-5])
            self.assertEqual(path.parent.name, 'Styles')
            self.assertEqual(replacement.parent.name, 'PlayerMotion')
            self.assertEqual(path.name, replacement.name)
            names.add(path.stem)
        self.assertEqual(names, {'DW_Right','DW_Left','DW_Right_02','DW_Left_02'})
        attacker = (ASSETS / 'Scripts/Character/Player/PlayerAttacker.cs').read_text()
        awake = method(attacker, 'Awake')
        self.assertIn('Resources.Load<AnimatorOverrideController>("DualSwingMotion")', awake)
        self.assertLess(awake.index('map.runtimeAnimatorController == _animator.runtimeAnimatorController'), awake.index('CacheAttackClips()'))

    def test_combo_resource_is_bound_to_the_correct_layers(self):
        data = (ASSETS / 'Resources/PlayerCombos.asset').read_text()
        single, dual = data.split('  dualPairs:', 1)
        def motions(layer):
            machine = self.blocks[re.search(r'fileID: (-?\d+)', field(self.layer(layer), 'm_StateMachine'))[1]]
            states = [self.blocks[s] for s in re.findall(r'm_State: \{fileID: (-?\d+)\}', machine)]
            return {field(s, 'm_Name'): field(s, 'm_Motion') for s in states if 'm_SpeedParameter: AttackSpeed' in s}
        bound = motions('Override')
        single = single.split('  sequences:',1)[1]
        names = []
        for guid in re.findall(r'fileID: -?\d+, guid: (\w+)', single):
            clip = Path(str(self.meta[guid])[:-5])
            self.assertIn(guid, bound[clip.stem], clip)
            names.append(clip.stem)
        for hand in 'RL':
            prefix = f'K_OH_{hand}'
            self.assertEqual([n for n in names if n.startswith(prefix)], [prefix+str(i) for i in range(1,6)])
        entries = re.findall(r'(right|left): \{fileID: (-?\d+), guid: (\w+)', dual)
        self.assertEqual(len(entries), 6)
        for idx,(side,local,guid) in enumerate(entries):
            self.assertEqual(side, ('right','left')[idx%2])
            name = f'DualWield_Attack_{idx//2+1:02}_{side[0].upper()}'
            self.assertEqual(guid, field(self.dual_meta,'guid'))
            self.assertEqual(field(self.dual_takes[local],'name'),name)
            self.assertIn(f'fileID: {local}, guid: {guid}',bound[name])
            self.assertEqual(int(field(self.dual_takes[local],'mirror')), (idx%2) ^ ((idx//2)%2))

    def test_ordered_player_combo_dispatch(self):
        attacker = (ASSETS / 'Scripts/Character/Player/PlayerAttacker.cs').read_text()
        setup = (ASSETS / 'Scripts/Editor/PlayerComboSetup.cs').read_text()
        library = (ASSETS / 'Scripts/Animations/PlayerComboLibrary.cs').read_text()
        defaults = method(setup, 'SetDefaults')
        profiles = re.findall(r'Sequence\((true|false), (true|false), ([^)]*)\)', defaults)
        self.assertEqual([(loop, held, re.findall(r'"([^"]+)"', clips)) for loop, held, clips in profiles], [
            ('true', 'true', ['OH_Sword_Light_Attack_Right_01', 'OH_Sword_Light_Attack_Right_02']),
            ('true', 'true', ['OH_Sword_Light_Attack_Left_01', 'OH_Sword_Light_Attack_Left_02']),
            ('true', 'true', ['TH_Sword_Light_Attack_01', 'TH_Sword_Light_Attack_02']),
            ('true', 'true', ['SP_Light_01', 'SP_Light_02', 'SP_Light_03']),
        ])
        self.assertEqual(re.findall(r'right = Clip\("(\w+)"\), left = Clip\("(\w+)"\)', defaults),
                         [('DW_Right', 'DW_Left'), ('DW_Right_02', 'DW_Left_02')])
        self.assertIn('Resources.Load<PlayerComboLibrary>("PlayerCombos")', method(attacker, 'Awake'))
        self.assertIn('PlayerComboLibrary.DualState(_combos, step, isLeftAttack)', method(attacker, 'HandleLightAttack'))
        self.assertIn('(_comboStep + 1) % PlayerComboLibrary.DualPairCount(_combos)', method(attacker, 'HandleLightAttack'))
        self.assertIn('_route.Next(_comboStep)', method(attacker, 'HandleWeaponCombo'))
        self.assertIn('Loop ? 0 : -1', library)
        self.assertNotIn('weapon.isSpear', attacker)
        self.assertNotIn('lastAttack ==', attacker)
        reset = method(attacker, 'RefreshDualPair')
        self.assertIn('_nextDualLeft = false;', reset)
        self.assertIn('_comboStep = 0;', reset)
        play = method(attacker, 'PlayAttack')
        for commit in ('_comboStep = step;', '_nextDualLeft = !isLeft;', 'lastAttack = stateName;'):
            self.assertLess(play.index('CrossFadeInFixedTime'), play.index(commit))
        self.assertNotIn('animationClips', play)

    def test_mobile_shoulder_turn_follows_swing_without_rotating_hips(self):
        player = ASSETS / 'Scripts/Character/Player'
        handler = (player / 'PlayerAnimatorHandler.cs').read_text()
        self.assertNotIn('ApplyDualSwingTurn', handler)
        for side in ('Left', 'Right'):
            for suffix in ('', '_02'):
                path = ASSETS / f'Data/Animations/Humanoid/PlayerMotion/DW_{side}{suffix}.anim'
                curves = path.read_text().split('  m_FloatCurves:')[1].split('  m_PPtrCurves:')[0]
                for key in ('Spine Twist Left-Right', 'Chest Twist Left-Right', 'Left Arm Down-Up', 'Right Arm Down-Up', 'RootT.y'):
                    curve = next(c for c in curves.split('    curve:')[1:] if f'attribute: {key}\n' in c)
                    values = [float(v) for v in re.findall(r'\n\s+value: ([^\n]+)', curve)]
                    self.assertTrue(all(math.isfinite(v) for v in values))
                    self.assertAlmostEqual(values[0], values[-1], places=4)
                    if key.startswith('Root'): self.assertEqual(max(values), min(values))
                    else: self.assertGreater(max(values) - min(values), .01, (path, key))

    def test_absolute_swing_tracks_have_distinct_arcs_and_joint_lag(self):
        folder = ASSETS / 'Data/Animations/Humanoid/PlayerMotion'
        for side in ('Right', 'Left'):
            windups = []
            for suffix in ('', '_02'):
                text = (folder / f'DW_{side}{suffix}.anim').read_text()
                tracks = text.split('  m_FloatCurves:')[1].split('  m_PPtrCurves:')[0].split('    curve:')[1:]
                def keys(name):
                    track = next(t for t in tracks if f'attribute: {name}\n' in t)
                    return [(float(t), float(v)) for t, v in re.findall(r'\n\s+time: (\S+)\s+value: (\S+)', track)]
                shoulder = keys(side + ' Shoulder Front-Back')
                wrist = keys(side + ' Hand Down-Up')
                arm = keys(side + ' Arm Down-Up')
                self.assertGreaterEqual(len(arm), 8)
                self.assertLess(shoulder[4][0], arm[4][0])
                self.assertLess(arm[4][0], wrist[4][0])
                windups.append(arm[2][1])
                chest = [v for _,v in keys('Chest Twist Left-Right')]
                self.assertGreater(max(chest) - min(chest), .6)
            self.assertGreater(windups[0] - windups[1], .45)

    def test_dual_slash_exit_matches_next_trimmed_entry(self):
        folder = ASSETS / 'Data/Animations/Humanoid/PlayerMotion'
        poses = []
        for name in ('DW_Right', 'DW_Left', 'DW_Right_02', 'DW_Left_02'):
            text = (folder / (name + '.anim')).read_text()
            length = float(field(text, 'm_StopTime'))
            close = float(re.search(r'- time: ([\d.]+)\n\s+functionName: CloseDamageCollider', text)[1])
            tracks = text.split('  m_FloatCurves:')[1].split('  m_PPtrCurves:')[0].split('    curve:')[1:]
            entry, exit_pose = {}, {}
            for track in tracks:
                key = field(track, 'attribute')
                if not re.match(r'(Spine |Chest |UpperChest |Head |Neck |(?:Right|Left) (?:Arm|Forearm|Hand|Shoulder) )', key):
                    continue
                pairs = [(float(t), float(v)) for t, v in re.findall(r'\n\s+time: (\S+)\s+value: (\S+)', track)]
                if len(pairs) <= 2: continue
                entry[key] = next(v for t,v in pairs if abs(t-length*.15) < .0001)
                exit_pose[key] = next(v for t,v in pairs if abs(t-close) < .0001)
            self.assertGreaterEqual(len(entry), 26)
            poses.append((entry, exit_pose))
        for i, (_, outgoing) in enumerate(poses):
            incoming = poses[(i+1) % len(poses)][0]
            self.assertEqual(outgoing.keys(), incoming.keys())
            for key in outgoing:
                self.assertAlmostEqual(outgoing[key], incoming[key], places=4, msg=f'{i}: {key}')

    def test_rebuilt_light_attack_margin(self):
        player = (ASSETS / 'Scripts/Character/Player/PlayerAttacker.cs').read_text()
        self.assertIn('float entry = _attackBlendIn;', player)
        self.assertIn('firstEvent, clip.frameRate, entry, windupSpeed', player)
        self.assertIn('Mathf.Max(0.1f, _activeSpeed)', player)
        for state in self.attacks:
            name = field(state, 'm_Name')
            path = ASSETS / 'Data/Animations/Humanoid/PlayerMotion' / (name + '.anim')
            if not path.exists() or 'Heavy' in name: continue
            text = path.read_text()
            first = min(float(t) for t in re.findall(r'- time: ([\d.]+)\n\s+functionName:', text))
            fps = float(field(text, 'm_SampleRate'))
            self.assertGreaterEqual(first, .055 * 1.5 * 1.35 + 1 / fps, name)

    def test_style_flinches_and_spear_items(self):
        states = {field(s, 'm_Name'): s for s in self.states}
        for name in ('DW_Flinch', 'SP_Flinch'):
            self.assertEqual(field(states[name], 'm_Tag'), 'BlockReaction')
            self.assertEqual(self.referenced_clip(states[name])[0].stem, name)
        for tier in ('Wooden', 'Stone', 'Bronze', 'Iron', 'Steel', 'Elvish'):
            folder = ASSETS / f'Data/Items/Weapons/Melee/{tier}_Spear'
            data = (folder / f'Item_Weapon_Melee_{tier}_Spear.asset').read_text()
            for flag in ('isSpear', 'isTwoHand', 'isMeleeWeapon'):
                self.assertIn(f'{flag}: 1', data)
            for clip in ('SP_Light_01','SP_Light_02','SP_Light_03','SP_Heavy'):
                self.assertIn(clip, data)
                self.assertIn(clip, states)
            self.assertTrue((folder / f'Object_Weapon_Melee_{tier}_Spear.prefab').is_file())

    def test_attacks_stop_immediately_and_trim_only_safe_phases(self):
        attacker = (ASSETS / "Scripts/Character/Player/PlayerAttacker.cs").read_text()
        self.assertNotIn('MovementSpeedMultiplier', attacker)
        self.assertIn('AttackAnimationRules.TrimStartSeconds', attacker)
        self.assertIn('_activeSpeed = 1f;', attacker)
        self.assertIn('_attackStartTrim = 0.15f;', attacker)
        self.assertIn('_windupSpeed = 1.5f;', attacker)
        self.assertIn('_moveCancelDelay = 0.08f;', attacker)
        self.assertIn('_heavyMoveCancelDelay = 0.14f;', attacker)
        play = attacker.split('private void PlayAttack(')[1].split('private bool IsAttackStateCurrent()')[0]
        self.assertLess(play.index('playerLocomotion.StopForAttack();'), play.index('_animator.CrossFadeInFixedTime'))
        self.assertIn('trimSeconds / windupSpeed', play)
        self.assertLess(play.index('_animator.SetFloat(AttackSpeed, windupSpeed)'), play.index('_animator.CrossFadeInFixedTime'))
        track = attacker.split('private void TrackAttack()')[1].split('private void OnDisable()')[0]
        self.assertIn('CanDodgeCancel && !HasBufferedAttack', track)
        self.assertIn('Time.time - _recoveryStartedAt >= recovery', track)
        self.assertIn('PlayTargetAnimation("Empty", false, true, RecoveryBlendOut)', track)
        self.assertIn('bool isHeavy = false)', attacker)
        self.assertIn('_isHeavyAttack = isHeavy;', attacker)
        self.assertIn('PlayAttack(weapon.OH_Heavy_Attack_01, weapon, false, true)', attacker)
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        sprint = motor.split('private bool WantsSprint =>')[1].split(';')[0]
        self.assertIn('!playerAttacker.AttackControlsMovement', sprint)
        speed = method(motor, 'GetGroundSpeed')
        self.assertNotIn('BlockSpeedMultiplier', speed)
        self.assertIn('_walkSpeed * (amount / 0.5f)', speed)
        stop = motor.split('public void StopForAttack()')[1].split('public void HandleMovement')[0]
        self.assertIn('playerManager.isGrounded && !playerManager.isAirborne ? 0f : velocity.y', stop)
        self.assertIn('new Vector3(0f, verticalVelocity, 0f)', stop)
        self.assertIn('moveDirection = Vector3.zero;', stop)
        self.assertIn('landingCarryVelocity = Vector3.zero;', stop)
        self.assertIn('playerManager.isSprinting = false;', stop)
        falling = motor.split('public void HandleFalling(')[1].split('private void BecomeAirborne()')[0]
        self.assertIn('bool groundedAttack = _groundFound && playerAttacker.AttackControlsMovement;', falling)
        self.assertIn('if(_justLanded || groundedAttack)', falling)
        self.assertNotIn('StopForAttack();', falling)
        animation = motor.split('public void UpdateLocomotionAnimation()')[1].split('private bool IsBuffered')[0]
        self.assertNotIn('local *= playerAttacker.MovementSpeedMultiplier;', animation)
        self.assertIn('float speed = GetGroundSpeed();', animation)
        self.assertIn('Mathf.InverseLerp(_walkSpeed, _movementSpeed, speed)', animation)
        self.assertIn('local = local.normalized * gait;', animation)
        self.assertIn('bool planted = playerAttacker.AttackControlsMovement;', animation)
        self.assertNotIn('StopForAttack();', method(motor, 'HandleMovement'))
        self.assertIn('Vector3 local = planted ? Vector3.zero :', animation)
        self.assertRegex(animation, r'if \(planted\)\s*\{\s*playerAnimatorHandler.StopLocomotionAnimation\(\);\s*return;')
        self.assertLess(animation.index('StopLocomotionAnimation()'), animation.index('UpdateAnimatorValues('))
        handler = (ASSETS / 'Scripts/Character/Player/PlayerAnimatorHandler.cs').read_text()
        for axis in ('vertical', 'horizontal', 'CrouchVertical', 'CrouchHorizontal'):
            self.assertIn(f'animator.SetFloat({axis}, 0f);', method(handler, 'StopLocomotionAnimation'))
        self.assertNotIn('UpdateAttackLocomotion', animation)
        rotation = motor.split('public void HandleRotation(float _delta)')[1].split('private Vector3 GetCameraForward()')[0]
        self.assertIn('!playerAnimatorHandler.animator.GetBool("canRotate") && !playerAttacker.IsAttacking)', rotation)
        self.assertIn('_animator.SetBool("canRotate", true);', attacker)
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        stop_rotation = handler.split('public override void StopRotation(AnimationEvent evt)')[1].split('public void EnableCombo')[0]
        self.assertIn('!playerAttacker.IsAttacking', stop_rotation)

    def test_attack_movement_ownership_ends_on_interrupt_and_disable(self):
        attacker = (ASSETS / "Scripts/Character/Player/PlayerAttacker.cs").read_text()
        ownership = attacker.split('public bool IsAttacking =>')[1].split(';')[0]
        for gate in ('_phase != AttackPhase.None', 'isActiveAndEnabled', '_animator.enabled',
                     '!playerStats.isDead', '_animator.GetBool("isInteracting")',
                     'Time.frameCount == _attackStartFrame', 'IsAttackStateCurrent()'):
            self.assertIn(gate, ownership)
        current = attacker.split('private bool IsAttackStateCurrent()')[1].split('public bool OwnsAttackEvent')[0]
        self.assertIn('GetNextAnimatorStateInfo', current)
        self.assertIn('state.fullPathHash == _attackStateHash', current)
        end = attacker.split('public void EndAttack()')[1].split('private void TrackAttack()')[0]
        self.assertIn('_phase = AttackPhase.None;', end)
        self.assertIn('CloseAllDamageColliders()', end)
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        play = handler.split('public override void PlayTargetAnimation(')[1].split('public bool IsRightFootPlanted()')[0]
        self.assertIn('playerAttacker.EndAttack()', play)

    def test_roll_direction_is_captured_and_owned_through_execution(self):
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        capture = motor.split('private Vector3 CaptureRollDirection')[1].split('private void BufferLandingRoll')[0]
        self.assertIn('Vector3 direction = GetMovementInput();', capture)
        self.assertIn('_rollDirectionDeadZone * _rollDirectionDeadZone', capture)
        self.assertIn('return hasInput ? direction.normalized : GetCameraForward();', capture)
        roll = motor.split('public void HandleRollingAndSprinting')[1].split('public void HandleFalling')[0]
        self.assertIn('_bufferedRollDirection = CaptureRollDirection(out _);', roll)
        self.assertIn('StartRoll(_bufferedRollDirection, Vector3.zero, 0.1f);', roll)
        self.assertNotIn('cameraObject.forward * inputManager.vertical', roll)
        start = motor.split('private void StartRoll(')[1].split('public Vector3 GetActionRootMotionVelocity')[0]
        self.assertLess(start.index('rigidbody.linearVelocity ='), start.index('PlayTargetAnimation("Roll"'))
        self.assertLess(start.index('FaceActionDirection(_activeRollDirection);'), start.index('PlayTargetAnimation("Roll"'))
        facing = motor.split('private void FaceActionDirection')[1].split('private void StartRoll')[0]
        self.assertIn('rigidbody.rotation = facing;', facing)
        self.assertIn('myTransform.rotation = facing;', facing)
        motion = motor.split('public Vector3 GetActionRootMotionVelocity')[1].split('public void HandleRollingAndSprinting')[0]
        self.assertIn('_activeRollDirection * (planar.magnitude / delta)', motion)
        self.assertIn('return velocity + landingCarryVelocity;', motion)
        landing = motor.split('private bool TryLandingRoll')[1].split('public void InterruptLandingRecovery')[0]
        self.assertIn('_landingRollHasInput ? _landingRollDirection', landing)
        self.assertIn('Mathf.Max(0f, Vector3.Dot(horizontal, direction))', landing)
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        self.assertIn('if (targetAnim != "Roll" && targetAnim != "Backstep" && playerLocomotion != null) playerLocomotion.EndRollMotion();', handler)

    def test_roll_iframes_are_melee_only_and_follow_active_roll(self):
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        self.assertIn('OwnsRollMotion(out float progress) && progress < _rollMeleeInvulnerability', motor)
        window = motor.split('private bool OwnsRollMotion(out float progress)')[1].split('private void FaceActionDirection')[0]
        self.assertIn('Time.frameCount == _rollStartFrame', window)
        self.assertIn('animator.GetNextAnimatorStateInfo(_overrideLayerIndex)', window)
        self.assertIn('progress = state.normalizedTime;', window)
        self.assertIn('state.IsName("Override.Roll")', window)
        self.assertIn('_activeRollDirection = Vector3.zero;', method(motor, 'EndRollMotion'))
        melee = (ASSETS / "Scripts/Items/DamageCollider.cs").read_text()
        dodge = melee.index('if (playerCharacterManager.HasRollIFrames) return;')
        self.assertLess(dodge, melee.index('playerCharacterManager.isParrying'))
        self.assertLess(dodge, melee.index('playerStats.TakeHealthDamage('))
        clip = (ASSETS / "Data/Animations/Humanoid/Movement/Roll.anim").read_text()
        self.assertNotIn('functionName: EnableIsInvulnerable', clip)

    def test_buffered_jumps_capture_direction_and_align_before_animation(self):
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        jump = motor.split('public void HandleJumping()')[1]
        self.assertIn('_bufferedJumpDirection = CaptureRollDirection(out _bufferedJumpHasInput);', jump)
        self.assertIn('_bufferedJumpSpeed = GetGroundSpeed();', jump)
        self.assertIn('_bufferedJumpDirection * _bufferedJumpSpeed', jump)
        self.assertIn(': Vector3.ProjectOnPlane(rigidbody.linearVelocity, Vector3.up)', jump)
        self.assertIn('Vector3 _jumpVelocity = horizontalVelocity;', jump)
        self.assertRegex(jump, r'if \(!isStrafing \|\| WantsSprint\)\s+FaceActionDirection\(horizontalVelocity\);')
        self.assertLess(jump.index('FaceActionDirection(horizontalVelocity);'), jump.index('playerAnimatorHandler.PlayJump('))
        self.assertNotIn('cameraObject.forward * inputManager.vertical', jump)
        self.assertIn('_bufferedSprintJump = JumpAnimationRules.UseSprintJump(WantsSprint, currentSpeed, _sprintSpeed);', jump)
        clear = motor.split('public void ClearBufferedJump()')[1].split('public void ClearBufferedMovementActions')[0]
        self.assertIn('_bufferedJumpHasInput = _bufferedSprintJump = false;', clear)

    def test_jump_roll_alias_is_limited_to_hard_landing_recovery(self):
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        recovery = motor.split('public void HandleLandingRecovery(float delta)')[1].split('public bool GetStumblePose')[0]
        alias = recovery.index('(inputManager.flag_Roll || inputManager.input_Jump)')
        self.assertLess(recovery.index('if (!_isLanding)'), alias)
        self.assertIn('_landElapsed <= _landingRollLateGrace', recovery)
        self.assertIn('_isLanding && (playerStats.isDead || playerManager.isAirborne)', recovery)
        self.assertIn('inputManager.input_Jump = false;', recovery)
        self.assertIn('_jumpBufferedAt = float.NegativeInfinity;', recovery)
        self.assertIn('_rollBufferedAt = _jumpBufferedAt = float.NegativeInfinity;', recovery)
        self.assertIn('TryLandingRoll(_landingImpactVelocity)', recovery)
        jumping = motor.split('public void HandleJumping()')[1]
        self.assertNotIn('TryLandingRoll', jumping)
        self.assertNotIn('_landingRollRequestTime', jumping)
        rolling = motor.split('public void HandleRollingAndSprinting(float delta)')[1].split('public void HandleFalling')[0]
        self.assertNotIn('inputManager.input_Jump', rolling)
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        self.assertLess(manager.index('HandleLandingRecovery(delta);'), manager.index('HandleJumping();'))
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        play = handler.split('public override void PlayTargetAnimation(')[1].split('public bool IsRightFootPlanted')[0]
        self.assertIn('if (targetAnim != "Land" && playerLocomotion != null)', play)
        self.assertIn('playerLocomotion.InterruptLandingRecovery();', play)

    def test_air_rotation_is_free_and_decoupled_from_momentum(self):
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        rotation = motor.split('public void HandleRotation(float _delta)')[1].split('private Vector3 GetCameraForward()')[0]
        # Airborne turning is handled before (and therefore regardless of) the grounded action lock.
        self.assertLess(rotation.index('if (playerManager.isAirborne)'), rotation.index('GetBool("canRotate")'))
        self.assertIn('_airRotationSpeed', rotation)
        air = motor.split('private void HandleAirControl(float delta)')[1].split('private void BeginLanding')[0]
        # Momentum must never depend on facing: no transform-forward reads or rotation writes in air control.
        self.assertNotIn('myTransform.forward', air)
        self.assertNotIn('myTransform.rotation', air)
        self.assertIn('Physics.Raycast(_probeOrigin, _input.normalized', air)
        self.assertIn('HandleAirControl(delta);', motor)

    def test_combat_buttons_route_by_intent_and_block_or_crouch_jump_rolls(self):
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        weapon = source.split('private void HandleWeaponInput(float _delta)')[1].split('private void HandleQuickSlotInput')[0]
        self.assertIn('ResolveAttackHand(rightKind, leftKind)', weapon)
        self.assertIn('ResolveBlock(rightKind, leftKind, input_LB)', weapon)
        self.assertIn('if (hand == AttackHand.Left) playerAttacker.HandleLBAction(timer_RB_Input);', weapon)
        self.assertNotIn('timer_LB_Input +=', source)
        self.assertNotIn('HandleWeaponSpecial', weapon)
        dodge = weapon.split('if (input_Jump && (playerLocomotion.IsCrouching || block != BlockingHand.None))')[1].split('}', 1)[0]
        self.assertIn('input_Jump = false;', dodge)
        self.assertIn('flag_Roll = true;', dodge)
        self.assertIn('GuardDodgeRequested = block != BlockingHand.None;', dodge)
        self.assertIn('playerLocomotion.ClearBufferedJump();', dodge)
        self.assertIn('_attackInputWeapon != weapon || _attackInputHand != hand', weapon)
        self.assertIn('_discardAttackUntilRelease', weapon)
        sprint = source.split('private void HandleSprintInput()')[1].split('private void ResetAttackInput')[0]
        self.assertNotIn('flag_Roll = true', sprint)
        self.assertNotIn('timer_Roll_Input +=', source)
        self.assertNotIn('timer_Roll_Input <', source)
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        roll = motor.split('public void HandleRollingAndSprinting')[1].split('public void HandleFalling')[0]
        self.assertIn('StartRoll(_bufferedRollDirection, Vector3.zero, 0.1f);', roll)
        self.assertNotIn('PlayTargetAnimation("Backstep"', roll)  # Use the shared committed dodge start.
        self.assertIn('_bufferedBackstep = inputManager.GuardDodgeRequested &&', roll)
        self.assertIn('-inputManager.vertical >= Mathf.Abs(inputManager.horizontal)', roll)
        start = method(motor, 'StartRoll')
        self.assertIn('_bufferedBackstep && IsBuffered(_rollBufferedAt)', start)
        retreat = start.split('if (_activeBackstep)')[1].split('else')[0]
        self.assertIn('-myTransform.forward', retreat)
        self.assertNotIn('FaceActionDirection', retreat)
        self.assertIn('PlayTargetAnimation("Backstep", true, false, blendTime)', retreat)

    def test_multi_hand_guards_are_independent_and_below_full_body_actions(self):
        layers = self.blocks["9100000"].split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        names = [re.search(r"m_Name: (.*)", layer)[1] for layer in layers]
        # Guard poses must not move the head directly or through its parent spine.
        for name, expected_parts in (("Guard Right", [6, 8, 12]), ("Guard Left", [5, 7, 11]),
                                     ("Guard Two-Handed", [5, 6, 7, 8, 11, 12])):
            layer = layers[names.index(name)]
            self.assertLess(names.index(name), names.index("Equipment Right"))
            self.assertGreater(names.index(name), names.index("Ready Arms"))
            self.assertIn("m_DefaultWeight: 0", layer)
            guid = re.search(r"m_Mask: \{fileID: 31900000, guid: (\w+)", layer)[1]
            mask = Path(str(self.meta[guid])[:-5]).read_text()
            raw = bytes.fromhex(re.search(r"m_Mask: ([0-9a-fA-F]+)", mask)[1])
            self.assertEqual([i // 4 for i in range(0, len(raw), 4) if int.from_bytes(raw[i:i + 4], "little")], expected_parts)
        attacker = (ASSETS / "Scripts/Character/Player/PlayerAttacker.cs").read_text()
        self.assertIn('hand == BlockingHand.Right || hand == BlockingHand.Both', attacker)
        self.assertIn('hand == BlockingHand.Left || hand == BlockingHand.Both', attacker)
        self.assertIn('bool twoHanded = hand == BlockingHand.TwoHanded;', attacker)

    def test_held_combat_prevents_sprint_override(self):
        source = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        strafe = re.search(r"\bCombatStance\s*=>\s*([^;]+);", source)[1]
        self.assertNotIn("IsCrouching", strafe)
        self.assertIn("isStrafing => IsCrouching || CombatStance", source)
        sprint = re.search(r"\bWantsSprint\s*=>\s*([^;]+);", source)[1]
        self.assertIn("_combatInputHeld", [term.strip() for term in strafe.split("||")])
        self.assertIn("!_combatInputHeld", [term.strip() for term in sprint.split("&&")])
        self.assertIn("if (held || _combatInputHeld)", source)
        self.assertIn("if (isStrafing && !WantsSprint)", source)

    def layer(self, name):
        layers = re.split(r"\n\s*- serializedVersion: 5\s*\n",
                          self.blocks["9100000"].split("m_AnimatorLayers:", 1)[1])[1:]
        return next(layer for layer in layers if field(layer, "m_Name") == name)

    def layer_default_state(self, name):
        machine_id = re.search(r"fileID: (-?\d+)", field(self.layer(name), "m_StateMachine"))[1]
        machine = self.blocks[machine_id]
        state_id = re.search(r"fileID: (-?\d+)", field(machine, "m_DefaultState"))[1]
        self.assertIn(state_id, re.findall(r"m_State: \{fileID: (-?\d+)\}", machine))
        return self.blocks[state_id]

    def referenced_clip(self, block):
        motion = field(block, "m_Motion")
        self.assertRegex(motion, r"fileID: 7400000,")
        guid = re.search(r"guid: (\w+)", motion)[1]
        self.assertIn(guid, self.meta)
        path = Path(str(self.meta[guid])[:-5])
        self.assertTrue(path.is_file(), str(path))
        return path, path.read_text()

    def crouch_tree(self):
        state = self.layer_default_state("Crouch Locomotion")
        tree_id = re.search(r"fileID: (-?\d+)", field(state, "m_Motion"))[1]
        tree = self.blocks[tree_id]
        self.assertEqual(field(tree, "m_Name"), "Crouch Directional")
        return tree

    def test_crouch_action_bindings_and_held_input_lifecycle(self):
        asset = json.loads((ASSETS / "Scripts/Input/PlayerControls.inputactions").read_text())
        actions = next(m for m in asset["maps"] if m["name"] == "Player Actions")
        crouch = [a for a in actions["actions"] if a["name"] == "Crouch"]
        self.assertEqual(len(crouch), 1)
        self.assertEqual(crouch[0]["type"], "Button")
        self.assertTrue(crouch[0]["initialStateCheck"])
        bindings = [b for b in actions["bindings"] if b["action"] == "Crouch"]
        self.assertEqual({b["path"] for b in bindings},
                         {"<Keyboard>/leftCtrl", "<Gamepad>/leftStickPress"})
        self.assertEqual(len(bindings), 2)
        self.assertTrue(all(not b["isComposite"] and not b["isPartOfComposite"] for b in bindings))
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        enable = method(source, "OnEnable")
        self.assertIn('FindAction("Player Actions/Crouch", true)', enable)
        for event, value in (("performed", "true"), ("canceled", "false")):
            self.assertRegex(enable, rf"crouch\.{event}\s*\+=\s*\w+\s*=>\s*input_Crouch\s*=\s*{value}")
        self.assertIn("input_Crouch = false;", method(source, "OnDisable"))
        tick = method(source, "TickInput")
        self.assertIn("UpdateCrouch(input_Crouch && !input_RB", tick)
        self.assertLess(tick.index("UpdateCrouch("), tick.index("HandleSprintInput("))
        # The menu-open branch handles suppressed input and returns before gameplay.
        self.assertLess(tick.index("UpdateCrouch("), tick.rindex("HandleWeaponInput("))

    def test_crouch_layers_are_complementary_opt_in_and_below_guards(self):
        layer = self.layer("Crouch Locomotion")
        upper = self.layer("Crouch Upper Body")
        self.assertEqual(field(layer, "m_SyncedLayerIndex"), "-1")
        for part, channels in ((layer, {3, 4, 9, 10}), (upper, {0, 1, 2, 5, 6, 7, 8, 11, 12})):
            self.assertEqual(field(part, "m_BlendingMode"), "0")
            self.assertEqual(field(part, "m_DefaultWeight"), "0")
            guid = re.search(r"guid: (\w+)", field(part, "m_Mask"))[1]
            mask = Path(str(self.meta[guid])[:-5]).read_text()
            raw = bytes.fromhex(field(mask, "m_Mask"))
            self.assertEqual({i // 4 for i in range(0, len(raw), 4) if any(raw[i:i+4])}, channels)
        layers = self.blocks["9100000"].split("m_AnimatorLayers:", 1)[1]
        names = re.findall(r"m_Name: ([^\n]+)", layers)
        index = names.index("Crouch Locomotion")
        self.assertEqual(int(field(upper, "m_SyncedLayerIndex")), index)
        self.assertEqual(field(upper, "m_SyncedLayerAffectsTiming"), "0")
        self.assertEqual(names[index + 1], "Crouch Upper Body")
        self.assertLess(index + 1, names.index("Ready Arms"))
        self.assertGreater(index, names.index("Relaxed Locomotion"))
        for name in ("Guard Right", "Guard Left", "Guard Two-Handed", "Upper Body", "Override"):
            self.assertLess(index, names.index(name), name)
        state = self.layer_default_state("Crouch Locomotion")
        self.assertEqual(field(state, "m_Name"), "Locomotion")
        self.assertEqual(field(state, "m_TimeParameterActive"), "0")
        self.assertEqual(field(state, "m_Mirror"), "0")
        self.assertEqual(field(state, "m_MirrorParameterActive"), "0")

    def test_crouch_upper_body_only_uses_forward_idle_and_backward(self):
        upper = self.layer("Crouch Upper Body")
        state = self.blocks[re.search(r"fileID: (-?\d+)", field(upper, "m_State"))[1]]
        self.assertEqual(state, self.layer_default_state("Crouch Locomotion"))
        tree = self.blocks[re.search(r"fileID: (-?\d+)", field(upper, "m_Motion"))[1]]
        self.assertEqual(field(tree, "m_BlendType"), "0")
        self.assertEqual(field(tree, "m_BlendParameter"), "CrouchAmount")
        idle, moving = re.split(r"\n\s*- serializedVersion: 2\s*\n", tree.split("m_Childs:", 1)[1])[1:]
        self.assertEqual(self.referenced_clip(idle)[0].stem, "Crouch_Idle_Humanoid")
        self.assertEqual([float(field(c, "m_Threshold")) for c in (idle, moving)], [0, 1])
        tree = self.blocks[re.search(r"fileID: (-?\d+)", field(moving, "m_Motion"))[1]]
        self.assertEqual(field(tree, "m_BlendParameter"), "CrouchStride")
        children = re.split(r"\n\s*- serializedVersion: 2\s*\n", tree.split("m_Childs:", 1)[1])[1:]
        clips = [(float(field(c, "m_Threshold")), self.referenced_clip(c)[0].stem,
                  float(field(c, "m_TimeScale"))) for c in children]
        self.assertEqual(clips, [(-1, "Crouch_Walk_Backward", -1),
                                 (1, "Crouch_Walk_Forward_Humanoid", 1)])

    def test_crouch_directional_tree_resolves_five_unmirrored_directions(self):
        tree = self.crouch_tree()
        self.assertEqual(field(tree, "m_BlendType"), "2")  # FreeformDirectional2D.
        for axis, key in (("Horizontal", "m_BlendParameter"), ("Vertical", "m_BlendParameterY")):
            parameter = "Crouch" + axis
            self.assertEqual(field(tree, key), parameter)
            self.assertRegex(self.blocks["9100000"], rf"m_Name: {parameter}\s+m_Type: 1\b")
        children = re.split(r"\n\s*- serializedVersion: 2\s*\n", tree.split("m_Childs:", 1)[1])[1:]
        expected = {(0, 0): "Crouch_Idle_Humanoid", (0, 1): "Crouch_Walk_Forward_Humanoid",
                    (0, -1): "Crouch_Walk_Backward", (-1, 0): "Crouch_Strafe_Left_Humanoid",
                    (1, 0): "Crouch_Strafe_Right_Humanoid"}
        self.assertEqual(len(children), 5)
        positions = []
        for child in children:
            position = tuple(map(float, re.search(r"x: ([-\d.]+), y: ([-\d.]+)", field(child, "m_Position")).groups()))
            positions.append(position)
            with self.subTest(position=position):
                self.assertIn(position, expected)
                path, _ = self.referenced_clip(child)
                self.assertEqual(path.stem, expected[position])
                self.assertEqual(field(child, "m_Mirror"), "0")
                speed = float(field(child, "m_TimeScale"))
                self.assertTrue(math.isfinite(speed))
                self.assertLess(speed, 0) if position == (0, -1) else self.assertGreater(speed, 0)
        self.assertEqual(set(positions), set(expected))

    def test_backward_crouch_is_a_separate_forward_duplicate(self):
        folder = ASSETS / "Data/Animations/Humanoid/Movement"
        forward = (folder / "Crouch_Walk_Forward_Humanoid.anim").read_text()
        backward = (folder / "Crouch_Walk_Backward.anim").read_text()
        self.assertNotEqual(field(forward, "m_Name"), field(backward, "m_Name"))
        # Compare authored channels, not a frozen pose snapshot. Playback reversal
        # belongs to the blend-tree child, not mirrored or double-reversed curves.
        def curves(clip):
            return clip.split("m_FloatCurves:", 1)[1].split("m_PPtrCurves:", 1)[0].split()
        self.assertEqual(curves(forward), curves(backward))
        self.assertEqual(float(field(forward, "m_StopTime")), float(field(backward, "m_StopTime")))

    def test_two_handed_guard_hold_uses_converted_humanoid_block(self):
        state = self.layer_default_state("Guard Two-Handed")
        self.assertEqual(field(state, "m_Name"), "Hold")
        path, _ = self.referenced_clip(state)
        self.assertEqual(path.name, "TH_Block_Humanoid.anim")
        self.assertEqual(field(state, "m_Mirror"), "0")
        self.assertEqual(field(state, "m_MirrorParameterActive"), "0")
        self.assertEqual(field(state, "m_TimeParameterActive"), "0")

    def test_shield_blocks_all_damage_without_skipping_reaction(self):
        stats = (ASSETS / "Scripts/Character/Player/PlayerStats.cs").read_text()
        damage = method(stats, "TakeHealthDamage")
        self.assertIn("blockable && animatorHandler.CanBlockHit", damage)
        self.assertIn("animatorHandler.IsShieldGuard ? 0f : _amount * (1f - blockDamageReduction)", damage)
        self.assertLess(damage.index("animatorHandler.IsShieldGuard"), damage.index("health_Current -= _amount"))
        self.assertRegex(damage, r"else if \(blocked\)\s+animatorHandler.PlayBlockReaction\(\);")

    def test_block_impact_only_allows_late_roll_or_movement_cancel(self):
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        cancel = method(motor, "HandleActionCancel")
        reaction = cancel.split('if (_state.IsTag("BlockReaction"))')[1].split('foreach (ActionCancelWindow')[0]
        self.assertIn('Mathf.Min(0.75f, 1f - 0.15f / _state.length)', reaction)
        self.assertRegex(reaction, r'if \(_state.normalizedTime >= cancelFrom\)\s*\{\s*if \(IsBuffered\(_rollBufferedAt\)\)\s*StartRoll\(_bufferedRollDirection,')
        self.assertRegex(reaction, r'else if \(_wantsToMove\)\s*CancelCurrentAction\(\);')
        self.assertNotIn('_jumpBufferedAt', reaction)
        self.assertNotIn('HasBufferedAttack', reaction)

    def test_block_reactions_use_full_body_action_and_return_to_empty(self):
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        impact = method(handler, "PlayBlockReaction")
        self.assertIn('PlayTargetAnimation(state, true, false, 0.05f)', impact)
        self.assertNotIn('Guard Recovery', impact)
        self.assertIn('animator.deltaPosition', method(handler, 'OnAnimatorMove'))

        def states(layer):
            machine_id = re.search(r"fileID: (-?\d+)", field(self.layer(layer), "m_StateMachine"))[1]
            return {field(self.blocks[i], "m_Name"): i for i in
                    re.findall(r"m_State: \{fileID: (-?\d+)\}", self.blocks[machine_id])}

        guard = states("Guard Two-Handed")
        override = states("Override")
        for name in ("BlockReact", "BlockReact_Left", "ShieldReactLeft", "ShieldReactRight"):
            full = self.blocks[override[name]]
            self.assertIn('"' + name + '"', impact)
            self.assertEqual(field(full, "m_Tag"), "BlockReaction")
            transition = self.blocks[re.search(r"m_Transitions:\s+- \{fileID: (-?\d+)", full)[1]]
            self.assertEqual(field(transition, "m_HasExitTime"), "1")
            self.assertEqual(field(transition, "m_DstState"), "{fileID: " + override["Empty"] + "}")
        self.assertEqual(field(self.layer("Override"), "m_Mask"), "{fileID: 0}")
        self.assertEqual(field(self.layer("Override"), "m_DefaultWeight"), "1")
        for suffix, mirror in (("", "0"), ("_Left", "1")):
            hold = self.blocks[guard["Hold" + suffix]]
            react = self.blocks[override["BlockReact" + suffix]]
            self.assertEqual(field(hold, "m_Mirror"), mirror)
            self.assertEqual(field(react, "m_Mirror"), mirror)
            self.assertEqual(self.referenced_clip(hold)[0].name, "TH_Block_Humanoid.anim")
            self.assertEqual(self.referenced_clip(react)[0].name, "TH_Block_React_Humanoid.anim")
            transition = self.blocks[re.search(r"m_Transitions:\s+- \{fileID: (-?\d+)", react)[1]]
            self.assertEqual(field(transition, "m_HasExitTime"), "1")
            self.assertEqual(field(transition, "m_DstState"), "{fileID: " + override["Empty"] + "}")

    def test_supported_flinch_preserves_visual_grip_only(self):
        handler = (ASSETS / 'Scripts/Character/Player/PlayerAnimatorHandler.cs').read_text()
        reaction = method(handler, 'IsSupportedFlinch')
        self.assertIn('_mirroredGuard ? "Override.BlockReact_Left" : "Override.BlockReact"', reaction)
        self.assertNotIn('IsTag("BlockReaction")', reaction)  # Also used by shields and spears.
        update = method(handler, 'UpdateGuardPresentation')
        self.assertIn('_supportedGripWeight = IsSupportedFlinch() ? 1f', update)
        self.assertIn('_gripReactionFrame = Time.frameCount;', method(handler, 'PlayBlockReaction'))
        self.assertIn('SetGuardAngles(right, left, _supportedGripWeight)', update)
        self.assertNotIn('playerManager.isBlocking =', update)
        self.assertIn('_supportedGripWeight = 0f;', method(handler, 'ClearGuardPresentation'))

    def test_shield_guards_use_raised_pose_and_runtime_placement(self):
        for side in ("Left", "Right"):
            with self.subTest(side=side):
                machine_id = re.search(r"fileID: (-?\d+)", field(self.layer("Guard " + side), "m_StateMachine"))[1]
                states = [self.blocks[i] for i in re.findall(r"m_State: \{fileID: (-?\d+)\}", self.blocks[machine_id])]
                shield = next(s for s in states if field(s, "m_Name") == "Shield")
                path, clip = self.referenced_clip(shield)
                # The imported blocks are authored for a deep turned lunge; arm-only they
                # held the shield low and edge-on. Raised clips are baked for an upright body.
                self.assertEqual(path.name, f"Block_Shield_{side}_Raised.anim")
                self.assertEqual(field(shield, "m_Mirror"), "0")
                curves = clip.split("m_FloatCurves:", 1)[1].split("m_PPtrCurves:", 1)[0]
                self.assertIn(f"attribute: {side} Arm Down-Up", curves)
                self.assertIn(f"attribute: {side} Forearm Stretch", curves)
                self.assertEqual(set(re.findall(r"classID: (\d+)", curves)), {"95"})
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        late = handler.split("private void LateUpdate()", 1)[1].split("private void PlaceGuardShield", 1)[0]
        self.assertIn("PlaceGuardShield(true);", late)
        self.assertIn("PlaceGuardShield(false);", late)
        place = handler.split("private void PlaceGuardShield(bool isLeft)", 1)[1].split("public static Transform ShieldFace", 1)[0]
        # Only while the Shield state of a weighted guard layer shows an equipped shield.
        self.assertIn("isLeft ? LeftShieldGuard : RightShieldGuard", place)
        self.assertIn("!item.isShield", place)
        # Placement follows the body (crouch/gait) and facing, aims the real shield face,
        # and blends by the guard layer weight so raising and lowering still ease.
        self.assertIn("animator.bodyPosition + up * _shieldGuardHeight + forward * _shieldGuardReach", place)
        self.assertIn("ShieldFace(slot.currentWeaponModel)", place)
        self.assertIn("Quaternion.Slerp(upperFrom, upperTo, weight)", place)

    def test_generated_crouch_and_guard_clips_have_humanoid_channels(self):
        folder = ASSETS / "Data/Animations/Humanoid"
        paths = [folder / "Movement" / (name + ".anim") for name in (
            "Crouch_Idle_Humanoid", "Crouch_Walk_Forward_Humanoid", "Crouch_Walk_Backward",
            "Crouch_Strafe_Left_Humanoid", "Crouch_Strafe_Right_Humanoid")]
        paths.append(folder / "Attacks/Melee/TH_Block_Humanoid.anim")
        paths.append(folder / "Attacks/Melee/TH_Block_React_Humanoid.anim")
        for path in paths:
            with self.subTest(clip=path.name):
                clip = path.read_text()
                self.assertEqual(field(clip, "m_Legacy"), "0")
                self.assertEqual(field(clip, "m_LoopTime"), "0" if "React" in path.name else "1")
                self.assertEqual(field(clip, "m_Events"), "[]")
                self.assertGreater(float(field(clip, "m_StopTime")), 0)
                curves = clip.split("m_FloatCurves:", 1)[1].split("m_PPtrCurves:", 1)[0]
                attributes = set(re.findall(r"attribute: ([^\n]+)", curves))
                self.assertTrue({"RootT.y", "Left Upper Leg Front-Back", "Right Upper Leg Front-Back",
                                 "Left Arm Down-Up", "Right Arm Down-Up"} <= attributes)
                self.assertEqual(set(re.findall(r"classID: (\d+)", curves)), {"95"})  # Animator, not Transform.
                self.assertTrue(all(not p.strip() for p in re.findall(r"^[ \t]*path:([^\n]*)", curves, re.M)))
                values = re.findall(r"^[ \t]*value:[ \t]*(\S+)", curves, re.M)
                self.assertTrue(values)
                self.assertTrue(all(math.isfinite(float(v)) for v in values))

    def test_stationary_guard_borrows_crouch_idle_without_forcing_crouch(self):
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        presentation = method(handler, "UpdateCrouchPresentation")
        self.assertIn('stationaryGuard = _guardHand != BlockingHand.None && localMovement.sqrMagnitude == 0f;', presentation)
        self.assertIn('crouching || stationaryGuard ? 1f : idleReady ? .5f : 0f', presentation)
        self.assertIn('_weaponSlots.OneHandReady', presentation)
        self.assertIn('playerStats.isDead || playerManager.isAirborne || animator.GetBool("isInteracting")', presentation)
        self.assertNotIn('SetCrouching(', presentation)
        self.assertNotIn('Stationary Guard', handler)
        layer = self.layer("Stationary Guard")
        self.assertEqual(field(layer, "m_DefaultWeight"), "0")

    def test_guard_blend_reaches_endpoints_and_selects_invisible_pose_immediately(self):
        source = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        update = method(source, "UpdateGuardPresentation")
        self.assertRegex(update, r"float blend\s*=\s*Mathf.Max\(0f,\s*delta\)\s*/\s*Mathf.Max\(0.01f,\s*_guardBlendTime\)")
        self.assertNotIn("moveAmount", update)
        for layer in ("_guardRightLayer", "_guardLeftLayer", "_guardTwoHandLayer"):
            self.assertRegex(update, rf"BlendGuard\({layer},[^;]+,\s*blend\);")
        blend = method(source, "BlendGuard")
        self.assertIn("Mathf.MoveTowards(animator.GetLayerWeight(layer), active ? 1f : 0f, blend)", blend)
        self.assertNotIn("Mathf.Lerp", blend)  # Exponential decay never finishes at zero.
        select = method(source, "SelectGuardState")
        self.assertIn('Animator.StringToHash(state)', select)
        self.assertRegex(select, r"if\s*\(hash == previous\)\s*return;")
        self.assertRegex(select, r"if\s*\(animator.GetLayerWeight\(layer\) < 0.01f\)\s*"
                         r"animator.Play\(hash, layer, 0f\);\s*else\s*"
                         r"animator.CrossFadeInFixedTime\(hash, _guardBlendTime, layer\);")
        self.assertGreater(select.index("previous = hash;"), select.index("animator.Play("))

    def test_crouch_speed_excludes_sprint_and_keeps_raw_directional_animation(self):
        source = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        sprint = re.search(r"\bWantsSprint\s*=>\s*([^;]+);", source)[1]
        self.assertIn("!IsCrouching", [term.strip() for term in sprint.split("&&")])
        strafe = re.search(r"\bisStrafing\s*=>\s*([^;]+);", source)[1]
        self.assertIn("IsCrouching", [term.strip() for term in strafe.split("||")])
        speed = method(source, "GetGroundSpeed")
        self.assertIn("float amount = inputManager.moveAmount;", speed)
        self.assertIn('IsCrouching ? _crouchSpeed * amount', speed)
        self.assertLess(speed.index("IsCrouching"), speed.index("WantsSprint"))
        self.assertIn("if (crouching) playerManager.isSprinting = false;", method(source, "SetCrouching"))
        animation = method(source, "UpdateLocomotionAnimation")
        self.assertLess(animation.index("InverseTransformDirection"), animation.index("UpdateCrouchPresentation"))
        self.assertLess(animation.index("UpdateCrouchPresentation"), animation.index("local = local.normalized * gait"))
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        presentation = method(handler, "UpdateCrouchPresentation")
        # One gait at a time (no cross-gait blends that float the feet), twisted toward
        # the heading and played at a rate matched to the real crouch speed.
        self.assertIn("CrouchGaitRules.Choose(heading, _crouchGait, _crouchGaitHysteresis)", presentation)
        self.assertIn("SetFloat(CrouchAmount, amount, _locomotionDampTime, delta)", presentation)
        self.assertIn("SetFloat(CrouchHorizontal, Mathf.Sin(gaitRadians) * stride)", presentation)
        self.assertIn("SetFloat(CrouchVertical, Mathf.Cos(gaitRadians) * stride)", presentation)
        self.assertIn("SetFloat(CrouchPlaybackSpeed, CrouchGaitRules.PlaybackSpeed(moveSpeed, amount, authored))", presentation)
        self.assertIn("float crouchSpeed = _crouchSpeed * inputManager.moveAmount;", animation)
        self.assertIn("UpdateCrouchPresentation(IsCrouching, local, planted ? 0f : crouchSpeed,", animation)
        state = self.layer_default_state("Crouch Locomotion")
        self.assertEqual(field(state, "m_SpeedParameter"), "CrouchPlaybackSpeed")
        self.assertEqual(field(state, "m_SpeedParameterActive"), "1")
        self.assertRegex(self.blocks["9100000"], r"m_Name: CrouchPlaybackSpeed\s+m_Type: 1\s+m_DefaultFloat: 1\b")
        late = handler.split("private void LateUpdate()", 1)[1].split("private void PlaceGuardShield", 1)[0]
        self.assertLess(late.index("ApplyCrouchTwist();"), late.index("PlaceGuardShield(true);"))
        twist = method(handler, "ApplyCrouchTwist")
        self.assertIn("_crouchTwist * animator.GetLayerWeight(_crouchLayer)", twist)
        self.assertIn("_spineBone.rotation = Quaternion.Inverse(twist) * _spineBone.rotation;", twist)
        self.assertIn('if (playerStats.isDead || playerManager.isAirborne || animator.GetBool("isInteracting")) targetWeight = 0f;', presentation)

    def test_loose_objects_never_support_block_or_push_the_player(self):
        tags = (ROOT / "ProjectSettings/TagManager.asset").read_text()
        layers = tags.split("  layers:", 1)[1].split("\n  m_", 1)[0].splitlines()[1:]
        self.assertEqual(layers[15].strip(), "- Loose Object")
        helper = (ASSETS / "Scripts/Other/LooseObject.cs").read_text()
        self.assertIn('LayerName = "Loose Object"', helper)
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        # Ground, landing, wall, air-steer and aim queries skip loose objects AND triggers
        # (pickup interaction spheres used to hold the player up).
        self.assertIn("_ignoreForGroundCheck = ~(1 << 8 | 1 << 11 | LooseObject.Mask);", motor)
        for query in re.findall(r"Physics\.Raycast\([^;]*_ignoreForGroundCheck[^;]*;", motor):
            self.assertIn("QueryTriggerInteraction.Ignore", query)
        self.assertIn("Physics.DefaultRaycastLayers & ~LooseObject.Mask", method(motor, "CanStand"))
        # Contacts are ignored on the player's side only; the player pushes them instead.
        self.assertIn("capsule.excludeLayers |= LooseObject.Mask;", motor)
        push = method(motor, "PushLooseObjects")
        self.assertIn("body.isKinematic", push)
        self.assertIn("body.AddForce(direction * (target - current), ForceMode.VelocityChange);", push)
        self.assertNotIn("rigidbody.", push.replace("rigidbody.linearVelocity", ""))  # never moves the player
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        fixed = method(manager, "FixedUpdate")
        self.assertGreater(fixed.index("PushLooseObjects(delta)"), fixed.index("HandleFalling("))
        ragdoll = (ASSETS / "Scripts/Other/Ragdoll/RagdollController.cs").read_text()
        self.assertIn("LooseObject.Assign(collider.gameObject);", method(ragdoll, "RagdollModeOn"))
        self.assertIn("ragdollLimbLayers[i]", method(ragdoll, "RagdollModeOff"))
        pickup = (ASSETS / "Scripts/Items/weaponPickup.cs").read_text()
        awake = method(pickup, "Awake")
        self.assertIn("LooseObject.Assign(gameObject);", awake)
        self.assertIn("AddComponent<Rigidbody>()", awake)
        self.assertIn("Sleep()", pickup)

    def test_crouch_release_and_standing_actions_require_headroom(self):
        source = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        release = method(source, "UpdateCrouch")
        self.assertRegex(release, r"if\s*\(!wanted && IsCrouching && !CanStand\(\)\)\s*return;")
        self.assertLess(release.index("!CanStand()"), release.index("SetCrouching(wanted)"))
        stand = method(source, "TryStandForAction")
        self.assertRegex(stand, r"if\s*\(!CanStand\(\)\)\s*return false;")
        self.assertLess(stand.index("!CanStand()"), stand.index("SetCrouching(false)"))
        self.assertIn("return true;", stand)
        headroom = method(source, "CanStand")
        self.assertIn("_standingCenters[i]", headroom)
        self.assertIn("_standingHeights[i]", headroom)
        self.assertIn("Physics.OverlapCapsuleNonAlloc(currentTop, standingTop,", headroom)
        self.assertIn("QueryTriggerInteraction.Ignore", headroom)
        self.assertRegex(headroom, r"if\s*\(count == _headroomHits.Length\)\s*return false;")
        for exclusion in ("!_headroomHits[h].transform.IsChildOf(transform)",
                          "!Physics.GetIgnoreLayerCollision", "!Physics.GetIgnoreCollision"):
            self.assertIn(exclusion, headroom)
        for name, effects in (("StartRoll", ("rigidbody.linearVelocity =", 'PlayTargetAnimation("Roll"')),
                              ("HandleJumping", ("PlayJump(", "PlayStandingJump(", "rigidbody.linearVelocity ="))):
            body = method(source, name)
            with self.subTest(action=name):
                self.assertRegex(body, r"if\s*\(!TryStandForAction\(\)\)\s*return;")
                for effect in effects:
                    self.assertLess(body.index("!TryStandForAction()"), body.index(effect))

    def test_attack_and_parry_input_is_consumed_when_standing_is_blocked(self):
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        weapon = method(source, "HandleWeaponInput")
        gate = re.search(r"if\s*\(\(attackHeld \|\| attackReleased \|\| parryRequested\)\s*&&\s*"
                         r"!playerLocomotion.TryStandForAction\(\)\)\s*\{([^{}]*)\}", weapon)
        self.assertIsNotNone(gate)
        for statement in ("ResetAttackInput(input_RB);", "input_CriticalAttack = false;", "return;"):
            self.assertIn(statement, gate[1])
        for dispatch in ("TryParryFromGuard();", "HandleBufferedAttack();", "HandleRBAction(", "HandleLBAction("):
            self.assertLess(gate.start(), weapon.index(dispatch))
        reset = method(source, "ResetAttackInput")
        self.assertIn("_attackInputHeld = false;", reset)
        self.assertIn("_discardAttackUntilRelease = suppressUntilRelease;", reset)
        self.assertIn("ClearAttackCharge();", reset)

    def test_sheathing_follows_strafe_mode_not_a_keybind(self):
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        sync = manager.index("SetSheathed(!playerLocomotion.CombatStance)")
        self.assertLess(manager.index("TickInput(delta);"), sync)
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        self.assertNotIn("Sheath.performed", source)
        self.assertNotIn("HandleSheathInput", source)
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        self.assertIn("handSlot.currentWeaponModel.SetActive(sheathSlot == null)", slots)

    def test_empty_hand_representation_and_block_cleanup(self):
        inventory = (ASSETS / "Scripts/Character/Player/PlayerInventory.cs").read_text()
        self.assertIn("weapon == null || weapon.isUnarmed || weapon == unarmedWeapon", inventory)
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        self.assertIn("playerAttacker.SetBlockingHand(attackHeld || attackReleased ? BlockingHand.None : block);", source)
        self.assertIn("playerAttacker.SetBlockingHand(BlockingHand.None);", source)
        self.assertIn("playerLocomotion.ClearCombatInputHold();", source)

    def test_presentation_layers_are_masked_and_below_combat_override(self):
        controller = self.blocks["9100000"]
        layers = controller.split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        names = [re.search(r"m_Name: (.*)", layer)[1] for layer in layers]
        for name in ("Relaxed Locomotion", "Ready Arms", "Equipment Right", "Equipment Left"):
            layer = layers[names.index(name)]
            self.assertIn("m_DefaultWeight: 0", layer)  # No effect on enemies.
            self.assertLess(names.index(name), names.index("Override"))
            if name == "Relaxed Locomotion":
                self.assertIn("m_Mask: {fileID: 0}", layer)
                self.assertLess(names.index(name), names.index("Ready Arms"))
                continue
            guid = re.search(r"m_Mask: \{fileID: 31900000, guid: (\w+)", layer)[1]
            mask = Path(str(self.meta[guid])[:-5]).read_text()
            raw = bytes.fromhex(re.search(r"m_Mask: (\w+)", mask)[1])
            parts = [int.from_bytes(raw[i:i + 4], "little") for i in range(0, len(raw), 4)]
            self.assertEqual(len(parts), 13)
            self.assertFalse(any(parts[i] for i in (0, 1, 2, 3, 4, 9, 10)))
            if name == "Equipment Right": self.assertEqual([i for i,v in enumerate(parts) if v], [6,8,12])
            if name == "Equipment Left": self.assertEqual([i for i,v in enumerate(parts) if v], [5,7,11])
        self.assertLess(names.index("Ready Arms"), names.index("Upper Body"))
        self.assertLess(names.index("Upper Body"), names.index("Equipment Right"))

    def test_two_handed_weapons_use_a_synced_two_handed_gait(self):
        layers = self.blocks["9100000"].split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        names = [re.search(r"m_Name: (.*)", layer)[1] for layer in layers]
        layer = layers[names.index("Two-Handed Locomotion")]
        self.assertIn("m_DefaultWeight: 0", layer)  # Enemies sharing the controller are unaffected.
        self.assertIn("m_SyncedLayerIndex: 0", layer)  # Same footfall timing as the base gait.
        self.assertIn("m_SyncedLayerAffectsTiming: 0", layer)
        self.assertNotIn("m_Motions: []", layer)  # Synced layers need explicit motions.
        self.assertLess(names.index("Two-Handed Locomotion"), names.index("Relaxed Locomotion"))
        self.assertLess(names.index("Two-Handed Locomotion"), names.index("Ready Arms"))
        tree_id = re.search(r"m_Motion: \{fileID: (-?\d+)\}", layer.split("m_Motions:")[1])[1]
        tree = self.blocks[tree_id]
        self.assertIn("m_Name: Two-Handed Blend Tree", tree)
        base_positions = re.findall(r"m_Position: \{x: ([-\d.]+), y: ([-\d.]+)\}", self.tree)
        self.assertEqual(re.findall(r"m_Position: \{x: ([-\d.]+), y: ([-\d.]+)\}", tree), base_positions)
        meta = self.meta["10bf55ddc5b1f20408e7fa0a8e93ae40"].read_text()
        for file_id in re.findall(r"m_Motion: \{fileID: (-?\d+), guid: 10bf55ddc5b1f20408e7fa0a8e93ae40", tree):
            name = re.search(r"74: " + file_id + r"\n\s+second: (\w+)", meta)[1]
            self.assertTrue(name.startswith("Core_TH_"), name)
        self.assertEqual(len(re.findall(r"guid: 10bf55ddc5b1f20408e7fa0a8e93ae40", tree)), 17)
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        self.assertIn('animator.GetLayerIndex("Two-Handed Locomotion")', slots)
        self.assertIn("twoHanded && !playerInventory.HasSpear && HasVisibleModel(right) && !relaxed ? 1f : 0f", slots)

    def test_shield_sheaths_fill_upper_first_with_main_hand_priority(self):
        source = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        choose = source.split('private WeaponHolderSlot GetSheathSlot(')[1].split('private static void ClearSheathCopy')[0]
        self.assertIn('HasVisibleModel(playerInventory.rightWeapon) && playerInventory.rightWeapon.isShield', choose)
        self.assertIn('return isLeft && mainHandHasShield ? sheathShield02 : sheathShield01;', choose)
        self.assertNotIn('return isLeft ? sheathShield01 : sheathShield02;', choose)
        self.assertIn('return isLeft ? sheathBow01 : sheathBow02;', choose)
        self.assertIn('return isLeft ? sheathHeavy01 : sheathHeavy02;', choose)
        reset = source.split('private void ResetPresentation(bool sheathed)')[1].split('private void TickArm')[0]
        first_place = reset.index('ApplyAttachment(false);')
        self.assertLess(reset.index('ClearSheathCopy(ref _rightSheathSlot);'), first_place)
        self.assertLess(reset.index('ClearSheathCopy(ref _leftSheathSlot);'), first_place)
        self.assertLess(first_place, reset.index('ApplyAttachment(true);'))
        load = source.split('public void LoadWeaponOnSlot(')[1].split('#region Sheathing')[0]
        self.assertIn('ResetPresentation(_isSheathed);', load)

    def test_shield_alignment_belongs_to_player_slot(self):
        slot = (ASSETS / "Scripts/Items/WeaponHolderSlot.cs").read_text()
        self.assertIn('GetMount(weaponItem.isShield)', slot)
        self.assertIn('SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity)', slot)
        player = (ASSETS / 'Data/Characters/Player/Character_Player.prefab').read_text()
        left = next(block for block in player.split('--- !u!') if 'isLeftHandSlot: 1' in block)
        mount = re.search(r'shieldMount: \{fileID: (\d+)\}', left)[1]
        parent = re.search(r'parentOverride: \{fileID: (\d+)\}', left)[1]
        child = player.split(f'--- !u!4 &{mount}\n')[1].split('--- !u!')[0]
        self.assertIn(f'm_Father: {{fileID: {parent}}}', child)
        shields = sorted((ASSETS / "Data/Items/Weapons/Melee").glob("*_Shield/Item_Weapon_Melee_*_Shield.asset"))
        self.assertEqual(len(shields), 6, "One shield per tier (Wooden..Elvish).")
        for path in shields:
            shield = path.read_text()
            self.assertNotRegex(shield, r'leftHand(Position|Rotation)Offset:')
        layers = self.blocks["9100000"].split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        for side in ("Left", "Right"):
            layer = next(l for l in layers if f"m_Name: Guard {side}\n" in l)
            machine = self.blocks[re.search(r"m_StateMachine: \{fileID: (-?\d+)\}", layer)[1]]
            states = [self.blocks[s] for s in re.findall(r"m_State: \{fileID: (-?\d+)\}", machine)]
            state = next(s for s in states if "m_Name: Shield\n" in s)
            self.assertIn("m_Mirror: 0", state)  # These clips are already handed; do not mirror twice.
            guid = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", state)[1]
            # Raised guards are baked per hand from the handed Block_Shield_{side} grips.
            self.assertEqual(self.meta[guid].name, f"Block_Shield_{side}_Raised.anim.meta")

    def test_ready_arms_use_weapon_idles_not_guard_loops(self):
        states = re.findall(r"m_State: \{fileID: (-?\d+)\}", self.blocks["8100000000000400"])
        self.assertEqual(len(states), 4)
        expected = {"Ready_OneHand": "OH_Idle_01", "Ready_TwoHand": "TH_Idle_01"}
        for sid in states:
            state = self.blocks[sid]
            name = re.search(r"m_Name: (\w+)", state)[1]
            with self.subTest(state=name):
                if name in ('SP_Travel', 'DW_Travel'):
                    tree = self.blocks[re.search(r'm_Motion: \{fileID: (-?\d+)', state)[1]]
                    self.assertEqual(field(tree, 'm_BlendParameter'), 'TravelGait')
                    parts = tree.split('m_Childs:', 1)[1].split('  - serializedVersion: 2')[1:]
                    self.assertEqual([self.referenced_clip(c)[0].stem for c in parts],
                                     [name[:3]+g for g in ('Idle','Walk','Run','Sprint')])
                    continue
                # The previous motions resolved to straight_sword_*_guard_idle_01.
                # Cosmetic readiness must not blend into a blocking pose.
                guid = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", state)[1]
                clip = Path(str(self.meta[guid])[:-5]).read_text()
                self.assertIn(f"m_Name: {expected[name]}\n", clip)
                self.assertIn("m_LoopTime: 1", clip)
                self.assertIn("m_Events: []", clip)
                self.assertIn("m_StateMachineBehaviours: []", state)
                self.assertIn("m_Speed: 1\n", state)
                self.assertIn("m_TimeParameterActive: 0", state)

                # Inspect the referenced clip, not just its name: both upper arms
                # stay lowered throughout the authored keys and close the loop.
                curves = clip.split("  m_FloatCurves:")[1].split("  m_PPtrCurves:")[0]
                for arm in ("Left", "Right"):
                    curve = next(b for b in curves.split("  - curve:")[1:]
                                 if f"attribute: {arm} Arm Down-Up\n" in b)
                    values = list(map(float, re.findall(r"\n\s+value: ([-\d.eE+]+)", curve)))
                    self.assertGreater(len(values), 1)
                    self.assertTrue(all(math.isfinite(v) and -1 <= v < -0.35 for v in values))
                    self.assertAlmostEqual(values[0], values[-1], delta=0.001)

    def test_ready_arms_remain_a_bounded_idle_only_player_overlay(self):
        layers = self.blocks["9100000"].split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        layer = next(b for b in layers if "m_Name: Ready Arms\n" in b)
        self.assertIn("m_BlendingMode: 0", layer)  # Override, never additive.
        self.assertIn("m_DefaultWeight: 0", layer)  # Enemies must remain opt-out.
        self.assertIn("m_IKPass: 0", layer)
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        posture = slots.split("private void UpdateArmPosture(bool immediate)")[1].split("private void ResetPresentation")[0]
        self.assertIn('twoHanded ? "Ready Arms.Ready_TwoHand" : "Ready Arms.Ready_OneHand"', posture)
        self.assertRegex(posture, r"if \(_readyPoseHash != readyHash\)\s*\{\s*"
                         r"animator.CrossFadeInFixedTime\(readyHash, _armPostureBlendTime, _readyArmsLayer\);")
        self.assertIn("relaxed || !armed ? 0f : 1f - Mathf.SmoothStep(0f, 1f, gait / 0.5f)", posture)
        self.assertIn("Mathf.Lerp(animator.GetLayerWeight(_readyArmsLayer), readyWeight, blend)", posture)
        for legacy in ("Right Arm", "Left Arm"):
            self.assertIn(f'SetLayerWeightIfExists("{legacy}", 0f)', posture)
        self.assertNotIn("_upperBodyLayer", posture)  # Guard keeps its independent priority.
        self.assertNotIn("SetBool(", posture)

    def test_equipment_states_reference_authored_nonlooping_reaches(self):
        for sm in ("8100000000000100", "8100000000000200"):
            states = re.findall(r"m_State: \{fileID: (-?\d+)\}", self.blocks[sm])
            self.assertEqual(len(states), 7)
            for sid in states:
                state = self.blocks[sid]
                self.assertIn("m_StateMachineBehaviours: []", state)
                motion, guid = re.search(r"m_Motion: \{fileID: (-?\d+), guid: (\w+)", state).groups()
                if field(state, 'm_Name').startswith(('DW_', 'SP_')):
                    path = Path(str(self.meta[guid])[:-5])
                    self.assertEqual(path.stem, field(state, 'm_Name'))
                    self.assertIn('m_LoopTime: 0', path.read_text())
                    self.assertIn('m_Events: []', path.read_text())
                    continue
                meta = self.meta[guid].read_text()
                clip = re.search(r"74: " + motion + r"\n\s+second: (\w+)", meta)[1]
                self.assertIn("equip", clip)
                definition = next(b for b in meta.split("    - serializedVersion: 16") if f"name: {clip}\n" in b)
                self.assertIn("loopTime: 0", definition)
                self.assertIn("events: []", definition)

    def test_relaxed_travel_uses_complete_gaits_without_manual_sampling(self):
        state = self.blocks["8100000000000301"]
        self.assertIn("m_TimeParameterActive: 0", state)
        self.assertNotIn("TravelCycle", self.text)
        relaxed = self.blocks["8100000000000302"]
        self.assertIn("m_BlendParameter: TravelGait", relaxed)
        self.assertNotIn("TravelGait", self.tree)
        clips = re.findall(r"m_Motion: \{fileID: 7400000, guid: (\w+)", relaxed)
        self.assertEqual(clips, ["55f2fab3c865d68459b414446100f823", "89e558de36f72084886dfaabd8788b4c",
                                 "06f28421863625047b9836059376cd99", "af7b1c4dce13c4d4195adf4855bca1be"])
        self.assertEqual(re.findall(r"m_Threshold: ([\d.]+)", relaxed), ["0", "0.5", "1", "2"])
        for guid in clips:
            clip = Path(str(self.meta[guid])[:-5]).read_text()
            self.assertIn("m_LoopTime: 1", clip)
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        self.assertNotIn("TravelCycle", slots)
        self.assertNotIn("GetCurrentAnimatorStateInfo(0)", slots)
        self.assertIn("magnitude, 0f, 2f", slots)

    def test_equipment_does_not_override_guard_or_lock_movement(self):
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        self.assertIn("fullBodyAction || blockBoth || IsGuardPoseActive(false)", slots)
        self.assertIn("fullBodyAction || blockBoth || IsGuardPoseActive(true)", slots)
        self.assertIn("if (!_upperIdleDirty || playerManager.isBlocking ||", slots)
        self.assertNotIn('SetBool("isInteracting", true)', slots)

    def test_sheath_checks_guard_animations_and_blends_cancellations(self):
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        self.assertIn('state.IsName(prefix + "Start")', slots)
        self.assertIn('state.IsName(prefix + "Loop")', slots)
        self.assertIn('state.IsName(prefix + "End")', slots)
        self.assertIn('GetNextAnimatorStateInfo(_upperBodyLayer)', slots)
        self.assertIn('arm.FadingOut = true;', slots)
        self.assertIn('bool relaxed = sheathComplete;', slots)
        self.assertNotIn('animator.Play(arm.StateHash', slots)

    def test_one_hand_equip_uses_row_selection_without_a_popup(self):
        slot = (ASSETS / "Scripts/Interface/WeaponInventorySlot.cs").read_text()
        ui = (ASSETS / "Scripts/Interface/InventoryMenuUI.cs").read_text()
        inventory = (ASSETS / "Scripts/Character/Player/PlayerInventory.cs").read_text()
        self.assertIn('PlayerInventory.DefaultsToLeftHand(item)', slot)
        self.assertIn('leftHand ?? PlayerInventory.DefaultsToLeftHand(weapon)', method(ui, 'ActivateItem'))
        self.assertIn('inventory.EquipWeapon(weapon, left)', method(ui, 'ActivateItem'))
        self.assertNotIn('HandPair(', ui)
        self.assertNotIn('ShowEquipmentTargets', ui)
        self.assertNotIn('leftHandPreferences', inventory)
        self.assertIn('EquipmentSelectionRules.Resolve(', inventory)
        self.assertNotIn('weaponsInRightHandSlots[playerInventory.currentRightWeaponIndex]', slot)

    def test_unarmed_strafe_does_not_force_forward_only_travel(self):
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        self.assertIn('bool sheathComplete = _isSheathed &&', slots)
        self.assertIn('bool relaxed = sheathComplete;', slots)
        self.assertNotIn('sheathComplete || !armed', slots)
        self.assertIn('float readyWeight = relaxed || !armed ? 0f', slots)
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        self.assertIn('SetSheathed(!playerLocomotion.CombatStance)', manager)

    def test_controller_internal_references_are_valid(self):
        ids = re.findall(r"^--- !u!\d+ &(-?\d+)", self.text, re.M)
        self.assertEqual(len(ids), len(set(ids)))
        for reference in re.findall(r"\{fileID: (-?\d+)\}", self.text):
            if reference != "0": self.assertIn(reference, self.blocks)

    def test_lower_speed_jump_has_its_own_airborne_and_fall_route(self):
        takeoff = self.blocks["8100000000000500"]
        airborne = self.blocks["8100000000000501"]
        self.assertIn("m_Name: Jump_Standing", takeoff)
        self.assertIn("m_Name: Airborne_Standing", airborne)
        for state in (takeoff, airborne):
            guid = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", state)[1]
            clip = Path(str(self.meta[guid])[:-5]).read_text()
            self.assertIn("m_Name: Upright Hop", clip)
            self.assertIn("m_LoopTime: 0", clip)
            self.assertIn("m_LoopBlendPositionY: 0", clip)
            self.assertIn("m_KeepOriginalPositionY: 1", clip)
            self.assertIn("attribute: Left Upper Leg", clip)  # Real humanoid curves.
            self.assertIn("m_MirrorParameterActive: 0", state)
            self.assertIn("m_Mirror: 0", state)
            self.assertIn("m_TimeParameterActive: 1", state)
            self.assertIn("m_TimeParameter: StandingAirTime", state)
        self.assertNotIn("8100000000000510", self.blocks)  # No timed takeoff-to-pose snap.
        self.assertIn("m_DstState: {fileID: 8100000000000502}", self.blocks["8100000000000511"])
        self.assertIn("m_DstState: {fileID: 8100000000000501}", self.blocks["8100000000000512"])

    def test_running_jump_uses_idle_motion_and_returns_from_its_own_fall(self):
        states = {re.search(r"m_Name: (.*)", state)[1]: state for state in self.states}
        for name in ("Jump_Running", "Airborne_Running"):
            state = states[name]
            self.assertIn("m_TimeParameter: StandingAirTime", state)
            self.assertIn("m_TimeParameterActive: 1", state)
            self.assertIn("m_MirrorParameter: AirMirror", state)
            self.assertIn("m_MirrorParameterActive: 0", state)
            guid = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", state)[1]
            idle_guid = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", states[name.replace("_Running", "_Standing")])[1]
            self.assertEqual(guid, idle_guid)
            clip = Path(str(self.meta[guid])[:-5]).read_text()
            self.assertIn("m_Name: Upright Hop\n", clip)
            self.assertIn("m_LoopTime: 0", clip)
            self.assertIn("m_LoopBlendPositionY: 0", clip)
            self.assertIn("m_KeepOriginalPositionY: 1", clip)
        fall = states["Fall_Running"]
        transition_id = re.search(r"m_Transitions:\n\s+- \{fileID: (-?\d+)\}", fall)[1]
        destination = re.search(r"m_DstState: \{fileID: (-?\d+)\}", self.blocks[transition_id])[1]
        self.assertIn("m_Name: Airborne_Running", self.blocks[destination])
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        self.assertIn('_runningJump = running;', handler)
        self.assertIn('targetAnim != "Jump_Standing" && targetAnim != "Jump_Running"', handler)
        self.assertIn('Mathf.Lerp(1f, 0.8f, intensity)', handler)
        extent = handler.split("public void UpdateStandingJumpExtent")[1].split("private void SetJumpArmWeight")[0]
        self.assertNotIn("if (_runningJump)", extent)
        takeoff = handler.split("public void PlayStandingJump")[1].split("public void UpdateStandingJumpExtent")[0]
        self.assertIn('animator.SetBool(_airMirrorHash, false);', takeoff)

    def test_fall_states_use_imported_falling_loop_and_enter_on_real_drops(self):
        meta = (ASSETS / "Data/Animations/Humanoid/Bundles/Falling.fbx.meta").read_text()
        guid = re.search(r"^guid: (\w+)", meta, re.M)[1]
        # Humanoid, looping, in place: physics owns the fall, the clip never drives the root.
        self.assertIn("animationType: 3", meta)
        for setting in ("loopTime: 1", "loopBlendOrientation: 1", "loopBlendPositionY: 1", "loopBlendPositionXZ: 1"):
            self.assertIn(setting, meta)
        machine = self.blocks["-142685527776795787"]
        states = {field(self.blocks[i], "m_Name"): self.blocks[i]
                  for i in re.findall(r"m_State: \{fileID: (-?\d+)\}", machine)}
        for name in ("Fall", "Fall_Standing", "Fall_Running"):
            with self.subTest(state=name):
                self.assertIn(f"guid: {guid}", field(states[name], "m_Motion"))
        entries = 0
        for name, state in states.items():
            for tid in re.findall(r"- \{fileID: (-?\d+)\}", state.split("m_Transitions:", 1)[1].split("m_StateMachineBehaviours", 1)[0]):
                transition = self.blocks[tid]
                destination = self.blocks[re.search(r"m_DstState: \{fileID: (-?\d+)\}", transition)[1]]
                if not field(destination, "m_Name").startswith("Fall"):
                    continue
                entries += 1
                # Flat-ground jumps land at ~7.6 m/s, so jumps never enter the fall loop;
                # real drops reach it quickly enough for it to be seen.
                threshold = float(re.search(r"m_ConditionEvent: VerticalVelocity\n\s+m_EventTreshold: ([-\d.]+)", transition)[1])
                self.assertEqual(threshold, -10)
                self.assertAlmostEqual(float(field(transition, "m_TransitionDuration")), 0.2)
        self.assertEqual(entries, 5)

    def test_authored_run_jump_has_compact_pose_and_no_root_travel(self):
        clip = (ASSETS / "Data/Animations/Humanoid/Movement/Running Jump Authored.anim").read_text()
        self.assertIn("m_SampleRate: 60", clip)
        self.assertIn("m_LoopBlendPositionXZ: 0", clip)
        curves = clip.split("  m_FloatCurves:")[1].split("  m_PPtrCurves:")[0]

        def values(name):
            curve = next(b for b in curves.split("  - serializedVersion: 2")[1:]
                         if f"attribute: {name}\n" in b)
            return list(map(float, re.findall(r"\n\s+value: ([-\d.eE+]+)", curve)))

        for name in ("RootT.x", "RootT.z"):
            self.assertTrue(all(abs(v) < 1e-6 for v in values(name)))
        for side in ("Left", "Right"):
            self.assertTrue(all(v < -0.35 for v in values(f"{side} Arm Down-Up")))
            self.assertTrue(all(v > 0 for v in values(f"{side} Upper Leg In-Out")))
            self.assertGreater(len(set(values(f"{side} Lower Leg Stretch"))), 3)
        self.assertTrue(all(abs(v) <= 0.21 for v in values("Spine Front-Back")))
        # Retained as an optional authored asset, but no longer used by running jumps.
        self.assertNotIn("guid: 50e2e9db6c1ad644dab299e8690cb753", self.text)

    def test_charge_preview_is_event_free_upper_body_below_actions(self):
        layers = self.blocks["9100000"].split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        names = [re.search(r"m_Name: (.*)", layer)[1] for layer in layers]
        layer = layers[names.index("Heavy Charge")]
        self.assertLess(names.index("Heavy Charge"), names.index("Override"))
        self.assertGreater(names.index("Heavy Charge"), names.index("Equipment Left"))
        self.assertIn("m_DefaultWeight: 0", layer)
        guid = re.search(r"m_Mask: \{fileID: 31900000, guid: (\w+)", layer)[1]
        mask = Path(str(self.meta[guid])[:-5]).read_text()
        raw = bytes.fromhex(re.search(r"m_Mask: ([0-9a-fA-F]+)", mask)[1])
        active = [i // 4 for i in range(0, len(raw), 4) if int.from_bytes(raw[i:i + 4], "little")]
        self.assertEqual(active, [1, 2, 5, 6, 7, 8, 11, 12])
        machine_id = re.search(r"m_StateMachine: \{fileID: (-?\d+)\}", layer)[1]
        state_id = re.search(r"m_State: \{fileID: (-?\d+)\}", self.blocks[machine_id])[1]
        state = self.blocks[state_id]
        self.assertIn("m_TimeParameter: ChargePoseTime", state)
        self.assertIn("m_TimeParameterActive: 1", state)
        self.assertIn("m_Speed: 0", state)
        guid = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", state)[1]
        clip = Path(str(self.meta[guid])[:-5]).read_text()
        self.assertIn("m_Name: Light Attack Charge Preview", clip)
        self.assertIn("m_Events: []", clip)
        self.assertIn("m_LoopBlendPositionY: 0", clip)
        source = (ASSETS / "Data/Animations/Humanoid/Attacks/Melee/OH_Sword_Light_Attack_Right_01.anim").read_text()

        def track(text, name):
            curves = text.split("  m_FloatCurves:")[1].split("  m_PPtrCurves:")[0]
            blocks = re.split(r"^  - (?:serializedVersion: \d+\n    )?curve:\s*\n", curves, flags=re.M)[1:]
            block = next(b for b in blocks if f"attribute: {name}\n" in b)
            return [tuple(map(float, key)) for key in re.findall(r"time: ([-\d.eE+]+)\n\s+value: ([-\d.eE+]+)", block)]

        for name in ("Right Arm Down-Up", "Right Arm Front-Back", "Spine Front-Back"):
            self.assertEqual(track(clip, name), track(source, name), "Preview must use light-attack motion, not a renamed heavy clip.")

    def test_new_block_press_cancels_charge_before_attack_release(self):
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        weapon = source.split('private void HandleWeaponInput(float _delta)')[1].split('private void HandleQuickSlotInput')[0]
        self.assertIn('bool blockPressed = input_LB && !_blockInputHeld;', weapon)
        self.assertIn('_blockInputHeld = input_LB;', weapon)
        cancel = weapon.split('if (blockPressed && block != BlockingHand.None)')[1].split('if (!input_RB)')[0]
        self.assertIn('ResetAttackInput(input_RB);', cancel)
        self.assertIn('playerAttacker.ClearBufferedAttack();', cancel)
        self.assertLess(weapon.index('if (blockPressed'), weapon.index('bool attackReleased'))
        self.assertIn('bool attackHeld = input_RB && !_discardAttackUntilRelease;', weapon)
        reset = source.split('private void ResetAttackInput')[1].split('private void HandleWeaponInput')[0]
        self.assertIn('_attackInputHeld = false;', reset)
        self.assertIn('ClearAttackCharge();', reset)
        disable = source.split('private void OnDisable()')[1].split('public void TickInput')[0]
        self.assertIn('_blockInputHeld = false;', disable)

    def test_dual_guard_parries_before_dual_attack_dispatch(self):
        weapon = method((ASSETS / 'Scripts/Input/InputManager.cs').read_text(), 'HandleWeaponInput')
        self.assertIn('bool parryRequested = attackHeld &&', weapon)
        self.assertLess(weapon.index('TryParryFromGuard();'),weapon.index('if (dual)'))
        dual = weapon.split('if (dual)')[1].split('if (block != BlockingHand.None &&')[0]
        self.assertLess(dual.index('QueueDualAttack();'), dual.index('HandleBufferedAttack();'))
        self.assertNotIn('ClearBufferedAttack()', dual)
        attacker = (ASSETS / 'Scripts/Character/Player/PlayerAttacker.cs').read_text()
        parry = method(attacker, 'TryParryFromGuard')
        self.assertNotIn('IsDualWielding',parry)
        self.assertNotIn('_nextDualLeft',parry)
        self.assertNotIn('_comboStep',parry)

    def test_guarded_attack_press_is_a_consumed_parry_exception(self):
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        weapon = source.split('private void HandleWeaponInput(float _delta)')[1].split('private void HandleQuickSlotInput')[0]
        self.assertIn('attackHeld && !_attackInputHeld && !blockPressed && block != BlockingHand.None', weapon)
        self.assertIn('if (parryRequested) playerAttacker.SetBlockingHand(block);', weapon)
        parry = weapon.split('if (parryRequested)\n')[1].split('if (block != BlockingHand.None &&')[0]
        for statement in ('ResetAttackInput(true);', 'playerAttacker.ClearBufferedAttack();',
                          'input_CriticalAttack = false;', 'playerAttacker.TryParryFromGuard();', 'return;'):
            self.assertIn(statement, parry)
        self.assertLess(weapon.index('flag_Roll = true;'), weapon.index('playerAttacker.TryParryFromGuard();'))
        self.assertLess(weapon.index('playerAttacker.TryParryFromGuard();'), weapon.index('playerAttacker.HandleBufferedAttack();'))
        attacker = (ASSETS / "Scripts/Character/Player/PlayerAttacker.cs").read_text()
        action = attacker.split('public bool TryParryFromGuard()')[1].split('public void SetBlockingHand')[0]
        for gate in ('playerStats.isDead', 'playerManager.isAirborne',
                     '!playerManager.isBlocking', '_animator.GetBool("isInteracting")'):
            self.assertIn(gate, action)
        self.assertIn('playerManager.isBlockingLeftHand && !playerManager.isBlockingRightHand && !playerManager.isBlockingTwoHand', action)
        self.assertIn('left ? "Parry_Parry_Left" : "Parry_Parry_Right"', action)
        self.assertIn('_animator.HasState', action)

    def test_parry_windows_close_on_interruption_and_ignore_old_events(self):
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        play = handler.split('public override void PlayTargetAnimation(')[1].split('public bool IsRightFootPlanted')[0]
        self.assertIn('playerManager.isParrying = false;', play)
        disable = handler.split('private void OnDisable()')[1].split('private void LateUpdate()')[0]
        self.assertIn('playerManager.isParrying = false;', disable)
        events = handler.split('public void EnableIsParrying(AnimationEvent evt)')[1].split('public void EnableIsInvulnerable()')[0]
        self.assertIn('if (!playerManager.isAirborne && OwnsOverrideEvent(evt))', events)
        self.assertIn('if (OwnsOverrideEvent(evt)) playerManager.isParrying = false;', events)
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        self.assertIn('playerAnimatorHandler.UpdateParryState();', manager)

    def test_stamina_has_no_gameplay_resource_cost_or_gate(self):
        gameplay = [ASSETS / "Scripts/Character/CharacterStats.cs", ASSETS / "Scripts/Items/WeaponItem.cs",
                    ASSETS / "Scripts/Input/InputManager.cs"]
        gameplay.extend((ASSETS / "Scripts/Character/Player").glob("*.cs"))
        for path in gameplay:
            text = path.read_text()
            self.assertNotRegex(text, r"stamina_Current|stamina_Max|stamina_Level|TakeStaminaDamage|RestoreStamina|PassiveRegenerateStamina|baseStamina|rollStaminaCost|jumpStaminaCost|landingRollStaminaCost")
        slots = (ASSETS / "Scripts/Character/Player/PlayerWeaponSlotManager.cs").read_text()
        for name in ("DrainStaminaLightAttack", "DrainStaminaHeavyAttack"):
            self.assertRegex(slots, rf"public void {name}\(AnimationEvent evt\)\s*\{{\s*\}}")
        bar = (ASSETS / "Scripts/Interface/StaminaBar.cs").read_text()
        self.assertIn("gameObject.SetActive(false);", bar)
        self.assertNotIn("private void Update()", bar)
        scene = (ASSETS / "Scenes/SampleScene.unity").read_text()
        bars = [b for b in re.split(r"^---", scene, flags=re.M) if "m_Name: Stamina Bar\n" in b]
        self.assertGreater(len(bars), 0)
        for root in bars:
            self.assertIn("m_IsActive: 0", root)

    def test_charge_feedback_does_not_change_attack_input_or_outlive_actions(self):
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        self.assertIn('playerAttacker.HandleRBAction(timer_RB_Input);', source)
        self.assertIn('SetAttackChargeIntent(hand == AttackHand.Right ? weapon : null,', source)
        self.assertIn('ResetAttackInput(input_RB);', source)
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        self.assertIn('!_chargeWeapon.isTwoHand && !_chargeWeapon.isShield', handler)
        self.assertIn('_chargeWeapon == playerInventory.rightWeapon', handler)
        self.assertIn('_chargeWeapon.OH_Heavy_Attack_01 == ChargeAnimationRules.HeavyAttackName', handler)
        self.assertIn('playerManager.isAirborne || playerManager.isBlocking', handler)
        self.assertIn('_chargeReleaseUntil > Time.time && playerAttacker.IsAttacking', handler)
        self.assertIn('_chargeHeldSeconds >= _chargeWeapon.heavyAttackHoldTime', handler)
        self.assertIn('attackState == ChargeAnimationRules.PreviewSourceAttackName ? _chargeSourceTime : 0f', handler)
        play = handler.split('public override void PlayTargetAnimation(')[1].split('public bool IsRightFootPlanted')[0]
        self.assertIn('ClearAttackCharge();', play)
        attacker = (ASSETS / "Scripts/Character/Player/PlayerAttacker.cs").read_text()
        self.assertIn('PrepareChargeRelease(weapon, stateName, _attackBlendIn)', attacker)
        self.assertIn('ClampStartSeconds(Mathf.Max(trimSeconds, chargedStart)', attacker)

    def test_attacks_use_full_body_without_walking_leg_overlay(self):
        layers = self.blocks["9100000"].split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        names = [re.search(r"m_Name: (.*)", layer)[1] for layer in layers]
        self.assertNotIn("Attack Locomotion", names)
        self.assertIn("m_Mask: {fileID: 0}", layers[names.index("Override")])
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        self.assertNotIn('UpdateAttackLocomotion', handler)
        self.assertNotIn('_attackLegsLayer', handler)

    def test_sprint_jump_clip_mirroring_and_timings_are_preserved(self):
        for sid, mirror, transition in (("2314300870610646394", 0, "-1618714644928671698"),
                                        ("4815162342108421338", 1, "8534666611932830681")):
            state = self.blocks[sid]
            self.assertIn("guid: 793092eeacd8b5e44a515bdb2a1ce490", state)
            self.assertIn(f"m_Mirror: {mirror}", state)
            self.assertIn("m_SpeedParameter: JumpSpeed", state)
            self.assertIn("m_ExitTime: 0.37", self.blocks[transition])
            self.assertIn("m_TransitionDuration: 0.15", self.blocks[transition])
            self.assertIn("m_DstState: {fileID: 4815162342108421337}", self.blocks[transition])
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        self.assertIn("_standingJump = true;", handler)
        self.assertIn("_standingJump = false;", handler)  # Ledge/sprint jumps must not inherit a standing jump.
        self.assertIn("JumpAnimationRules.AdvanceStandingPose", handler)

    def test_standing_jump_uses_render_updates_and_unlocked_landing_blend(self):
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        manager = (ASSETS / "Scripts/Character/Player/PlayerManager.cs").read_text()
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        self.assertEqual(manager.count("UpdateStandingJumpPose(delta);"), 1)
        fixed = manager.split("private void FixedUpdate()")[1].split("private void LateUpdate()")[0]
        self.assertNotIn("UpdateStandingJumpPose", fixed)
        landing = handler.split("public void FinishJumpAnimation()")[1].split("public void UpdateStandingJumpPose")[0]
        self.assertIn('PlayTargetAnimation("Empty", false, true,', landing)
        self.assertIn("JumpAnimationRules.LandingPose", handler)
        self.assertIn("FaceActionDirection(horizontalVelocity);", motor)
        self.assertIn("UpdateAirborneAnimation(_verticalSpeed, _landingSoon, groundProximity)", motor)

    def test_adaptive_jump_arm_layer_is_isolated_and_opt_in(self):
        layers = self.blocks["9100000"].split("  m_AnimatorLayers:")[1].split("  - serializedVersion: 5")[1:]
        names = [re.search(r"m_Name: (.*)", layer)[1] for layer in layers]
        layer = layers[names.index("Standing Jump Arms")]
        self.assertGreater(names.index("Standing Jump Arms"), names.index("Override"))
        self.assertIn("m_DefaultWeight: 0", layer)
        guid = re.search(r"m_Mask: \{fileID: 31900000, guid: (\w+)", layer)[1]
        mask = Path(str(self.meta[guid])[:-5]).read_text()
        raw = bytes.fromhex(re.search(r"m_Mask: (\w+)", mask)[1])
        parts = [int.from_bytes(raw[i:i + 4], "little") for i in range(0, len(raw), 4)]
        self.assertEqual([i for i, active in enumerate(parts) if active], [5, 6, 7, 8, 11, 12])
        state = self.blocks["8100000000000601"]
        self.assertIn("m_Speed: 0", state)
        self.assertIn("guid: 55f2fab3c865d68459b414446100f823", state)
        self.assertNotIn("guid: 01d5dddad426edf42a67797ced35d495", state)
        self.assertIn("m_StateMachineBehaviours: []", state)
        handler = (ASSETS / "Scripts/Character/Player/PlayerAnimatorHandler.cs").read_text()
        self.assertIn("OwnsStandingJumpArms()", handler)
        self.assertIn("SetJumpArmWeight(0f)", handler)
        self.assertIn("JumpAnimationRules.JumpArmIntensity", handler)
        motor = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        self.assertIn("if (playerAnimatorHandler.IsStandingJump)", motor)
        self.assertIn("QueryTriggerInteraction.Ignore", motor)

    def test_jump_arm_reference_is_actually_lowered(self):
        # A layer called Low_Arms is not enough: its source must not be another
        # raised jump pose. Check the real neutral-clip humanoid arm curves.
        clip = Path(str(self.meta["55f2fab3c865d68459b414446100f823"])[:-5]).read_text()
        curves = clip.split("  m_FloatCurves:")[1].split("  m_PPtrCurves:")[0]
        for arm in ("Left", "Right"):
            curve = next(b for b in curves.split("  - curve:")[1:] if f"attribute: {arm} Arm Down-Up\n" in b)
            value = float(re.search(r"\n\s+value: ([-\d.eE+]+)", curve)[1])
            self.assertLess(value, -0.4, "Neutral reference must lower the upper arm, not spread it horizontally.")


class WeaponPrefabContracts(unittest.TestCase):
    """Hand and sheath slots mount Object prefabs at identity, so every held weapon must share one layout."""

    HAND = (0.63314587, 0.13314621, -0.13363044, 0.75069386)
    SHIELD = (-0.52339864, 0.49984294, 0.35662672, 0.59078616)

    @staticmethod
    def components(value):
        return tuple(float(v) for v in re.findall(r"[xyzw]: ([-\d.eE+]+)", value))

    @staticmethod
    def pivot_transform(text):
        go = re.search(r"--- !u!1 &(\d+)\nGameObject:(?:(?!\n--- ).)*?m_Name: WeaponPivot\n", text, re.S)[1]
        block = re.search(r"--- !u!4 &\d+\nTransform:(?:(?!\n--- ).)*?m_GameObject: \{fileID: " + go + r"\}(?:(?!\n--- ).)*", text, re.S)[0]
        return re.search(r"m_LocalRotation: (\{.*?\})", block)[1], re.search(r"m_LocalPosition: (\{.*?\})", block)[1]

    def test_every_melee_object_prefab_shares_the_hand_or_shield_pivot(self):
        prefabs = sorted((ASSETS / "Data/Items/Weapons/Melee").glob("*/Object_Weapon_Melee_*.prefab"))
        self.assertGreaterEqual(len(prefabs), 48 + 4)  # forged set + kept lightsabers
        for path in prefabs:
            with self.subTest(prefab=path.name):
                text = path.read_text()
                root = re.search(r"Transform:(?:(?!\n--- ).)*?m_Father: \{fileID: 0\}", text, re.S)[0]
                self.assertIn("m_LocalRotation: {x: 0, y: 0, z: 0, w: 1}", root)
                self.assertIn("m_LocalPosition: {x: 0, y: 0, z: 0}", root)
                rotation, position = self.pivot_transform(text)
                expected = self.SHIELD if path.name.endswith("_Shield.prefab") else self.HAND
                for actual, wanted in zip(self.components(rotation), expected):
                    self.assertAlmostEqual(actual, wanted, places=5)  # Unity re-normalises quaternions
                self.assertEqual(self.components(position), (0.0, 0.0, 0.0))


if __name__ == "__main__":
    unittest.main(verbosity=2)
