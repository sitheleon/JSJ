using UnityEngine;
namespace Reservoir {
public sealed class WaterSurfaceMotion:MonoBehaviour{
 public Renderer surface; MaterialPropertyBlock block;static readonly int ST=Shader.PropertyToID("_BaseMap_ST");
 void Awake(){block=new MaterialPropertyBlock();}
 void Update(){if(surface==null)return;surface.GetPropertyBlock(block);block.SetVector(ST,new Vector4(7,7,Time.time*.012f,Mathf.Sin(Time.time*.13f)*.06f));surface.SetPropertyBlock(block);}
}}
