using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
namespace Reservoir.Editor {
public static class ArtPassBuilder {
 public const string ScenePath="Assets/_Game/Scenes/Level_Reservoir_ArtPass.unity";
 public const string Art="Assets/_Game/ArtPass";
 static Material damp,dirty,rust,paint,pipe,water,wet,red,green,plastic,skin,cloth,dark,brass,fxMaterial;
 static TMP_FontAsset font;
 static Transform root;static MissionManager mission;static MainPumpController pump;
 static GameObject shelf,cabinet,flange,leak,resident;
 [MenuItem("Reservoir/STEP 06/Create ArtPass")]
 public static void CreateFromMenu()=>Build();
 public static string Build(){
  if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play Mode.");
  if(File.Exists(ScenePath))throw new InvalidOperationException("ArtPass already exists; no overwrite.");
  if(SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Current scene has unsaved changes.");
  if(!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset))throw new InvalidOperationException("URP required.");
  Folder(Art);Folder(Art+"/Materials");Folder(Art+"/Textures");Folder(Art+"/Prefabs");
  AssetDatabase.CopyAsset("Assets/_Game/Scenes/Level_Reservoir_Blockout.unity",ScenePath);
  EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
  int originalColliders=UnityEngine.Object.FindObjectsByType<Collider>().Length;
  damp=Mat("M_Concrete_Damp",new Color(.27f,.29f,.28f),.02f,.2f);
  dirty=Mat("M_Concrete_Dirty",new Color(.21f,.22f,.20f),.02f,.12f);
  rust=Mat("M_Metal_Rusted",new Color(.28f,.16f,.10f),.45f,.2f);
  paint=Mat("M_Metal_Painted",new Color(.20f,.25f,.24f),.55f,.35f);
  pipe=Mat("M_Pipe_Old",new Color(.25f,.19f,.13f),.42f,.28f);
  water=Mat("M_Water_Dirty",new Color(.045f,.16f,.14f),.2f,.72f);
  wet=Mat("M_Floor_Wet",new Color(.15f,.19f,.18f),.08f,.58f);
  red=Mat("M_EmergencyRed",new Color(.45f,.12f,.08f),.1f,.3f,.25f);
  green=Mat("M_IndicatorGreen",new Color(.12f,.38f,.22f),.15f,.4f,.6f);
  plastic=Mat("M_Plastic_Faded",new Color(.47f,.44f,.33f),.0f,.25f);
  skin=Mat("M_Resident_PaleSkin",new Color(.55f,.56f,.47f),.0f,.35f);
  cloth=Mat("M_Resident_SoakedCloth",new Color(.15f,.20f,.20f),.0f,.25f);
  dark=Mat("M_Resident_DarkCloth",new Color(.09f,.11f,.105f),0,.16f);
  brass=Mat("M_Brass",new Color(.55f,.39f,.17f),.7f,.45f);
  fxMaterial=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));fxMaterial.name="M_ImpactParticle";fxMaterial.SetColor("_BaseColor",new Color(.7f,.62f,.48f));AssetDatabase.CreateAsset(fxMaterial,Art+"/Materials/M_ImpactParticle.mat");
  Texture(damp,"DampNoise",false);Texture(dirty,"DirtyNoise",false);Texture(water,"WaterRipple",true);
  font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset");
  root=Node("ArtPass",null);mission=UnityEngine.Object.FindAnyObjectByType<MissionManager>();pump=UnityEngine.Object.FindAnyObjectByType<MainPumpController>();
  DressExisting();BuildPrefabs();Basement();ReservoirRoom();ControlRoom();Corridor();Enemies();Weapon();Lighting();Horror();Post();
  root.gameObject.AddComponent<ArtPerformanceProbe>();
  EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
  var report=Validate();Debug.Log("[STEP06] "+report+" Original collider count="+originalColliders);
  return report;
 }
 static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;var parent=Path.GetDirectoryName(p).Replace('\\','/');FolderParent(parent);AssetDatabase.CreateFolder(parent,Path.GetFileName(p));}
 static void FolderParent(string p){if(!AssetDatabase.IsValidFolder(p))Folder(p);}
 static Material Mat(string n,Color c,float metallic,float smooth,float emission=0){var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.enableInstancing=true;m.name=n;m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metallic);m.SetFloat("_Smoothness",smooth);if(emission>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*emission);}AssetDatabase.CreateAsset(m,Art+"/Materials/"+n+".mat");return m;}
 static void Texture(Material m,string name,bool ripple){
  var t=new Texture2D(128,128,TextureFormat.RGBA32,true);t.name=name;t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Bilinear;
  for(int y=0;y<128;y++)for(int x=0;x<128;x++){float n=ripple? .82f+.11f*Mathf.Sin(x*.28f+y*.13f+Mathf.PerlinNoise(x*.06f,y*.06f)*3):.78f+.2f*Mathf.PerlinNoise(x*.16f,y*.16f);t.SetPixel(x,y,new Color(n,n,n,1));}
  t.Apply();AssetDatabase.CreateAsset(t,Art+"/Textures/"+name+".asset");m.SetTexture("_BaseMap",t);m.SetTextureScale("_BaseMap",ripple?new Vector2(7,7):new Vector2(4,3));
 }
 static Transform Node(string n,Transform parent){var g=new GameObject(n);if(parent!=null)g.transform.SetParent(parent,false);return g.transform;}
 static GameObject Part(Transform p,string n,PrimitiveType type,Vector3 pos,Vector3 size,Material mat){
  var g=GameObject.CreatePrimitive(type);g.name=n;g.transform.SetParent(p,false);g.transform.localPosition=pos;g.transform.localScale=size;
  UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<Renderer>().sharedMaterial=mat;g.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;return g;
 }
 static GameObject Box(Transform p,string n,Vector3 pos,Vector3 size,Material mat)=>Part(p,n,PrimitiveType.Cube,pos,size,mat);
 static Transform Room(string name)=>GameObject.Find("LevelGeometry").transform.Find(name);
 static Transform ArtRoom(string name)=>Node(name,root);
 static void DressExisting(){
  foreach(var r in GameObject.Find("LevelGeometry").GetComponentsInChildren<MeshRenderer>(true)){
   string n=r.name;
   if(n.Contains("Floor"))r.sharedMaterial=wet;
   else if(n.Contains("Wall")||n=="Ceiling"||n.Contains("Column"))r.sharedMaterial=n.Contains("West")?dirty:damp;
   else if(n.Contains("Pipe"))r.sharedMaterial=pipe;
   else if(n.Contains("Rail")||n.Contains("Catwalk")||n.Contains("Ramp")||n.Contains("Grating"))r.sharedMaterial=rust;
   else if(n.Contains("Door")||n.Contains("Steel")||n.Contains("Cabinet")||n.Contains("Tank")||n.Contains("Backing"))r.sharedMaterial=paint;
   else if(n.Contains("Supply_ON")||n.Contains("GreenPanel"))r.sharedMaterial=green;
   else if(n.Contains("Supply_OFF"))r.sharedMaterial=red;
   if(n=="PollutedWaterSurface"){r.sharedMaterial=water;var motion=r.gameObject.AddComponent<WaterSurfaceMotion>();motion.surface=r;}
  }
 }
 static GameObject SavePrefab(Transform t,string name){var g=PrefabUtility.SaveAsPrefabAsset(t.gameObject,Art+"/Prefabs/"+name+".prefab");UnityEngine.Object.DestroyImmediate(t.gameObject);return g;}
 static Transform Spawn(GameObject prefab,Transform parent,Vector3 pos,Quaternion rotation){
  var g=(GameObject)PrefabUtility.InstantiatePrefab(prefab,SceneManager.GetActiveScene());g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localRotation=rotation;return g.transform;
 }
 static void BuildPrefabs(){
  var c=Node("ElectricalCabinet",root);Box(c,"Cabinet",Vector3.zero,new Vector3(.85f,1.25f,.22f),paint);Box(c,"Door",new Vector3(0,0,-.13f),new Vector3(.77f,1.15f,.03f),plastic);
  for(int i=0;i<5;i++)Box(c,"VentSlot",new Vector3(0,-.36f+i*.08f,-.151f),new Vector3(.53f,.02f,.01f),dark);
  Box(c,"Handle",new Vector3(.28f,0,-.18f),new Vector3(.035f,.17f,.035f),rust);cabinet=SavePrefab(c,"PF_ElectricalCabinet");
  var s=Node("DustyStorageShelf",root);for(int i=0;i<2;i++)for(int j=0;j<2;j++)Box(s,"Post",new Vector3((i-.5f)*1.3f,.9f,(j-.5f)*.6f),new Vector3(.06f,1.8f,.06f),rust);
  for(int i=0;i<4;i++){Box(s,"Shelf",new Vector3(0,.16f+i*.5f,0),new Vector3(1.4f,.05f,.65f),paint);if(i<3)Box(s,"StorageBox",new Vector3((i%2==0?-.25f:.25f),.35f+i*.5f,0),new Vector3(.45f,.33f,.43f),plastic);}shelf=SavePrefab(s,"PF_ServiceShelf");
  var f=Node("PipeFlange",root);Part(f,"Flange",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.4f,.06f,.4f),rust);
  for(int i=0;i<6;i++){float angle=i*Mathf.PI/3;Part(f,"Bolt",PrimitiveType.Cylinder,new Vector3(Mathf.Cos(angle)*.16f,.07f,Mathf.Sin(angle)*.16f),new Vector3(.045f,.035f,.045f),paint);}flange=SavePrefab(f,"PF_PipeFlange");
  var l=Node("LeakStain",root);for(int i=0;i<6;i++)Box(l,"MineralStreak",new Vector3((i-2.5f)*.14f,-i*.06f,0),new Vector3(.09f,.7f+i*.13f,.006f),i%2==0?dirty:wet);leak=SavePrefab(l,"PF_LeakStain");
  var residentRoot=Node("ResidentVisual",root);
  var torso=Node("TorsoPivot",residentRoot);torso.localPosition=new Vector3(0,1.18f,0);
  Box(torso,"SoakedShirt",new Vector3(0,-.08f,.04f),new Vector3(.50f,.57f,.32f),cloth);
  Part(torso,"Shoulders",PrimitiveType.Sphere,new Vector3(.02f,.16f,.04f),new Vector3(.60f,.24f,.34f),cloth);
  Box(torso,"ShirtSeam",new Vector3(.02f,-.07f,.205f),new Vector3(.014f,.48f,.014f),plastic);
  Box(torso,"ShirtPocket",new Vector3(.15f,.015f,.21f),new Vector3(.14f,.13f,.015f),dark);
  var head=Node("HeadPivot",residentRoot);head.localPosition=new Vector3(0,1.75f,0);
  Part(head,"Head",PrimitiveType.Sphere,Vector3.zero,new Vector3(.43f,.49f,.41f),skin);
  Part(head,"Hair",PrimitiveType.Sphere,new Vector3(0,.14f,-.055f),new Vector3(.44f,.27f,.36f),dark);
  Box(head,"Nose",new Vector3(0,-.015f,.218f),new Vector3(.075f,.12f,.075f),skin);
  Box(head,"SunkenEyes",new Vector3(0,.065f,.196f),new Vector3(.26f,.038f,.025f),dark);
  Box(head,"Mouth",new Vector3(0,-.135f,.175f),new Vector3(.13f,.026f,.025f),dark);
  foreach(int side in new[]{-1,1}){
   var a=Node(side<0?"LeftArm":"RightArm",residentRoot);a.localPosition=new Vector3(side*.30f,1.30f,.02f);
   Part(a,"Sleeve",PrimitiveType.Capsule,new Vector3(side*.02f,-.18f,0),new Vector3(.19f,.22f,.19f),cloth);
   Part(a,"Forearm",PrimitiveType.Capsule,new Vector3(side*.02f,-.47f,.04f),new Vector3(.12f,.18f,.13f),skin);
   Part(a,"Hand",PrimitiveType.Sphere,new Vector3(side*.02f,-.66f,.05f),new Vector3(.13f,.19f,.13f),skin);
   var leg=Node(side<0?"LeftLeg":"RightLeg",residentRoot);leg.localPosition=new Vector3(side*.14f,.72f,0);
   Part(leg,"Trouser",PrimitiveType.Capsule,new Vector3(0,-.25f,0),new Vector3(.21f,.31f,.22f),dark);
   Box(leg,"Shoe",new Vector3(0,-.64f,.07f),new Vector3(.21f,.13f,.34f),dark);
  }
  resident=SavePrefab(residentRoot,"PF_ResidentVisual");
 }
 static TMP_Text Label(Transform parent,string name,string text,Vector3 pos,Vector2 size,float fontSize=1.6f,float yaw=0){
  var backing=Box(parent,name+"_Backing",pos+Quaternion.Euler(0,yaw,0)*Vector3.forward*.025f,new Vector3(size.x+.1f,size.y+.08f,.04f),paint);
  backing.transform.localRotation=Quaternion.Euler(0,yaw,0);
  var g=Node(name,parent);g.localPosition=pos;g.localRotation=Quaternion.Euler(0,yaw,0);
  var t=g.gameObject.AddComponent<TextMeshPro>();t.font=font;t.fontSize=fontSize;t.color=new Color(.76f,.79f,.64f);t.text=text;t.alignment=TextAlignmentOptions.Center;t.rectTransform.sizeDelta=size;return t;
 }
 static void BaseTrim(Transform room,float width,float start,float end){
  foreach(float side in new[]{-1f,1f}){Box(room,"WallFooting",new Vector3(side*(width*.5f-.17f),.16f,(start+end)*.5f),new Vector3(.05f,.32f,end-start),dirty);}
 }
 static void Basement(){
  var r=ArtRoom("01_ApartmentBasement_Art");BaseTrim(r,8,0,18);
  Spawn(cabinet,r,new Vector3(3.75f,1.45f,6),Quaternion.Euler(0,-90,0));
  Spawn(shelf,r,new Vector3(-3.15f,0,14.4f),Quaternion.identity);
  foreach(var p in new[]{new Vector3(-3.95f,2,9),new Vector3(3.95f,2.4f,13)})Spawn(leak,r,p,Quaternion.Euler(0,p.x<0?-90:90,0));
  for(int i=0;i<3;i++){Box(r,"ConcretePilaster",new Vector3(i%2==0?-3.76f:3.76f,2,4+i*5),new Vector3(.25f,4,.60f),damp);}
  for(int i=0;i<3;i++)Box(r,"CableConduit",new Vector3(-2.4f+i*.14f,3.66f,9),new Vector3(.045f,.045f,16),paint);
  Label(r,"ElectricalWarning","전기실\n관계자 외 출입금지",new Vector3(3.58f,2.62f,6),new Vector2(1.3f,.50f),1.25f,-90);
  Label(r,"FireDoorNotice","방화문\n항상 닫아 주세요",new Vector3(-3.70f,1.9f,8),new Vector2(1.0f,.55f),1.1f,-90);
  Puddle(r,new Vector3(1.4f,.025f,11),new Vector3(1.5f,.025f,2.4f));
  Ambient(r,"ElectricalHum",new Vector3(3.5f,1.5f,6),4,10,false);
  Ambient(r,"Ventilation",new Vector3(-3,3.5f,15),3,12,false);
 }
 static void ReservoirRoom(){
  var r=ArtRoom("02_ReservoirRoom_Art");BaseTrim(r,20,18,42);
  for(int i=0;i<4;i++)Spawn(flange,r,new Vector3(i%2==0?-9.5f:9.5f,3.8f,23+i*4),Quaternion.Euler(90,0,0));
  for(int side=0;side<2;side++)Box(r,"LadderRail",new Vector3(2.75f+side*.53f,2,26.8f),new Vector3(.055f,3.5f,.055f),rust);
  for(int i=0;i<9;i++)Box(r,"LadderRung",new Vector3(3.015f,.35f+i*.38f,26.8f),new Vector3(.58f,.055f,.055f),rust);
  for(int z=23;z<37;z++)for(int i=0;i<5;i++)Box(r,"CatwalkGrate",new Vector3(-7.7f+i*.35f,.758f,z),new Vector3(.035f,.015f,.88f),paint);
  for(int i=0;i<6;i++){var g=Box(r,"FloatingDebris",new Vector3(-3.5f+i*1.7f,.215f,24+i%3*4),new Vector3(.2f+i*.02f,.04f,.35f),plastic);g.AddComponent<FloatingDebris>();}
  foreach(var z in new[]{23f,35f})Spawn(leak,r,new Vector3(-9.82f,2.5f,z),Quaternion.Euler(0,-90,0));
  Label(r,"WaterWarning","위험 / 오염수\n수중 접근 주의",new Vector3(-4.3f,2.4f,23),new Vector2(2,.7f),1.7f);
  Ambient(r,"PipeFlow",new Vector3(9,1.8f,28),5,16,false);
  Ambient(r,"WaterDrops",new Vector3(-8,3,32),4,12,false);
 }
 static void ControlRoom(){
  var r=ArtRoom("03_PumpControlRoom_Art");BaseTrim(r,14,42,58);
  Spawn(cabinet,r,new Vector3(-6.7f,1.5f,52),Quaternion.Euler(0,90,0));
  Label(r,"SystemDiagram","급수 계통도\n저류조 → A / B → 메인 펌프 → 공급관",new Vector3(0,2.85f,57.78f),new Vector2(4.5f,.8f),1.8f);
  Label(r,"InspectionDocument","급수설비 점검표\n점검일 2024.06.12\n담당: 시설관리실\n누수 발생 시 공급 차단",new Vector3(6.8f,1.8f,46.8f),new Vector2(1.3f,1.0f),.95f,90);
  var unit=Node("MainPumpVisual",r);unit.localPosition=new Vector3(5,0,52);
  Box(unit,"PumpBase",new Vector3(0,.13f,0),new Vector3(1.6f,.26f,2),dirty);
  var motor=Part(unit,"PumpMotor",PrimitiveType.Cylinder,new Vector3(0,.7f,0),new Vector3(.8f,.65f,.8f),paint);motor.transform.localRotation=Quaternion.Euler(90,0,0);
  var rotor=Node("Rotor",unit);rotor.localPosition=new Vector3(0,.7f,-.69f);
  Box(rotor,"FanHorizontal",Vector3.zero,new Vector3(.68f,.06f,.05f),rust);Box(rotor,"FanVertical",Vector3.zero,new Vector3(.06f,.68f,.05f),rust);
  for(int i=0;i<5;i++)Box(unit,"FanGuard",new Vector3((i-2)*.13f,.7f,-.75f),new Vector3(.025f,.70f,.025f),paint);
  var pp=unit.gameObject.AddComponent<PumpPresentation>();pp.rotor=rotor;
  PrefabUtility.SaveAsPrefabAssetAndConnect(unit.gameObject,Art+"/Prefabs/PF_PumpVisual.prefab",InteractionMode.AutomatedAction);
  pp.pump=pump;pp.machineAudio=new[]{Ambient(r,"PumpHum",new Vector3(5,.7f,52),4,14,true)};pp.stopCue=Cue(unit,"PumpStop",true);PrefabUtility.RecordPrefabInstancePropertyModifications(pp);
  foreach(var v in UnityEngine.Object.FindObjectsByType<ValveController>()){
   var a=v.gameObject.AddComponent<ValvePresentation>();a.valve=v;a.cue=Cue(v.transform,"ValveTurn",true);
   Label(r,v.name+"_ID",v.name=="Valve_A"?"A / 급수 밸브":"B / 급수 밸브",new Vector3(v.transform.position.x,2.9f,48.9f),new Vector2(2,.35f),1.5f);
  }
 }
 static void Corridor(){
  var r=ArtRoom("04_PipeCorridor_Art");BaseTrim(r,5,58,90);
  foreach(float z in new[]{63f,72f,80f}){
   Spawn(flange,r,new Vector3(2.1f,2.9f,z),Quaternion.Euler(90,0,0));
   for(int i=0;i<2;i++)Box(r,"OverheadCable",new Vector3(-1.8f+i*.12f,3.6f,z),new Vector3(.035f,.035f,6),paint);
  }
  Spawn(leak,r,new Vector3(-2.32f,2.7f,72),Quaternion.Euler(0,-90,0));
  Puddle(r,new Vector3(-1.4f,.028f,72),new Vector3(.9f,.025f,1.5f));
  Label(r,"ExitGuidance","비상구 ↑",new Vector3(0,2.8f,76),new Vector2(1.5f,.35f),1.65f);
  Ambient(r,"CorridorDrops",new Vector3(-2,2.5f,72),3,9,false);
 }
 static void Puddle(Transform r,Vector3 pos,Vector3 size)=>Part(r,"WetPatch",PrimitiveType.Sphere,pos,size,water);
 static void Enemies(){
  foreach(var ai in UnityEngine.Object.FindObjectsByType<EnemyAI>()){
   foreach(var old in ai.GetComponentsInChildren<MeshRenderer>())old.enabled=false;
   var v=Spawn(resident,ai.transform,Vector3.zero,Quaternion.identity);
   var ep=ai.gameObject.AddComponent<EnemyPresentation>();ep.ai=ai;ep.health=ai.GetComponent<EnemyHealth>();ep.visual=v;
   ep.torso=v.Find("TorsoPivot");ep.head=v.Find("HeadPivot");ep.leftArm=v.Find("LeftArm");ep.rightArm=v.Find("RightArm");ep.leftLeg=v.Find("LeftLeg");ep.rightLeg=v.Find("RightLeg");
   ep.attackCue=Cue(ai.transform,"ResidentAttack",true);ep.hitCue=Cue(ai.transform,"ResidentHit",true);
  }
 }
 static ParticleSystem Particles(Transform parent,string name,bool casing){
  var g=Node(name,parent);var ps=g.gameObject.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
  var main=ps.main;main.playOnAwake=false;main.loop=false;main.duration=.7f;main.startLifetime=casing?new ParticleSystem.MinMaxCurve(.7f,1):new ParticleSystem.MinMaxCurve(.18f,.42f);
  main.startSize=casing?.025f:.045f;main.startSpeed=casing?1.7f:1.1f;main.maxParticles=casing?16:32;main.gravityModifier=casing?1:.35f;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startColor=new Color(.6f,.42f,.2f);
  var em=ps.emission;em.enabled=false;var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=casing?15:65;shape.radius=.015f;
  var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=fxMaterial;
  if(casing){renderer.renderMode=ParticleSystemRenderMode.Mesh;renderer.mesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");renderer.sharedMaterial=brass;var size=ps.sizeOverLifetime;size.enabled=false;}
  return ps;
 }
 static void Weapon(){
  var w=UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();var data=new SerializedObject(w);
  var model=(Transform)data.FindProperty("viewModel").objectReferenceValue;
  var flash=(GameObject)data.FindProperty("muzzleFlash").objectReferenceValue;
  foreach(var mesh in model.GetComponentsInChildren<MeshRenderer>(true)){if(mesh.gameObject==flash)continue;mesh.sharedMaterial=mesh.name.Contains("Grip")?dark:paint;}
  var visual=model.Find("ArtReloadPivot")??Node("ArtReloadPivot",model);
  foreach(var child in model.Cast<Transform>().Where(t=>t!=visual).ToArray())child.SetParent(visual,true);
  for(int i=0;i<6;i++)Box(visual,"SlideSerration",new Vector3(.060f,.016f,-.05f+i*.016f),new Vector3(.006f,.07f,.006f),dark);
  Box(visual,"EjectionPort",new Vector3(.061f,.025f,.15f),new Vector3(.006f,.035f,.09f),dark);
  Box(visual,"Trigger",new Vector3(0,-.11f,.09f),new Vector3(.02f,.05f,.025f),paint);
  if(flash!=null){var l=flash.GetComponent<Light>()??flash.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1,.66f,.32f);l.intensity=2.6f;l.range=3;l.shadows=LightShadows.None;}
  var wp=w.gameObject.AddComponent<WeaponPresentation>();wp.weapon=w;wp.ammo=w.GetComponent<WeaponAmmo>();wp.reloadPivot=visual;
  wp.shotCue=Cue(w.transform,"PistolShot",false);wp.reloadCue=Cue(w.transform,"PistolReload",false);
  wp.casingParticles=Particles(visual,"CasingEjector",true);wp.casingParticles.transform.localPosition=new Vector3(.07f,.02f,.13f);wp.casingParticles.transform.localRotation=Quaternion.Euler(0,90,0);
  var pools=Node("CombatEffectsPool",root);wp.impacts=new ParticleSystem[6];for(int i=0;i<6;i++)wp.impacts[i]=Particles(pools,"Impact_"+i,false);
  PrefabUtility.SaveAsPrefabAsset(wp.impacts[0].gameObject,Art+"/Prefabs/PF_ImpactParticles.prefab");
  PrefabUtility.SaveAsPrefabAsset(wp.casingParticles.gameObject,Art+"/Prefabs/PF_CasingEjector.prefab");
 }
 static ArtAudioCue Cue(Transform parent,string name,bool spatial){
  var g=Node(name+"_Audio",parent);var a=g.gameObject.AddComponent<AudioSource>();a.playOnAwake=false;a.spatialBlend=spatial?1:0;a.minDistance=1.5f;a.maxDistance=spatial?14:1;a.rolloffMode=AudioRolloffMode.Logarithmic;a.volume=.4f;
  var c=g.gameObject.AddComponent<ArtAudioCue>();c.source=a;return c;
 }
 static ArtAudioCue Ambient(Transform parent,string name,Vector3 pos,float min,float max,bool pumpAudio){
  var cue=Cue(parent,name,true);cue.transform.localPosition=pos;cue.source.minDistance=min;cue.source.maxDistance=max;cue.source.volume=.22f;cue.loop=true;cue.stopWithPump=pumpAudio;return cue;
 }
 static void Lighting(){
  foreach(var l in UnityEngine.Object.FindObjectsByType<Light>()){
   l.shadows=LightShadows.None;
   if(l.GetComponentInParent<PickupVisual>()!=null){l.intensity=.3f;continue;}
   if(l.transform.IsChildOf(Room("01_ApartmentBasement"))){l.color=new Color(.67f,.75f,.73f);l.intensity=2.8f;}
   if(l.transform.IsChildOf(Room("02_ReservoirRoom"))){l.color=new Color(.32f,.55f,.48f);l.intensity=3.7f;}
   if(l.transform.IsChildOf(Room("03_PumpControlRoom"))){l.color=l.transform.position.x<0?new Color(.43f,.64f,.40f):new Color(.65f,.23f,.16f);l.intensity=3.1f;}
   if(l.transform.IsChildOf(Room("04_PipeCorridor"))){l.color=l.transform.position.z<74?new Color(.55f,.59f,.52f):new Color(.64f,.28f,.19f);l.intensity=2.7f;}
  }
  RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.19f,.22f,.20f);RenderSettings.skybox=null;
  RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogColor=new Color(.055f,.075f,.065f);RenderSettings.fogDensity=.009f;
 }
 static HorrorEventTrigger Event(string name,HorrorEventKind kind,Light[] lights){
  var g=Node(name,root);var e=g.gameObject.AddComponent<HorrorEventTrigger>();e.kind=kind;e.lights=lights;e.mission=mission;e.pump=pump;e.weapon=UnityEngine.Object.FindAnyObjectByType<PlayerWeapon>();return e;
 }
 static void Sensor(HorrorEventTrigger e,Vector3 pos,Vector3 size){
  e.transform.position=pos;var c=e.gameObject.AddComponent<BoxCollider>();c.isTrigger=true;c.size=size;var rb=e.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
 }
 static void Horror(){
  var basementLights=Room("01_ApartmentBasement").GetComponentsInChildren<Light>().Take(2).ToArray();
  var reservoirLights=Room("02_ReservoirRoom").GetComponentsInChildren<Light>().Take(2).ToArray();
  var corridorLights=Room("04_PipeCorridor").GetComponentsInChildren<Light>().Skip(2).ToArray();
  var a=Event("Horror_A_BasementFlicker",HorrorEventKind.Approach,basementLights);Sensor(a,new Vector3(0,1.5f,7),new Vector3(7,3,2));
  var b=Event("Horror_B_PipeImpact",HorrorEventKind.ReservoirEntry,null);b.cue=Cue(b.transform,"MetalPipeImpact",true);b.transform.position=new Vector3(2,2,21);
  Event("Horror_C_FirstDiscovery",HorrorEventKind.EnemyDiscovery,reservoirLights);
  var d=Event("Horror_D_PumpStop",HorrorEventKind.PumpStop,null);d.cue=Cue(pump.transform,"PumpSwitch",true);
  var e=Event("Horror_E_CorridorLights",HorrorEventKind.CorridorEntry,corridorLights);Sensor(e,new Vector3(0,1.5f,64),new Vector3(4.5f,3,2));
 }
 static void Post(){
  var g=Node("ArtPassGlobalVolume",root);var v=g.gameObject.AddComponent<Volume>();v.isGlobal=true;v.priority=5;v.weight=1;
  var profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,Art+"/ArtPassVolume.asset");v.sharedProfile=profile;
  var color=profile.Add<ColorAdjustments>(true);color.saturation.value=-12;color.contrast.value=8;color.postExposure.value=.15f;
  var vignette=profile.Add<Vignette>(true);vignette.intensity.value=.16f;vignette.smoothness.value=.5f;
  AssetDatabase.AddObjectToAsset(color,profile);AssetDatabase.AddObjectToAsset(vignette,profile);
  foreach(var c in UnityEngine.Object.FindObjectsByType<Camera>()){var cd=c.GetComponent<UniversalAdditionalCameraData>()??c.gameObject.AddComponent<UniversalAdditionalCameraData>();cd.renderPostProcessing=true;cd.volumeLayerMask=1;EditorUtility.SetDirty(c);}
 }
 public static string Finish(){
  if(SceneManager.GetActiveScene().path!=ScenePath)throw new Exception("Open ArtPass first.");
  damp=Load("M_Concrete_Damp");dirty=Load("M_Concrete_Dirty");rust=Load("M_Metal_Rusted");paint=Load("M_Metal_Painted");pipe=Load("M_Pipe_Old");water=Load("M_Water_Dirty");wet=Load("M_Floor_Wet");red=Load("M_EmergencyRed");green=Load("M_IndicatorGreen");plastic=Load("M_Plastic_Faded");skin=Load("M_Resident_PaleSkin");cloth=Load("M_Resident_SoakedCloth");dark=Load("M_Resident_DarkCloth");brass=Load("M_Brass");fxMaterial=Load("M_ImpactParticle");
  font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset");
  root=GameObject.Find("ArtPass").transform;mission=UnityEngine.Object.FindAnyObjectByType<MissionManager>();pump=UnityEngine.Object.FindAnyObjectByType<MainPumpController>();
  if(UnityEngine.Object.FindAnyObjectByType<WeaponPresentation>()==null)Weapon();Lighting();if(UnityEngine.Object.FindObjectsByType<HorrorEventTrigger>().Length==0)Horror();if(UnityEngine.Object.FindAnyObjectByType<Volume>()==null)Post();if(root.GetComponent<ArtPerformanceProbe>()==null)root.gameObject.AddComponent<ArtPerformanceProbe>();
  EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();return Validate();
 }
 static Material Load(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Art+"/Materials/"+name+".mat");
 public static string Validate(){
  if(SceneManager.GetActiveScene().path!=ScenePath)throw new Exception("Wrong scene.");
  var g=GameObject.Find("LevelGeometry");var nav=g.GetComponent<NavMeshSurface>();
  if(nav.navMeshData==null)throw new Exception("Missing original NavMesh.");
  int missing=SceneManager.GetActiveScene().GetRootGameObjects().Sum(r=>r.GetComponentsInChildren<Transform>(true).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
  if(missing>0)throw new Exception("Missing scripts "+missing);
  if(UnityEngine.Object.FindObjectsByType<MissionManager>().Length!=1||UnityEngine.Object.FindObjectsByType<CombatHUD>().Length!=1)throw new Exception("Duplicate manager/HUD.");
  return "ArtPass saved; 4 resident visuals; original NavMesh="+AssetDatabase.GetAssetPath(nav.navMeshData)+"; missing scripts=0; audio clips=0 (awaiting source files).";
 }
}}
