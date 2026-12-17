// Unity MCP method body. Start idle on clear level ground with a guard-capable loadout.
var player = UnityEngine.Object.FindFirstObjectByType<BON.PlayerManager>();
if (!Application.isPlaying || !player || player.isInteracting || player.isAirborne ||
    UnityEditor.SessionState.GetBool("styles.active",false) || UnityEditor.SessionState.GetBool("step.active",false)) return "Need idle player";
var a = player.GetComponentInChildren<Animator>();
var rb = player.GetComponent<Rigidbody>();
var start = rb.position;
var rot = rb.rotation;
int layer = a.GetLayerIndex("Override");
var settings = UnityEngine.InputSystem.InputSystem.settings;
var bg = settings.backgroundBehavior;
var focus = settings.editorInputBehaviorInPlayMode;
bool dirty = UnityEditor.EditorUtility.IsDirty(settings);
var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
var keys = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
var axes = new [] {Vector2.zero,Vector2.down*.46f,Vector2.down,Vector2.up,Vector2.right,Vector2.down};
string[] labels = {"idle mouse","walking pad","back mouse","forward pad","right pad","unguarded pad"};
var report = new System.Text.StringBuilder();
int row=0, frame=-1, entries=0, shot=0;
bool seen=false, guarded=false, last=false, wrong=false;
float since=Time.time, turn=0, distance=0;
Vector3 origin=start;
Quaternion facing=rot;
UnityEditor.EditorApplication.CallbackFunction tick=null;
System.Action finish=delegate {
    UnityEditor.EditorApplication.update-=tick;
    if (pad.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
    if (keys.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(keys);
    if (mouse.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
    settings.backgroundBehavior=bg;
    settings.editorInputBehaviorInPlayMode=focus;
    if (!dirty) UnityEditor.EditorUtility.ClearDirty(settings);
    if (rb) {rb.position=start;rb.rotation=rot;rb.linearVelocity=Vector3.zero;}
    UnityEditor.SessionState.SetBool("step.active",false);
    UnityEditor.SessionState.SetString("step.report",report.ToString());
};
tick=delegate {
    if (!player || !Application.isPlaying || UnityEditor.EditorApplication.isPaused) {finish();return;}
    if (frame==Time.frameCount) return;
    frame=Time.frameCount;
    try {
        float t=Time.time-since;
        bool back=row<3, jump=row==5, keyboard=row==0 || row==2;
        bool guard=!jump && t<1.79f;
        bool press=t>=.62f && t<.81f;
        var axis=t>.29f && t<.89f ? axes[row] : Vector2.zero;
        var gs=new UnityEngine.InputSystem.LowLevel.GamepadState();
        var ms=new UnityEngine.InputSystem.LowLevel.MouseState();
        var ks=new System.Collections.Generic.List<UnityEngine.InputSystem.Key>();
        if (keyboard) {
            if (guard) ms=ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right);
            if (press) ks.Add(UnityEngine.InputSystem.Key.Space);
            if (axis.y<0) ks.Add(UnityEngine.InputSystem.Key.S);
        } else {
            gs.leftTrigger=guard ? 1 : 0;
            gs.leftStick=axis;
            if (press) gs=gs.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.South);
        }
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,gs);
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse,ms);
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(keys,new UnityEngine.InputSystem.LowLevel.KeyboardState(ks.ToArray()));
        if (t<.62f) { origin=rb.position; facing=player.transform.rotation; guarded|=player.isBlocking; }
        var state=a.IsInTransition(layer) ? a.GetNextAnimatorStateInfo(layer) : a.GetCurrentAnimatorStateInfo(layer);
        bool step=state.IsName("Override.Backstep"), roll=state.IsName("Override.Roll");
        bool active=jump ? player.isAirborne : back ? step : roll;
        if (active && !last) entries++;
        last=active;
        wrong |= (step && !back) || (roll && (back || jump)) || (!jump && player.isAirborne);
        if (active) {
            seen=true;
            turn=Mathf.Max(turn,Quaternion.Angle(facing,player.transform.rotation));
            distance=Vector3.Dot(rb.position-origin,facing*Vector3.back);
            if (row==0 && shot<6 && state.normalizedTime>=new float[]{.07f,.17f,.28f,.4f,.51f,.66f}[shot]) {
                UnityEngine.ScreenCapture.CaptureScreenshot("Temp/backstep-"+shot+".png");shot++;
            }
        }
        if (t>=1.72f && t<1.79f && !jump && !player.isBlocking) wrong=true;
        if (t<2.14f) return;
        bool pass=seen && !wrong && entries==1 && (jump || guarded) && (!back || (turn<6 && distance>.75f));
        report.AppendLine((pass?"PASS ":"FAIL ")+labels[row]+" count="+entries+" retreat="+distance+" yaw="+turn+" guard="+guarded+" wrong="+wrong);
        row++;
        if (row==axes.Length) {finish();return;}
        rb.position=start;rb.rotation=rot;rb.linearVelocity=Vector3.zero;
        entries=0;seen=guarded=last=wrong=false;turn=distance=0;since=Time.time;
    } catch(System.Exception ex) {report.AppendLine(ex.ToString());finish();throw;}
};
settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
UnityEditor.SessionState.SetBool("step.active",true);
UnityEditor.SessionState.SetString("step.report","running");
UnityEditor.EditorApplication.update+=tick;
return "started";