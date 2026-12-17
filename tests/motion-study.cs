// Edit Mode builds the player map. Play Mode verifies automatic startup without injecting clips.
var map = UnityEngine.Resources.Load<UnityEngine.AnimatorOverrideController>("DualSwingMotion");
if (!map) return "Missing baseline override";
var trial = UnityEngine.Application.isPlaying;
const string assetPath = "Assets/Resources/ArcMotion.overrideController";
var arc = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimatorOverrideController>(assetPath);
var entries = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<UnityEngine.AnimationClip,UnityEngine.AnimationClip>>();
map.GetOverrides(entries);
var result = new System.Text.StringBuilder();
foreach (string id in new [] {"DW_Idle", "DW_Walk", "DW_Right", "DW_Left", "DW_Right_02", "DW_Left_02", "Backstep"})
{
    int index = entries.FindIndex(e => e.Key.name == id);
    if (index < 0) return "Missing key: " + id;
    var pair = entries[index];
    var old = pair.Value ? pair.Value : pair.Key;
    string path = "Assets/MotionPrototype/" + id + ".fbx";
    bool loop = id == "DW_Idle" || id == "DW_Walk";
    bool retreat = id == "Backstep";
    if (!trial)
    {
        var importer = (UnityEditor.ModelImporter)UnityEditor.AssetImporter.GetAtPath(path);
        importer.animationType = UnityEditor.ModelImporterAnimationType.Human;
        importer.avatarSetup = UnityEditor.ModelImporterAvatarSetup.CreateFromThisModel;
        importer.animationCompression = UnityEditor.ModelImporterAnimationCompression.Off;
        var clips = importer.defaultClipAnimations;
        if (clips.Length != 1) return "Expected one take: " + id;
        var take = clips[0];
        take.name = id;
        take.loopTime = loop;
        take.lockRootRotation = take.lockRootHeightY = true;
        take.lockRootPositionXZ = !retreat;
        take.keepOriginalOrientation = take.keepOriginalPositionXZ = take.keepOriginalPositionY = true;
        var events = old.events;
        foreach (var ev in events) ev.time /= old.length;
        take.events = events;
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }
    var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>(path);
    var source = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>(path);
    var rig = source.GetComponent<UnityEngine.Animator>();
    if (!rig || !rig.avatar || !rig.avatar.isValid || !rig.avatar.isHuman ||
        source.GetComponentsInChildren<UnityEngine.Renderer>(true).Length != 0 ||
        source.GetComponentsInChildren<UnityEngine.Transform>(true).Any(t => t.name.StartsWith("CTL_")))
        return "Invalid export or leaked authoring controls: " + id;
    var mapping = rig.avatar.humanDescription.human;
    foreach (var joint in new [] {"Hips","Chest","UpperChest","RightHand","LeftHand","RightFoot","LeftFoot"})
        if (!mapping.Any(b => b.humanName == joint && b.boneName == joint)) return "Wrong rig: " + id + " " + joint;
    if (!clip || !clip.humanMotion || clip.name != id || clip.isLooping != loop ||
        UnityEngine.Mathf.Abs(clip.length - (retreat ? .93f : old.length)) > .001f) return "Invalid clip: " + id + " " + clip;
    if (retreat && (clip.averageSpeed.z >= -1f || Mathf.Abs(clip.averageSpeed.x) > .15f))
        return "Invalid retreat motion: " + clip.averageSpeed;
    var previous = old.events;
    var imported = clip.events;
    if (previous.Length != imported.Length || (!loop && !retreat && imported.Length == 0)) return "Event count: " + id;
    for (int i = 0; i < imported.Length; i++)
        if (previous[i].functionName != imported[i].functionName || UnityEngine.Mathf.Abs(previous[i].time-imported[i].time) > .001f)
            return "Event mismatch: " + id + " " + imported[i].functionName + " " + imported[i].time;
    entries[index] = new System.Collections.Generic.KeyValuePair<UnityEngine.AnimationClip,UnityEngine.AnimationClip>(pair.Key,clip);
    result.AppendLine(id + " seconds=" + clip.length + " events=" + imported.Length);
}
if (trial)
{
    var player = UnityEngine.Object.FindFirstObjectByType<BON.PlayerManager>();
    var animator = player.GetComponentInChildren<BON.PlayerAttacker>().GetComponent<UnityEngine.Animator>();
    if (!arc || animator.runtimeAnimatorController != arc) return "ArcMotion is not active";
    foreach (var entry in entries)
        if (arc[entry.Key] != (entry.Value ? entry.Value : entry.Key)) return "Unexpected slot: " + entry.Key.name;
    result.AppendLine("ArcMotion active; all slots verified");
}
else
{
    if (arc && arc.runtimeAnimatorController != map.runtimeAnimatorController) return "Unexpected Arc base controller";
    if (!arc)
    {
        arc = new UnityEngine.AnimatorOverrideController(map.runtimeAnimatorController);
        UnityEditor.AssetDatabase.CreateAsset(arc, assetPath);
    }
    arc.ApplyOverrides(entries);
    UnityEditor.EditorUtility.SetDirty(arc);
    UnityEditor.AssetDatabase.SaveAssetIfDirty(arc);
}
return result.ToString();