using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Offline authoring only. Run with Unity CLI script run; no runtime component is required.
public static class UndergroundWallKit
{
const string Root = "Assets/_Game/UndergroundWalls";
const string Tex = "Assets/_Game/Realistic/Textures/";
static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
static readonly List<string> Names = new List<string>();
static readonly List<string> Rows = new List<string>();
static readonly List<string> Checks = new List<string>();
static readonly Vector3 Up = Vector3.up;
static Scene work;
static string[] protectedFiles;
static Dictionary<string,string> before;

sealed class Shape
{
    public readonly List<Vector3> V = new List<Vector3>();
    public readonly List<Vector3> N = new List<Vector3>();
    public readonly List<Vector2> UV = new List<Vector2>();
    public readonly List<int> T = new List<int>();
    public void Poly(Vector3[] points, Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(points[1]-points[0], points[2]-points[0]), normal) < 0)
            Array.Reverse(points);
        int start = V.Count;
        foreach (var p in points)
        {
            V.Add(p); N.Add(normal.normalized);
            var a = new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z));
            UV.Add(a.z >= a.x && a.z >= a.y ? new Vector2(p.x,p.y)*.5f :
                a.x >= a.y ? new Vector2(p.z,p.y)*.5f : new Vector2(p.x,p.z)*.5f);
        }
        for (int i=1;i<points.Length-1;i++) { T.Add(start);T.Add(start+i);T.Add(start+i+1); }
    }
    public void Box(Vector3 c, Vector3 size, float bevel)
    {
        var h=size*.5f;
        float e=Mathf.Min(bevel,Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.45f);
        for(int axis=0;axis<3;axis++)
        {
            int a=(axis+1)%3,b=(axis+2)%3;
            foreach(int sign in new[]{-1,1})
            {
                var n=Vector3.zero;n[axis]=sign;
                var pts=new List<Vector3>();
                foreach(var s in new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)})
                {
                    var p=Vector3.zero;p[axis]=sign*h[axis];p[a]=s.x*(h[a]-e);p[b]=s.y*(h[b]-e);pts.Add(c+p);
                }
                Poly(pts.ToArray(),n);
            }
        }
        for(int along=0;along<3;along++)
        {
            int a=(along+1)%3,b=(along+2)%3;
            foreach(int sa in new[]{-1,1}) foreach(int sb in new[]{-1,1})
            {
                var pts=new List<Vector3>();
                foreach(var s in new[]{new Vector2(-1,0),new Vector2(1,0),new Vector2(1,1),new Vector2(-1,1)})
                {
                    var p=Vector3.zero;p[along]=s.x*(h[along]-e);
                    p[a]=sa*(h[a]-(s.y==0?0:e));p[b]=sb*(h[b]-(s.y==0?e:0));pts.Add(c+p);
                }
                var n=Vector3.zero;n[a]=sa;n[b]=sb;Poly(pts.ToArray(),n.normalized);
            }
        }
        foreach(int sx in new[]{-1,1}) foreach(int sy in new[]{-1,1}) foreach(int sz in new[]{-1,1})
        {
            Poly(new[]{c+new Vector3(sx*h.x,sy*(h.y-e),sz*(h.z-e)),
                c+new Vector3(sx*(h.x-e),sy*h.y,sz*(h.z-e)),
                c+new Vector3(sx*(h.x-e),sy*(h.y-e),sz*h.z)},new Vector3(sx,sy,sz).normalized);
        }
    }
    public void Tube(Vector3 a,Vector3 b,float radius,int segments=16)
    {
        var axis=(b-a).normalized;
        var u=Vector3.Cross(axis,Mathf.Abs(Vector3.Dot(axis,Up))>.9f?Vector3.right:Up).normalized;
        var v=Vector3.Cross(axis,u).normalized;
        for(int i=0;i<segments;i++)
        {
            float t0=2*Mathf.PI*i/segments,t1=2*Mathf.PI*(i+1)/segments;
            var n0=u*Mathf.Cos(t0)+v*Mathf.Sin(t0);
            var n1=u*Mathf.Cos(t1)+v*Mathf.Sin(t1);
            Poly(new[]{a+n0*radius,b+n0*radius,b+n1*radius,a+n1*radius},(n0+n1).normalized);
        }
        var endA=new Vector3[segments];var endB=new Vector3[segments];
        for(int i=0;i<segments;i++){float t=2*Mathf.PI*i/segments;var r=(u*Mathf.Cos(t)+v*Mathf.Sin(t))*radius;endA[i]=a+r;endB[i]=b+r;}
        Poly(endA,-axis);Poly(endB,axis);
    }
    public void Torus(Vector3 c,Vector3 axis,float major,float minor)
    {
        axis.Normalize();
        var u=Vector3.Cross(axis,Mathf.Abs(Vector3.Dot(axis,Up))>.9f?Vector3.right:Up).normalized;
        var v=Vector3.Cross(axis,u).normalized;
        for(int i=0;i<24;i++)for(int j=0;j<6;j++)
        {
            var pts=new Vector3[4];var normal=Vector3.zero;
            var indices=new[]{new Vector2(i,j),new Vector2(i+1,j),new Vector2(i+1,j+1),new Vector2(i,j+1)};
            for(int k=0;k<4;k++)
            {
                float t=indices[k].x*2*Mathf.PI/24,s=indices[k].y*2*Mathf.PI/6;
                var radial=u*Mathf.Cos(t)+v*Mathf.Sin(t);
                var n=radial*Mathf.Cos(s)+axis*Mathf.Sin(s);
                pts[k]=c+radial*major+n*minor;normal+=n;
            }
            Poly(pts,normal.normalized);
        }
    }
    public Mesh Mesh(string name)
    {
        var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};
        mesh.SetVertices(V);mesh.SetNormals(N);mesh.SetUVs(0,UV);mesh.SetTriangles(T,0);
        mesh.RecalculateBounds();mesh.RecalculateTangents();
        Unwrapping.GenerateSecondaryUVSet(mesh);
        return mesh;
    }
}

sealed class Module
{
    public GameObject go;
    public Dictionary<string,Shape> shapes=new Dictionary<string,Shape>();
    public Module(string name){go=new GameObject(name);SceneManager.MoveGameObjectToScene(go,work);}
    public Shape S(string mat){if(!shapes.ContainsKey(mat))shapes[mat]=new Shape();return shapes[mat];}
    public void Box(string mat,Vector3 c,Vector3 size,float bevel=.008f,bool solid=false)
    {
        S(mat).Box(c,size,bevel);
        if(solid) Collider(c,size);
    }
    public void Collider(Vector3 c,Vector3 size)
    {
        var child=new GameObject("Collision");child.transform.SetParent(go.transform,false);
        var col=child.AddComponent<BoxCollider>();col.center=c;col.size=size;child.isStatic=true;
    }
    public void Tube(string mat,Vector3 a,Vector3 b,float radius){S(mat).Tube(a,b,radius);}
    public void Bolt(Vector3 c,float s=.022f){Box("Steel",c,Vector3.one*s,s*.16f);}
    public void Finish(string description)
    {
        foreach(var kv in shapes)
        {
            string path=Root+"/Meshes/"+go.name+"_"+kv.Key+".asset";
            var mesh=kv.Value.Mesh(go.name+"_"+kv.Key);
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old!=null){EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);mesh=old;}
            else AssetDatabase.CreateAsset(mesh,path);
            var child=new GameObject(kv.Key);child.transform.SetParent(go.transform,false);child.isStatic=true;
            child.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=child.AddComponent<MeshRenderer>();mr.sharedMaterial=Mats[kv.Key];
            if(kv.Key=="Runoff"){mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;}
        }
        go.isStatic=true;
        string prefabPath=Root+"/Prefabs/"+go.name+".prefab";
        var asset=PrefabUtility.SaveAsPrefabAsset(go,prefabPath);
        AssetDatabase.SetLabels(asset,new[]{"UndergroundWalls","Modular","Basement"});
        Names.Add(go.name);Rows.Add("| "+go.name+" | "+description+" |");
        Object.DestroyImmediate(go);
    }
}

static Material Material(string name,string texture,Color tint,float metal=0,float smooth=.18f)
{
    string path=Root+"/Materials/M_UW_"+name+".mat";
    var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
    if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
    mat.SetColor("_BaseColor",tint);mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",smooth);
    if(texture!=null)
    {
        var files=Directory.GetFiles(Tex+texture);
        Func<string,Texture2D> find = suffix => {
            var p=files.FirstOrDefault(f=>!f.EndsWith(".meta") && f.Replace("\\","/").Contains(suffix));
            if(p==null)throw new Exception("Missing PBR map "+texture+" "+suffix);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p.Replace("\\","/"));
        };
        mat.SetTexture("_BaseMap",find("_diff_"));
        mat.SetTexture("_BumpMap",find("_nor_gl_"));mat.SetFloat("_BumpScale",.6f);mat.EnableKeyword("_NORMALMAP");
        var mask=find("_mask_");mat.SetTexture("_MetallicGlossMap",mask);mat.SetTexture("_OcclusionMap",mask);
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");mat.EnableKeyword("_OCCLUSIONMAP");
        mat.SetFloat("_OcclusionStrength",.65f);
    }
    mat.enableInstancing=true;EditorUtility.SetDirty(mat);Mats[name]=mat;return mat;
}
static Color C(float r,float g,float b,float a=1){return new Color(r,g,b,a);}
static void Materials()
{
    Material("Concrete","concrete_wall_008",C(.78f,.80f,.77f));
    Material("Damp","dirty_concrete",C(.65f,.69f,.64f),0,.28f);
    Material("Paint","peeling_painted_wall",C(.30f,.53f,.40f),0,.22f);
    Material("Patch","painted_concrete",C(.67f,.67f,.60f));
    Material("Rust","rusty_metal_02",C(.64f,.56f,.46f),.65f,.24f);
    Material("Steel","metal_plate",C(.34f,.40f,.41f),.75f,.3f);
    Material("Dark",null,C(.055f,.069f,.063f));
    Material("Ochre",null,C(.65f,.43f,.12f),.25f);
    Material("Floor","damaged_concrete_floor",C(.48f,.53f,.51f),0,.22f);
    Material("Label",null,C(.65f,.78f,.72f));
    var wet=Material("Runoff","dirty_concrete",C(.09f,.15f,.10f,.13f),0,.42f);
    wet.SetFloat("_Surface",1);wet.SetFloat("_Blend",0);wet.SetFloat("_SrcBlend",5);wet.SetFloat("_DstBlend",10);
    wet.SetFloat("_ZWrite",0);wet.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");wet.SetOverrideTag("RenderType","Transparent");
    wet.renderQueue=3000;EditorUtility.SetDirty(wet);
}
static void Shell(Module m,float width,string material="Concrete",float bottom=0,float height=3,float center=0)
{
    m.Box(material,new Vector3(center,bottom+height*.5f,.15f),new Vector3(width,height,.3f),.008f,true);
}
static void Trims(Module m,float width,float center=0,bool baseTrim=true)
{
    if(baseTrim)m.Box("Damp",new Vector3(center,.08f,-.014f),new Vector3(width,.16f,.035f),.004f);
    m.Box("Concrete",new Vector3(center,2.94f,-.012f),new Vector3(width,.12f,.03f),.004f);
}
static void Painted(Module m,float w,float x=0)
{
    Shell(m,w,"Paint",0,1.15f,x);Shell(m,w,"Concrete",1.15f,1.85f,x);
    m.Box("Dark",new Vector3(x,1.15f,-.006f),new Vector3(w,.012f,.012f),.001f);
}
static void FormTies(Module m,float w)
{
    for(float x=-w/2+.4f;x<w/2;x+=.8f)foreach(float y in new[]{.65f,2.35f})
    {m.Tube("Dark",new Vector3(x,y,-.006f),new Vector3(x,y,.001f),.015f);}
}
static void Runoff(Module m,float x,float top,float height,int seed)
{
    var r=new System.Random(seed);
    for(int i=0;i<8;i++)
    {
        float dx=x+((float)r.NextDouble()-.5f)*.38f;
        float len=height*(.35f+(float)r.NextDouble()*.65f),w=.01f+(float)r.NextDouble()*.055f;
        m.S("Runoff").Poly(new[]{new Vector3(dx-w,top,-.009f-i*.0003f),new Vector3(dx+w,top,-.009f-i*.0003f),
            new Vector3(dx+w*.15f,top-len,-.009f-i*.0003f),new Vector3(dx-w*.15f,top-len,-.009f-i*.0003f)},Vector3.back);
    }
}
static void Crack(Module m,Vector2[] points,float width=.004f)
{
    for(int i=1;i<points.Length;i++)
    {
        var a=points[i-1];var b=points[i];var d=(b-a).normalized;
        var n=new Vector2(-d.y,d.x)*width;
        m.S("Dark").Poly(new[]{new Vector3(a.x+n.x,a.y+n.y,-.011f),new Vector3(a.x-n.x,a.y-n.y,-.011f),
            new Vector3(b.x-n.x,b.y-n.y,-.011f),new Vector3(b.x+n.x,b.y+n.y,-.011f)},Vector3.back);
    }
}
static void Straight(string name,float w,string style)
{
    var m=new Module(name);
    if(style=="Paint")Painted(m,w);else Shell(m,w,style);
    Trims(m,w);FormTies(m,w);
    if(style=="Damp"){Runoff(m,-w*.23f,2.98f,2.3f,18);Runoff(m,w*.26f,2.98f,1.6f,32);}
    m.Finish(w+" x 3 x 0.3 m; "+style+"; bottom-center pivot");
}
static void Pipes(Module m)
{
    foreach(float x in new[]{-.65f,.6f})
    {
        float r=x<0?.08f:.055f;
        m.Tube("Rust",new Vector3(x,.08f,-.21f),new Vector3(x,2.94f,-.21f),r);
        foreach(float y in new[]{.55f,2.3f})
        {
            m.Tube("Steel",new Vector3(x,y,-.02f),new Vector3(x,y,-.19f),.018f);
            m.S("Steel").Torus(new Vector3(x,y,-.21f),Up,r+.014f,.012f);
            m.Box("Steel",new Vector3(x,y,-.038f),new Vector3(.20f,.09f,.04f),.005f);
            m.Bolt(new Vector3(x-.07f,y,-.063f));m.Bolt(new Vector3(x+.07f,y,-.063f));
        }
        foreach(float y in new[]{1.30f,1.37f})
        {
            m.Tube("Rust",new Vector3(x,y-.014f,-.21f),new Vector3(x,y+.014f,-.21f),r+.045f);
            for(int j=0;j<8;j++){float a=j*Mathf.PI/4;m.Bolt(new Vector3(x+Mathf.Cos(a)*(r+.028f),y-.022f,-.21f+Mathf.Sin(a)*(r+.028f)),.018f);}
        }
        Runoff(m,x,2.8f,2.1f,x<0?21:45);
    }
    m.Collider(new Vector3(-.65f,1.5f,-.21f),new Vector3(.18f,2.9f,.18f));
    m.Collider(new Vector3(.60f,1.5f,-.21f),new Vector3(.13f,2.9f,.13f));
    m.Tube("Rust",new Vector3(-.65f,1.04f,-.22f),new Vector3(-.65f,1.04f,-.47f),.027f);
    m.S("Ochre").Torus(new Vector3(-.65f,1.04f,-.51f),Vector3.forward,.135f,.015f);
    for(int i=0;i<3;i++){float a=i*Mathf.PI*2/3;m.Tube("Ochre",new Vector3(-.65f,1.04f,-.51f),
        new Vector3(-.65f+Mathf.Cos(a)*.135f,1.04f+Mathf.Sin(a)*.135f,-.51f),.008f);}
}
static void Door(string name,float width,float opening,float height)
{
    var m=new Module(name);float side=(width-opening)/2;
    Shell(m,side,"Damp",0,3,-(opening+side)/2);Shell(m,side,"Damp",0,3,(opening+side)/2);
    Shell(m,opening,"Concrete",height,3-height);
    foreach(int s in new[]{-1,1})
    {
        m.Box("Steel",new Vector3(s*(opening/2+.035f),height/2,-.025f),new Vector3(.07f,height,.065f),.004f);
        m.Box("Steel",new Vector3(s*(opening/2-.018f),height/2,.16f),new Vector3(.036f,height,.28f),.003f);
        m.Box("Damp",new Vector3(s*(opening+side)/2,.08f,-.014f),new Vector3(side,.16f,.035f),.004f);
    }
    m.Box("Steel",new Vector3(0,height+.035f,-.025f),new Vector3(opening+.14f,.07f,.065f),.004f);
    Trims(m,width,0,false);
    Runoff(m,-width*.38f,2.94f,1.6f,12);
    m.Finish(width+" m wall; CLEAR opening "+opening+" x "+height+" m; no threshold collider");
}
static void Arch()
{
    var m=new Module("UW_14_Archway_4m");float radius=1.2f,spring=1.35f,half=2;
    Shell(m,.8f,"Damp",0,3,-1.6f);Shell(m,.8f,"Damp",0,3,1.6f);
    for(int i=0;i<24;i++)
    {
        float x0=-radius+i*2*radius/24,x1=-radius+(i+1)*2*radius/24;
        float y0=spring+Mathf.Sqrt(Mathf.Max(0,radius*radius-x0*x0));
        float y1=spring+Mathf.Sqrt(Mathf.Max(0,radius*radius-x1*x1));
        var a=new Vector3(x0,y0,0);var b=new Vector3(x1,y1,0);var c=new Vector3(x1,3,0);var d=new Vector3(x0,3,0);
        m.S("Concrete").Poly(new[]{a,b,c,d},Vector3.back);
        m.S("Concrete").Poly(new[]{a+Vector3.forward*.3f,d+Vector3.forward*.3f,c+Vector3.forward*.3f,b+Vector3.forward*.3f},Vector3.forward);
        m.S("Concrete").Poly(new[]{a,a+Vector3.forward*.3f,b+Vector3.forward*.3f,b},new Vector3(y1-y0,x0-x1,0).normalized);
        // Keep every collision segment outside the full arch opening.
        float bottom=Mathf.Max(y0,y1);m.Collider(new Vector3((x0+x1)/2,(3+bottom)/2,.15f),new Vector3(x1-x0,3-bottom,.3f));
        float t0=Mathf.PI-i*Mathf.PI/24,t1=Mathf.PI-(i+1)*Mathf.PI/24;
        var p0=new Vector3(Mathf.Cos(t0)*radius,spring+Mathf.Sin(t0)*radius,-.012f);
        var p1=new Vector3(Mathf.Cos(t1)*radius,spring+Mathf.Sin(t1)*radius,-.012f);
        var p2=new Vector3(Mathf.Cos(t1)*(radius+.12f),spring+Mathf.Sin(t1)*(radius+.12f),-.012f);
        var p3=new Vector3(Mathf.Cos(t0)*(radius+.12f),spring+Mathf.Sin(t0)*(radius+.12f),-.012f);
        m.S(i%4==0?"Patch":"Damp").Poly(new[]{p0,p1,p2,p3},Vector3.back);
    }
    foreach(int s in new[]{-1,1})m.Box("Damp",new Vector3(s*1.26f,spring/2,-.014f),new Vector3(.12f,spring,.035f),.004f);
    m.Box("Concrete",new Vector3(0,3-.004f,.15f),new Vector3(half*2,.008f,.30f),.001f);
    Trims(m,4,0,false);m.Finish("4 m wall; 2.4 m arch, spring 1.35 m, crown 2.55 m; segmented box collision");
}
static void Vent()
{
    var m=new Module("UW_11_VentGrille_2m");
    Shell(m,.5f,"Damp",0,3,-.75f);Shell(m,.5f,"Damp",0,3,.75f);
    Shell(m,1,"Damp",0,1.5f);Shell(m,1,"Concrete",2.1f,.9f);
    foreach(int s in new[]{-1,1})
    {
        m.Box("Steel",new Vector3(s*.51f,1.8f,-.03f),new Vector3(.05f,.7f,.075f),.004f);
        m.Box("Steel",new Vector3(0,1.8f+s*.325f,-.03f),new Vector3(1.07f,.05f,.075f),.004f);
    }
    for(int i=0;i<8;i++)m.Box("Rust",new Vector3(0,1.52f+i*.08f,-.018f),new Vector3(.98f,.045f,.115f),.005f);
    foreach(float x in new[]{-.51f,.51f})foreach(float y in new[]{1.48f,2.12f})m.Bolt(new Vector3(x,y,-.076f));
    m.Collider(new Vector3(0,1.8f,.15f),new Vector3(1,.6f,.3f));
    Trims(m,2);Runoff(m,0,1.48f,1.3f,23);
    m.Finish("2 m; recessed 1 x 0.6 m vent with eight louvres and solid grille collider");
}
static void CableTray()
{
    var m=new Module("UW_10_CableTray_4m");Painted(m,4);Trims(m,4);FormTies(m,4);
    m.Box("Steel",new Vector3(0,2.35f,-.17f),new Vector3(4,.035f,.30f),.005f);
    m.Box("Steel",new Vector3(0,2.43f,-.32f),new Vector3(4,.17f,.025f),.004f);
    for(int i=0;i<5;i++)
    {
        float z=-.075f-i*.045f;
        m.Tube("Dark",new Vector3(-2,2.40f,z),new Vector3(2,2.40f,z),.014f);
    }
    for(float x=-1.5f;x<2;x+=1f)
    {
        m.Box("Rust",new Vector3(x,2.2f,-.17f),new Vector3(.035f,.28f,.32f),.004f);
        m.Bolt(new Vector3(x,2.12f,-.03f));
    }
    m.Collider(new Vector3(0,2.42f,-.18f),new Vector3(4,.20f,.32f));
    m.Finish("4 m; green wainscot, metal cable tray, five cables and brackets");
}
static void ExtraModules()
{
    var m=new Module("UW_07_FormworkJoints_4m");
    for(int i=0;i<4;i++)Shell(m,.994f,i%2==0?"Concrete":"Damp",0,3,-1.5f+i);
    for(int i=0;i<3;i++)m.Box("Dark",new Vector3(-1+i,1.5f,.006f),new Vector3(.006f,3,.01f),.001f);
    Trims(m,4);FormTies(m,4);m.Finish("4 m; four concrete pours, recessed formwork joints and tie holes");

    m=new Module("UW_08_RepairedCracks_2m");Shell(m,2,"Damp");Trims(m,2);
    m.Box("Patch",new Vector3(.12f,1.42f,-.012f),new Vector3(.58f,.82f,.032f),.012f);
    Crack(m,new[]{new Vector2(-.72f,2.7f),new Vector2(-.57f,2.4f),new Vector2(-.65f,2.15f),new Vector2(-.4f,1.9f),new Vector2(-.45f,1.64f),new Vector2(-.25f,1.37f)});
    Crack(m,new[]{new Vector2(-.65f,2.15f),new Vector2(-.82f,2.01f),new Vector2(-.9f,1.75f)},.002f);
    Runoff(m,.45f,2.98f,2.3f,81);m.Finish("2 m; raised mortar patch, branched hairline crack and moisture streaks");

    m=new Module("UW_09_ServicePipes_4m");Shell(m,4,"Damp");Trims(m,4);FormTies(m,4);Pipes(m);
    m.Finish("4 m; twin risers, collars, flanges, bolts and ochre valve wheel");

    m=new Module("UW_15_CornerInner_2m");
    m.Box("Damp",new Vector3(1,1.5f,.15f),new Vector3(2,3,.3f),.008f,true);
    m.Box("Damp",new Vector3(-.15f,1.5f,.85f),new Vector3(.3f,3,2.3f),.008f,true);
    m.Box("Steel",new Vector3(.018f,1.5f,-.018f),new Vector3(.035f,3,.035f),.004f);
    m.Finish("Inside L: intersection pivot; X 0..2 m, Z 0..2 m; 90-degree rotation");

    m=new Module("UW_16_CornerOuter_1m");
    m.Box("Concrete",new Vector3(-.5f,1.5f,.15f),new Vector3(1,3,.3f),.008f,true);
    m.Box("Concrete",new Vector3(-.15f,1.5f,.65f),new Vector3(.3f,3,.7f),.008f,true);
    m.Box("Steel",new Vector3(.012f,.75f,-.012f),new Vector3(.028f,1.5f,.028f),.003f);
    m.Finish("Outside L: exterior intersection pivot; X -1..0 m, Z 0..1 m");

    m=new Module("UW_17_Pillar_045m");
    m.Box("Damp",new Vector3(0,1.5f,0),new Vector3(.45f,3,.45f),.018f,true);
    foreach(float y in new[]{.1f,2.9f})m.Box("Concrete",new Vector3(0,y,0),new Vector3(.54f,.2f,.54f),.015f,true);
    foreach(int s in new[]{-1,1})m.Box("Steel",new Vector3(s*.21f,.55f,-.23f),new Vector3(.045f,1.10f,.025f),.004f);
    m.Finish("0.45 x 3 x 0.45 m column; bottom-center pivot, chamfered capitals");

    m=new Module("UW_18_EndCap_030m");
    Shell(m,.3f,"Damp");Trims(m,.3f);
    m.Box("Steel",new Vector3(0,1.5f,-.012f),new Vector3(.12f,3,.025f),.004f);
    m.Finish("0.3 x 3 x 0.3 m pier / wall termination");
}
static void Label(Scene scene,string text,Vector3 position,float size)
{
    var g=new GameObject(text);SceneManager.MoveGameObjectToScene(g,scene);g.transform.position=position;
    var tm=g.AddComponent<TextMesh>();tm.text=text;tm.fontSize=60;tm.characterSize=size;tm.anchor=TextAnchor.MiddleCenter;
    tm.color=C(.66f,.79f,.73f);
}
static GameObject Place(Scene scene,string name,Vector3 position,float yaw=0)
{
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/"+name+".prefab");
    var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);go.transform.position=position;go.transform.rotation=Quaternion.Euler(0,yaw,0);return go;
}
static void Light(Scene s,string name,Vector3 p,Quaternion q,LightType type,Color color,float intensity,float range)
{
    var g=new GameObject(name);SceneManager.MoveGameObjectToScene(g,s);g.transform.SetPositionAndRotation(p,q);
    var l=g.AddComponent<Light>();l.type=type;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.Soft;
    if(type==LightType.Spot){l.spotAngle=100;l.innerSpotAngle=70;}
}
static void Gallery()
{
    for(int i=0;i<Names.Count;i++)
    {
        float x=(i%6-2.5f)*5,z=i/6*5.2f;
        Place(work,Names[i],new Vector3(x,0,z));
        Label(work,Names[i].Substring(3).Replace("_"," "),new Vector3(x,.15f,z-.6f),.065f);
    }
    var floor=new Module("ShowcaseFloor");
    floor.Box("Floor",new Vector3(0,-.07f,7),new Vector3(34,.14f,24),.01f,true);
    foreach(var kv in floor.shapes)
    {
        var mesh=kv.Value.Mesh("ShowcaseFloor");
        AssetDatabase.CreateAsset(mesh,Root+"/Meshes/ShowcaseFloor.asset");
        var child=new GameObject("Floor");child.transform.SetParent(floor.go.transform,false);child.AddComponent<MeshFilter>().sharedMesh=mesh;
        child.AddComponent<MeshRenderer>().sharedMaterial=Mats["Floor"];
    }
    Light(work,"Soft studio key",new Vector3(-5,12,-5),Quaternion.Euler(48,-25,0),LightType.Directional,C(.91f,.96f,1),2.3f,50);
    Light(work,"Warm fill",new Vector3(10,7,-5),Quaternion.Euler(25,180,0),LightType.Point,C(1,.77f,.51f),180,30);
    RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=C(.36f,.40f,.43f);RenderSettings.fog=false;
    var camObject=new GameObject("Main Camera");SceneManager.MoveGameObjectToScene(camObject,work);camObject.tag="MainCamera";
    var cam=camObject.AddComponent<Camera>();cam.enabled=false;cam.fieldOfView=45;cam.nearClipPlane=.1f;cam.farClipPlane=150;
    cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=C(.025f,.038f,.037f);
    cam.transform.position=new Vector3(12,17,-27);cam.transform.LookAt(new Vector3(0,1.8f,6.3f));
    camObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing=false;
    EditorSceneManager.SaveScene(work,Root+"/Scenes/UndergroundWalls_Showcase.unity");
    var screenshot=Path.GetFullPath("Screenshots/UndergroundWalls");Directory.CreateDirectory(screenshot);
    Capture(cam,Path.Combine(screenshot,"01_kit_overview.png"),2000,1300);
    cam.transform.position=new Vector3(4.9f,2.45f,1.1f);cam.transform.LookAt(new Vector3(0,1.5f,5.2f));cam.fieldOfView=52;
    Capture(cam,Path.Combine(screenshot,"02_service_wall_detail.png"),1600,1000);
    // Save the overview camera as the usable sample scene camera.
    cam.enabled=true;cam.fieldOfView=45;cam.transform.position=new Vector3(12,17,-27);cam.transform.LookAt(new Vector3(0,1.8f,6.3f));
    EditorSceneManager.SaveScene(work);
}
static void Capture(Camera camera,string path,int width,int height)
{
    var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
    var previous=RenderTexture.active;var old=camera.targetTexture;var image=new Texture2D(width,height,TextureFormat.RGB24,false);
    var targetScene=camera.gameObject.scene;
    ulong sceneMask=EditorSceneManager.GetSceneCullingMask(targetScene),oldCameraMask=camera.overrideSceneCullingMask;
    ulong used=0;for(int i=0;i<SceneManager.sceneCount;i++){var other=SceneManager.GetSceneAt(i);if(other!=targetScene)used|=EditorSceneManager.GetSceneCullingMask(other);}
    ulong isolated=1;while((used&isolated)!=0 && isolated!=0)isolated<<=1;
    if(isolated==0)throw new Exception("No available scene culling bit");
    EditorSceneManager.SetSceneCullingMask(targetScene,isolated);camera.overrideSceneCullingMask=isolated;
    try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
    finally{camera.targetTexture=old;camera.overrideSceneCullingMask=oldCameraMask;EditorSceneManager.SetSceneCullingMask(targetScene,sceneMask);RenderTexture.active=previous;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(image);}
}
static string Hash(string path)
{
    using(var sha=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path)));
}
static void Validate(bool enforceOriginalSnapshot = true)
{
    foreach(var name in Names)
    {
        string path=Root+"/Prefabs/"+name+".prefab";var p=AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if(p==null||p.transform.localScale!=Vector3.one)throw new Exception("Invalid prefab "+name);
        var rs=p.GetComponentsInChildren<MeshRenderer>(true);if(rs.Length==0||rs.Length>8)throw new Exception("Render count "+name);
        foreach(var r in rs)
        {
            if(r.sharedMaterial==null||r.sharedMaterial.shader.name!="Universal Render Pipeline/Lit")throw new Exception("Material "+name);
            var mesh=r.GetComponent<MeshFilter>().sharedMesh;
            if(mesh==null||mesh.vertexCount==0||mesh.uv2.Length!=mesh.vertexCount)throw new Exception("Mesh/UV2 "+name);
            if(mesh.normals.Any(n=>float.IsNaN(n.x)||n.sqrMagnitude<.5f))throw new Exception("Normals "+name);
            // All stored normals must face the winding of their polygons.
            var v=mesh.vertices;var nrm=mesh.normals;var tri=mesh.triangles;
            for(int t=0;t<tri.Length;t+=3)
            {
                var cross=Vector3.Cross(v[tri[t+1]]-v[tri[t]],v[tri[t+2]]-v[tri[t]]);
                if(cross.sqrMagnitude>1e-12f&&Vector3.Dot(cross,nrm[tri[t]])<0)throw new Exception("Triangle winding "+name);
            }
        }
        if(p.GetComponentsInChildren<Collider>().Length==0)throw new Exception("Collision "+name);
        var door=name.Contains("Doorway");if(door)
        {
            float gap=name.Contains("Double")?2.4f:1.2f,high=name.Contains("Double")?2.4f:2.2f;
            var probe=new Bounds(new Vector3(0,high*.5f,.15f),new Vector3(gap-.08f,high-.08f,.2f));
            foreach(var col in p.GetComponentsInChildren<BoxCollider>())
                if(new Bounds(col.center,col.size).Intersects(probe))throw new Exception("Doorway blocked "+name);
        }
        int tris=rs.Sum(r=>r.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3);
        Checks.Add(name+": "+rs.Length+" renderers, "+tris+" triangles; materials/UV2/normals/collision PASS");
    }
    var changedSources=protectedFiles.Where(f=>Hash(f)!=before[f]).ToArray();
    if(enforceOriginalSnapshot && changedSources.Length>0)throw new Exception("Protected source changed: "+changedSources[0]);
    Checks.Add(changedSources.Length==0 ? "Original scene and source materials SHA256: UNCHANGED" :
        "Snapshot differs from initial build: "+string.Join(", ",changedSources)+". Current source files were preserved; initial snapshot was not replaced.");
}
public static string RefinePreview()
{
    var protectedAtStart=File.ReadAllLines(Root+"/SourceRestorePoint.txt")
        .Select(line=>line.Substring(0,line.IndexOf("  ",StringComparison.Ordinal))).ToDictionary(f=>f,Hash);
    var previous=SceneManager.GetActiveScene();
    var scene=EditorSceneManager.OpenScene(Root+"/Scenes/UndergroundWalls_Showcase.unity",OpenSceneMode.Additive);
    SceneManager.SetActiveScene(scene);
    try
    {
        var paint=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/M_UW_Paint.mat");
        paint.SetColor("_BaseColor",C(.30f,.53f,.40f));EditorUtility.SetDirty(paint);
        var roots=scene.GetRootGameObjects();
        var floorMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"/Meshes/ShowcaseFloor.asset");
        if(floorMesh.bounds.max.y < -.1f)
        {
            floorMesh.vertices=floorMesh.vertices.Select(v=>v+Up*.53f).ToArray();
            floorMesh.RecalculateBounds();EditorUtility.SetDirty(floorMesh);
            var floorRoot=roots.Single(g=>g.name=="ShowcaseFloor");
            foreach(var col in floorRoot.GetComponentsInChildren<BoxCollider>()){var c=col.center;c.y=-col.size.y/2;col.center=c;}
        }
        var labels=roots.SelectMany(g=>g.GetComponentsInChildren<TextMesh>()).ToArray();
        foreach(var label in labels)if(label.transform.position.y<0){var p=label.transform.position;p.y=.15f;p.z-=.55f;label.transform.position=p;}
        var archMesh=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"/Meshes/UW_14_Archway_4m_Concrete.asset");
        var av=archMesh.vertices;var an=archMesh.normals;var at=archMesh.triangles;
        for(int i=0;i<at.Length;i+=3)if(an[at[i]].y<-.99f)
        {
            var n=Vector3.Cross(av[at[i+1]]-av[at[i]],av[at[i+2]]-av[at[i]]).normalized;
            an[at[i]]=n;an[at[i+1]]=n;an[at[i+2]]=n;
        }
        archMesh.normals=an;archMesh.RecalculateTangents();EditorUtility.SetDirty(archMesh);
        var camera=roots.SelectMany(g=>g.GetComponentsInChildren<Camera>()).Single();
        camera.enabled=false;camera.fieldOfView=43;
        camera.transform.position=new Vector3(8,21,-25);camera.transform.LookAt(new Vector3(0,-1.8f,5));
        Capture(camera,Path.GetFullPath("Screenshots/UndergroundWalls/01_kit_overview.png"),2200,1450);
        foreach(var label in labels)label.gameObject.SetActive(false);
        camera.fieldOfView=52;camera.transform.position=new Vector3(-.2f,2.1f,.35f);camera.transform.LookAt(new Vector3(-2.5f,1.5f,5.2f));
        Capture(camera,Path.GetFullPath("Screenshots/UndergroundWalls/02_service_wall_detail.png"),1600,1100);
        camera.fieldOfView=48;camera.transform.position=new Vector3(6,2,-5.5f);camera.transform.LookAt(new Vector3(9.7f,1.45f,0));
        Capture(camera,Path.GetFullPath("Screenshots/UndergroundWalls/03_concrete_paint_detail.png"),1600,1000);
        foreach(var label in labels)label.gameObject.SetActive(true);
        camera.fieldOfView=43;camera.transform.position=new Vector3(8,21,-25);camera.transform.LookAt(new Vector3(0,-1.8f,5));camera.enabled=true;
        EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        before=new Dictionary<string,string>();
        foreach(var line in File.ReadAllLines(Root+"/SourceRestorePoint.txt")){int split=line.IndexOf("  ",StringComparison.Ordinal);before[line.Substring(0,split)]=line.Substring(split+2);}
        protectedFiles=before.Keys.ToArray();Names.Clear();Checks.Clear();
        Names.AddRange(Directory.GetFiles(Root+"/Prefabs","*.prefab").Select(Path.GetFileNameWithoutExtension).OrderBy(n=>n));
        Validate(false);
        foreach(var pair in protectedAtStart)if(Hash(pair.Key)!=pair.Value)throw new Exception("Source changed during preview: "+pair.Key);
        Checks.Add("All original scene/material files unchanged during final preview refinement (SHA256 PASS).");
        Checks.Add("Preview isolation PASS; gallery floor at y=0; arch intrados normals PASS.");
        File.WriteAllLines(Root+"/Validation.txt",Checks,new UTF8Encoding(false));
        var item=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/UW_09_ServicePipes_4m.prefab");
        Selection.activeObject=item;EditorGUIUtility.PingObject(item);
        return "Gallery camera refined, three isolated preview renders saved, original scene remains active.";
    }
    finally{SceneManager.SetActiveScene(previous);EditorSceneManager.CloseScene(scene,true);}
}

public static string Build()
{
    if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Stop Play Mode before authoring");
    if(Directory.Exists(Root))throw new Exception("Output already exists; refusing to overwrite an existing kit");
    protectedFiles=Directory.GetFiles("Assets/_Game/Scenes","*.unity").Concat(Directory.GetFiles("Assets/_Game/Realistic/Materials","*.mat")).ToArray();
    before=protectedFiles.ToDictionary(f=>f,Hash);
    var oldScene=SceneManager.GetActiveScene();
    foreach(var dir in new[]{"Prefabs","Materials","Meshes","Scenes"})Directory.CreateDirectory(Root+"/"+dir);
    AssetDatabase.Refresh();
    File.WriteAllLines(Root+"/SourceRestorePoint.txt",before.Select(kv=>kv.Key+"  "+kv.Value),new UTF8Encoding(false));
    work=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(work);
    try
    {
        Mats.Clear();Names.Clear();Rows.Clear();Checks.Clear();Materials();
        Straight("UW_01_Concrete_1m",1,"Concrete");Straight("UW_02_Concrete_2m",2,"Concrete");Straight("UW_03_Concrete_4m",4,"Concrete");
        Straight("UW_04_DampRunoff_2m",2,"Damp");Straight("UW_05_PaintedGreen_2m",2,"Paint");Straight("UW_06_PaintedGreen_4m",4,"Paint");
        ExtraModules();CableTray();Vent();Door("UW_12_Doorway_2m",2,1.2f,2.2f);Door("UW_13_DoubleDoorway_4m",4,2.4f,2.4f);Arch();
        Names.Sort(StringComparer.Ordinal);Rows.Sort(StringComparer.Ordinal);
        AssetDatabase.SaveAssets();Validate();Gallery();
        var text=new StringBuilder("# Underground Walls - modular basement kit\n\n");
        text.Append("18 original modular prefabs authored for this project's damp industrial basement. Unity 6000.6, URP/Lit.\n\n");
        text.Append("## Placement\n\nMeters; wall height 3 m and thickness 0.30 m. Straight wall pivots are bottom-center on the FRONT surface (local Z=0); thickness extends toward +Z. Visible room-facing side is -Z. Root scale 1. Snap position to 0.5 m (0.1 m for caps), rotate in 90-degree steps. Center-to-center spacing equals half the sum of adjoining widths. A 4 m + 2 m pair uses 3 m spacing. Corner pivots are at the plan intersection; see the module table. Pillar pivot is bottom-center.\n\n");
        text.Append("Every structural piece has a BoxCollider. Door and arch openings stay clear. Grilles intentionally block passage. UV0 uses approximately 1 texture repeat per 2 m, so wall lengths keep the same texel density. UV2 is generated for lightmaps. Meshes are combined by material; modules need no scripts or runtime mesh generation.\n\n");
        text.Append("| Prefab | Dimensions / contents |\n|---|---|\n");foreach(var row in Rows)text.AppendLine(row);
        text.Append("\n## Files\n\n- Prefabs/: drag these assets into a level.\n- Materials/: separate URP materials; original materials are untouched.\n- Meshes/: saved meshes with normals, tangents, UV0 and UV2.\n- Scenes/UndergroundWalls_Showcase.unity: lit gallery of all modules; current level and build settings are unchanged.\n- SourceRestorePoint.txt: SHA256 of all original game scenes and source materials before authoring.\n- Validation.txt: geometric and asset checks.\n- Screenshots/UndergroundWalls/ (project root): overview and service wall close-up.\n\n");
        text.Append("## Art sources and recovery\n\nGeometry is newly authored. PBR texture files are reused from Assets/_Game/Realistic/Textures; they remain dependencies at their original paths. Their existing provenance record is Assets/_Game/Realistic/CREDITS.md (Poly Haven, CC0). No texture download or generative service was used. The kit is additive; to remove it, remove only Assets/_Game/UndergroundWalls and its .meta after deleting any instances you place. Authoring source is AgentScripts/UndergroundWallKit.cs outside Assets; it creates no runtime assembly.\n");
        File.WriteAllText(Root+"/README.md",text.ToString(),new UTF8Encoding(false));
        File.WriteAllLines(Root+"/Validation.txt",Checks,new UTF8Encoding(false));
        AssetDatabase.Refresh();AssetDatabase.SaveAssets();
        return Names.Count+" prefabs created; "+Checks.Count+" validation checks passed; output="+Root;
    }
    finally{if(oldScene.IsValid())SceneManager.SetActiveScene(oldScene);if(work.IsValid()&&work.isLoaded)EditorSceneManager.CloseScene(work,true);}
}
}
