// Unity MCP Play Mode method body. Use a clear level path, neutral input and idle player.
var inv=UnityEngine.Object.FindFirstObjectByType<BON.PlayerInventory>();
if (!Application.isPlaying || !inv || UnityEditor.SessionState.GetBool("styles.active",false) || UnityEditor.SessionState.GetBool("swingStyle.active",false) || UnityEditor.SessionState.GetBool("five.active",false)) return "Need idle Play Mode";
var pm=inv.GetComponent<BON.PlayerManager>();
var at=inv.GetComponentInChildren<BON.PlayerAttacker>();
var slots=inv.GetComponentInChildren<BON.PlayerWeaponSlotManager>();
var anim=at.GetComponent<Animator>();
int layer=anim.GetLayerIndex("Override");
var rb=inv.GetComponent<Rigidbody>();
var start=rb.position;
var rotation=rb.rotation;
var oldR=inv.rightWeapon;var oldL=inv.leftWeapon;
bool sheathed=slots.IsSheathed;
var items=new[]{"Iron_Sword","Iron_Shield","Steel_Sword"}.Select(n=>UnityEditor.AssetDatabase.LoadAssetAtPath<BON.WeaponItem>("Assets/Data/Items/Weapons/Melee/"+n+"/Item_Weapon_Melee_"+n+".asset")).ToArray();
if(items.Any(x=>!x)||pm.isAirborne||pm.isInteracting)return "Missing equipment or busy";
var cfg=UnityEngine.InputSystem.InputSystem.settings;
var bg=cfg.backgroundBehavior;var focus=cfg.editorInputBehaviorInPlayMode;
bool dirty=UnityEditor.EditorUtility.IsDirty(cfg);
var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
var mouse=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
var report=new System.Text.StringBuilder();
var times=new System.Text.StringBuilder();
var launch=new System.Text.StringBuilder();
bool capture=UnityEditor.SessionState.GetBool("five.capture",false);
var path="Temp/Five-"+DateTime.Now.ToString("HHmmss");
System.IO.Directory.CreateDirectory(path);
var rt=capture ? RenderTexture.GetTemporary(864,600,24) : null;
var frameImage=capture ? new Texture2D(864,600,TextureFormat.RGB24,false) : null;
int row=-1,frame=-1,count=0,hits=0,shots=0;
float since=0,edge=0,photo=0;
bool held=false,hit=false,bad=false,startedSprint=false,measured=false;
var last="";
var origin=start;
var forward=Vector3.forward;
UnityEditor.EditorApplication.CallbackFunction tick=null;
System.Action finish=delegate {
    UnityEditor.EditorApplication.update-=tick;
    if (frameImage) UnityEngine.Object.DestroyImmediate(frameImage);
    if (rt) RenderTexture.ReleaseTemporary(rt);
    if(pad.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
    if(mouse.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
    cfg.backgroundBehavior=bg;cfg.editorInputBehaviorInPlayMode=focus;
    if(!dirty) UnityEditor.EditorUtility.ClearDirty(cfg);
    if(inv){inv.EquipWeapon(oldR,false);inv.EquipWeapon(oldL,true);slots.SetSheathed(sheathed);}
    if(rb){rb.position=start;rb.rotation=rotation;rb.linearVelocity=Vector3.zero;}
    UnityEditor.SessionState.SetBool("five.active",false);
    UnityEditor.SessionState.SetString("five.result",report.ToString());
    System.IO.File.WriteAllText(path+"/frames.tsv",times.ToString());
    System.IO.File.WriteAllText(path+"/launch.tsv",launch.ToString());
};
tick=delegate {
    if (!pm || !Application.isPlaying || UnityEditor.EditorApplication.isPaused){finish();return;}
    if(frame==Time.frameCount)return;
    frame=Time.frameCount;
    try {
        float now=Time.time;
        if(row<0 || now-since>(row%3==2?6.85f:5.5f)){
            if(row>=0){
                bool ok=!bad && count>=6 && hits==count && (row<3 || startedSprint);
                report.AppendLine((ok?" PASS ":" FAIL ")+"row="+row+" hits="+hits+" sprintEntry="+startedSprint+" invalid="+bad);
            }
            if(++row==6){finish();return;}
            rb.position=start;rb.rotation=rotation;rb.linearVelocity=Vector3.zero;
            inv.EquipWeapon(items[row%3==1?1:0],false);
            inv.EquipWeapon(items[row%3==0?1:row%3==1?0:2],true);
            slots.SetSheathed(false);
            since=now;count=hits=0;bad=startedSprint=held=hit=false;last="";edge=now+.78f;
        }
        float t=now-since;
        bool dual=row%3==2, moving=row>=3;
        if(moving && t<.78f && pm.isSprinting) startedSprint=true;
        float until=dual?5.35f:4.08f;
        if(t<until && now>=edge){held=!held;edge=now+.076f;}
        if(t>=until)held=false;
        var gs=new UnityEngine.InputSystem.LowLevel.GamepadState();
        var ms=new UnityEngine.InputSystem.LowLevel.MouseState();
        if(moving && t>.4f && t<until){gs.leftStick=Vector2.right;gs=gs.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.East);}
        if(moving)gs.rightTrigger=held?1:0;
        else if(held)ms=ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,gs);
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,ms);
        if(at.IsAttacking){
            var info=anim.IsInTransition(layer)?anim.GetNextAnimatorStateInfo(layer):anim.GetCurrentAnimatorStateInfo(layer);
            if(last!=at.lastAttack){
                bool left=dual ? count%2==1 : row%3==1;
                var want=dual ? "DualWield_Attack_"+(1+count%3).ToString("D2")+"_"+(left?"L":"R") : "K_OH_"+(left?"L":"R")+(1+count%5);
                if(at.lastAttack!=want || pm.isUsingLeftHand!=left){bad=true;report.Append("[expected "+want+"]");}
                last=at.lastAttack;count++;hit=measured=false;origin=rb.position;forward=pm.transform.forward;
                report.Append(last+" ");
            }
            if (!at.AttackControlsMovement || pm.isSprinting || !info.IsName("Override."+last)) {bad=true;report.Append("[lock="+at.AttackControlsMovement+" sprint="+pm.isSprinting+" state="+info.shortNameHash+"]");}
            if (count==1) launch.AppendLine(string.Join("\t",new object[]{row,t,info.normalizedTime,anim.IsInTransition(layer),rb.position.x-origin.x,rb.position.z-origin.z,anim.deltaPosition.x,anim.deltaPosition.z,pm.transform.forward.x}));
            var right=slots.rightHandDamageCollider;var leftSlot=slots.leftHandDamageCollider;
            bool r=right && right.GetComponent<Collider>().enabled;
            bool l=leftSlot && leftSlot.GetComponent<Collider>().enabled;
            if(r||l){if(r==l || l!=pm.isUsingLeftHand){bad=true;report.Append("[wrong collider]");}if(!hit){hits++;hit=true;}}
            if(at.CanDodgeCancel && hit && !measured){
                measured=true;
                var delta=rb.position-origin;
                if(Vector3.Dot(delta,forward)<.15f || Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,forward)))>.2f){bad=true;report.Append("[delta="+delta.ToString("F2")+" forward="+forward.ToString("F2")+"]");}
            }
        }
        if(capture && row<3 && t>.52f && t<until+.62f && now>=photo){
            photo=now+.025f;
            times.AppendLine(row+"\t"+shots+"\t"+t+"\t"+last);
            var camera=Camera.main;
            var target=camera.targetTexture;
            var active=RenderTexture.active;
            try {
                camera.targetTexture=rt;
                camera.Render();
                RenderTexture.active=rt;
                frameImage.ReadPixels(new Rect(0,0,864,600),0,0,false);
                System.IO.File.WriteAllBytes(path+"/"+(shots++).ToString("D3")+".jpg",ImageConversion.EncodeToJPG(frameImage,94));
            } finally {camera.targetTexture=target;RenderTexture.active=active;}
        }
    }catch(Exception e){report.AppendLine(e.ToString());finish();throw;}
};
cfg.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
cfg.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
UnityEditor.SessionState.SetBool("five.active",true);
UnityEditor.SessionState.SetString("five.result","running");
UnityEditor.EditorApplication.update+=tick;
return path;