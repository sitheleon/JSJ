using UnityEngine; using UnityEditor; using System.Linq;
var m = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/_Game/Assets/Chemlight/Chemlight_LOD0.asset");
var v = m.vertices; var idx = m.GetIndices(2).Distinct().ToArray();
var h = new int[12]; var ys = new float[12,2];
for (int k=0;k<12;k++){ys[k,0]=9;ys[k,1]=-9;}
foreach (var i in idx) { int k = (int)((Mathf.Atan2(v[i].z, v[i].x) * Mathf.Rad2Deg + 360) % 360 / 30); h[k]++; ys[k,0]=Mathf.Min(ys[k,0],v[i].y); ys[k,1]=Mathf.Max(ys[k,1],v[i].y);}
return string.Join(" | ", Enumerable.Range(0,12).Select(k => $"{k*30}°:{h[k]} y{ys[k,0]:F2}..{ys[k,1]:F2}"));
