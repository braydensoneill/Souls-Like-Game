# Player melee combat

Keep these rules consistent across equipment, input, animation, movement and damage handling. Left-click / RT attacks. Right-click / LT holds guard only for styles that support it. Pressing attack while already guarding, including dual cross-block, parries once. A parry must not queue a swing or advance the combo or hand. Resume guard after recovery if still held.

| Equipment | Attack movement | Successful block | Parry |
| --- | --- | --- | --- |
| Shield + one-handed melee weapon, either hand | Animation controls travel | No health damage | Yes |
| Two-handed melee weapon, including spears | Animation controls travel | Half damage and stagger | Yes |
| Two one-handed melee weapons | Animation controls travel | Cross-block with both weapons; half damage and stagger | Yes |

- Spears use the same gameplay rules as every other two-handed melee weapon. Only their animations differ. Do not add spear-specific exceptions for equipment, input, movement, attack chaining, blocking, parrying, damage or recovery.
- For dual wield, start right and alternate hands on each started swing. Never advance on a rejected or expired input, hold, or release. Use the swinging hand's weapon and hit window. Reset on equipment change.
- Dual wield uses the same full-body attack layer, facing, root motion, sprint interruption and recovery rules as one hand with a shield. No player-controlled travel during the committed swing.
- One-handed light combos have five increasingly weighty steps. Dual wield uses three linked steps from DualWield_Combo. Keep dual hand alternation independent of the combo index, including across odd-length loops.
- Keep the Unity input asset and generated wrapper synchronized. Check mouse and gamepad bindings, run combat routing and animation tests, and verify all three styles in Unity Play Mode after changes. Test the two-handed style with both a spear and a non-spear weapon.