# Player melee combat

Keep these rules consistent across equipment, input, animation, movement and damage handling. Left-click / RT attacks. Right-click / LT holds guard only for styles that support it. Pressing attack while guarding parries once instead of attacking or charging.

| Equipment | Attack movement | Successful block | Parry |
| --- | --- | --- | --- |
| Shield + one-handed melee weapon, either hand | Animation controls travel | No health damage | Yes |
| Two-handed melee weapon | Animation controls travel | Half damage and stagger | Yes |
| Two one-handed melee weapons | Player controls travel throughout the swing | No guard; right-click / LT does nothing | No |

- For dual wield, start right and alternate hands on each started swing. Never advance on a rejected or expired input, hold, or release. Use the swinging hand's weapon and hit window. Reset on equipment change.
- Keep locomotion visible beneath dual swings. Do not apply attack root motion, stop movement, or cancel the swing just because the player moves. Preserve other action locks.
- Keep the Unity input asset and generated wrapper synchronized. Check mouse and gamepad bindings, run combat routing and animation tests, and verify all three styles in Unity Play Mode after changes.