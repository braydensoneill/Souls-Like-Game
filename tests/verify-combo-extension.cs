// Unity MCP method body. Use a fresh Play Mode session and inspect SessionState 'comboTest'.
if (!UnityEditor.EditorApplication.isPlaying) return "Enter Play Mode";
var player = UnityEngine.Object.FindFirstObjectByType<BON.PlayerInventory>();
var attacker = player.GetComponentInChildren<BON.PlayerAttacker>();
var animator = attacker.GetComponent<UnityEngine.Animator>();
var field = typeof(BON.PlayerAttacker).GetField("_combos", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
var original = (BON.PlayerComboLibrary)field.GetValue(attacker);
var item = UnityEditor.AssetDatabase.LoadAssetAtPath<BON.WeaponItem>("Assets/Data/Items/Weapons/Melee/Iron_Greatsword/Item_Weapon_Melee_Iron_Greatsword.asset");
if (!item || !original || animator.GetBool("isInteracting")) return "Need an idle player and the built library";
var library = UnityEngine.Object.Instantiate(original);
var seq = System.Array.Find(library.sequences, s => s.itemOpener == item.TH_Sword_Light_Attack_01);
var a = seq.steps[0]; var b = seq.steps[1];
seq.steps = new[]{b,a,b,a,b,a,b};
seq.loop = false;
var log = new System.Text.StringBuilder();
var right = player.rightWeapon; var left = player.leftWeapon;
int count = 0; bool sent = false, finished = false;
float start = UnityEngine.Time.time;
UnityEditor.EditorApplication.CallbackFunction tick = null;
System.Action<string> end = delegate(string status) {
    UnityEditor.EditorApplication.update -= tick;
    if (attacker) field.SetValue(attacker, original);
    if (player) { player.EquipWeapon(right,false); player.EquipWeapon(left,true); }
    UnityEngine.Object.DestroyImmediate(library);
    UnityEditor.SessionState.SetString("comboTest", status+" "+log.ToString());
};
tick = delegate {
    try {
        if (!attacker || UnityEngine.Time.time-start>18f) { end("FAIL timeout"); return; }
        if (finished && !attacker.IsAttacking) { end(count==7 ? "PASS" : "FAIL count"); return; }
        if (count > 0 && !attacker.CanDodgeCancel) sent = false;
        if (sent || finished || (count > 0 && !(attacker.CanDodgeCancel && animator.GetBool("canDoCombo")))) return;
        sent = true;
        if (count == seq.steps.Length) {
            var route = new BON.PlayerComboLibrary.Route(library,item,false);
            if (route.Next(count-1) != -1) { end("FAIL finite sequence wrapped"); return; }
            finished = true;
            return;
        }
        attacker.HandleRBAction(.05f);
        log.Append(attacker.lastAttack+" ");
        if (attacker.lastAttack != seq.steps[count].name) { end("FAIL order"); return; }
        count++;
    } catch(System.Exception ex) { end(ex.ToString()); }
};
player.EquipWeapon(item,false);
field.SetValue(attacker,library);
UnityEditor.SessionState.SetString("comboTest","running");
UnityEditor.EditorApplication.update += tick;
return "started";