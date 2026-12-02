using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Reservoir;
using Object=UnityEngine.Object;

public static class HorrorReview
{
    static string PathOf(Transform t){return t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;}
    public static string Inspect()
    {
        var b=new StringBuilder();
        var urp=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        b.AppendLine("URP="+(urp?AssetDatabase.GetAssetPath(urp):"none")+" HDR="+(urp&&urp.supportsHDR));
        b.AppendLine("Fog="+RenderSettings.fog+" "+RenderSettings.fogMode+" density="+RenderSettings.fogDensity+" color="+RenderSettings.fogColor+" ambient="+RenderSettings.ambientLight);
        foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            b.AppendLine("CAM "+PathOf(c.transform)+" position="+c.transform.position+" FOV="+c.fieldOfView+" far="+c.farClipPlane+" pp="+(c.TryGetComponent<UniversalAdditionalCameraData>(out var d)&&d.renderPostProcessing));
        foreach(var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include))
        {
            b.AppendLine("VOLUME "+v.name+" priority="+v.priority+" weight="+v.weight+" profile="+AssetDatabase.GetAssetPath(v.sharedProfile));
            if(v.sharedProfile!=null)foreach(var c in v.sharedProfile.components)b.AppendLine("  "+c.name+" "+EditorJsonUtility.ToJson(c));
        }
        foreach(var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include).OrderBy(l=>l.transform.position.z))
            b.AppendLine("LIGHT "+PathOf(l.transform)+" pos="+l.transform.position+" "+l.type+" power="+l.intensity+" range="+l.range+" color="+l.color+" shadows="+l.shadows+" active="+l.gameObject.activeInHierarchy);
        foreach(var h in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include))
            b.AppendLine("EVENT "+h.name+" "+h.kind+" pos="+h.transform.position+" clip="+(h.cue&&h.cue.clip?h.cue.clip.name:"null"));
        foreach(var e in Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include))
            b.AppendLine("ENEMY "+e.name+" at="+e.transform.position+" active="+e.gameObject.activeInHierarchy);
        foreach(var p in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include))
        {var v=p.velocityOverLifetime;if(v.enabled&& (v.x.mode!=v.y.mode||v.x.mode!=v.z.mode))b.AppendLine("BAD PARTICLES "+PathOf(p.transform)+" "+v.x.mode+"/"+v.y.mode+"/"+v.z.mode);}
        var player=Object.FindAnyObjectByType<ReservoirFirstPersonController>();
        if(player!=null)b.AppendLine("PLAYER "+player.transform.position+" "+(player.GetComponent<BodycamCamera>()?EditorJsonUtility.ToJson(player.GetComponent<BodycamCamera>()):"no bodycam"));
        var flash=Object.FindAnyObjectByType<PlayerFlashlight>();if(flash)b.AppendLine("FLASH "+EditorJsonUtility.ToJson(flash));
        Directory.CreateDirectory("Screenshots/HorrorRealism");File.WriteAllText("Screenshots/HorrorRealism/baseline.txt",b.ToString());
        return b.ToString();
    }
    public static string CaptureBefore()=>Capture("before");
    public static string CaptureAfter()=>Capture("after");
    static string Capture(string prefix)
    {
        var main=Object.FindAnyObjectByType<ReservoirFirstPersonController>().PlayerCamera;
        var go=new GameObject("HorrorReviewCamera"){hideFlags=HideFlags.HideAndDontSave};var cam=go.AddComponent<Camera>();cam.CopyFrom(main);cam.enabled=false;
        var data=go.AddComponent<UniversalAdditionalCameraData>();data.renderPostProcessing=true;data.volumeLayerMask=~0;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var torchGo=new GameObject("ReviewTorch"){hideFlags=HideFlags.HideAndDontSave};torchGo.transform.SetParent(go.transform,false);torchGo.transform.localPosition=new Vector3(.14f,-.13f,.08f);
        var torch=torchGo.AddComponent<Light>();var spec=Object.FindAnyObjectByType<PlayerFlashlight>();torch.type=LightType.Spot;torch.intensity=spec?spec.intensity:5;torch.range=spec?spec.range:22;
        torch.spotAngle=58;torch.innerSpotAngle=22;torch.color=new Color(1,.95f,.86f);torch.shadows=LightShadows.Soft;torch.shadowBias=.035f;torch.shadowNormalBias=.12f;torch.shadowNearPlane=.08f;
        var rt=new RenderTexture(1600,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var image=new Texture2D(1600,900,TextureFormat.RGB24,false);var active=RenderTexture.active;
        var positions=new[]{main.transform.position,new Vector3(0,1.65f,20.6f),new Vector3(0,1.65f,63)};
        var looks=new[]{main.transform.position+main.transform.forward*10,new Vector3(-2,1.55f,34),new Vector3(0,1.5f,78)};
        try
        {
            Directory.CreateDirectory("Screenshots/HorrorRealism");
            for(int i=0;i<positions.Length;i++)
            {
                cam.transform.SetPositionAndRotation(positions[i],Quaternion.LookRotation(looks[i]-positions[i]));cam.targetTexture=rt;
                cam.Render();cam.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1600,900),0,0);image.Apply();
                File.WriteAllBytes("Screenshots/HorrorRealism/"+prefix+"_"+i+".png",image.EncodeToPNG());
            }
            return "Saved three "+prefix+" review frames.";
        }
        finally{RenderTexture.active=active;cam.targetTexture=null;rt.Release();Object.DestroyImmediate(image);Object.DestroyImmediate(rt);Object.DestroyImmediate(go);}
    }
}
