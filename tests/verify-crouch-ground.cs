// Play Mode method body. Start idle on level ground with a guard-capable loadout.
// Read sole.result after sole.active clears. Temp/soles.tsv records phase index,
// phase time, layer weight, visible sole gap, root gap, hip height and blocking.
// Temp/sole-0..8.png: standing, idle, forward, back, left, right, diagonal, guard, exit.
var p = UnityEngine.Object.FindFirstObjectByType<BON.PlayerManager>();
if (!Application.isPlaying || !p || p.isAirborne || p.isInteracting || UnityEditor.SessionState.GetBool("sole.active",false) ||
    UnityEditor.SessionState.GetBool("styles.active",false)) return "Need idle player";
var a = p.GetComponentInChildren<Animator>();
var skin = a.GetComponentsInChildren<SkinnedMeshRenderer>().First(r=>r.name=="Alpha_Surface");
var rb = p.GetComponent<Rigidbody>();
var origin = rb.position;
var rotation = rb.rotation;
var mesh = new Mesh();
var vertices = new System.Collections.Generic.List<Vector3>();
var settings = UnityEngine.InputSystem.InputSystem.settings;
var bg = settings.backgroundBehavior;
var focus = settings.editorInputBehaviorInPlayMode;
bool dirty = UnityEditor.EditorUtility.IsDirty(settings);
var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
var log = new System.Text.StringBuilder();
var moves = new [] { Vector2.zero,Vector2.zero,Vector2.up,Vector2.down,Vector2.left,Vector2.right,new Vector2(.4f,.4f),Vector2.zero,Vector2.zero };
float start=Time.time, last=-1;
int photo=-1;
var counts=new int[moves.Length];
int floating=0, buried=0;
int layer=a.GetLayerIndex("Crouch Locomotion");
UnityEditor.EditorApplication.CallbackFunction tick=null;
System.Action finish=delegate {
    UnityEditor.EditorApplication.update-=tick;
    if(pad.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
    settings.backgroundBehavior=bg;
    settings.editorInputBehaviorInPlayMode=focus;
    if(!dirty) UnityEditor.EditorUtility.ClearDirty(settings);
    if(rb){rb.position=origin;rb.rotation=rotation;rb.linearVelocity=Vector3.zero;}
    UnityEngine.Object.DestroyImmediate(mesh);
    System.IO.File.WriteAllText("Temp/soles.tsv",log.ToString());
    UnityEditor.SessionState.SetString("sole.result",(counts.All(n=>n>=10) && floating==0 && buried==0 ? "PASS" : "FAIL")+" samples above 3cm="+floating+" below -3cm="+buried);
    UnityEditor.SessionState.SetBool("sole.active",false);
};
tick=delegate {
    if(!p || !Application.isPlaying || UnityEditor.EditorApplication.isPaused){finish();return;}
    float t=Time.time-start;
    int i=(int)(t/1.4f);
    if(i>=moves.Length){finish();return;}
    if(t-last<.018f)return;
    last=t;
    try {
        var gs=new UnityEngine.InputSystem.LowLevel.GamepadState();
        if(i>0 && i<8) gs=gs.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftStick);
        gs.leftStick=moves[i];
        gs.leftTrigger=i==7 ? 1 : 0;
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,gs);
        var hit=Physics.RaycastAll(p.transform.position+Vector3.up*.6f,Vector3.down,1.5f,~0,QueryTriggerInteraction.Ignore)
            .Where(h=>!h.transform.IsChildOf(p.transform)).OrderBy(h=>h.distance).First();
        skin.BakeMesh(mesh);
        mesh.GetVertices(vertices);
        var basis=skin.transform.localToWorldMatrix;
        float bottom=float.MaxValue;
        foreach(var v in vertices) bottom=Mathf.Min(bottom,basis.MultiplyPoint3x4(v).y);
        if (i>0 && i<8 && t-i*1.4f>.4f && a.GetLayerWeight(layer)>.99f && (i!=7 || p.isBlocking)) {
            counts[i]++;
            if (bottom-hit.point.y>.03f) floating++;
            if (bottom-hit.point.y<-.03f) buried++;
        } else if ((i==0 || i==8) && a.GetLayerWeight(layer)<.6f) counts[i]++;
        if (photo!=i && t-i*1.4f>.75f) {
            UnityEngine.ScreenCapture.CaptureScreenshot("Temp/sole-"+i+".png");
            photo=i;
        }
        log.AppendLine(string.Join("\t",new object[]{i,t-i*1.4f,a.GetLayerWeight(layer),bottom-hit.point.y,p.transform.position.y-hit.point.y,a.GetBoneTransform(HumanBodyBones.Hips).position.y-hit.point.y,p.isBlocking}));
    }catch{finish();throw;}
};
settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
UnityEditor.SessionState.SetString("sole.result","running");
UnityEditor.SessionState.SetBool("sole.active",true);
UnityEditor.EditorApplication.update+=tick;
return "recording";