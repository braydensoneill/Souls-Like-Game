"""Serialized-asset/source regression checks; not a substitute for Unity Play Mode."""
from pathlib import Path
import math
import re
import unittest

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Assets"
CONTROLLER = ASSETS / "Data/Animations/Controllers and Masks/Controllerss/Humanoid.controller"


class AnimationContracts(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.text = CONTROLLER.read_text()
        cls.blocks = dict(re.findall(r"^--- !u!\d+ &(-?\d+)\n(.*?)(?=^---|\Z)", cls.text, re.M | re.S))
        cls.tree = next(b for b in cls.blocks.values() if "m_Name: Blend Tree\n" in b)
        cls.states = [cls.blocks[i] for i in re.findall(r"m_State: \{fileID: (-?\d+)\}", cls.blocks["-142685527776795787"])]
        cls.attacks = [s for s in cls.states if re.search(r"m_Name: .*_Attack_", s)]
        cls.meta = {re.search(r"^guid: (\w+)", p.read_text(), re.M)[1]: p for p in (ASSETS / "Data/Animations").rglob("*.meta") if re.search(r"^guid: (\w+)", p.read_text(), re.M)}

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

    def test_speed_parameter_only_affects_reachable_melee_states(self):
        self.assertEqual(len(self.attacks), 7)
        self.assertRegex(self.text, r"m_Name: AttackSpeed\n\s+m_Type: 1\n\s+m_DefaultFloat: 1")
        for state in self.states:
            if state in self.attacks:
                self.assertIn("m_SpeedParameterActive: 1", state)
                self.assertIn("m_SpeedParameter: AttackSpeed", state)
            else:
                self.assertNotIn("m_SpeedParameter: AttackSpeed", state)

    def test_attack_trim_hit_cost_close_and_exit_order(self):
        for state in self.attacks:
            guid = re.search(r"m_Motion: \{fileID: 7400000, guid: (\w+)", state)[1]
            clip = Path(str(self.meta[guid])[:-5]).read_text()
            length = float(re.search(r"m_StopTime: ([\d.]+)", clip)[1])
            events = {name: float(t) for t, name in re.findall(r"- time: ([\d.]+)\n\s+functionName: (\w+)", clip)}
            self.assertLess(length * 0.08, min(events.values()))
            self.assertLess(events["OpenDamageCollider"], events["CloseDamageCollider"])
            cost = next(t for name, t in events.items() if name.startswith("DrainStamina"))
            self.assertLess(cost, events["CloseDamageCollider"])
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

    def test_held_combat_prevents_sprint_override(self):
        source = (ASSETS / "Scripts/Character/Player/PlayerLocomotion.cs").read_text()
        self.assertIn("isStrafing => _combatInputHeld ||", source)
        self.assertIn("WantsSprint => !_combatInputHeld", source)
        self.assertIn("if (held || _combatInputHeld)", source)
        self.assertIn("if (isStrafing && !WantsSprint)", source)

    def test_empty_hand_representation_and_block_cleanup(self):
        inventory = (ASSETS / "Scripts/Character/Player/PlayerInventory.cs").read_text()
        self.assertIn("weapon == null || weapon.isUnarmed || weapon == unarmedWeapon", inventory)
        source = (ASSETS / "Scripts/Input/InputManager.cs").read_text()
        self.assertIn("playerAttacker.SetBlockingHand(block);", source)
        self.assertIn("playerAttacker.SetBlockingHand(BlockingHand.None);", source)
        self.assertIn("playerLocomotion.ClearCombatInputHold();", source)


if __name__ == "__main__":
    unittest.main(verbosity=2)