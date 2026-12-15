# Player melee combat

Keep these rules consistent across equipment, input, animation, movement and damage handling. Left-click / RT attacks. Right-click / LT holds guard only for styles that support it. Pressing attack while guarding parries once for styles that support parrying. Dual wield instead lowers the cross-block and starts the next normal alternating swing. Resume guard after recovery if still held.

| Equipment | Attack movement | Successful block | Parry |
| --- | --- | --- | --- |
| Shield + one-handed melee weapon, either hand | Animation controls travel | No health damage | Yes |
| Two-handed melee weapon, including spears | Animation controls travel | Half damage and stagger | Yes |
| Two one-handed melee weapons | Player controls running and sprinting throughout the swing | Cross-block with both weapons; half damage and stagger | No |

- Spears use the same gameplay rules as every other two-handed melee weapon. Only their animations differ. Do not add spear-specific exceptions for equipment, input, movement, attack chaining, blocking, parrying, damage or recovery.
- For dual wield, start right and alternate hands on each started swing. Never advance on a rejected or expired input, hold, or release. Use the swinging hand's weapon and hit window. Reset on equipment change.
- Keep the locomotion root, hips and legs through dual swings and recovery. Blend the attack's spine and chest motion with the arms so the torso follows each swing. Do not apply attack root motion, snap facing, interrupt sprint, or cancel the swing just because the player moves. Preserve other action locks.
- Keep the Unity input asset and generated wrapper synchronized. Check mouse and gamepad bindings, run combat routing and animation tests, and verify all three styles in Unity Play Mode after changes. Test the two-handed style with both a spear and a non-spear weapon.