// Start immediately before verify-styles. One frame per ~1/24 game second, not a fixed-rate simulation.
if (!UnityEngine.Application.isPlaying || !UnityEngine.Camera.main) return "Need Play Mode and MainCamera";
var inv = UnityEngine.Object.FindFirstObjectByType<BON.PlayerInventory>();
var animator = inv.GetComponentInChildren<UnityEngine.Animator>();
var dir = "Motion/Review/" + System.DateTime.Now.ToString("yyyyMMdd-HHmmss");
System.IO.Directory.CreateDirectory(dir);
var trace = new System.Text.StringBuilder();
var start = UnityEngine.Time.realtimeSinceStartup;
float last = -1;
int index = 0;
UnityEditor.EditorApplication.CallbackFunction tick = null;
tick = delegate {
    if (!inv || !UnityEngine.Application.isPlaying || UnityEngine.Time.realtimeSinceStartup - start > 120 ||
        (index > 0 && !inv.IsDualWielding) || index >= 300)
    {
        UnityEditor.EditorApplication.update -= tick;
        System.IO.File.WriteAllText(dir + "/frames.tsv", trace.ToString());
        return;
    }
    if (!inv.IsDualWielding || !UnityEditor.SessionState.GetBool("styles.active", false) || UnityEngine.Time.time-last < .04f) return;
    var camera = UnityEngine.Camera.main;
    if (!camera) return;
    var old = camera.targetTexture;
    var active = UnityEngine.RenderTexture.active;
    var rt = UnityEngine.RenderTexture.GetTemporary(640,360,24);
    var tex = new UnityEngine.Texture2D(640,360,UnityEngine.TextureFormat.RGB24,false);
    try
    {
        last = UnityEngine.Time.time;
        camera.targetTexture = rt;
        camera.Render();
        UnityEngine.RenderTexture.active = rt;
        tex.ReadPixels(new UnityEngine.Rect(0,0,640,360),0,0,false);
        System.IO.File.WriteAllBytes(dir + "/" + index.ToString("D3") + ".jpg", UnityEngine.ImageConversion.EncodeToJPG(tex,90));
        trace.Append(index++).Append('\t').Append(last);
        for (int i=0; i<animator.layerCount; i++)
        {
            if (i>0 && animator.GetLayerWeight(i)<.01f) continue;
            foreach (var c in animator.GetCurrentAnimatorClipInfo(i))
                if (c.weight>.01f) trace.Append('\t').Append(animator.GetLayerName(i)).Append(':').Append(c.clip.name);
        }
        trace.AppendLine();
    }
    catch { UnityEditor.EditorApplication.update -= tick; throw; }
    finally
    {
        camera.targetTexture = old;
        UnityEngine.RenderTexture.active = active;
        UnityEngine.RenderTexture.ReleaseTemporary(rt);
        UnityEngine.Object.DestroyImmediate(tex);
    }
};
UnityEditor.EditorApplication.update += tick;
return dir;