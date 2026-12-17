// Unity MCP, Play Mode. No scripts, equipment, or layer overrides from the live player.
if (!UnityEngine.Application.isPlaying) return "Play Mode required";
var source = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Data/Characters/Player/Art_Player.fbx");
var models = new UnityEngine.GameObject[8];
var booth = new UnityEngine.GameObject("Motion study camera");
var cam = booth.AddComponent<UnityEngine.Camera>();
var light = booth.AddComponent<UnityEngine.Light>();
var old = UnityEngine.RenderTexture.active;
var rt = UnityEngine.RenderTexture.GetTemporary(192,224,24);
var sheet = new UnityEngine.Texture2D(192*8,224*4,UnityEngine.TextureFormat.RGB24,false);
try
{
    cam.enabled = false;
    cam.orthographic = true;
    cam.orthographicSize = 1.1f;
    cam.farClipPlane = 8;
    cam.clearFlags = UnityEngine.CameraClearFlags.SolidColor;
    cam.backgroundColor = new UnityEngine.Color(.16f,.19f,.24f);
    cam.targetTexture = rt;
    light.type = UnityEngine.LightType.Point;
    light.range = 7;
    light.intensity = 3;
    var clip = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.AnimationClip>("Assets/MotionPrototype/DW_Walk.fbx");
    for (int i=0;i<8;i++)
    {
        var origin = new UnityEngine.Vector3(i*12,500,0);
        var model = models[i] = UnityEngine.Object.Instantiate(source);
        var a = model.GetComponent<UnityEngine.Animator>();
        if (!a || !a.isHuman) return "Need source Humanoid";
        a.cullingMode = UnityEngine.AnimatorCullingMode.AlwaysAnimate;
        clip.SampleAnimation(model,clip.length*i/8f);
        model.transform.SetPositionAndRotation(origin,UnityEngine.Quaternion.identity);
        for (int j=0;j<4;j++)
        {
            var center = origin + UnityEngine.Vector3.up*.88f;
            cam.transform.position = center + UnityEngine.Quaternion.Euler(0,new float[]{0,90,180,135}[j],0)*UnityEngine.Vector3.forward*3;
            cam.transform.LookAt(center);
            cam.Render();
            UnityEngine.RenderTexture.active = rt;
            sheet.ReadPixels(new UnityEngine.Rect(0,0,192,224),192*i,224*(3-j),false);
        }
    }
    sheet.Apply(false);
    System.IO.File.WriteAllBytes("Motion/Kestrel/UnityWalk.png",UnityEngine.ImageConversion.EncodeToPNG(sheet));
    return "Captured";
}
finally
{
    cam.targetTexture = null;
    UnityEngine.RenderTexture.active = old;
    UnityEngine.RenderTexture.ReleaseTemporary(rt);
    UnityEngine.Object.DestroyImmediate(sheet);
    UnityEngine.Object.DestroyImmediate(booth);
    foreach (var model in models) if (model) UnityEngine.Object.DestroyImmediate(model);
}