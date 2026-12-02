using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Reservoir;
using Reservoir.Editor;
using static Reservoir.Editor.SignagePainter;
using Object=UnityEngine.Object;

public static class KoreanFacilityDressing
{
    const string Root="Assets/_Game/KoreanFacility";
    const string Complex="청솔마을 2단지";
    static Transform sceneRoot;
    static readonly Dictionary<string,GameObject> Prefabs=new Dictionary<string,GameObject>();
    static readonly Dictionary<string,Material> Materials=new Dictionary<string,Material>();
    static readonly Dictionary<string,Mesh> Meshes=new Dictionary<string,Mesh>();
    static readonly List<string> Manifest=new List<string>();
    static readonly List<string> Checks=new List<string>();
    sealed class Design
    {
        public string id,title,sub,body,kind,pict;
        public float w,h;
        public Color band;
        public Design(string id,string title,string sub,string body,float w,float h,Color band,string kind="plate",string pict=null)
        {this.id=id;this.title=title;this.sub=sub;this.body=body;this.w=w;this.h=h;this.band=band;this.kind=kind;this.pict=pict;}
    }
    static Design[] Designs()=>new[]{
        new Design("mechanical_room","급수기계실","B2 · MECHANICAL ROOM","청솔마을 2단지  |  시설관리구역",.72f,.28f,Navy),
        new Design("staff_only","관계자 외 출입금지","시설관리 담당자 외 출입을 제한합니다","출입 전 관리사무소 확인  ·  내선 201",.50f,.35f,Red,"plate","ring"),
        new Design("electric","감전위험","분전반 · 전기설비","젖은 손으로 만지지 마십시오",.34f,.43f,Yellow,"warning","bolt"),
        new Design("flood","침수주의","바닥이 젖어 있습니다","이동 시 발밑을 확인하십시오",.40f,.48f,Yellow,"warning","drop"),
        new Design("lockout","작업중","밸브 조작금지","시설관리실 확인 후 조작\n담당 : 김 주임  /  내선 201",.14f,.22f,Red,"tag"),
        new Design("daily_check","급수설비 일일점검표","2026년 11월  /  지하 2층","",.21f,.297f,Navy,"inspection"),
        new Design("shift_note","야간근무자 전달사항","청솔마을 2단지 관리사무소","",.21f,.297f,Navy,"note"),
        new Design("extinguisher","소화기","FIRE EXTINGUISHER","물건을 쌓아두지 마십시오",.19f,.45f,Red,"fire","extinguisher"),
        new Design("drain_hose","배수호스","사용 후 밸브를 잠가 주세요","청솔마을 2단지 시설관리실",.28f,.13f,Green),
        new Design("waste","폐기물 임시보관","시설관리실 수거 예정","일반 쓰레기 투기금지",.32f,.23f,Green),
        new Design("cleaning_water","청소용수","마시지 마십시오","용도 외 사용금지",.13f,.16f,Blue,"paper"),
        new Design("wet_floor","미끄럼주의","CAUTION · WET FLOOR","바닥이 젖어 있습니다",.245f,.36f,Yellow,"warning","triangle"),
        new Design("tank_hatch","저수조 점검구","추락주의 · 덮개 임의개방 금지","사용 후 덮개 및 잠금상태 확인",.55f,.22f,Yellow),
        new Design("valve_a","급수 차단밸브 A","A 계통 · P-01 연결","임의 조작금지  /  시설관리실",.25f,.17f,Green),
        new Design("contact","시설관리 안내","누수 · 침수 발견 시 연락 바랍니다","관리사무소  내선 201\n야간 당직자 확인 후 출입하십시오",.38f,.27f,Navy)
    };
    static TMP_Text T(SignagePainter p,float x,float y,float w,float h,string text,float size,Color color,bool bold=false,TextAlignmentOptions align=TextAlignmentOptions.TopLeft)
    {
        var t=p.Text(x,y,w,h,text,size,color,align,bold);t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=size*.82f;
        t.textWrappingMode=TextWrappingModes.NoWrap;return t;
    }
    static void Draw(SignagePainter p,Design d)
    {
        float W=p.W,H=p.H;
        p.Box(0,0,W,H,d.kind=="warning"?Yellow:d.kind=="fire"?Red:d.kind=="tag"?Paper:White);
        p.Frame(12,12,W-24,H-24,3,d.kind=="fire"?White:Grey);
        if(d.kind=="inspection")
        {
            T(p,40,44,W-80,80,d.title,56,Ink,true,TextAlignmentOptions.Center);
            T(p,48,132,W-96,42,d.sub,29,Grey);
            T(p,48,184,W-96,34,"점검자 : 김 민 수       확인 : 시설관리실",27,Ink);
            float y=260,row=100;float[] xs={40,485,655,825,W-40};
            for(int i=0;i<10;i++)p.HLine(40,y+i*row,W-80,2,Grey);
            foreach(float x in xs)p.VLine(x,y,row*9,2,Grey);
            p.Box(41,y+1,W-82,row-2,new Color(.85f,.88f,.86f));
            T(p,56,y+28,405,56,"점 검 항 목",32,Ink,true);
            for(int c=0;c<3;c++)T(p,xs[c+1]+12,y+28,145,50,"11 / "+(20+c),27,Ink,true);
            string[] rows={"펌프 운전 · 진동","급수 압력","배관 누수","저수조 수위","집수정 배수펌프","전기실 누전 여부","출입문 잠금","비고"};
            for(int r=0;r<rows.Length;r++)
            {
                T(p,56,y+(r+1)*row+28,405,55,rows[r],31,Ink);
                for(int c=0;c<3;c++)p.Hand(xs[c+1]+25,y+(r+1)*row+28,135,60,r==7?(c==2?"재확인":"-"):"양호",30,c-2,Pen);
            }
            T(p,45,H-117,W-90,36,"청솔마을 2단지  ·  지하급수시설",27,Grey);
            p.Hand(49,H-75,W-90,42,"11/23  B계통 배관 진동 확인 요망",31,-1,Red);return;
        }
        if(d.kind=="note")
        {
            p.Box(0,0,W,H,Paper);T(p,55,60,W-110,90,d.title,55,Ink,true);
            T(p,55,155,W-110,50,d.sub,30,Grey);p.HLine(55,225,W-110,3,Ink);
            string[] lines={"11 / 23   02 : 10","B계통 배관에서 울림 반복.","펌프실 앞 바닥에 물이 고여 있음.","배수호스는 사용 후 제자리에.","작업 후 출입문 잠금 확인.","이상 발생 시 당직자에게 연락."};
            for(int i=0;i<lines.Length;i++){p.HLine(55,330+i*124,W-110,1,new Color(.7f,.73f,.73f));p.Hand(67,259+i*124,W-130,82,lines[i],38,i%2==0?-1:1);}
            p.Ring(W-153,H-155,76,new Color(.67f,.11f,.1f,.8f));
            T(p,W-218,H-195,140,92,"확 인\n관리실",32,Red,true,TextAlignmentOptions.Center);
            p.Hand(55,H-125,570,74,"시설반  김 주임",40,-2,Pen);return;
        }
        if(d.kind=="fire")
        {
            p.Pict("extinguisher",W*.25f,H*.09f,W*.5f,H*.35f,White);
            T(p,25,H*.51f,W-50,H*.18f,"소 화 기",W*.2f,White,true,TextAlignmentOptions.Center);
            T(p,25,H*.72f,W-50,H*.07f,d.sub,27,White,true,TextAlignmentOptions.Center);
            T(p,25,H*.85f,W-50,H*.08f,d.body,30,White,false,TextAlignmentOptions.Center);return;
        }
        if(d.kind=="warning")
        {
            float icon=Mathf.Min(W*.46f,H*.34f),ix=(W-icon)/2,iy=H*.065f;
            p.Pict("triangle",ix,iy,icon,icon,Black);p.Pict("triangleInner",ix,iy,icon,icon,Yellow);
            p.Pict(d.pict=="bolt"?"bolt":d.pict=="drop"?"drop":"excl",ix+icon*.22f,iy+icon*.18f,icon*.56f,icon*.56f,Black);
            T(p,25,H*.48f,W-50,H*.16f,d.title,W*.148f,Black,true,TextAlignmentOptions.Center);
            T(p,25,H*.68f,W-50,H*.1f,d.sub,W*.054f,Black,true,TextAlignmentOptions.Center);
            T(p,25,H*.82f,W-50,H*.10f,d.body,W*.048f,Black,false,TextAlignmentOptions.Center);
            p.Stripes(0,H-32,W,32,Yellow,Black);return;
        }
        if(d.kind=="tag")
        {
            p.Box(0,0,W,H,Red);p.Box(25,H*.39f,W-50,H*.55f,Paper);
            T(p,30,H*.09f,W-60,H*.24f,d.title,W*.22f,White,true,TextAlignmentOptions.Center);
            T(p,35,H*.46f,W-70,H*.14f,d.sub,W*.11f,Ink,true,TextAlignmentOptions.Center);
            T(p,35,H*.66f,W-70,H*.20f,d.body,W*.052f,Ink,false,TextAlignmentOptions.Center);return;
        }
        p.Box(0,0,W,H*.25f,d.band);
        T(p,30,H*.045f,W-60,H*.17f,d.title,W*(d.id=="mechanical_room"?.115f:.096f),d.band==Yellow?Black:White,true,TextAlignmentOptions.Center);
        T(p,28,H*.36f,W-56,H*.19f,d.sub,W*.047f,Ink,true,TextAlignmentOptions.Center);
        T(p,28,H*.65f,W-56,H*.23f,d.body,W*.038f,Grey,false,TextAlignmentOptions.Center);
    }
    static Material Plain(string id,Color color,float metal=0,float smooth=.22f)
    {
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.name="M_KF_"+id;
        mat.SetColor("_BaseColor",color);mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",smooth);mat.enableInstancing=true;
        AssetDatabase.CreateAsset(mat,Root+"/Materials/"+mat.name+".mat");Materials[id]=mat;return mat;
    }
    static Material Surface(string path)=>AssetDatabase.LoadAssetAtPath<Material>(path);
    static GameObject Box(Transform parent,string name,Vector3 position,Vector3 size,Material material)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent,false);g.transform.localPosition=position;g.transform.localScale=size;g.GetComponent<Renderer>().sharedMaterial=material;g.isStatic=true;return g;
    }
    static GameObject Cylinder(Transform parent,string name,Vector3 point,float radius,float height,Material mat)
    {
        var g=GameObject.CreatePrimitive(PrimitiveType.Cylinder);g.name=name;Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent,false);g.transform.localPosition=point;g.transform.localScale=new Vector3(radius*2,height/2,radius*2);g.GetComponent<Renderer>().sharedMaterial=mat;g.isStatic=true;return g;
    }
    static Mesh Quad(float w,float h)
    {
        string key="face_"+w.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+"_"+h.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);
        if(Meshes.TryGetValue(key,out var saved))return saved;
        var m=new Mesh{name=key};m.vertices=new[]{new Vector3(-w/2,-h/2,0),new Vector3(w/2,-h/2,0),new Vector3(-w/2,h/2,0),new Vector3(w/2,h/2,0)};
        m.uv=new[]{new Vector2(0,0),new Vector2(1,0),new Vector2(0,1),new Vector2(1,1)};
        m.normals=new[]{Vector3.back,Vector3.back,Vector3.back,Vector3.back};m.tangents=Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();
        m.triangles=new[]{0,2,1,2,3,1};m.RecalculateBounds();Unwrapping.GenerateSecondaryUVSet(m);AssetDatabase.CreateAsset(m,Root+"/Meshes/"+key+".asset");Meshes[key]=m;return m;
    }
    static void Face(Transform parent,string id,float w,float h,Vector3 position)
    {
        var g=new GameObject("Label_"+id,typeof(MeshFilter),typeof(MeshRenderer));g.transform.SetParent(parent,false);g.transform.localPosition=position;
        g.GetComponent<MeshFilter>().sharedMesh=Quad(w,h);g.GetComponent<MeshRenderer>().sharedMaterial=Materials[id];g.isStatic=true;
    }
    static void Save(GameObject go,string id)
    {
        go.name="KF_"+id;go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        var asset=PrefabUtility.SaveAsPrefabAsset(go,Root+"/Prefabs/"+go.name+".prefab");AssetDatabase.SetLabels(asset,new[]{"KoreanFacility","Basement","Korean"});Prefabs[id]=asset;Object.DestroyImmediate(go);
    }
    static void Sign(Design d,int seed)
    {
        int width=d.id=="daily_check"||d.id=="shift_note"?1024:900;
        int height=Mathf.RoundToInt(width*d.h/d.w);
        Texture2D texture;using(var painter=new SignagePainter(width,height,White))
        {Draw(painter,d);texture=painter.Bake(d.kind=="warning"?.48f:.38f,seed,d.kind=="paper"||d.kind=="note"||d.kind=="inspection",d.kind=="plate");}
        string file=Root+"/Textures/"+d.id+".png";File.WriteAllBytes(file,texture.EncodeToPNG());Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(file,ImportAssetOptions.ForceUpdate);
        var importer=(TextureImporter)AssetImporter.GetAtPath(file);importer.wrapMode=TextureWrapMode.Clamp;importer.mipmapEnabled=true;importer.anisoLevel=4;importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.CompressedHQ;importer.SaveAndReimport();
        var mat=Plain(d.id,Color.white,d.kind=="plate"?.15f:0,d.kind=="paper"?.12f:.27f);mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(file));
        var root=new GameObject("Sign");float depth=d.kind=="paper"||d.kind=="inspection"||d.kind=="note"?.0015f:.008f;
        Box(root.transform,"Backing",new Vector3(0,0,depth/2),new Vector3(d.w+.006f,d.h+.006f,depth),Materials["Steel"]);
        Face(root.transform,d.id,d.w,d.h,new Vector3(0,0,-.001f));
        if(d.kind=="plate"||d.kind=="fire")
            foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1})
                Box(root.transform,"Rivet",new Vector3(x*(d.w/2-.014f),y*(d.h/2-.014f),-.002f),new Vector3(.005f,.005f,.002f),Materials["Steel"]);
        if(d.kind=="tag")Box(root.transform,"TagTie",new Vector3(0,d.h/2+.025f,.007f),new Vector3(.004f,.06f,.004f),Materials["Steel"]);
        Save(root,d.id);Manifest.Add(d.id+" | "+d.w+" x "+d.h+" m | "+d.title+" | "+d.sub+" | "+d.body.Replace("\n"," / "));
    }
    static Bounds BoundsOf(GameObject go)
    {var rs=go.GetComponentsInChildren<Renderer>(true);var b=rs[0].bounds;for(int i=1;i<rs.Length;i++)b.Encapsulate(rs[i].bounds);return b;}
    static GameObject Model(Transform parent,string id,Vector3 position,float height,float yaw=0)
    {
        string file=Directory.GetFiles("Assets/_Game/Realistic/Models/"+id,"*.fbx").First().Replace("\\","/");
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(file);var go=(GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.name=id;go.transform.SetParent(parent,false);go.transform.localRotation=Quaternion.Euler(0,yaw,0);
        var b=BoundsOf(go);float factor=height/Mathf.Max(.001f,b.size.y);go.transform.localScale*=factor;b=BoundsOf(go);
        go.transform.position+=parent.TransformPoint(position)-new Vector3(b.center.x,b.min.y,b.center.z);
        foreach(var col in go.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(col);
        return go;
    }
    static void ChildSign(Transform parent,string id,Vector3 position,Quaternion? rotation=null)
    {
        var g=(GameObject)PrefabUtility.InstantiatePrefab(Prefabs[id]);g.transform.SetParent(parent,false);
        g.transform.localPosition=position;g.transform.localRotation=rotation??Quaternion.identity;
    }
    static void Kits()
    {
        var notice=new GameObject("NoticeBoard");
        Box(notice.transform,"Backplate",new Vector3(0,0,.018f),new Vector3(.86f,.68f,.035f),Materials["Paint"]);
        Box(notice.transform,"Cork",new Vector3(0,-.035f,-.003f),new Vector3(.80f,.55f,.01f),Materials["Cork"]);
        Face(notice.transform,"contact",.76f,.115f,new Vector3(0,.25f,-.01f));
        ChildSign(notice.transform,"daily_check",new Vector3(-.24f,-.035f,-.015f));
        ChildSign(notice.transform,"shift_note",new Vector3(.02f,-.04f,-.018f),Quaternion.Euler(0,0,2));
        ChildSign(notice.transform,"lockout",new Vector3(.275f,-.07f,-.018f),Quaternion.Euler(0,0,-4));
        foreach(int x in new[]{-1,1})foreach(int y in new[]{-1,1})Box(notice.transform,"Frame",new Vector3(x*.415f,y*.325f,0),new Vector3(.025f,.025f,.05f),Materials["Steel"]);
        Save(notice,"notice_board");

        var clipboard=new GameObject("InspectionClipboard");
        Box(clipboard.transform,"Board",new Vector3(0,0,.007f),new Vector3(.242f,.335f,.014f),Materials["Cork"]);
        ChildSign(clipboard.transform,"daily_check",new Vector3(0,-.005f,-.002f));
        Box(clipboard.transform,"SpringClip",new Vector3(0,.145f,-.013f),new Vector3(.078f,.026f,.014f),Materials["Steel"]);
        Save(clipboard,"inspection_clipboard");

        var stand=new GameObject("WetFloorStand");
        foreach(int side in new[]{-1,1})
        {
            var panel=new GameObject("FoldingPanel");panel.transform.SetParent(stand.transform,false);
            panel.transform.localPosition=new Vector3(0,.275f,side*.075f);
            panel.transform.localRotation=Quaternion.Euler(16,side<0?0:180,0);
            Box(panel.transform,"PlasticPanel",new Vector3(0,-.04f,0),new Vector3(.30f,.47f,.016f),Materials["Yellow"]);
            Box(panel.transform,"HandleLeft",new Vector3(-.132f,.225f,0),new Vector3(.036f,.10f,.016f),Materials["Yellow"]);
            Box(panel.transform,"HandleRight",new Vector3(.132f,.225f,0),new Vector3(.036f,.10f,.016f),Materials["Yellow"]);
            Box(panel.transform,"HandleTop",new Vector3(0,.272f,0),new Vector3(.30f,.026f,.016f),Materials["Yellow"]);
            Face(panel.transform,"wet_floor",.245f,.36f,new Vector3(0,-.045f,-.009f));
        }
        Box(stand.transform,"Hinge",new Vector3(0,.54f,0),new Vector3(.27f,.015f,.015f),Materials["Steel"]);
        Save(stand,"wet_floor_stand");

        var fire=new GameObject("FirePoint");
        Box(fire.transform,"Base",new Vector3(0,.018f,0),new Vector3(.28f,.036f,.23f),Materials["Red"]);
        Model(fire.transform,"korean_fire_extinguisher_01",new Vector3(0,.038f,0),.55f);
        Box(fire.transform,"Mount",new Vector3(0,.63f,.11f),new Vector3(.045f,1.20f,.025f),Materials["Steel"]);
        ChildSign(fire.transform,"extinguisher",new Vector3(0,.92f,.095f));
        Save(fire,"fire_point");

        var hose=new GameObject("HoseStation");
        Model(hose.transform,"garden_hose_wall_mounted_01",new Vector3(0,0,.04f),.55f);
        ChildSign(hose.transform,"drain_hose",new Vector3(0,.68f,0));
        Save(hose,"drain_hose_station");

        var kit=new GameObject("JanitorSupplies");
        Model(kit.transform,"plastic_crate_01",new Vector3(0,0,0),.26f);
        var can=Model(kit.transform,"plastic_jerrycan",new Vector3(.08f,.27f,.02f),.35f,180);
        ChildSign(kit.transform,"cleaning_water",new Vector3(.08f,.43f,-.135f));
        Model(kit.transform,"multi_cleaner_bottle",new Vector3(-.12f,.27f,-.02f),.23f,15);
        Save(kit,"janitor_supplies");
    }
    static GameObject Place(string id,Vector3 position,Quaternion rotation)
    {
        var g=(GameObject)PrefabUtility.InstantiatePrefab(Prefabs[id]);g.transform.SetParent(sceneRoot,true);
        g.transform.SetPositionAndRotation(position,rotation);g.name="KF_"+id;
        return g;
    }
    static GameObject Wall(string id,Vector3 center,Vector3 outward,float max=1.6f)
    {
        var origin=center+outward*.6f;var hits=Physics.RaycastAll(origin,-outward,max,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        var hit=hits.Where(h=>Vector3.Dot(h.normal,outward)>.62f&&!h.transform.IsChildOf(sceneRoot))
            .OrderBy(h=>h.distance).FirstOrDefault();
        var point=hit.collider!=null?hit.point+outward*.028f:center;
        var g=Place(id,point,Quaternion.LookRotation(-outward,Vector3.up));
        Checks.Add(id+": wall mounting "+(hit.collider!=null?"raycast "+hit.collider.name:"authored anchor"));
        return g;
    }
    static float Floor(Vector3 desired)
    {
        var hits=Physics.RaycastAll(desired+Vector3.up*2.7f,Vector3.down,5f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        var valid=hits.Where(h=>h.normal.y>.7f&&!h.transform.IsChildOf(sceneRoot)&&h.point.y<desired.y+1.8f).OrderByDescending(h=>h.point.y).ToArray();
        return valid.Length>0?valid[0].point.y+.008f:desired.y;
    }
    static GameObject FloorPlace(string id,Vector3 point,float yaw=0,bool solid=true)
    {
        point.y=Floor(point);var g=Place(id,point,Quaternion.Euler(0,yaw,0));
        if(solid)
        {
            var b=BoundsOf(g);var c=g.AddComponent<BoxCollider>();c.center=g.transform.InverseTransformPoint(b.center);
            var local=new Bounds();bool first=true;foreach(var r in g.GetComponentsInChildren<Renderer>(true))
            {for(int i=0;i<8;i++){var q=r.bounds.center+Vector3.Scale(r.bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));if(first){local=new Bounds(g.transform.InverseTransformPoint(q),Vector3.zero);first=false;}else local.Encapsulate(g.transform.InverseTransformPoint(q));}}
            c.center=local.center;c.size=local.size;
            var obstacle=g.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.center=c.center;obstacle.size=c.size;obstacle.carving=true;obstacle.carveOnlyStationary=true;
        }
        return g;
    }
    public static string Apply()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Apply in Edit Mode");
        var scene=SceneManager.GetActiveScene();if(scene.path!="Assets/_Game/Scenes/Level_Reservoir_Final.unity")throw new Exception("Open final level");
        if(GameObject.Find("KoreanFacilityDressing")!=null || Directory.Exists(Root))throw new Exception("Korean facility set already exists");
        string backup=Path.GetFullPath("Backups/KoreanFacility/"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));Directory.CreateDirectory(backup);
        if(!EditorSceneManager.SaveScene(scene,Path.Combine(backup,"Level_Reservoir_Final.before.unity"),true))throw new Exception("Scene backup failed");
        File.Copy("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset",Path.Combine(backup,"SurvivalKoreanSDF.before.asset"));
        File.WriteAllText("AgentScripts/KoreanFacilityBackup.txt",backup);
        foreach(var dir in new[]{"Textures","Materials","Meshes","Prefabs"})Directory.CreateDirectory(Root+"/"+dir);AssetDatabase.Refresh();
        sceneRoot=new GameObject("KoreanFacilityDressing").transform;Prefabs.Clear();Materials.Clear();Meshes.Clear();Manifest.Clear();Checks.Clear();
        Materials["Steel"]=Surface("Assets/_Game/UndergroundWalls/Materials/M_UW_Steel.mat");
        if(Materials["Steel"]==null)Materials["Steel"]=Plain("Steel",new Color(.28f,.31f,.31f),.7f,.32f);
        Materials["Paint"]=Plain("Paint",new Color(.19f,.27f,.22f),.4f,.28f);
        Materials["Cork"]=Plain("Cork",new Color(.34f,.25f,.13f));
        Materials["Yellow"]=Plain("SafetyYellow",new Color(.72f,.55f,.10f),0,.24f);
        Materials["Red"]=Plain("FireRed",new Color(.46f,.055f,.035f),.2f,.3f);
        int seed=91;foreach(var d in Designs())Sign(d,seed++);
        Kits();
        Wall("mechanical_room",new Vector3(-3.65f,2.35f,5.6f),Vector3.right);
        Wall("staff_only",new Vector3(-3.65f,1.6f,5.6f),Vector3.right);
        Wall("notice_board",new Vector3(-3.65f,1.70f,8),Vector3.right);
        Wall("contact",new Vector3(3.65f,1.7f,7.4f),Vector3.left);
        Wall("electric",new Vector3(3.65f,1.6f,12.7f),Vector3.left);
        Wall("drain_hose_station",new Vector3(-3.65f,1.0f,14.8f),Vector3.right);
        FloorPlace("fire_point",new Vector3(3.3f,0,15.3f),90);
        FloorPlace("janitor_supplies",new Vector3(-3.18f,0,15.3f),-90);
        Wall("tank_hatch",new Vector3(9.5f,1.8f,22.2f),Vector3.left);
        Wall("flood",new Vector3(9.5f,1.5f,32.3f),Vector3.left);
        Wall("staff_only",new Vector3(-9.5f,1.8f,27.5f),Vector3.right);
        Wall("notice_board",new Vector3(-3.4f,1.85f,42.35f),Vector3.forward);
        Wall("electric",new Vector3(6.5f,1.7f,52),Vector3.left);
        Wall("shift_note",new Vector3(-6.5f,1.6f,46),Vector3.right);
        var desk=Object.FindObjectsByType<Transform>().FirstOrDefault(t=>t.name=="CC0_metal_office_desk");
        if(desk!=null)
        {
            var b=BoundsOf(desk.gameObject);Place("inspection_clipboard",new Vector3(b.center.x+.24f,b.max.y+.018f,b.center.z),Quaternion.Euler(90,0,12));
        }
        FloorPlace("wet_floor_stand",new Vector3(-5.7f,0,54.8f),-35);
        FloorPlace("fire_point",new Vector3(5.8f,0,55.8f),90);
        Wall("waste",new Vector3(-25,1.1f,43.1f),Vector3.forward);
        FloorPlace("janitor_supplies",new Vector3(-25.8f,0,54.5f),170);
        Wall("contact",new Vector3(25,1.8f,55),Vector3.back);
        Wall("flood",new Vector3(22.5f,1.5f,43.1f),Vector3.forward);
        Wall("electric",new Vector3(-1.95f,1.65f,61.5f),Vector3.right);
        FloorPlace("wet_floor_stand",new Vector3(-1.72f,0,63.7f),-10);
        Wall("staff_only",new Vector3(1.95f,1.75f,77),Vector3.left);
        Wall("tank_hatch",new Vector3(-1.95f,1.5f,85),Vector3.right);
        foreach(var valve in Object.FindObjectsByType<ValveController>())
        {
            var p=valve.transform.position;var tag=Place("lockout",p+new Vector3(.22f,.25f,-.08f),Quaternion.identity);tag.name="KF_Lockout_"+valve.name;
            if(valve.name.Contains("A"))Place("valve_a",p+new Vector3(0,.65f,.01f),Quaternion.identity);
        }
        foreach(var pair in Prefabs)
        {
            var renderers=pair.Value.GetComponentsInChildren<Renderer>(true);
            if(renderers.Length==0 || renderers.Any(r=>r.sharedMaterials.Any(m=>m==null || m.shader==null || m.shader.name.Contains("InternalErrorShader"))))
                throw new Exception("Missing render material: "+pair.Key);
        }
        int count=sceneRoot.childCount;
        var pistol=Object.FindAnyObjectByType<PistolViewModel>();
        if(pistol==null || !pistol.eventClips.Any(c=>c!=null&&c.name=="Gun Reload Sound Effect-(HD)"))throw new Exception("Reload clip was lost");
        if(Object.FindAnyObjectByType<BasementDread>()==null)throw new Exception("Horror pass was lost");
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        File.WriteAllLines(Root+"/ASSET_LIST.txt",Manifest.Concat(Checks),new UTF8Encoding(false));
        File.WriteAllText(Root+"/CREDITS.txt","New Hangul signage and kit assemblies authored for "+Complex+". Existing project SignagePainter and Korean font reused. Selected CC0 models remain dependent on Assets/_Game/Realistic; see that folder's CREDITS.md.");
        AssetDatabase.Refresh();
        return Designs().Length+" sign designs, "+(Prefabs.Count-Designs().Length)+" assembled prop prefabs; "+count+" placements. Backup="+backup;
    }
}
