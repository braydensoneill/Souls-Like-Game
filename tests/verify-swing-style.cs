// Unity MCP CodeDom body. Start grounded, idle, with clear space to sprint.
// unity-mcp code execute -f tests/verify-swing-style.cs
// unity-mcp code execute 'return UnityEditor.SessionState.GetString(\"swingStyle\", \"\");'
const string id = "swingStyle";
try
{
    if (!UnityEditor.EditorApplication.isPlaying || UnityEditor.EditorApplication.isPaused || UnityEngine.Time.timeScale <= 0)
        return "Enter unpaused Play Mode first";
    if (UnityEditor.SessionState.GetBool(id + ".active", false) || UnityEditor.SessionState.GetBool("five.active",false)) return "Already running";
    var inv = UnityEngine.Object.FindFirstObjectByType<BON.PlayerInventory>();
    if (!inv) return "No player";
    var root = inv.transform;
    var pm = inv.GetComponent<BON.PlayerManager>();
    var rb = inv.GetComponent<UnityEngine.Rigidbody>();
    var at = inv.GetComponentInChildren<BON.PlayerAttacker>();
    var slots = inv.GetComponentInChildren<BON.PlayerWeaponSlotManager>();
    var move = inv.GetComponentInChildren<BON.PlayerLocomotion>();
    var anim = at ? at.GetComponent<UnityEngine.Animator>() : null;
    if (!pm || !rb || !slots || !move || !anim || !anim.isHuman || !anim.isActiveAndEnabled ||
        pm.isAirborne || pm.isBlocking || at.IsAttacking || at.HasBufferedAttack || anim.GetBool("isInteracting"))
        return "Player not ready or not idle";
    int layer = anim.GetLayerIndex("Override");
    if (layer < 0 || anim.GetLayerWeight(layer) < .99f) return "Invalid full-body layer";
    // These are isolated presses after recovery, not chains. Only hand parity persists.
    string[] states = { "DualWield_Attack_01_R", "DualWield_Attack_01_L", "DualWield_Attack_01_R", "DualWield_Attack_01_L" };
    foreach (string name in states)
        if (!anim.HasState(layer, UnityEngine.Animator.StringToHash("Override." + name))) return "Missing " + name;
    var hips = anim.GetBoneTransform(UnityEngine.HumanBodyBones.Hips);
    var chest = anim.GetBoneTransform(UnityEngine.HumanBodyBones.Chest);
    var hands = new[] { anim.GetBoneTransform(UnityEngine.HumanBodyBones.RightHand), anim.GetBoneTransform(UnityEngine.HumanBodyBones.LeftHand) };
    var feet = new[] { anim.GetBoneTransform(UnityEngine.HumanBodyBones.RightFoot), anim.GetBoneTransform(UnityEngine.HumanBodyBones.LeftFoot) };
    if (!hips || !chest || !hands[0] || !hands[1] || !feet[0] || !feet[1]) return "Missing humanoid bones";
    const string items = "Assets/Data/Items/Weapons/Melee/";
    var right = UnityEditor.AssetDatabase.LoadAssetAtPath<BON.WeaponItem>(items + "Iron_Sword/Item_Weapon_Melee_Iron_Sword.asset");
    var left = UnityEditor.AssetDatabase.LoadAssetAtPath<BON.WeaponItem>(items + "Steel_Sword/Item_Weapon_Melee_Steel_Sword.asset");
    var oldR = inv.rightWeapon;
    var oldL = inv.leftWeapon;
    if (!right || !left || !oldR || !oldL) return "Missing equipment";
    bool sheathed = slots.IsSheathed;
    var origin = rb.position;
    var heading = rb.rotation;
    var velocity = rb.linearVelocity;
    var spin = rb.angularVelocity;
    var settings = UnityEngine.InputSystem.InputSystem.settings;
    var bg = settings.backgroundBehavior;
    var focus = settings.editorInputBehaviorInPlayMode;
    bool dirty = UnityEditor.EditorUtility.IsDirty(settings);
    UnityEngine.InputSystem.Gamepad pad = null;
    UnityEngine.GameObject rig = null;
    UnityEngine.Camera cam = null;
    UnityEngine.Light lamp = null;
    UnityEngine.Texture2D sheet = null;
    UnityEngine.RenderTexture rt = null;
    const int W = 256, H = 224;
    float[] targets = { .21f, .30f, .39f, .46f, .54f, .62f, .73f };
    string[] columns = { "21", "30", "39", "46", "54", "62", "73", "rec" };
    bool sprintTest = !UnityEditor.SessionState.GetBool("swingStyle.runOnly", false);
    string path = System.IO.Path.Combine(UnityEngine.Application.dataPath, sprintTest ? "../Temp/swing-style.png" : "../Temp/swing-run.png");
    var log = new System.Text.StringBuilder();
    log.AppendLine("Rows: " + string.Join(", ", states) + ". Left half idle, right half " + (sprintTest ? "sprint" : "run") + ". Each: " + string.Join(" ", columns) + " (% then recovery). Blank = missed.");
    log.AppendLine("Times in game seconds; wall = real seconds. Hand paths root-relative, feet world XZ from press. Hit = collider opens, not enemy contact.");
    var shots = new bool[8, 8];
    var clips = new UnityEngine.AnimationClip[4];
    var twists = new System.Collections.Generic.List<UnityEngine.Quaternion>();
    var planted = new UnityEngine.Vector3[2];
    var prevLead = UnityEngine.Vector3.zero;
    var prevOff = prevLead;
    int index = 0, phase = -1, frame = -1, count = 0, sprint = 0, gaps = 0, errors = 0;
    float start = UnityEngine.Time.time, since = start, press = start, prevTime = start, prevN = -1;
    double wallStart = UnityEditor.EditorApplication.timeSinceStartup, pressWall = wallStart, lastWall = -1;
    float range = 0, travel = 0, peak = 0, drift = 0, min = 0, sum = 0, max = 0;
    float outside = -10, inside = 10, lowest = 10, lowestPhase = 0;
    bool done = false, hit = false, recovered = false, started = false, equipped = false;
    string window = "", order = "", label = "";
    System.Action<string> trace = delegate(string text) { log.AppendFormat("{0:F3} {1}\n", UnityEngine.Time.time - start, text); };
    System.Action<string> fail = delegate(string text) { errors++; trace("FAIL " + text); };
    System.Action<int, float> photo = delegate(int col, float normalized)
    {
        int row = index % 4;
        var active = UnityEngine.RenderTexture.active;
        try
        {
            var target = root.position + UnityEngine.Vector3.up * 1.02f;
            var dir = root.TransformDirection(new UnityEngine.Vector3(.55f, .16f, .84f));
            cam.transform.position = target + dir * 4.6f;
            cam.transform.LookAt(target);
            lamp.transform.rotation = UnityEngine.Quaternion.LookRotation(-dir - UnityEngine.Vector3.up * .65f + root.right * .35f);
            lamp.enabled = true;
            cam.Render();
            UnityEngine.RenderTexture.active = rt;
            sheet.ReadPixels(new UnityEngine.Rect(0, 0, W, H), (index / 4 * 8 + col) * W, (3 - row) * H, false);
            shots[index, col] = true;
            trace(columns[col] + "=" + normalized.ToString("F3"));
        }
        finally { UnityEngine.RenderTexture.active = active; lamp.enabled = false; }
    };
    UnityEditor.EditorApplication.CallbackFunction tick = null;
    System.Action<UnityEditor.PlayModeStateChange> play = null;
    UnityEditor.AssemblyReloadEvents.AssemblyReloadCallback reload = null;
    System.Action<System.Action> safe = delegate(System.Action action)
    {
        try { action(); } catch (System.Exception e) { errors++; log.AppendLine(e.ToString()); }
    };
    System.Action finish = delegate
    {
        if (done) return;
        done = true;
        UnityEditor.EditorApplication.update -= tick;
        UnityEditor.EditorApplication.playModeStateChanged -= play;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= reload;
        safe(delegate { if (pad != null && pad.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad); });
        safe(delegate { settings.backgroundBehavior = bg; });
        safe(delegate { settings.editorInputBehaviorInPlayMode = focus; });
        safe(delegate { if (!dirty) UnityEditor.EditorUtility.ClearDirty(settings); });
        safe(delegate { if (equipped && at) at.ClearBufferedAttack(); });
        safe(delegate { if (equipped && move) move.ClearCombatInputHold(); });
        safe(delegate { if (equipped && inv) inv.EquipWeapon(oldR, false); });
        safe(delegate { if (equipped && inv) inv.EquipWeapon(oldL, true); });
        safe(delegate { if (equipped && slots) slots.SetSheathed(sheathed); });
        safe(delegate { if (rb) { rb.position = origin; rb.rotation = heading; rb.linearVelocity = velocity; rb.angularVelocity = spin; } });
        safe(delegate { if (cam) cam.targetTexture = null; });
        safe(delegate { if (rt) UnityEngine.RenderTexture.ReleaseTemporary(rt); });
        safe(delegate { if (rig) UnityEngine.Object.DestroyImmediate(rig); });
        safe(delegate
        {
            if (!sheet) return;
            sheet.Apply(false);
            System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(sheet));
            log.AppendLine(path);
        });
        safe(delegate { if (sheet) UnityEngine.Object.DestroyImmediate(sheet); });
        for (int i = 0; i < 8; i++)
        {
            string missing = "";
            for (int c = 0; c < 8; c++) if (!shots[i, c]) missing += " " + columns[c];
            if (missing != "") fail((i < 4 ? "idle " : "run ") + states[i % 4] + " missed:" + missing);
        }
        if (index != 8 || order != "RLRLRLRL") fail("incomplete sequence or incorrect hits");
        trace("completed=" + index + "/8 hits=" + order + " skippedFrames=" + gaps + " failures=" + errors);
        UnityEditor.SessionState.SetString(id, log.ToString());
        UnityEditor.SessionState.SetBool(id + ".active", false);
        UnityEditor.SessionState.SetBool("swingStyle.runOnly", false);
    };
    play = delegate(UnityEditor.PlayModeStateChange change)
    {
        if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode) { fail("Play Mode exit"); finish(); }
    };
    reload = delegate { fail("assembly reload"); finish(); };
    tick = delegate
    {
        try
        {
            float now = UnityEngine.Time.time;
            double wall = UnityEditor.EditorApplication.timeSinceStartup;
            if (!inv || !anim || !UnityEditor.EditorApplication.isPlaying || UnityEditor.EditorApplication.isPaused ||
                now - start >= 18.5f || wall - wallStart > 60)
            { fail("interrupted or timeout " + label); finish(); return; }
            int nextFrame = UnityEngine.Time.frameCount;
            if (frame == nextFrame || wall <= lastWall) return;
            if (frame >= 0 && nextFrame > frame + 1) gaps += nextFrame - frame - 1;
            frame = nextFrame;
            lastWall = wall;
            if (phase == -1)
            {
                // Leave the alternate pairing in place for a player tick to reset even an existing dual pair.
                if (now - since < .12f) return;
                inv.EquipWeapon(right, false);
                inv.EquipWeapon(left, true);
                move.SetCombatInputHeld(true);
                slots.SetSheathed(false);
                phase = 0;
                since = now;
                return;
            }
            bool run = index >= 4 && index < 8;
            int row = index % 4, lead = row % 2;
            string hand = lead == 0 ? "R" : "L";
            bool transition = anim.IsInTransition(layer);
            var current = anim.GetCurrentAnimatorStateInfo(layer);
            var next = anim.GetNextAnimatorStateInfo(layer);
            bool empty = !transition && current.IsName("Override.Empty");
            var rc = slots.rightHandDamageCollider ? slots.rightHandDamageCollider.GetComponent<UnityEngine.Collider>() : null;
            var lc = slots.leftHandDamageCollider ? slots.leftHandDamageCollider.GetComponent<UnityEngine.Collider>() : null;
            if (!rc || !lc || inv.rightWeapon != right || inv.leftWeapon != left || !inv.IsDualWielding ||
                pm.isAirborne || pm.isBlocking || pm.isParrying || anim.GetLayerWeight(layer) < .99f)
            { fail("invalid equipment, colliders, locomotion or layer"); finish(); return; }
            string open = (rc.enabled && rc.gameObject.activeInHierarchy ? "R" : "") + (lc.enabled && lc.gameObject.activeInHierarchy ? "L" : "");
            if (open != window && open != "")
            {
                order += open;
                trace(string.Format("{0} hit={1} input->hit={2:F3}s wall={3:F3}s", label, open, now - press, wall - pressWall));
                if (phase != 1 || hit || open != hand || !at.AttackControlsMovement) fail("unexpected hit window");
                hit = true;
            }
            window = open;
            var v = rb.linearVelocity;
            v.y = 0;
            float speed = v.magnitude;
            bool down = false;
            if (phase == 2)
            {
                if (now - since > .22f) { finish(); return; }
            }
            else if (phase == 0)
            {
                if (now - since > 2f) { fail("not ready for " + states[row] + " state=" + current.shortNameHash + " speed=" + speed); finish(); return; }
                if (now - since >= (index == 0 ? .75f : index == 4 ? .5f : .08f) && empty && !at.IsAttacking &&
                    !at.HasBufferedAttack && !anim.GetBool("isInteracting") && !slots.IsSheathed &&
                    (run ? pm.isSprinting == sprintTest && speed > .5f : speed < .15f))
                {
                    label = (run ? "run " : "idle ") + states[row];
                    trace(label + " RT down speed=" + speed.ToString("F2"));
                    phase = 1;
                    press = prevTime = now;
                    pressWall = wall;
                    down = true;
                    started = hit = recovered = false;
                    count = sprint = 0;
                    range = travel = peak = drift = sum = max = 0;
                    outside = -10; inside = lowest = 10;
                    min = float.MaxValue;
                    prevN = -1;
                    twists.Clear();
                    twists.Add(UnityEngine.Quaternion.Inverse(hips.rotation) * chest.rotation);
                    prevLead = root.InverseTransformPoint(hands[lead].position);
                    prevOff = root.InverseTransformPoint(hands[1 - lead].position);
                    for (int f = 0; f < 2; f++) planted[f] = feet[f].position;
                }
            }
            else
            {
                down = now - press < .055f;
                if (now - press > 1.95f || (!started && now - press > .65f))
                { fail(label + " missed start or stuck state=" + current.shortNameHash + " last=" + at.lastAttack); finish(); return; }
                string full = "Override." + states[row];
                bool incoming = transition && next.IsName(full);
                bool playing = incoming || current.IsName(full);
                if (at.IsAttacking && (!at.AttackControlsMovement || at.lastAttack != states[row] || pm.isUsingLeftHand != (lead == 1)))
                { fail(label + " invalid attack=" + at.lastAttack + " left=" + pm.isUsingLeftHand); finish(); return; }
                if ((!playing && (!empty || (started && at.IsAttacking))) || (transition && !incoming && !next.IsName("Override.Empty")))
                { fail(label + " invalid state=" + current.shortNameHash + " next=" + next.shortNameHash); finish(); return; }
                if (playing && now > prevTime)
                {
                    float n = incoming ? next.normalizedTime : current.normalizedTime;
                    if (float.IsNaN(n) || float.IsInfinity(n) || n < prevN || n < 0)
                    { fail(label + " invalid normalized time=" + n); finish(); return; }
                    var sources = incoming ? anim.GetNextAnimatorClipInfo(layer) : anim.GetCurrentAnimatorClipInfo(layer);
                    if (sources.Length == 1 && sources[0].clip && sources[0].weight > 0)
                    {
                        var clip = sources[0].clip;
                        if (!started)
                        {
                            trace(label + " clip=" + clip.name + " first=" + n.ToString("F3"));
                            if (!at.AttackControlsMovement) fail("no active full-body attack");
                            if (!run)
                            {
                                for (int k = 0; k < row; k++) if ((clips[k] == clip) != (states[k] == states[row])) fail("wrong opener " + clip.name);
                                clips[row] = clip;
                            }
                            started = true;
                        }
                        if (clips[row] != clip) { fail("clip mismatch " + clip.name); finish(); return; }
                        var twist = UnityEngine.Quaternion.Inverse(hips.rotation) * chest.rotation;
                        foreach (var prior in twists) range = UnityEngine.Mathf.Max(range, UnityEngine.Quaternion.Angle(prior, twist));
                        twists.Add(twist);
                        var a = root.InverseTransformPoint(hands[lead].position);
                        var b = root.InverseTransformPoint(hands[1 - lead].position);
                        if (open == hand)
                        {
                            var box = (UnityEngine.BoxCollider)(lead == 0 ? rc : lc);
                            var tip = root.InverseTransformPoint(box.transform.TransformPoint(box.center + UnityEngine.Vector3.up * box.size.y * .5f));
                            float x = lead == 0 ? tip.x : -tip.x;
                            outside = UnityEngine.Mathf.Max(outside, x);
                            if (outside > .2f) inside = UnityEngine.Mathf.Min(inside, x);
                            if (tip.y < lowest) { lowest = tip.y; lowestPhase = n; }
                        }
                        peak = UnityEngine.Mathf.Max(peak, UnityEngine.Vector3.Distance(a, prevLead) / (now - prevTime));
                        travel += UnityEngine.Vector3.Distance(b, prevOff);
                        prevLead = a;
                        prevOff = b;
                        prevTime = now;
                        prevN = n;
                        count++;
                        if (run)
                        {
                            // Empty owns movement as soon as the recovery crossfade starts.
                            if (pm.isSprinting && (at.IsAttacking || !recovered || !transition || !next.IsName("Override.Empty"))) sprint++;
                            min = UnityEngine.Mathf.Min(min, speed);
                            max = UnityEngine.Mathf.Max(max, speed);
                            sum += speed;
                        }
                        else for (int f = 0; f < 2; f++)
                        {
                            var offset = feet[f].position - planted[f];
                            offset.y = 0;
                            drift = UnityEngine.Mathf.Max(drift, offset.magnitude);
                        }
                        // Only photograph live frames. Never backfill skipped targets with a later pose.
                        for (int c = 0; c < targets.Length; c++)
                            if (!shots[index, c] && n >= targets[c] && n - targets[c] <= .055f) photo(c, n);
                        if (at.CanDodgeCancel) recovered = true;
                        if (!shots[index, 7] && recovered && (n >= .82f || (transition && !incoming))) photo(7, n);
                    }
                    else if (!transition) fail(label + " invalid clip count/weight");
                }
                if (started && empty && !at.IsAttacking)
                {
                    trace(label + " sweep=" + outside.ToString("F2") + " to " + inside.ToString("F2") + " lowest=" + lowest.ToString("F2") + " at " + lowestPhase.ToString("F3"));
                    if (inside > -.2f || lowest < 0f) fail(label + " did not sweep across or went below root");
                    if (!hit || !recovered || open != "") fail(label + " hit=" + hit + " recovery=" + recovered + " open=" + open);
                    if (run && sprint != 0) fail(label + " sprint continued through attack");
                    trace(string.Format("{0} samples={1} chest/hips range={2:F1}deg offhand={3:F3}m peakLead={4:F2}m/s ", label, count, range, travel, peak) +
                        (run ? string.Format("sprint={0}/{1} min/avg/max={2:F2}/{3:F2}/{4:F2}m/s", sprint, count, min, sum / count, max) : "footDrift=" + drift.ToString("F3") + "m"));
                    index++;
                    phase = index == 8 ? 2 : 0;
                    since = now;
                    run = index >= 4 && index < 8;
                    down = false;
                }
            }
            var gs = new UnityEngine.InputSystem.LowLevel.GamepadState();
            if (run)
            {
                gs.leftStick = new UnityEngine.Vector2(index < 6 ? 1 : -1, 0);
                if (sprintTest) gs = gs.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East);
            }
            gs.rightTrigger = down ? 1f : 0f;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, gs);
        }
        catch (System.Exception e) { fail(e.ToString()); finish(); }
    };
    try
    {
        UnityEditor.SessionState.SetBool(id + ".active", true);
        UnityEditor.SessionState.SetString(id, "running");
        UnityEditor.EditorApplication.playModeStateChanged += play;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += reload;
        settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
        settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
        rig = new UnityEngine.GameObject("Swing probe");
        rig.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
        cam = rig.AddComponent<UnityEngine.Camera>();
        cam.enabled = false;
        cam.fieldOfView = 39;
        cam.nearClipPlane = .08f;
        cam.farClipPlane = 9;
        cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
        cam.backgroundColor = new UnityEngine.Color(.25f, .29f, .34f);
        var lightObject = new UnityEngine.GameObject("Swing key");
        lightObject.transform.SetParent(rig.transform, false);
        lightObject.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
        lamp = lightObject.AddComponent<UnityEngine.Light>();
        lamp.enabled = false;
        lamp.type = UnityEngine.LightType.Directional;
        lamp.intensity = 1.4f;
        rt = UnityEngine.RenderTexture.GetTemporary(W, H, 24);
        cam.targetTexture = rt;
        sheet = new UnityEngine.Texture2D(W * 16, H * 4, UnityEngine.TextureFormat.RGB24, false);
        sheet.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
        sheet.SetPixels32(new UnityEngine.Color32[W * 16 * H * 4]);
        equipped = true;
        inv.EquipWeapon(left, false);
        inv.EquipWeapon(right, true);
        UnityEditor.EditorApplication.update += tick;
        return "started: swingStyle";
    }
    catch (System.Exception e) { fail(e.ToString()); finish(); return e.Message; }
}
catch (System.Exception error)
{
    UnityEditor.SessionState.SetString(id, error.ToString());
    return error.Message;
}