// Edit Mode Unity MCP method body. Run with the player scene open.
// Output: Temp/player-motions.png. Rows follow the names below, columns 10/35/60/85%.
if (UnityEditor.EditorApplication.isPlaying) return "Use Edit Mode";
var map = UnityEngine.Resources.Load<UnityEngine.AnimatorOverrideController>("DualSwingMotion");
var source = UnityEngine.Object.FindFirstObjectByType<BON.PlayerAnimatorHandler>();
var entries = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<UnityEngine.AnimationClip,UnityEngine.AnimationClip>>();
map.GetOverrides(entries);
string[] examples = {"Idle", "OH_Idle_01", "TH_Idle_01", "Walk Forward", "Core_OH_Run_F_01_rootM", "Sprint Forward", "Crouch_Walk_Forward_Humanoid", "Upright Hop", "Jump", "Land", "Roll", "Pickup"};
var allowed = new System.Collections.Generic.HashSet<string>(new[]{"DW_Right","DW_Left","DW_Right_02","DW_Left_02"});
var holder = new UnityEngine.GameObject("Player pose validation");
holder.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
holder.SetActive(false);
var prior = UnityEngine.RenderTexture.active;
const int w = 240, h = 210;
var rt = UnityEngine.RenderTexture.GetTemporary(w,h,24);
var sheet = new UnityEngine.Texture2D(w*4,h*examples.Length,UnityEngine.TextureFormat.RGB24,false);
var meshes=new System.Collections.Generic.List<UnityEngine.Mesh>();
try
{
    var model = UnityEngine.Object.Instantiate(source.gameObject,holder.transform,false);
    foreach (var script in model.GetComponentsInChildren<UnityEngine.MonoBehaviour>(true)) if (script) script.enabled=false;
    foreach (var body in model.GetComponentsInChildren<UnityEngine.Rigidbody>(true)) body.isKinematic=true;
    var anim = model.GetComponent<UnityEngine.Animator>();
    anim.runtimeAnimatorController=null;
    anim.cullingMode=UnityEngine.AnimatorCullingMode.AlwaysAnimate;
    foreach(var skin in model.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>(true)) skin.updateWhenOffscreen=true;
    anim.fireEvents=false;
    anim.applyRootMotion=false;
    var cameraObject=new UnityEngine.GameObject("Review camera");
    cameraObject.transform.SetParent(holder.transform,false);
    var cam=cameraObject.AddComponent<UnityEngine.Camera>();
    cam.enabled=false;
    cam.targetTexture=rt;
    cam.clearFlags=UnityEngine.CameraClearFlags.SolidColor;
    cam.backgroundColor=new UnityEngine.Color(.14f,.19f,.26f);
    cam.fieldOfView=38;
    cam.farClipPlane=9;
    var light=cameraObject.AddComponent<UnityEngine.Light>();
    light.type=UnityEngine.LightType.Directional;
    light.intensity=1.1f;
    holder.transform.position=new UnityEngine.Vector3(0,150,0);
    holder.SetActive(true);
    anim.Rebind();
    var skins=model.GetComponentsInChildren<UnityEngine.SkinnedMeshRenderer>();
    foreach(var skin in skins){
        var snapshot=new UnityEngine.GameObject("Pose snapshot");
        snapshot.transform.SetParent(skin.transform,false);
        var mesh=new UnityEngine.Mesh();meshes.Add(mesh);
        snapshot.AddComponent<UnityEngine.MeshFilter>().sharedMesh=mesh;
        var renderer=snapshot.AddComponent<UnityEngine.MeshRenderer>();
        renderer.sharedMaterials=skin.sharedMaterials;renderer.enabled=skin.enabled;
        skin.enabled=false;
    }
    var bones=new System.Collections.Generic.List<UnityEngine.Transform>();
    for(int i=0;i<=(int)UnityEngine.HumanBodyBones.RightHand;i++)
    {
        var bone=anim.GetBoneTransform((UnityEngine.HumanBodyBones)i);
        if (bone) bones.Add(bone);
    }
    var reference=new UnityEngine.Quaternion[bones.Count];
    var changed=new System.Collections.Generic.List<string>();
    int measured=0, rendered=0;
    var ranges=new System.Text.StringBuilder();
    foreach(var entry in entries)
    {
        var effective = entry.Value ? entry.Value : entry.Key;
        if (effective != entry.Key && !allowed.Contains(entry.Key.name)) throw new System.Exception("Unexpected override: "+entry.Key.name);
        float difference=0;
        int row=System.Array.IndexOf(examples,entry.Key.name);
        var graph=UnityEngine.Playables.PlayableGraph.Create("Humanoid comparison");
        try {
        graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual);
        var output=UnityEngine.Animations.AnimationPlayableOutput.Create(graph,"Avatar",anim);
        var original=UnityEngine.Animations.AnimationClipPlayable.Create(graph,entry.Key);
        var rebuilt=UnityEngine.Animations.AnimationClipPlayable.Create(graph,effective);
        var mixer=UnityEngine.Animations.AnimationMixerPlayable.Create(graph,2);
        graph.Connect(original,0,mixer,0);graph.Connect(rebuilt,0,mixer,1);
        UnityEngine.Playables.PlayableOutputExtensions.SetSourcePlayable(output,mixer);
        var foot=anim.GetBoneTransform(UnityEngine.HumanBodyBones.LeftFoot);
        var startFoot=UnityEngine.Vector3.zero;
        float travel=0;
        original.SetApplyFootIK(false);rebuilt.SetApplyFootIK(false);
        graph.Play();
        System.Action<UnityEngine.Animations.AnimationClipPlayable,float> sample=delegate(UnityEngine.Animations.AnimationClipPlayable motion,float timeValue){
            bool first=motion.Equals(original);
            UnityEngine.Playables.PlayableExtensions.SetInputWeight(mixer,0,first?1f:0f);
            UnityEngine.Playables.PlayableExtensions.SetInputWeight(mixer,1,first?0f:1f);
            UnityEngine.Playables.PlayableExtensions.SetTime(motion,(double)timeValue);
            graph.Evaluate(0f);
        };
        for(int frame=0;frame<=20;frame++)
        {
            float time=effective.length*frame/20f;
            model.transform.SetLocalPositionAndRotation(UnityEngine.Vector3.zero,UnityEngine.Quaternion.identity);
            sample(original,time);
            for(int i=0;i<bones.Count;i++) reference[i]=bones[i].localRotation;
            model.transform.SetLocalPositionAndRotation(UnityEngine.Vector3.zero,UnityEngine.Quaternion.identity);
            sample(rebuilt,time);
            var point=foot.position-anim.GetBoneTransform(UnityEngine.HumanBodyBones.Hips).position;
            if(frame==0) startFoot=point;
            travel=UnityEngine.Mathf.Max(travel,UnityEngine.Vector3.Distance(startFoot,point));
            for(int i=0;i<bones.Count;i++)
            {
                float delta=UnityEngine.Quaternion.Angle(reference[i],bones[i].localRotation);
                if(float.IsNaN(delta) || float.IsInfinity(bones[i].position.sqrMagnitude) || float.IsNaN(bones[i].position.sqrMagnitude))
                    throw new System.Exception("Invalid pose "+entry.Key.name+" frame "+frame);
                difference=UnityEngine.Mathf.Max(difference,delta);
            }
            if(row>=0 && frame%5==2)
            {
                for(int i=0;i<skins.Length;i++) skins[i].BakeMesh(meshes[i]);
                var target=anim.GetBoneTransform(UnityEngine.HumanBodyBones.Hips).position+UnityEngine.Vector3.up*.1f;
                cam.transform.position=target+new UnityEngine.Vector3(2.6f,.45f,2.8f);
                cam.transform.LookAt(target);
                cam.Render();UnityEngine.RenderTexture.active=rt;
                sheet.ReadPixels(new UnityEngine.Rect(0,0,w,h),w*(frame/5),h*(examples.Length-row-1),false);
                rendered++;
            }
        }
        if(row>=0) ranges.AppendLine(entry.Key.name+" foot excursion="+travel.ToString("F3"));
        } finally {graph.Destroy();}
        if(difference>=.1f) changed.Add(entry.Key.name);
        measured++;
    }
    sheet.Apply();
    System.IO.File.WriteAllBytes(UnityEngine.Application.dataPath+"/../Temp/player-motions.png",UnityEngine.ImageConversion.EncodeToPNG(sheet));
    if(!allowed.SetEquals(changed)) throw new System.Exception("Unexpected differences: "+string.Join(",",changed.ToArray()));
    return "Clips="+measured+" poses="+(measured*21)+" renders="+rendered+" changed="+string.Join(",",changed.ToArray())+"\n"+ranges;
}
finally
{
    UnityEngine.RenderTexture.active=prior;
    UnityEngine.Object.DestroyImmediate(holder);
    foreach(var mesh in meshes)UnityEngine.Object.DestroyImmediate(mesh);
    UnityEngine.RenderTexture.ReleaseTemporary(rt);
    UnityEngine.Object.DestroyImmediate(sheet);
}