// Unity MCP method body. From the project root in unpaused Play Mode, idle with >20 HP:
// unity-mcp code execute -f tests/verify-styles.cs
// Runs asynchronously. When SessionState key "styles.active" is false, read the summary:
// unity-mcp code execute 'return UnityEditor.SessionState.GetString("styles", "");'
// Contact sheet: Temp/style-sheet.png. Review the trace and poses, not just the peaks.
// Summary key: footMin = lowest foot relative to root / ground; step, rotation and root
// are peak consecutive-frame changes near transitions (root-relative bone position,
// root-relative bone rotation and world root position). skipped = frame gaps.
// sprint = sprinting / sampled dual attack frames during the run; minSpeed = lowest
// speed on those frames. 999 means no minimum sampled. wrongHandFrames counts hit
// window mismatches; parryWindows counts entries; sequence lists state:hand starts.

if (!UnityEditor.EditorApplication.isPlaying || UnityEditor.EditorApplication.isPaused)
    return "Enter unpaused Play Mode first";
if (UnityEditor.SessionState.GetBool("styles.active", false)) return "Already running";

var inv = UnityEngine.Object.FindFirstObjectByType<BON.PlayerInventory>();
if (!inv) return "No player";
var root = inv.transform;
var pm = inv.GetComponent<BON.PlayerManager>();
var stats = inv.GetComponent<BON.PlayerStats>();
var input = inv.GetComponent<BON.InputManager>();
var move = inv.GetComponentInChildren<BON.PlayerLocomotion>();
var at = inv.GetComponentInChildren<BON.PlayerAttacker>();
var slots = inv.GetComponentInChildren<BON.PlayerWeaponSlotManager>();
var handler = inv.GetComponentInChildren<BON.PlayerAnimatorHandler>();
var anim = at.GetComponent<UnityEngine.Animator>();
var rb = inv.GetComponent<UnityEngine.Rigidbody>();
int layer = anim.GetLayerIndex("Override");
int mobile = anim.GetLayerIndex("Mobile Actions");
if (mobile >= 0 && anim.GetLayerWeight(mobile) > .001f) return "Unexpected mobile action overlay";
if (!move || !handler || !stats || !input || !slots || !rb || layer < 0 || !anim.isHuman)
    return "Player not ready";

string[] names = {
    "Iron_Spear", "Iron_Sword", "Iron_Greatsword", "Iron_Sword", "Wooden_Spear",
    "Stone_Spear", "Bronze_Spear", "Steel_Spear", "Elvish_Spear", "Steel_Sword", "Iron_Shield"
};
var items = new BON.WeaponItem[names.Length];
var log = new System.Text.StringBuilder();
for (int i = 0; i < names.Length; i++)
{
    string n = names[i];
    items[i] = UnityEditor.AssetDatabase.LoadAssetAtPath<BON.WeaponItem>(
        "Assets/Data/Items/Weapons/Melee/" + n + "/Item_Weapon_Melee_" + n + ".asset");
    if (!items[i]) log.AppendLine("MISSING " + n);
}

var controller = anim.runtimeAnimatorController;
log.AppendLine("Player controller: " + controller.name);
while (controller is UnityEngine.AnimatorOverrideController)
    controller = ((UnityEngine.AnimatorOverrideController)controller).runtimeAnimatorController;
var ac = controller as UnityEditor.Animations.AnimatorController;
var labels = new System.Collections.Generic.Dictionary<int, string>();
if (ac != null)
{
    var stack = new System.Collections.Generic.Stack<UnityEditor.Animations.AnimatorStateMachine>();
    stack.Push(ac.layers[layer].stateMachine);
    while (stack.Count > 0)
    {
        var machine = stack.Pop();
        foreach (var child in machine.states)
            labels[UnityEngine.Animator.StringToHash(child.state.name)] = child.state.name;
        foreach (var sub in machine.stateMachines) stack.Push(sub.stateMachine);
    }
}
string[] expected = {
    "DualWield_Attack_01_R", "DualWield_Attack_01_L", "DW_Flinch", "SP_Light_01", "SP_Light_02", "SP_Light_03",
    "SP_Heavy", "SP_Parry", "SP_Flinch"
};
foreach (string e in expected) labels[UnityEngine.Animator.StringToHash(e)] = e;
var seen = new System.Collections.Generic.HashSet<string>();
var bones = new UnityEngine.Transform[6];
var ids = new[] {
    UnityEngine.HumanBodyBones.LeftFoot, UnityEngine.HumanBodyBones.RightFoot,
    UnityEngine.HumanBodyBones.Hips, UnityEngine.HumanBodyBones.Chest,
    UnityEngine.HumanBodyBones.LeftHand, UnityEngine.HumanBodyBones.RightHand
};
for (int i = 0; i < ids.Length; i++) bones[i] = anim.GetBoneTransform(ids[i]);
var previous = new UnityEngine.Vector3[6];
var rotations = new UnityEngine.Quaternion[6];

var settings = UnityEngine.InputSystem.InputSystem.settings;
var bg = settings.backgroundBehavior;
var focus = settings.editorInputBehaviorInPlayMode;
bool dirty = UnityEditor.EditorUtility.IsDirty(settings);
var oldR = inv.rightWeapon;
var oldL = inv.leftWeapon;
bool sheathed = slots.IsSheathed;
var origin = rb.position;
var heading = rb.rotation;
var vel = rb.linearVelocity;
var spin = rb.angularVelocity;
float hp = stats.getHealthCurrent();
if (hp <= 20 || stats.isDead || anim.GetBool("isInteracting")) return "Start idle with >20 HP";

UnityEngine.InputSystem.Gamepad pad = null;
UnityEngine.InputSystem.Mouse mouse = null;
UnityEngine.GameObject rig = null;
UnityEngine.Camera cam = null;
UnityEngine.Light key = null;
UnityEngine.Texture2D sheet = null;
UnityEngine.RenderTexture rt = null;
const int W = 320, H = 256, rows = 9, cols = 8;
string[] poses = { "drawn", "windup", "hit", "recovery", "guard", "reaction", "parry", "run" };
var quality = new int[rows, cols];
string path = System.IO.Path.Combine(UnityEngine.Application.dataPath, "../Temp/style-sheet.png");
log.AppendLine("Rows: Iron spear, dual, greatsword, shield, Wooden/Stone/Bronze/Steel/Elvish spear. Each row front then oblique below. Columns: " + string.Join(", ", poses));

int row = -1, phase = -1, frame = -1, presses = 0, chains = 0, runFrames = 0;
int sprints = 0, wrong = 0, parries = 0, gaps = 0;
float start = UnityEngine.Time.time, since = start, edge = start, foot = 999, ground = 999;
float jump = 0, angle = 0, rootJump = 0, lastTime = start, transitionUntil = start;
float guardAt = -1, runMin = 999, measureJumpsFrom = start;
float gripGap = 0;
string lowPose = "";
int gripSamples = 0;
int handoffs = 0;
float worstHandoff = 0f;
var priorHands = new UnityEngine.Vector3[2];
UnityEngine.Transform guardMount = null;
UnityEngine.Quaternion guardRotation = UnityEngine.Quaternion.identity;
float maxGripDrift = 0f;
int reactionSamples = 0;
bool done = false, first = true, wasParry = false, wasAttack = false, wasGuard = false;
bool hit = false, started = false, down = false, queued = false, heavy = false, damaged = false;
string last = "", window = "", jumpAt = "", combo = "", previousAttack = "";
var lastPos = origin;

System.Action<string> trace = delegate(string text)
{
    log.AppendFormat("{0:F3} {1}\n", UnityEngine.Time.time - start, text);
};
System.Action<int, int> shot = delegate(int col, int rank)
{
    if (quality[row, col] >= rank) return;
    var old = UnityEngine.RenderTexture.active;
    try
    {
        key.enabled = true;
        var target = root.position + UnityEngine.Vector3.up * 1.04f;
        for (int view = 0; view < 2; view++)
        {
            var dir = root.TransformDirection(view == 0 ? UnityEngine.Vector3.forward : new UnityEngine.Vector3(.82f, 0, .57f));
            cam.transform.position = target + dir * 4.5f + UnityEngine.Vector3.up * (view == 0 ? .28f : .98f);
            cam.transform.LookAt(target);
            key.transform.rotation = UnityEngine.Quaternion.LookRotation(-dir - UnityEngine.Vector3.up * .8f + root.right * .35f);
            cam.Render();
            UnityEngine.RenderTexture.active = rt;
            sheet.ReadPixels(new UnityEngine.Rect(0, 0, W, H), col * W, (rows * 2 - 1 - row * 2 - view) * H, false);
        }
        quality[row, col] = rank;
        trace("photo " + poses[col] + " " + last + " rank=" + rank);
    }
    finally
    {
        key.enabled = false;
        UnityEngine.RenderTexture.active = old;
    }
};
System.Action<float> health = delegate(float value)
{
    stats.setHealthCurrent(value);
    if (stats.health_Bar) stats.health_Bar.SetCurrentBarValue(value);
};
System.Action restorePosition = delegate
{
    rb.position = origin;
    rb.rotation = heading;
    rb.linearVelocity = vel;
    rb.angularVelocity = spin;
};
System.Action report = delegate
{
    if (row < 0 || row >= rows) return;
    if (row == 0 || row >= 4)
    {
        log.AppendLine("Peak spear flinch palm gap (m)=" + gripGap.ToString("F3") + " samples=" + gripSamples);
        if (gripSamples == 0) log.AppendLine("FAIL: missing spear flinch contact samples");
        if (gripGap > .045f) log.AppendLine("FAIL: detached spear support hand");
    }
    log.AppendLine("Lowest foot at " + lowPose);
    log.AppendFormat("footMin(root/ground m)={0:F3}/{1:F3} transition peak local step={2:F3}m {3} rotation={4:F1}deg root={5:F3}m skipped={6} sprint={7}/{8} minSpeed={9:F2} wrongHandFrames={10} parryWindows={11} sequence={12}\n",
        foot, ground, jump, jumpAt, angle, rootJump, gaps, sprints, runFrames, runMin, wrong, parries, combo);
    if (wrong != 0 || parries != 1 || !damaged || combo.Length == 0)
        log.AppendLine("FAIL: hand, parry, guard or attack coverage on " + names[row]);
    if (row == 1 && (runFrames == 0 || sprints != 0 || !combo.StartsWith("DualWield_Attack_01_R:R " +
        "DualWield_Attack_01_L:L DualWield_Attack_02_R:R DualWield_Attack_03_L:L DualWield_Attack_01_R:R")))
        log.AppendLine("FAIL: dual attack movement lock or alternating hands");
    if (row == 1)
    {
        log.AppendLine("Dual handoffs=" + handoffs + " peak chest-local hand step=" + worstHandoff.ToString("F3") + "m");
        if (handoffs < 3) log.AppendLine("FAIL: missing rapid dual transitions");
    }
    for (int c = 0; c < cols; c++)
        if (quality[row, c] == 0) log.AppendLine("NO POSE " + poses[c]);
};

UnityEditor.EditorApplication.CallbackFunction tick = null;
System.Action<UnityEditor.PlayModeStateChange> play = null;
UnityEditor.AssemblyReloadEvents.AssemblyReloadCallback reload = null;
System.Action<System.Action> safe = delegate(System.Action action)
{
    try { action(); }
    catch (System.Exception err) { log.AppendLine(err.ToString()); }
};
System.Action finish = delegate
{
    if (done) return;
    done = true;
    UnityEditor.EditorApplication.update -= tick;
    UnityEditor.EditorApplication.playModeStateChanged -= play;
    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -= reload;
    safe(report);
    safe(delegate { if (pad != null && pad.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad); });
    safe(delegate { if (mouse != null && mouse.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse); });
    safe(delegate { settings.backgroundBehavior = bg; });
    safe(delegate { settings.editorInputBehaviorInPlayMode = focus; });
    safe(delegate { if (!dirty) UnityEditor.EditorUtility.ClearDirty(settings); });
    safe(delegate { if (stats) health(hp); });
    safe(delegate
    {
        if (inv)
        {
            inv.EquipWeapon(oldR, false);
            inv.EquipWeapon(oldL, true);
            if (slots) slots.SetSheathed(sheathed);
        }
    });
    safe(delegate { if (rb) restorePosition(); });
    safe(delegate
    {
        if (cam) cam.targetTexture = null;
        if (rt) UnityEngine.RenderTexture.ReleaseTemporary(rt);
    });
    safe(delegate { if (rig) UnityEngine.Object.DestroyImmediate(rig); });
    safe(delegate
    {
        if (sheet)
        {
            sheet.Apply(false);
            System.IO.File.WriteAllBytes(path, UnityEngine.ImageConversion.EncodeToPNG(sheet));
        }
    });
    safe(delegate { if (sheet) UnityEngine.Object.DestroyImmediate(sheet); });
    foreach (string e in expected) log.AppendLine(e + (seen.Contains(e) ? " observed" : " NOT OBSERVED"));
    trace("finished");
    UnityEditor.SessionState.SetBool("styles.active", false);
    UnityEditor.SessionState.SetString("styles", log.ToString());
};
play = delegate(UnityEditor.PlayModeStateChange change)
{
    if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode) finish();
};
reload = delegate { finish(); };
System.Action<int> advance = delegate(int next)
{
    phase = next;
    since = UnityEngine.Time.time;
    guardAt = -1;
    down = false;
    started = false;
    hit = false;
    queued = false;
    transitionUntil = since + .22f;
};

tick = delegate
{
    try
    {
        float now = UnityEngine.Time.time;
        if (!inv || !UnityEditor.EditorApplication.isPlaying || now - start >= 58.5f)
        {
            trace("interrupted or time budget");
            finish();
            return;
        }
        if (frame == UnityEngine.Time.frameCount || UnityEditor.EditorApplication.isPaused) return;
        int deltaFrames = UnityEngine.Time.frameCount - frame;
        frame = UnityEngine.Time.frameCount;
        if (phase < 0)
        {
            report();
            row++;
            while (row < rows && (!items[row] || (row == 1 && !items[9]) || (row == 3 && !items[10]))) row++;
            if (row == rows)
            {
                finish();
                return;
            }
            restorePosition();
            measureJumpsFrom = UnityEngine.Time.time + .12f;
            at.ClearBufferedAttack();
            inv.EquipWeapon(items[row], false);
            if (row == 1 || row == 3) inv.EquipWeapon(items[row == 1 ? 9 : 10], true);
            move.SetCombatInputHeld(true);
            slots.SetSheathed(false);
            trace("ROW " + row + " " + names[row] + " actual=" + inv.rightWeapon.name + "/" +
                (inv.leftWeapon ? inv.leftWeapon.name : "-") + " twoHand=" + items[row].isTwoHand +
                " hold=" + items[row].heavyAttackHoldTime);
            first = true;
            wasAttack = wasGuard = wasParry = heavy = damaged = false;
            last = window = jumpAt = combo = previousAttack = "";
            chains = presses = runFrames = sprints = wrong = parries = gaps = 0;
            foot = ground = runMin = 999;
            jump = angle = rootJump = 0;
            gripGap = 0;
            gripSamples = 0;
            advance(0);
        }

        bool dual = row == 1, spear = row == 0 || row >= 4, padFirst = row % 2 == 0 ||
            (row == 1 && UnityEditor.SessionState.GetBool("styles.dualMouseParry", false));
        float dt = now - since;
        int actionLayer = layer;
        bool trans = anim.IsInTransition(actionLayer);
        var info = trans ? anim.GetNextAnimatorStateInfo(actionLayer) : anim.GetCurrentAnimatorStateInfo(actionLayer);
        string state;
        if (!labels.TryGetValue(info.shortNameHash, out state)) state = info.shortNameHash.ToString();
        bool attacking = at.IsAttacking, busy = anim.GetBool("isInteracting"), blocking = pm.isBlocking;
        string hand = pm.isUsingLeftHand ? "L" : "R";
        if (dual && bones[3])
        {
            bool chaining = wasAttack && attacking && state != last && deltaFrames == 1;
            if (chaining) handoffs++;
            for (int i = 0; i < 2; i++)
            {
                var point = bones[3].InverseTransformPoint(bones[4+i].position);
                if (chaining) worstHandoff = UnityEngine.Mathf.Max(worstHandoff, UnityEngine.Vector3.Distance(priorHands[i],point));
                priorHands[i] = point;
            }
        }
        var rc = slots.rightHandDamageCollider ? slots.rightHandDamageCollider.GetComponent<UnityEngine.Collider>() : null;
        var lc = slots.leftHandDamageCollider ? slots.leftHandDamageCollider.GetComponent<UnityEngine.Collider>() : null;
        string open = (rc && rc.enabled && rc.gameObject.activeInHierarchy ? "R" : "") +
                      (lc && lc.enabled && lc.gameObject.activeInHierarchy ? "L" : "");
        if (state != last || attacking != wasAttack || blocking != wasGuard || wasParry != pm.isParrying || open != window)
        {
            transitionUntil = now + .18f;
            trace("state=" + state + " n=" + info.normalizedTime.ToString("F2") + " attack=" + (attacking ? hand : "-") +
                " hit=" + (open == "" ? "-" : open) + " guard=" + blocking + " parry=" + pm.isParrying + " sprint=" + pm.isSprinting);
            if (pm.isParrying && !wasParry) parries++;
            if (attacking && (!wasAttack || previousAttack != at.lastAttack))
            {
                combo += state + ":" + hand + " ";
                previousAttack = at.lastAttack;
                queued = false;
            }
            last = state;
            window = open;
            wasAttack = attacking;
            wasGuard = blocking;
            wasParry = pm.isParrying;
        }
        seen.Add(state);
        if (open != "" && attacking && open != hand) wrong++;

        bool near = trans || now < transitionUntil;
        if (!first && deltaFrames != 1) gaps++;
        // Both samples must follow the artificial teleport's settling interval.
        bool measureJump = !first && deltaFrames == 1 && near && lastTime >= measureJumpsFrom;
        if (measureJump)
            rootJump = UnityEngine.Mathf.Max(rootJump, UnityEngine.Vector3.Distance(root.position, lastPos));
        for (int b = 0; b < bones.Length; b++)
        {
            if (!bones[b]) continue;
            var pos = root.InverseTransformPoint(bones[b].position);
            var rot = UnityEngine.Quaternion.Inverse(root.rotation) * bones[b].rotation;
            if (measureJump)
            {
                float step = UnityEngine.Vector3.Distance(pos, previous[b]);
                if (step > jump)
                {
                    jump = step;
                    jumpAt = ids[b] + " " + state + " dt=" + (now - lastTime).ToString("F3");
                }
                angle = UnityEngine.Mathf.Max(angle, UnityEngine.Quaternion.Angle(rotations[b], rot));
            }
            previous[b] = pos;
            rotations[b] = rot;
            if (b < 2 && !pm.isAirborne && !first)
            {
                foot = UnityEngine.Mathf.Min(foot, bones[b].position.y - root.position.y);
                var probe = bones[b].position;
                probe.y = root.position.y + .55f;
                float best = 999;
                foreach (var ray in UnityEngine.Physics.RaycastAll(probe, UnityEngine.Vector3.down, 1.6f, ~0, UnityEngine.QueryTriggerInteraction.Ignore))
                    if (!ray.collider.transform.IsChildOf(root) && ray.distance < best) best = ray.distance;
                if (best < 999 && bones[b].position.y - probe.y + best < ground)
                {
                    ground = bones[b].position.y - probe.y + best;
                    lowPose = state + " n=" + info.normalizedTime.ToString("F2") + " phase=" + phase;
                }
            }
        }
        lastPos = root.position;
        lastTime = now;
        first = false;

        bool attack = false, guard = false, usePad = padFirst, run = false;
        if (phase == 0)
        {
            // Interrupt the first reach deliberately; the other tiers show settled idle.
            if (dt > (row == 0 ? .16f : .82f) && !busy && !slots.IsSheathed && !blocking)
            {
                shot(0, 1);
                advance(1);
            }
            else if (dt > 1.1f) advance(1);
        }
        else if (phase == 1 || phase == 2)
        {
            bool isHeavy = phase == 2;
            usePad = isHeavy ? !padFirst : (chains % 2 == 0 ? padFirst : !padFirst);
            if (!down && !started && dt < .35f)
            {
                down = true;
                edge = now;
                started = true;
                trace((usePad ? "pad" : "mouse") + (isHeavy ? " heavy" : " light"));
            }
            if (down)
            {
                attack = now == edge || (isHeavy
                    ? input.timer_RB_Input <= items[row].heavyAttackHoldTime + .07f && now - edge < items[row].heavyAttackHoldTime + .5f
                    : now - edge < .055f);
                if (!attack)
                {
                    down = false;
                    trace("release timer=" + input.timer_RB_Input);
                }
            }
            if (attacking)
            {
                if (!isHeavy && chains == 0)
                {
                    if (open != "")
                    {
                        hit = true;
                        shot(2, info.normalizedTime >= .48f ? 2 : 1);
                    }
                    else if (at.CanDodgeCancel || hit) shot(3, info.normalizedTime > .66f ? 2 : 1);
                    else if (info.normalizedTime > .05f) shot(1, info.normalizedTime > .19f ? 2 : 1);
                }
                if (row == 0 && !isHeavy && chains < 2 && !queued && !down && at.CanDodgeCancel && anim.GetBool("canDoCombo"))
                {
                    chains++;
                    queued = true;
                    down = true;
                    edge = now;
                    attack = true;
                    usePad = chains % 2 == 0 ? padFirst : !padFirst;
                    trace("combo tap " + (chains + 1) + " pad=" + usePad);
                }
                if (isHeavy && state == "SP_Heavy") heavy = true;
            }
            // Release is queued at the end of this tick. Do not start guarding
            // before the player has actually processed the heavy release.
            if ((!down && (!isHeavy || heavy) && !busy && !attacking && !at.HasBufferedAttack && now - edge > .32f && dt > .38f) ||
                dt > (isHeavy ? items[row].heavyAttackHoldTime + 2.3f : row == 0 ? 4.3f : 1.95f))
            {
                if (isHeavy) trace("heavy observed=" + heavy);
                advance(row == 0 && !isHeavy ? 2 : 3);
            }
        }
        else if (phase == 3)
        {
            usePad = !padFirst;
            guard = true;
            if (handler.CanBlockHit && !pm.isInvulnerable)
            {
                if (guardAt < 0) guardAt = now;
                if (now - guardAt > .24f)
                {
                    shot(4, 1);
                    if (row == 2)
                    {
                        guardMount = slots.rightHandSlot.currentWeaponModel.transform.parent;
                        guardRotation = guardMount.localRotation;
                        trace("2H guard mount=" + guardMount.name + " rotation=" + guardRotation);
                        if (UnityEngine.Quaternion.Angle(guardRotation, UnityEngine.Quaternion.identity) < 1f)
                            trace("FAIL: missing two-handed guard rotation");
                    }
                    float before = stats.getHealthCurrent();
                    stats.TakeHealthDamage(20, true);
                    float after = stats.getHealthCurrent();
                    trace("guard hp=" + before + "->" + after + " expected loss=" + (row == 3 ? 0 : 10));
                    if (UnityEngine.Mathf.Abs(before - after - (row == 3 ? 0 : 10)) > .01f)
                        trace("FAIL: guard damage " + names[row]);
                    health(before);
                    damaged = true;
                    advance(4);
                }
            }
            else guardAt = -1;
            if (!damaged && dt > 1.1f)
            {
                trace("guard timeout");
                advance(5);
            }
        }
        else if (phase == 4)
        {
            guard = true;
            usePad = !padFirst;
            bool react = state.Contains("Flinch") || state.Contains("React");
            if (row == 2 && guardMount)
            {
                float drift = UnityEngine.Quaternion.Angle(guardRotation, guardMount.localRotation);
                if (drift > .1f && drift > maxGripDrift) trace("2H grip drift=" + drift + " during " + state);
                maxGripDrift = UnityEngine.Mathf.Max(maxGripDrift, drift);
                if (state == "BlockReact") reactionSamples++;
            }
            if (react && info.normalizedTime > .04f) shot(5, info.normalizedTime > .22f ? 2 : 1);
            if (spear && react && !trans && rc && slots.leftHandSlot)
            {
                var offset = slots.leftHandSlot.GetMount(false).position - rc.transform.position;
                gripSamples++;
                gripGap = UnityEngine.Mathf.Max(gripGap, UnityEngine.Vector3.ProjectOnPlane(offset, rc.transform.up).magnitude);
            }
            if ((dt > .22f && handler.CanBlockHit && !react) || dt > 1.35f)
            {
                trace("guard resumed=" + blocking);
                if (row == 2)
                {
                    trace("2H flinch samples=" + reactionSamples + " max mount drift (deg)=" + maxGripDrift);
                    if (reactionSamples == 0 || maxGripDrift > .1f) trace("FAIL: two-handed flinch grip changed");
                }
                if (!blocking) trace("FAIL: guard did not resume " + names[row]);
                advance(5);
            }
        }
        else if (phase == 5)
        {
            guard = true;
            usePad = !padFirst;
            if (!started && handler.CanBlockHit && dt > .1f)
            {
                started = true;
                edge = now;
                trace("guard attack pad=" + usePad);
            }
            if (started)
            {
                attack = now - edge < (dual ? 1.05f : .115f);
                if (dual && (attacking || open != "" || at.HasBufferedAttack)) trace("FAIL: cross-block parry queued a swing");
                if ((pm.isParrying || state.Contains("Parry")) && info.normalizedTime > .05f)
                    shot(6, pm.isParrying && info.normalizedTime > .16f ? 2 : 1);
                if (now - edge > (dual ? 1.18f : .34f) && !busy && !attacking && blocking)
                {
                    trace("post action guard=" + blocking);
                    guard = false;
                    advance(6);
                }
            }
            if (dt > 1.65f)
            {
                trace("guard action timeout");
                guard = attack = false;
                advance(6);
            }
        }
        else if (phase == 6)
        {
            run = true;
            usePad = true;
            float speed = rb.linearVelocity.magnitude;
            if (dt > .21f && speed > .5f && !busy) shot(7, pm.isSprinting ? 2 : 1);
            if (dual && dt > .38f && dt < 4.75f)
            {
                if (now >= edge || presses == 0)
                {
                    down = !down;
                    edge = now + .075f;
                    if (down) presses++;
                }
                attack = down;
                usePad = presses % 2 == 0;
                if (attacking)
                {
                    if (!at.AttackControlsMovement) trace("FAIL: swing lost movement ownership");
                    runFrames++;
                    if (pm.isSprinting) sprints++;
                    runMin = UnityEngine.Mathf.Min(runMin, speed);
                }
            }
            if (dt > (dual ? 4.85f : .53f))
            {
                advance(7);
                run = attack = false;
            }
        }
        else if (phase == 7)
        {
            if (row == 2 && guardMount && UnityEngine.Quaternion.Angle(guardMount.localRotation, UnityEngine.Quaternion.identity) > .1f)
                trace("FAIL: guard rotation persisted after release");
            if ((!busy && !at.HasBufferedAttack && dt > .12f) || dt > 1.5f) advance(-1);
        }

        var gs = new UnityEngine.InputSystem.LowLevel.GamepadState();
        var ms = new UnityEngine.InputSystem.LowLevel.MouseState();
        if (run)
        {
            gs.leftStick = new UnityEngine.Vector2(dual && dt > 1.25f ? -1 : 1, 0);
            gs = gs.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East);
        }
        if (usePad)
        {
            gs.rightTrigger = attack ? 1f : 0f;
            gs.leftTrigger = guard ? 1f : 0f;
        }
        else
        {
            if (attack) ms = ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
            if (guard) ms = ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right);
        }
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, gs);
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, ms);
    }
    catch (System.Exception err)
    {
        log.AppendLine(err.ToString());
        finish();
    }
};

try
{
    UnityEditor.SessionState.SetBool("styles.active", true);
    UnityEditor.SessionState.SetString("styles", "running");
    UnityEditor.EditorApplication.playModeStateChanged += play;
    UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += reload;
    settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
    settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
    pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
    mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();

    rig = new UnityEngine.GameObject("Temporary style camera");
    rig.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
    cam = rig.AddComponent<UnityEngine.Camera>();
    cam.enabled = false;
    cam.fieldOfView = 39;
    cam.nearClipPlane = .08f;
    cam.farClipPlane = 9;
    cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
    cam.backgroundColor = new UnityEngine.Color(.25f, .29f, .34f);
    var lamp = new UnityEngine.GameObject("Temporary key");
    lamp.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
    lamp.transform.SetParent(rig.transform, false);
    key = lamp.AddComponent<UnityEngine.Light>();
    key.enabled = false;
    key.type = UnityEngine.LightType.Directional;
    key.intensity = 1.4f;
    rt = UnityEngine.RenderTexture.GetTemporary(W, H, 24);
    cam.targetTexture = rt;
    sheet = new UnityEngine.Texture2D(W * cols, H * rows * 2, UnityEngine.TextureFormat.RGB24, false);
    sheet.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
    UnityEditor.EditorApplication.update += tick;
    return "started";
}
catch (System.Exception failure)
{
    log.AppendLine(failure.ToString());
    finish();
    return failure.Message;
}