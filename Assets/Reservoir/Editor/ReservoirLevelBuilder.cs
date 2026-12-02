using System;
using System.IO;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace Reservoir.Editor
{
    public static class ReservoirLevelBuilder
    {
        public const string ScenePath = "Assets/_Game/Scenes/Level_Reservoir_Blockout.unity";
        const string Root = "Assets/_Game";
        static Material concrete, metal, pipe, teal, red, green, white, water;
        static TMP_FontAsset font;
        static MissionManager mission;
        static CombatHUD hud;
        static PlayerHealth player;
        static StorySubtitles story;
        static Scene level;

        [MenuItem("Reservoir/STEP 05/Create Reservoir Level")]
        public static string Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play Mode first.");
            if (File.Exists(ScenePath)) throw new InvalidOperationException("Level already exists. Builder will never overwrite an existing scene.");
            var previous = SceneManager.GetActiveScene();
            if (previous.isDirty) throw new InvalidOperationException("Current scene has unsaved changes; preserve them before creating the level.");
            Folders();
            level = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(level);
            EditorSceneManager.CloseScene(previous, true);
            concrete = Mat("Concrete", new Color(.24f,.29f,.3f));
            metal = Mat("GalvanizedSteel", new Color(.24f,.31f,.33f), .6f);
            pipe = Mat("OxidizedPipe", new Color(.24f,.16f,.11f), .5f);
            teal = Mat("TealMarking", new Color(.12f,.65f,.62f), .2f);
            red = Mat("EmergencyRed", new Color(.7f,.08f,.045f), .1f, true);
            green = Mat("PanelGreen", new Color(.12f,.75f,.4f), .1f, true);
            white = Mat("Fluorescent", new Color(.6f,.8f,.87f), 0, true);
            water = Mat("PollutedWater", new Color(.04f,.24f,.22f), .7f);
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset");
            if (font == null) throw new InvalidOperationException("Existing Korean font missing.");
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.18f,.23f,.25f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(.025f,.055f,.065f);
            RenderSettings.fogDensity = .013f;
            var systems = Node("LevelSystems");
            mission = systems.AddComponent<MissionManager>();
            var p = Spawn("Assets/Reservoir/Prefabs/FirstPersonPlayer.prefab", null, new Vector3(0,.08f,3), "FirstPersonPlayer");
            player = p.GetComponent<PlayerHealth>();
            var h = Spawn("Assets/Reservoir/Prefabs/CombatHUD.prefab", null, Vector3.zero, "CombatHUD");
            hud = h.GetComponent<CombatHUD>();
            Set(hud,"ammo",p.GetComponent<WeaponAmmo>());
            Set(hud,"weapon",p.GetComponent<PlayerWeapon>());
            Set(hud,"playerHealth",player);
            Set(hud,"hydration",p.GetComponent<PlayerHydration>());
            Set(p.GetComponent<PlayerInteractor>(),"hud",hud);
            Set(mission,"player",player);
            BuildUI(h.transform);

            var geometry = Node("LevelGeometry");
            var basement = Room(geometry.transform,"01_ApartmentBasement",8,0,18,4,true);
            var reservoir = Room(geometry.transform,"02_ReservoirRoom",20,18,42,5,false);
            var control = Room(geometry.transform,"03_PumpControlRoom",14,42,58,4,false);
            var corridor = Room(geometry.transform,"04_PipeCorridor",5,58,90,4,false);
            WallPortal(basement,8,18,4,4);
            WallPortal(reservoir,20,18,4,5);
            WallPortal(reservoir,20,42,4,5);
            WallPortal(control,14,42,4,4);
            WallPortal(control,14,58,4,4);
            WallPortal(corridor,5,58,4,4);
            Cube(corridor,"EndWall",new Vector3(0,2,90),new Vector3(5,4,.3f),concrete);
            DoorFrame(basement,18,4);
            DoorFrame(reservoir,42,4);
            DoorFrame(control,58,4);
            DoorFrame(corridor,84,4);

            for(int z=3;z<18;z+=6) Fixture(basement,new Vector3(0,3.6f,z),new Color(.55f,.73f,1f),2.5f,10);
            for(int z=23;z<42;z+=8)
            {
                Fixture(reservoir,new Vector3(-5,4.5f,z),new Color(.15f,.85f,.7f),3.2f,12);
                Fixture(reservoir,new Vector3(6,4.5f,z),new Color(.15f,.65f,.68f),2.6f,11);
            }
            for(int z=61;z<90;z+=7) Fixture(corridor,new Vector3(0,3.55f,z),z%2==0 ? new Color(.8f,.22f,.12f):new Color(.4f,.58f,.65f),2f,8);
            Pipes(basement,3.55f,0,18,3.1f);
            Pipes(reservoir,9.5f,18,42,3.8f);
            Pipes(control,6.5f,42,58,3.3f);
            Pipes(corridor,2.1f,58,90,2.9f);
            // Closed side service door is scenery; the forward portals remain fully passable.
            Cube(basement,"ServiceDoor",new Vector3(-3.81f,1.4f,8),new Vector3(.15f,2.8f,1.7f),metal);
            Sign(basement,"BasementGuide","B2 / 지하 급수시설\n저류실  →  급수 제어실",new Vector3(0,2.8f,17.7f),new Vector2(3.7f,.65f),.22f);
            Sign(basement,"Controls","WASD 이동 · SHIFT 달리기\nLMB 발사 · R 재장전 · E 조작",new Vector3(0,2.3f,7),new Vector2(3.8f,.7f),.16f);
            Sign(reservoir,"ReservoirSign","02 / 임시 저류실\n오염수 주의",new Vector3(0,3.35f,21),new Vector2(3.8f,.7f),.24f);
            Sign(control,"ControlSign","03 / 급수 제어실\n밸브 A + B → 메인 펌프",new Vector3(0,3.15f,45),new Vector2(4.4f,.6f),.2f);

            var tank = Primitive(reservoir,PrimitiveType.Cylinder,"ReservoirTank",new Vector3(5,2,29),new Vector3(5.6f,2,5.6f),metal);
            Sign(reservoir,"TankLabel","R-02\n오염수 저장",new Vector3(5,2.3f,26.15f),new Vector2(2,.7f),.2f);
            for(int z=24;z<=36;z+=12)
            {
                Cube(reservoir,"SupportColumn",new Vector3(-8.7f,2.5f,z),new Vector3(.55f,5,.55f),concrete);
                Cube(reservoir,"SupportColumn",new Vector3(8.7f,2.5f,z),new Vector3(.55f,5,.55f),concrete);
            }
            var surface = Cube(reservoir,"PollutedWaterSurface",new Vector3(0,.16f,29.5f),new Vector3(19,.035f,15),water);
            UnityEngine.Object.DestroyImmediate(surface.GetComponent<Collider>());
            var waterGo = Trigger(reservoir,"WaterZone_Reservoir",new Vector3(0,.18f,29.5f),new Vector3(19,.7f,15));
            waterGo.AddComponent<WaterZone>();
            Cube(reservoir,"MetalCatwalk",new Vector3(-7,.65f,29.5f),new Vector3(2,.2f,15),metal);
            Ramp(reservoir,"EntryRamp",new Vector3(-7,.3f,20.5f),new Vector3(2,.2f,3.1f),-14);
            Ramp(reservoir,"ExitRamp",new Vector3(-7,.3f,38.5f),new Vector3(2,.2f,3.1f),14);
            for(int z=23;z<=36;z+=3)
            {
                Cube(reservoir,"RailPost",new Vector3(-8,1.2f,z),new Vector3(.08f,1.1f,.08f),metal);
                Cube(reservoir,"RailPost",new Vector3(-6,1.2f,z),new Vector3(.08f,1.1f,.08f),metal);
            }
            Cube(reservoir,"OuterHandrail",new Vector3(-8,1.75f,29.5f),new Vector3(.08f,.08f,15),metal);
            Cube(reservoir,"InnerHandrail",new Vector3(-6,1.75f,29.5f),new Vector3(.08f,.08f,15),metal);
            for(int z=59;z<89;z+=2) Cube(corridor,"FloorGrating",new Vector3(0,.015f,z),new Vector3(3.8f,.025f,.08f),metal);

            var vA = Valve(control,"Valve_A","밸브 A",new Vector3(-3.2f,1.4f,49));
            var vB = Valve(control,"Valve_B","밸브 B",new Vector3(3.2f,1.4f,49));
            var pump = Pump(control,new Vector3(0,0,55));
            SetArray(mission,"valves",new UnityEngine.Object[]{vA,vB});
            Set(mission,"pump",pump);
            Zone(basement,"Trigger_ReservoirEntrance",new Vector3(0,1.5f,17),new Vector3(7.5f,3,1),MissionStage.Investigate);
            Zone(reservoir,"Trigger_ReservoirCrossed",new Vector3(0,1.5f,39.7f),new Vector3(19.5f,3,1.3f),MissionStage.CrossReservoir);
            Zone(control,"Trigger_ControlRoom",new Vector3(0,1.5f,44),new Vector3(13.5f,3,1.5f),MissionStage.FindControlRoom);
            BuildExit(corridor);
            var pickups = Node("RecoveryPickups");
            Item(pickups.transform,"WaterBottle",new Vector3(2.6f,0,10));
            Item(pickups.transform,"Bacchus",new Vector3(-2.6f,0,12));
            Item(pickups.transform,"WaterBottle",new Vector3(-7,.75f,30));
            Item(pickups.transform,"Vita500",new Vector3(8,0,39));
            Item(pickups.transform,"WaterBottle",new Vector3(-5,0,53));
            Item(pickups.transform,"Bacchus",new Vector3(5,0,54));
            Item(pickups.transform,"Vita500",new Vector3(-1.5f,0,73));
            Item(pickups.transform,"WaterBottle",new Vector3(1.5f,0,80));

            var nav = geometry.AddComponent<NavMeshSurface>();
            nav.collectObjects = CollectObjects.Children;
            nav.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            nav.overrideVoxelSize = true;
            nav.voxelSize = .12f;
            nav.BuildNavMesh();
            if(nav.navMeshData == null) throw new InvalidOperationException("NavMesh bake failed.");
            AssetDatabase.CreateAsset(nav.navMeshData,Root+"/Navigation/ReservoirNavMesh.asset");
            var enemyRoot = Node("Enemies");
            var enemies = new[] {
                Enemy(enemyRoot.transform,"Reservoir_Enemy_01",new Vector3(-1.5f,.05f,28)),
                Enemy(enemyRoot.transform,"Reservoir_Enemy_02",new Vector3(6,.05f,38)),
                Enemy(enemyRoot.transform,"Corridor_Enemy_01",new Vector3(.5f,.05f,68)),
                Enemy(enemyRoot.transform,"Corridor_Enemy_02",new Vector3(-.5f,.05f,78))
            };
            var discovery = systems.AddComponent<EnemyDiscovery>();
            Set(discovery,"playerCamera",p.GetComponent<ReservoirFirstPersonController>().PlayerCamera);
            Set(discovery,"subtitles",story);
            SetArray(discovery,"enemies",enemies.Cast<UnityEngine.Object>().ToArray());
            EditorSceneManager.MarkSceneDirty(level);
            EditorSceneManager.SaveScene(level,ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = p;
            return Validate();
        }

        public static string Validate()
        {
            if(SceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Wrong scene.");
            var roots = level.IsValid() ? level.GetRootGameObjects() : SceneManager.GetActiveScene().GetRootGameObjects();
            int missing = roots.Sum(r=>r.GetComponentsInChildren<Transform>(true).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)));
            if(missing != 0) throw new InvalidOperationException("Missing scripts: "+missing);
            if(UnityEngine.Object.FindObjectsByType<MissionManager>().Length != 1 ||
                UnityEngine.Object.FindObjectsByType<CombatHUD>().Length != 1)
                throw new InvalidOperationException("Duplicate/missing managers or HUD.");
            var path = new NavMeshPath();
            Vector3[] points = {new Vector3(0,0,3),new Vector3(0,0,20),new Vector3(-2,0,35),new Vector3(0,0,46),new Vector3(0,0,61),new Vector3(0,0,81)};
            for(int i=1;i<points.Length;i++)
            {
                if(!NavMesh.SamplePosition(points[i-1],out var a,2,NavMesh.AllAreas) ||
                   !NavMesh.SamplePosition(points[i],out var b,2,NavMesh.AllAreas) ||
                   !NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path) || path.status!=NavMeshPathStatus.PathComplete)
                    throw new InvalidOperationException("Disconnected NavMesh segment "+i);
            }
            foreach(var agent in UnityEngine.Object.FindObjectsByType<NavMeshAgent>())
                if(!NavMesh.SamplePosition(agent.transform.position,out _,1,NavMesh.AllAreas)) throw new InvalidOperationException("Enemy not on nav: "+agent.name);
            return "Saved "+ScenePath+"; four connected zones; NavMesh vertices="+NavMesh.CalculateTriangulation().vertices.Length+"; 4 enemies; 8 pickups; 2 valves; 1 CombatHUD; missing scripts=0.";
        }

        static void Folders()
        {
            foreach(string path in new[]{Root,Root+"/Scenes",Root+"/Materials",Root+"/Prefabs",Root+"/Navigation"})
                if(!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\','/'),Path.GetFileName(path));
        }
        static Material Mat(string name,Color color,float metallic=0,bool emissive=false)
        {
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name=name; m.SetColor("_BaseColor",color); m.SetFloat("_Metallic",metallic); m.SetFloat("_Smoothness",.25f);
            if(emissive){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",color*.8f);}
            AssetDatabase.CreateAsset(m,Root+"/Materials/"+name+".mat");
            return m;
        }
        static GameObject Node(string name,Transform parent=null)
        {
            var g=new GameObject(name); if(parent!=null) g.transform.SetParent(parent,false); return g;
        }
        static GameObject Primitive(Transform parent,PrimitiveType type,string name,Vector3 pos,Vector3 scale,Material mat)
        {
            var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.SetParent(parent,false);
            g.transform.localPosition=pos;g.transform.localScale=scale;g.GetComponent<Renderer>().sharedMaterial=mat;return g;
        }
        static GameObject Cube(Transform p,string n,Vector3 pos,Vector3 scale,Material m)=>Primitive(p,PrimitiveType.Cube,n,pos,scale,m);
        static Transform Room(Transform root,string name,float width,float start,float end,float height,bool cap)
        {
            var r=Node(name,root).transform;float length=end-start;float mid=(start+end)*.5f;
            Cube(r,"Floor",new Vector3(0,-.2f,mid),new Vector3(width,.4f,length),concrete);
            Cube(r,"Ceiling",new Vector3(0,height+.15f,mid),new Vector3(width,.3f,length),concrete);
            Cube(r,"Wall_West",new Vector3(-width*.5f, height*.5f,mid),new Vector3(.3f,height,length),concrete);
            Cube(r,"Wall_East",new Vector3(width*.5f, height*.5f,mid),new Vector3(.3f,height,length),concrete);
            if(cap)Cube(r,"RearWall",new Vector3(0,height*.5f,start),new Vector3(width,height,.3f),concrete);
            return r;
        }
        static void WallPortal(Transform p,float width,float z,float opening,float h)
        {
            float w=(width-opening)*.5f;
            Cube(p,"PortalWall_Left",new Vector3(-(opening+w)*.5f,h*.5f,z),new Vector3(w,h,.3f),concrete);
            Cube(p,"PortalWall_Right",new Vector3((opening+w)*.5f,h*.5f,z),new Vector3(w,h,.3f),concrete);
            Cube(p,"PortalLintel",new Vector3(0,(h+3)*.5f,z),new Vector3(opening,h-3,.3f),concrete);
        }
        static void DoorFrame(Transform p,float z,float width)
        {
            Cube(p,"SteelJamb_Left",new Vector3(-width*.5f,1.5f,z),new Vector3(.16f,3,.5f),metal);
            Cube(p,"SteelJamb_Right",new Vector3(width*.5f,1.5f,z),new Vector3(.16f,3,.5f),metal);
            Cube(p,"SteelHeader",new Vector3(0,3,z),new Vector3(width,.18f,.5f),metal);
        }
        static Light Fixture(Transform p,Vector3 pos,Color color,float intensity,float range)
        {
            Cube(p,"LightHousing",pos+Vector3.up*.1f,new Vector3(1.2f,.14f,.28f),metal);
            var strip=Cube(p,"LightStrip",pos,new Vector3(1,.05f,.2f),white);
            UnityEngine.Object.DestroyImmediate(strip.GetComponent<Collider>());
            var g=Node("FacilityLight",p);g.transform.localPosition=pos-Vector3.up*.2f;
            var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;return l;
        }
        static void Pipes(Transform p,float x,float start,float end,float y)
        {
            foreach(float side in new[]{-1f,1f})
            {
                var g=Primitive(p,PrimitiveType.Cylinder,"SupplyPipe",new Vector3(x*side,y,(start+end)*.5f),new Vector3(.22f,(end-start)*.5f,.22f),pipe);
                g.transform.localRotation=Quaternion.Euler(90,0,0);
                for(float z=start+2;z<end;z+=5)Cube(p,"PipeBracket",new Vector3(x*side,y,z),new Vector3(.35f,.45f,.12f),metal);
            }
        }
        static void Ramp(Transform p,string n,Vector3 pos,Vector3 scale,float angle)
        {var g=Cube(p,n,pos,scale,metal);g.transform.localRotation=Quaternion.Euler(angle,0,0);}
        static TMP_Text Sign(Transform p,string n,string content,Vector3 pos,Vector2 size,float fontSize)
        {
            var board=Cube(p,n+"_Backing",pos+Vector3.forward*.035f,new Vector3(size.x+.15f,size.y+.12f,.06f),metal);
            var g=Node(n,p);g.transform.localPosition=pos;var t=g.AddComponent<TextMeshPro>();
            t.font=font;t.fontSize=fontSize*10;t.text=content;t.alignment=TextAlignmentOptions.Center;t.color=new Color(.7f,.95f,.9f);
            t.rectTransform.sizeDelta=size;t.textWrappingMode=TextWrappingModes.Normal;
            return t;
        }
        static GameObject Trigger(Transform p,string n,Vector3 pos,Vector3 size)
        {
            var g=Node(n,p);g.transform.localPosition=pos;
            var c=g.AddComponent<BoxCollider>();c.size=size;c.isTrigger=true;
            var rb=g.AddComponent<Rigidbody>();rb.isKinematic=true;rb.useGravity=false;
            return g;
        }
        static void Zone(Transform p,string n,Vector3 pos,Vector3 size,MissionStage stage)
        {var z=Trigger(p,n,pos,size).AddComponent<MissionZoneTrigger>();Set(z,"mission",mission);Set(z,"requiredStage",(int)stage);}
        static ValveController Valve(Transform parent,string name,string label,Vector3 pos)
        {
            var root=Node(name,parent);root.transform.localPosition=pos;
            Cube(root.transform,"PipeMount",Vector3.forward*.28f,new Vector3(.7f,2.8f,.45f),pipe);
            var body=Primitive(root.transform,PrimitiveType.Cylinder,"ValveBody",Vector3.zero,new Vector3(.65f,.18f,.65f),metal);
            body.transform.localRotation=Quaternion.Euler(90,0,0);
            var handle=Node("Handle",root.transform);handle.transform.localPosition=new Vector3(0,0,-.25f);
            Cube(handle.transform,"Lever",Vector3.zero,new Vector3(1.1f,.12f,.13f),teal);
            Cube(handle.transform,"LeverTip",new Vector3(.48f,.13f,0),new Vector3(.14f,.38f,.18f),teal);
            var collider=root.AddComponent<BoxCollider>();collider.center=new Vector3(0,0,-.1f);collider.size=new Vector3(1.3f,1.25f,.6f);
            var status=Sign(root.transform,"ValveStatus",label+"\nOPEN",new Vector3(0,1.1f,-.05f),new Vector2(1.8f,.55f),.18f);
            var v=root.AddComponent<ValveController>();Set(v,"handle",handle.transform);Set(v,"statusText",status);Set(v,"valveLabel",label);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root,Root+"/Prefabs/"+name+".prefab",InteractionMode.AutomatedAction);
            Set(v,"mission",mission);Set(v,"hud",hud);
            return v;
        }
        static MainPumpController Pump(Transform parent,Vector3 pos)
        {
            var root=Node("MainPump",parent);root.transform.localPosition=pos;
            Cube(root.transform,"ControlCabinet",new Vector3(0,1.2f,.35f),new Vector3(2.8f,2.4f,.7f),metal);
            Cube(root.transform,"GreenPanel",new Vector3(0,1.8f,-.03f),new Vector3(2.3f,.8f,.05f),green);
            var switchG=Cube(root.transform,"PumpSwitch",new Vector3(0,1,-.15f),new Vector3(.18f,.6f,.2f),red);
            switchG.transform.localRotation=Quaternion.Euler(0,0,35);
            var run=Cube(root.transform,"Supply_ON",new Vector3(-.75f,1,-.08f),new Vector3(.3f,.3f,.1f),green);
            var off=Cube(root.transform,"Supply_OFF",new Vector3(.75f,1,-.08f),new Vector3(.3f,.3f,.1f),teal);off.SetActive(false);
            var label=Sign(root.transform,"PumpStatus","MAIN PUMP\nON / 공급 중",new Vector3(0,2.65f,-.05f),new Vector2(2.8f,.55f),.18f);
            var pump=root.AddComponent<MainPumpController>();Set(pump,"switchHandle",switchG.transform);Set(pump,"runningIndicator",run);Set(pump,"stoppedIndicator",off);Set(pump,"statusText",label);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root,Root+"/Prefabs/MainPump.prefab",InteractionMode.AutomatedAction);
            Set(pump,"mission",mission);
            var l1=Fixture(parent,new Vector3(-4,3.5f,47),new Color(.1f,1,.35f),3,10);
            var l2=Fixture(parent,new Vector3(4,3.5f,54),new Color(1,.12f,.06f),3,10);
            SetArray(pump,"controlLights",new UnityEngine.Object[]{l1,l2});
            return pump;
        }
        static void BuildExit(Transform parent)
        {
            var door=Cube(parent,"EmergencyDoor",new Vector3(0,1.5f,84),new Vector3(3.9f,3,.25f),metal);
            var modifier=door.AddComponent<NavMeshModifier>();modifier.ignoreFromBuild=true;
            var obstacle=door.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.carving=true;
            obstacle.size=Vector3.one;
            var status=Sign(parent,"ExitSign","EXIT / 비상 출입구\n급수 차단 후 개방",new Vector3(0,3.3f,83.7f),new Vector2(3.8f,.6f),.2f);
            var sensor=Trigger(parent,"EscapeDoor_Approach",new Vector3(0,1.5f,82),new Vector3(4.5f,3,2.5f));
            var controller=sensor.AddComponent<EscapeDoor>();
            Set(controller,"mission",mission);Set(controller,"hud",hud);Set(controller,"door",door.transform);Set(controller,"blocker",door.GetComponent<Collider>());Set(controller,"obstacle",obstacle);Set(controller,"statusText",status);
            var trigger=Trigger(parent,"EscapeTrigger",new Vector3(0,1.5f,87),new Vector3(4.5f,3,2)).AddComponent<EscapeTrigger>();
            Set(trigger,"mission",mission);Set(trigger,"door",controller);Set(trigger,"hud",hud);
        }
        static GameObject Spawn(string path,Transform parent,Vector3 pos,string name)
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(asset==null)throw new InvalidOperationException("Missing prefab "+path);
            var g=(GameObject)PrefabUtility.InstantiatePrefab(asset,SceneManager.GetActiveScene());
            g.name=name;g.transform.SetParent(parent,false);g.transform.position=pos;return g;
        }
        static void Item(Transform parent,string type,Vector3 pos)=>Spawn("Assets/Reservoir/Prefabs/Recovery/PF_"+type+".prefab",parent,pos,type+"_"+parent.childCount);
        static EnemyAI Enemy(Transform parent,string name,Vector3 pos)
        {
            var g=Spawn("Assets/Reservoir/Prefabs/FloodedPursuer.prefab",parent,pos,name);
            var ai=g.GetComponent<EnemyAI>();Set(ai,"player",player.transform);Set(ai,"playerHealth",player);return ai;
        }
        static GameObject Panel(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size,Color color)
        {
            var g=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Image));g.transform.SetParent(parent,false);
            var r=(RectTransform)g.transform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=pos;r.sizeDelta=size;
            var image=g.GetComponent<UnityEngine.UI.Image>();image.color=color;image.raycastTarget=false;return g;
        }
        static TMP_Text UIText(Transform parent,string name,string value,Vector2 anchor,Vector2 pos,Vector2 size,float fontSize)
        {
            var g=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI));g.transform.SetParent(parent,false);
            var t=g.GetComponent<TMP_Text>();t.font=font;t.text=value;t.fontSize=fontSize;t.color=Color.white;t.raycastTarget=false;
            var r=t.rectTransform;r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=pos;r.sizeDelta=size;
            t.textWrappingMode=TextWrappingModes.Normal;return t;
        }
        static void BuildUI(Transform canvas)
        {
            var overlay=new GameObject("MissionOverlay",typeof(RectTransform));overlay.transform.SetParent(canvas,false);
            var rect=(RectTransform)overlay.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var top=Panel(overlay.transform,"ObjectivePanel",new Vector2(0,1),new Vector2(36,-32),new Vector2(610,154),new Color(.025f,.07f,.08f,.9f));
            UIText(top.transform,"ObjectiveHeader","OBJECTIVE / 현재 목표",new Vector2(0,1),new Vector2(20,-14),new Vector2(570,26),18).color=new Color(.35f,.85f,.75f);
            var objective=UIText(top.transform,"Objective","지하 급수시설을 조사하십시오.",new Vector2(0,1),new Vector2(20,-51),new Vector2(570,55),27);
            var count=UIText(top.transform,"ValveCount","VALVES CLOSED   0 / 2",new Vector2(0,0),new Vector2(20,12),new Vector2(570,25),18);
            var sub=Panel(overlay.transform,"SubtitlePanel",new Vector2(.5f,0),new Vector2(0,196),new Vector2(1000,64),new Color(.015f,.03f,.035f,.86f));
            var line=UIText(sub.transform,"Subtitle","",new Vector2(.5f,.5f),Vector2.zero,new Vector2(960,50),27);line.alignment=TextAlignmentOptions.Center;
            sub.SetActive(false);
            var success=Panel(overlay.transform,"EscapeSuccess",new Vector2(.5f,.5f),Vector2.zero,new Vector2(1920,1080),new Color(.015f,.04f,.045f,.97f));
            var srect=(RectTransform)success.transform;srect.anchorMin=Vector2.zero;srect.anchorMax=Vector2.one;srect.offsetMin=srect.offsetMax=Vector2.zero;
            UIText(success.transform,"SuccessTitle","탈출 성공",new Vector2(.5f,.5f),new Vector2(0,60),new Vector2(900,100),64).alignment=TextAlignmentOptions.Center;
            UIText(success.transform,"SuccessBody","급수 공급을 차단하고 시설을 탈출했습니다.\n저수조 / STEP 05",new Vector2(.5f,.5f),new Vector2(0,-55),new Vector2(1000,100),28).alignment=TextAlignmentOptions.Center;
            success.SetActive(false);
            var mh=overlay.AddComponent<MissionHUD>();Set(mh,"objective",objective);Set(mh,"valveCount",count);Set(mh,"objectivePanel",top.transform);Set(mh,"successPanel",success);
            story=overlay.AddComponent<StorySubtitles>();Set(story,"label",line);Set(story,"panel",sub);
            PrefabUtility.SaveAsPrefabAssetAndConnect(overlay,Root+"/Prefabs/MissionOverlay.prefab",InteractionMode.AutomatedAction);
            Set(mh,"mission",mission);Set(mission,"subtitles",story);
        }
        static void Set(UnityEngine.Object target,string field,UnityEngine.Object value)
        {var s=new SerializedObject(target);s.FindProperty(field).objectReferenceValue=value;s.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.RecordPrefabInstancePropertyModifications(target);}
        static void Set(UnityEngine.Object target,string field,string value)
        {var s=new SerializedObject(target);s.FindProperty(field).stringValue=value;s.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.RecordPrefabInstancePropertyModifications(target);}
        static void Set(UnityEngine.Object target,string field,int value)
        {var s=new SerializedObject(target);s.FindProperty(field).intValue=value;s.ApplyModifiedPropertiesWithoutUndo();}
        static void SetArray(UnityEngine.Object target,string field,UnityEngine.Object[] values)
        {var s=new SerializedObject(target);var a=s.FindProperty(field);a.arraySize=values.Length;for(int i=0;i<values.Length;i++)a.GetArrayElementAtIndex(i).objectReferenceValue=values[i];s.ApplyModifiedPropertiesWithoutUndo();PrefabUtility.RecordPrefabInstancePropertyModifications(target);}
    }
}
