using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Reservoir;
using Reservoir.Editor;
using static Reservoir.Editor.SoundSynth;
using Object=UnityEngine.Object;

public static class HorrorRealismPass
{
    const string Root="Assets/_Game/HorrorRealism";
    const string RootName="HorrorRealism";
    static readonly Color TubeColor=new Color(.80f,.86f,.81f);
    static T Add<T>(GameObject go) where T:Component {return go.GetComponent<T>() ?? go.AddComponent<T>();}
    static T Override<T>(VolumeProfile profile) where T:VolumeComponent
    {
        if(!profile.TryGet<T>(out var value)){value=profile.Add<T>(true);AssetDatabase.AddObjectToAsset(value,profile);}
        value.active=true;return value;
    }
    static VolumeProfile Profile(string name)
    {
        var p=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(p,Root+"/"+name+".asset");return p;
    }
    static AudioClip Audio(string name,float[] x,float peak)
    {
        Filter(x,Biquad.HP(65));Reverb(x,.7f,.14f,.6f,.018f);Master(x,peak,.88f);
        int fade=(int)(SR*.005f);for(int i=0;i<fade;i++){float k=.5f-.5f*Mathf.Cos(Mathf.PI*i/fade);x[i]*=k;x[x.Length-1-i]*=k;}
        return SoundSynth.Save(Root+"/Audio",name,x);
    }
    static AudioClip Metal()
    {
        var x=Buf(1.6f);Thump(x,.01f,.5f,82,.045f,.5f);
        Modal(x,.012f,.24f,new[]{178f,363f,745f,1260f},new[]{.16f,.105f,.052f,.026f},new[]{1f,.65f,.3f,.12f},2401);
        Burst(x,.012f,.23f,.006f,Biquad.BP(2200,1),2402);
        Friction(x,.08f,.58f,570,.9f,.11f,2403,75);
        Thump(x,.39f,.13f,103,.032f,.3f);Burst(x,.392f,.12f,.004f,Biquad.BP(1750,1.2f),2404);
        return Audio("building_metal_settle",x,.67f);
    }
    static AudioClip Pressure()
    {
        var x=Buf(2.4f);Friction(x,.02f,1.1f,330,1.6f,.24f,2410,42);Friction(x,.12f,.9f,1410,1.2f,.09f,2411,87);
        Modal(x,.16f,.13f,new[]{198f,471f,1157f},new[]{.18f,.10f,.04f},new[]{1f,.5f,.16f},2412);
        Thump(x,.78f,.20f,120,.055f,.6f);Burst(x,.79f,.12f,.01f,Biquad.BP(1800,.8f),2413);
        Modal(x,.96f,.08f,new[]{350f,780f},new[]{.07f,.025f},new[]{1f,.3f},2414);
        return Audio("building_pipe_pressure",x,.58f);
    }
    static AudioClip Relay()
    {
        var x=Buf(.7f);foreach(var t in new[]{.006f,.038f,.089f})
        {Burst(x,t,.3f*Mathf.Exp(-t*7),.0025f,Biquad.BP(2300,1.2f),2420+(int)(t*1000));Thump(x,t,.12f,210,.013f,.4f);}
        Friction(x,.035f,.16f,350,.9f,.11f,2424,180);
        return Audio("building_relay_contact",x,.43f);
    }
    static AudioClip Drop()
    {
        var x=Buf(.9f);Burst(x,.006f,.5f,.002f,Biquad.BP(3800,1.5f),2430);
        Modal(x,.008f,.07f,new[]{910f,1680f,3230f},new[]{.027f,.012f,.005f},new[]{1f,.34f,.12f},2431);
        Burst(x,.04f,.055f,.018f,Biquad.LP(850),2432,.006f);
        return Audio("building_single_drop",x,.36f);
    }
    static LightFlicker Ballast(Light light)
    {
        var flicker=Add<LightFlicker>(light.gameObject);flicker.minGap=16;flicker.maxGap=41;flicker.dropTo=.64f;
        EditorUtility.SetDirty(flicker);return flicker;
    }
    static void Occlude(AudioSource source,Transform listener)
    {
        if(source==null || source.spatialBlend<.5f)return;
        var o=Add<SpatialAudioOcclusion>(source.gameObject);o.listener=listener;
        var enemy=source.GetComponentInParent<EnemyAI>();o.sourceOwner=enemy!=null?enemy.transform:source.transform;
        o.obstructedCutoff=enemy!=null?950f:1300f;EditorUtility.SetDirty(o);
    }
    static void Dust(Transform root,string name,Vector3 point,Vector3 size)
    {
        var go=new GameObject(name);go.transform.SetParent(root,false);go.transform.position=point;
        var p=go.AddComponent<ParticleSystem>();p.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var m=p.main;m.loop=true;m.playOnAwake=true;m.duration=8;m.startLifetime=new ParticleSystem.MinMaxCurve(6f,10f);
        m.maxParticles=40;m.startSize=new ParticleSystem.MinMaxCurve(.003f,.007f);m.startSpeed=0;
        m.startColor=new Color(.64f,.69f,.63f,.10f);m.simulationSpace=ParticleSystemSimulationSpace.World;
        var e=p.emission;e.rateOverTime=3f;
        var s=p.shape;s.shapeType=ParticleSystemShapeType.Box;s.scale=size;
        var v=p.velocityOverLifetime;v.x=new ParticleSystem.MinMaxCurve(-.02f,.02f);v.y=new ParticleSystem.MinMaxCurve(-.025f,-.012f);v.z=new ParticleSystem.MinMaxCurve(-.015f,.015f);v.enabled=true;
        var color=p.colorOverLifetime;color.enabled=true;var gradient=new Gradient();
        gradient.SetKeys(new[]{new GradientColorKey(new Color(.64f,.69f,.63f),0),new GradientColorKey(new Color(.64f,.69f,.63f),1)},
            new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.15f,.15f),new GradientAlphaKey(.1f,.8f),new GradientAlphaKey(0,1)});color.color=gradient;
        var r=p.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/WeaponFX/M_FX_Smoke.mat");
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
    }
    public static string Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Apply in Edit Mode");
        var scene=SceneManager.GetActiveScene();if(scene.path!="Assets/_Game/Scenes/Level_Reservoir_Final.unity")throw new Exception("Open final level");
        if(GameObject.Find(RootName)!=null)throw new Exception("Horror realism pass already exists; restore the saved scene backup before applying it again.");
        string backup=File.ReadAllText("AgentScripts/HorrorBackup.txt").Trim();
        if(!EditorSceneManager.SaveScene(scene,Path.Combine(backup,"Level_Reservoir_Final.before.unity"),true))throw new Exception("Scene restore point failed");
        int collidersBefore=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Length;
        int enemiesBefore=Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Length;
        foreach(var directory in new[]{"Audio","Profiles"})Directory.CreateDirectory(Root+"/"+directory);AssetDatabase.Refresh();
        var player=Object.FindAnyObjectByType<ReservoirFirstPersonController>();var cam=player.PlayerCamera;
        var root=new GameObject(RootName);var volume=root.AddComponent<Volume>();volume.isGlobal=true;volume.priority=30;volume.weight=1;
        var profile=Profile("HorrorRealismVolume");volume.sharedProfile=profile;
        Override<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
        var grade=Override<ColorAdjustments>(profile);grade.postExposure.Override(.12f);grade.contrast.Override(11f);grade.saturation.Override(-14f);
        var white=Override<WhiteBalance>(profile);white.temperature.Override(-3f);white.tint.Override(1f);
        var vig=Override<Vignette>(profile);vig.color.Override(Color.black);vig.intensity.Override(.24f);vig.smoothness.Override(.55f);vig.rounded.Override(false);
        var lens=Override<LensDistortion>(profile);lens.intensity.Override(.085f);lens.scale.Override(1.025f);lens.xMultiplier.Override(1f);lens.yMultiplier.Override(1f);
        Override<ChromaticAberration>(profile).intensity.Override(.025f);
        var grain=Override<FilmGrain>(profile);grain.type.Override(FilmGrainLookup.Thin1);grain.intensity.Override(.12f);grain.response.Override(.75f);
        var bloom=Override<Bloom>(profile);bloom.threshold.Override(1.15f);bloom.intensity.Override(.18f);bloom.scatter.Override(.5f);
        Override<MotionBlur>(profile).intensity.Override(.055f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.043f;RenderSettings.fogColor=new Color(.008f,.012f,.015f);
        RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(.032f,.039f,.043f);
        RenderSettings.ambientEquatorColor=new Color(.014f,.018f,.021f);RenderSettings.ambientGroundColor=new Color(.007f,.008f,.008f);
        cam.farClipPlane=70;cam.nearClipPlane=.045f;
        var cameraData=Add<UniversalAdditionalCameraData>(cam.gameObject);cameraData.renderPostProcessing=true;cameraData.volumeLayerMask=~0;
        cameraData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var mount=player.GetComponent<BodycamCamera>();if(mount!=null)
        {mount.fieldOfView=82;mount.intensity=.72f;mount.bobHeight=.018f;mount.bobSide=.013f;mount.stepRoll=.72f;mount.turnRoll=.011f;mount.idleDrift=.12f;mount.maxTurnOffset=2.1f;EditorUtility.SetDirty(mount);cam.fieldOfView=82;}
        var flash=player.GetComponent<PlayerFlashlight>();if(flash!=null)
        {flash.intensity=3.6f;flash.range=20f;flash.beamAngle=62;flash.hotSpotAngle=27;flash.beamInertia=2.2f;EditorUtility.SetDirty(flash);}
        var stress=Object.FindObjectsByType<Volume>(FindObjectsInactive.Include).FirstOrDefault(v=>v.name=="BodycamStressVolume");
        if(stress!=null && stress.sharedProfile!=null)
        {
            var copy=Profile("HorrorStress");foreach(var component in stress.sharedProfile.components)
            {var cloned=Object.Instantiate(component);copy.components.Add(cloned);AssetDatabase.AddObjectToAsset(cloned,copy);}
            stress.sharedProfile=copy;stress.priority=40;
            Override<ChromaticAberration>(copy).intensity.Override(.1f);Override<FilmGrain>(copy).intensity.Override(.25f);
            var distorted=Override<LensDistortion>(copy);distorted.intensity.Override(.13f);distorted.scale.Override(1.035f);
            var stressGrade=Override<ColorAdjustments>(copy);stressGrade.saturation.Override(-26);stressGrade.postExposure.Override(.08f);stressGrade.contrast.Override(15f);
            Override<Vignette>(copy).intensity.Override(.4f);EditorUtility.SetDirty(stress);
        }
        var lights=Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
        int lightCount=0;
        foreach(var light in lights)
        {
            if(light.GetComponentInParent<ReservoirFirstPersonController>()!=null)continue;
            if(light.GetComponentInParent<RecoveryPickup>()!=null)
            {
                light.intensity=Mathf.Min(light.intensity,.18f);light.range=Mathf.Min(light.range,1.35f);
                light.color=new Color(.57f,.69f,.61f);EditorUtility.SetDirty(light);continue;
            }
            if(light.name=="Fill"){light.intensity*=.18f;light.range*=.8f;}
            else if(light.name=="FacilityLight")
            {
                light.intensity*=.72f;light.range*=.96f;light.shadowBias=.025f;light.shadowNormalBias=.12f;
                if(light.color.b>light.color.r*.6f)light.color=Color.Lerp(light.color,TubeColor,.65f);
                Ballast(light);
            }
            else if(light.name=="PracticalLight")
            {light.shadows=LightShadows.Soft;light.shadowBias=.035f;light.shadowNormalBias=.12f;light.intensity*=.85f;}
            else if(light.name=="WorkFloodlight")light.intensity*=.65f;
            EditorUtility.SetDirty(light);lightCount++;
        }
        foreach(var f in Object.FindObjectsByType<LightFlicker>(FindObjectsInactive.Include)){f.minGap=16;f.maxGap=41;f.dropTo=.64f;EditorUtility.SetDirty(f);}
        foreach(var pickup in Object.FindObjectsByType<PickupVisual>(FindObjectsInactive.Include))
        {
            var s=new SerializedObject(pickup);s.FindProperty("bobHeight").floatValue=0;s.FindProperty("rotationSpeed").floatValue=0;
            s.FindProperty("pulseAmount").floatValue=.06f;s.ApplyModifiedProperties();
        }
        int smokeFixed=0;
        foreach(var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Include))
        {
            var v=ps.velocityOverLifetime;
            if(!v.enabled || (v.x.mode==v.y.mode && v.x.mode==v.z.mode))continue;
            if(v.y.mode!=ParticleSystemCurveMode.TwoConstants)throw new Exception("Unexpected particle curve mode");
            v.enabled=false;var x=v.x;var z=v.z;v.x=new ParticleSystem.MinMaxCurve(x.constant,x.constant);v.z=new ParticleSystem.MinMaxCurve(z.constant,z.constant);v.enabled=true;
            EditorUtility.SetDirty(ps);smokeFixed++;
        }
        var metal=Metal();var pressure=Pressure();var relay=Relay();var drop=Drop();
        var dread=root.AddComponent<BasementDread>();dread.player=player.transform;dread.health=player.GetComponent<PlayerHealth>();dread.foley=player.GetComponent<PlayerFoley>();
        var beats=new List<BasementDread.Beat>();
        var labels=new[]{"Entry_PipeBehind","Reservoir_Pressure","Control_Relay","West_DuctSettle","East_Leak","Corridor_PowerDip"};
        var points=new[]{new Vector3(0,0,12),new Vector3(0,0,21.5f),new Vector3(0,0,48),new Vector3(-12,0,49),new Vector3(13,0,49),new Vector3(0,0,65)};
        var sources=new[]{new Vector3(-3.3f,2.4f,10),new Vector3(6,2.8f,27),new Vector3(-3.3f,2.1f,52),new Vector3(-22,2.7f,50),new Vector3(22,2.6f,47),new Vector3(-1.8f,2.6f,62)};
        var clips=new[]{metal,pressure,relay,metal,drop,relay};
        for(int i=0;i<labels.Length;i++)
        {
            var go=new GameObject(labels[i]);go.transform.SetParent(root.transform,false);go.transform.position=sources[i];
            var audio=go.AddComponent<AudioSource>();audio.playOnAwake=false;audio.loop=false;audio.spatialBlend=1;audio.dopplerLevel=0;
            audio.minDistance=1.4f;audio.maxDistance=24;audio.rolloffMode=AudioRolloffMode.Logarithmic;audio.reverbZoneMix=.32f;audio.volume=.38f;
            var nearLamp=lights.Where(l=>l.name=="FacilityLight").OrderBy(l=>(l.transform.position-sources[i]).sqrMagnitude).FirstOrDefault();
            beats.Add(new BasementDread.Beat{label=labels[i],listenerPoint=points[i],radius=i==1?4.5f:3.3f,delay=i==0?1.1f:.65f,source=audio,clip=clips[i],gain=i==4?.3f:.38f,lamp=i==5&&nearLamp?Ballast(nearLamp):null,lampDip=.24f});
        }
        dread.beats=beats.ToArray();
        foreach(var source in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
        {
            if(source.GetComponentInParent<ReservoirFirstPersonController>()!=null)continue;
            Occlude(source,cam.transform);
            if(source.name.Contains("Ventilation"))source.volume=Mathf.Min(source.volume,.19f);
            if(source.name.Contains("ElectricalHum"))source.volume=Mathf.Min(source.volume,.14f);
        }
        foreach(var voice in Object.FindObjectsByType<EnemyVoice>(FindObjectsInactive.Include))
        {voice.idleGap=new Vector2(10f,22f);if(voice.voice!=null)voice.voice.maxDistance=19;EditorUtility.SetDirty(voice);}
        foreach(var evt in Object.FindObjectsByType<HorrorEventTrigger>(FindObjectsInactive.Include))
        {
            if(evt.kind==HorrorEventKind.EnemyDiscovery && evt.cue!=null)
            {evt.cue.clip=pressure;if(evt.cue.source!=null){evt.cue.source.volume=.22f;evt.cue.source.spatialBlend=1;}EditorUtility.SetDirty(evt.cue);}
        }
        Dust(root.transform,"Dust_InLamp",new Vector3(0,2.6f,9),new Vector3(3,.7f,5));
        Dust(root.transform,"Dust_Control",new Vector3(-3,2.5f,48),new Vector3(3,.6f,4));
        Dust(root.transform,"Dust_Corridor",new Vector3(0,2.4f,66),new Vector3(1.8f,.6f,4));
        if(Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Length!=collidersBefore ||
           Object.FindObjectsByType<EnemyAI>(FindObjectsInactive.Include).Length!=enemiesBefore)throw new Exception("Gameplay geometry or resident count changed unexpectedly");
        var pistol=Object.FindAnyObjectByType<PistolViewModel>();
        if(pistol==null || !pistol.eventClips.Any(c=>c!=null && c.name=="Gun Reload Sound Effect-(HD)"))throw new Exception("Selected reload recording was lost");
        EditorUtility.SetDirty(profile);EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        string result="Horror realism applied: "+lightCount+" lights balanced; 6 spatial beats; "+Object.FindObjectsByType<SpatialAudioOcclusion>(FindObjectsInactive.Include).Length+
            " occlusion sources; 3 dust systems; "+smokeFixed+" smoke curve errors fixed. Colliders="+collidersBefore+"; residents="+enemiesBefore+"; selected reload preserved. Backup="+backup;
        File.WriteAllText(Path.Combine(backup,"applied.txt"),result);return result;
    }
}
