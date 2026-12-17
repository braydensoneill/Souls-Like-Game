// Unity MCP Play Mode: isolated Humanoid samples, not the live character.
if (!UnityEngine.Application.isPlaying) return "Enter Play Mode";
var attacker = UnityEngine.Object.FindFirstObjectByType<BON.PlayerAttacker>();
var map = attacker.GetComponent<Animator>().runtimeAnimatorController as AnimatorOverrideController;
var library = Resources.Load<BON.PlayerComboLibrary>("PlayerCombos");
var chain = Enumerable.Range(0,2*library.dualPairs.Length).Select(i => {
    var row=library.dualPairs[i%library.dualPairs.Length];
    var clip=i%2==0 ? row.right : row.left;
    return map ? map[clip] : clip;
}).ToArray();
if (chain.Length == 0 || chain.Any(c => !c || !c.humanMotion)) return "FAIL: missing dual motions";
var trim = new UnityEditor.SerializedObject(attacker).FindProperty("_attackStartTrim").floatValue;
var serialized = new UnityEditor.SerializedObject(attacker);
float restart = serialized.FindProperty("_dualRestartBlend").floatValue;
float entry = serialized.FindProperty("_attackBlendIn").floatValue;
float windup = serialized.FindProperty("_windupSpeed").floatValue;
var model = UnityEngine.Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Data/Characters/Player/Art_Player.fbx"));
try
{
    var anim = model.GetComponent<Animator>();
    var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
    var bones = new [] {HumanBodyBones.RightHand,HumanBodyBones.LeftHand,HumanBodyBones.Chest}.Select(b => anim.GetBoneTransform(b)).ToArray();
    var report = new System.Text.StringBuilder();
    for (int i=0;i<chain.Length;i++)
    {
        var from = chain[i];
        var to = chain[(i+1)%chain.Length];
        var release = from.events.Single(e => e.functionName == "EnableCombo");
        if (from.events.Single(e => e.functionName == "CloseDamageCollider").time > release.time)
            return "FAIL: link before hit close: " + from.name;
        from.SampleAnimation(model,release.time);
        // Different FBX slices have different root origins. Compare the body pose,
        // not the metres travelled from the start of each independent take.
        var points = bones.Select(b => model.transform.InverseTransformVector(b.position-hips.position)).ToArray();
        var rotations = bones.Select(b => Quaternion.Inverse(model.transform.rotation)*b.rotation).ToArray();
        to.SampleAnimation(model,to.length*trim);
        float gap=0, angle=0;
        for (int j=0;j<bones.Length;j++)
        {
            gap = Mathf.Max(gap,Vector3.Distance(points[j],model.transform.InverseTransformVector(bones[j].position-hips.position)));
            angle = Mathf.Max(angle,Quaternion.Angle(rotations[j],Quaternion.Inverse(model.transform.rotation)*bones[j].rotation));
        }
        if ((i+1)%library.dualPairs.Length==0) {
            float margin=(to.events.Min(e=>e.time)-to.length*trim-1f/to.frameRate)/windup;
            if (restart<=entry || restart>margin) report.Append("FAIL: unsafe restart ");
            report.Append("Blended restart "+restart+"s; unblended gap: ");
        } else if (gap>.035f || angle>10f) report.Append("FAIL: ");
        report.AppendLine(from.name+" -> "+to.name+": "+gap.ToString("F4")+"m, "+angle.ToString("F2")+"deg");
    }
    return report.ToString();
}
finally { UnityEngine.Object.DestroyImmediate(model); }