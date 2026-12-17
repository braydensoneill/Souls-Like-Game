// Unity MCP method body. Start idle on level ground with a guard-capable loadout.
// Leave physical controls neutral. Two revolutions per pressure, standing then crouched.
// After circle.active clears, read SessionState["circle.result"]. Temp/guard-circle.tsv:
// seconds, band, dt, max foot step (m), max foot turn (deg), horizontal, vertical,
// crouch weight, guarding, base phase, contributing clips. All foot data is root-relative.
var p = UnityEngine.Object.FindFirstObjectByType<BON.PlayerManager>();
if (!Application.isPlaying || !p || p.isAirborne || p.isInteracting || UnityEditor.SessionState.GetBool("circle.active",false)) return "Need idle player";
var a = p.GetComponentInChildren<Animator>();
var rb = p.GetComponent<Rigidbody>();
var origin = rb.position;
var rotation = rb.rotation;
var feet = new [] {a.GetBoneTransform(HumanBodyBones.LeftFoot), a.GetBoneTransform(HumanBodyBones.RightFoot)};
var prev = new Vector3[2];
var lastRot = new Quaternion[2];
var settings = UnityEngine.InputSystem.InputSystem.settings;
var bg = settings.backgroundBehavior;
var focus = settings.editorInputBehaviorInPlayMode;
bool dirty = UnityEditor.EditorUtility.IsDirty(settings);
var pad = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
var log = new System.Text.StringBuilder();
float start = Time.time, last = start;
int frame = -1;
var radii = new float[]{.39f,.52f,1f,.39f,.52f,1f};
var samples = new int[radii.Length];
int jumps = 0;
UnityEditor.EditorApplication.CallbackFunction tick = null;
System.Action finish = delegate {
    UnityEditor.EditorApplication.update -= tick;
    UnityEditor.SessionState.SetBool("circle.active",false);
    if (pad.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
    settings.backgroundBehavior = bg;
    settings.editorInputBehaviorInPlayMode = focus;
    if (!dirty) UnityEditor.EditorUtility.ClearDirty(settings);
    if (rb) {rb.position=origin;rb.rotation=rotation;rb.linearVelocity=Vector3.zero;}
    System.IO.File.WriteAllText("Temp/guard-circle.tsv",log.ToString());
    UnityEditor.SessionState.SetString("circle.result", (jumps==0 && samples.All(n=>n>20) ? "PASS" : "FAIL") +
        " abrupt steps="+jumps+" samples="+string.Join(",",samples.Select(n=>n.ToString()).ToArray()));
};
tick = delegate {
    if (!p || !Application.isPlaying || UnityEditor.EditorApplication.isPaused) {finish();return;}
    if (frame==Time.frameCount) return;
    try {
        float t=Time.time-start, dt=Time.time-last;
        int band=(int)(t/4f);
        if (band>=radii.Length) {finish();return;}
        float angle=t*Mathf.PI;
        var gs = new UnityEngine.InputSystem.LowLevel.GamepadState();
        gs.leftStick = new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*radii[band];
        gs.leftTrigger=1;
        bool low = band>=3;
        if (low) gs=gs.WithButton(UnityEngine.InputSystem.LowLevel.GamepadButton.LeftStick);
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad,gs);
        float step=0, twist=0;
        for(int i=0;i<2;i++) {
            var point=p.transform.InverseTransformPoint(feet[i].position);
            var rot=Quaternion.Inverse(p.transform.rotation)*feet[i].rotation;
            step=Mathf.Max(step,Vector3.Distance(prev[i],point));
            twist=Mathf.Max(twist,Quaternion.Angle(lastRot[i],rot));
            prev[i]=point; lastRot[i]=rot;
        }
        if (dt>0 && frame>=0) {
            var clips=a.GetCurrentAnimatorClipInfo(low ? a.GetLayerIndex("Crouch Locomotion") : 0).Where(c=>c.weight>.01f).Select(c=>c.clip.name+":"+c.weight.ToString("F2")).ToArray();
            if (p.isBlocking && t%4f>.55f && dt<.04f && (a.GetLayerWeight(a.GetLayerIndex("Crouch Locomotion"))>.9f)==low)
            {
                samples[band]++;
                // Allow ordinary swing speed and sampling jitter; skip starts and frame stalls.
                // The original cardinal switches exceeded this bound 20 times over six circles.
                if (step>.035f+dt*11f) jumps++;
            }
            log.AppendLine(string.Join("\t",new object[]{t,band,dt,step,twist,a.GetFloat("Horizontal"),a.GetFloat("Vertical"),a.GetLayerWeight(a.GetLayerIndex("Crouch Locomotion")),p.isBlocking,a.GetCurrentAnimatorStateInfo(0).normalizedTime,string.Join(",",clips)}));
        }
        frame=Time.frameCount; last=Time.time;
    } catch {finish(); throw;}
};
settings.backgroundBehavior=UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
settings.editorInputBehaviorInPlayMode=UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
UnityEditor.SessionState.SetBool("circle.active",true);
UnityEditor.EditorApplication.update+=tick;
return "Recording";