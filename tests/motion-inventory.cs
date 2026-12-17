// Unity MCP method body. Run with the trial map active to identify actual references.
var a = UnityEngine.Object.FindFirstObjectByType<BON.PlayerManager>().GetComponentInChildren<UnityEngine.Animator>();
var live = new System.Collections.Generic.HashSet<UnityEngine.AnimationClip>(a.runtimeAnimatorController.animationClips);
var lines = new System.Collections.Generic.List<string>();
lines.Add("Path\tClip\tReferencedByPlayer\tSeconds\tFPS\tLoop\tRootCurves\tImport\tEvents");
var paths = UnityEditor.AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/") &&
    new [] { ".anim", ".fbx", ".dae", ".blend" }.Contains(System.IO.Path.GetExtension(p).ToLowerInvariant()));
foreach (var path in paths.OrderBy(p => p))
{
    var model = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.ModelImporter;
    foreach (var c in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path).OfType<UnityEngine.AnimationClip>())
    {
        if (c.name.StartsWith("__preview__")) continue;
        var track = string.Join(";", c.events.Select(e => e.functionName + "@" + e.time).ToArray());
        lines.Add(string.Join("\t", new object[] {path,c.name,live.Contains(c),c.length,c.frameRate,c.isLooping,c.hasRootCurves,
            model ? model.animationType.ToString() + "/" + model.animationCompression : "native",track}));
    }
}
System.IO.File.WriteAllLines("Motion/Inventory.tsv", lines.ToArray());
if (a.runtimeAnimatorController.name == "ArcMotion")
{
    var checklist = new System.Collections.Generic.List<string>();
    checklist.Add("# Player clip checklist\n\nChecked = authored in Kestrel, not a visual sign-off. Unchecked = still inherited. References are not proof that a state is reachable.\n");
    foreach (var c in live.OrderBy(c => c.name))
    {
        var path = UnityEditor.AssetDatabase.GetAssetPath(c);
        var authored = path.StartsWith("Assets/MotionPrototype/") && UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<UnityEngine.Avatar>().Any(v => v.isHuman && v.isValid && v.humanDescription.human.Any(h => h.humanName == "Hips" && h.boneName == "Hips"));
        var supplied = path == "Assets/MotionPrototype/DualWield_Combo.fbx";
        checklist.Add("- [" + (authored && !supplied ? "x" : " ") + "] `" + c.name + "`" + (supplied ? " — supplied dual combo (active)" : ""));
    }
    System.IO.File.WriteAllLines("Motion/Kestrel/Checklist.md",checklist.ToArray());
}
return a.runtimeAnimatorController.name + " references " + live.Count + "; inventoried " + (lines.Count-1);