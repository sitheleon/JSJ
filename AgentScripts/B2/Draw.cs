using System.Linq; using UnityEngine; using System.IO;
public static class B2Draw { public static string Run() {
 var f = typeof(Reservoir.Editor.FloorLayoutPass).GetField("B2Rects", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
 var arr = (System.Array)f.GetValue(null);
 int W = 2200, H = 1650; var tex = new Texture2D(W, H); var px = Enumerable.Repeat(new Color32(255,255,255,255), W*H).ToArray();
 var sb = new System.Text.StringBuilder();
 foreach (var o in arr) { var t = o.GetType(); string n = (string)t.GetField("Item1").GetValue(o); float x0=(float)t.GetField("Item2").GetValue(o), x1=(float)t.GetField("Item3").GetValue(o), y0=(float)t.GetField("Item4").GetValue(o), y1=(float)t.GetField("Item5").GetValue(o);
  for (int y=(int)y0;y<y1;y++) for (int x=(int)x0;x<x1;x++) if (x>=0&&x<W&&y>=0&&y<H) px[(H-1-y)*W+x] = new Color32(150,190,230,255);
  sb.AppendLine($"{n} {x0}-{x1} x {y0}-{y1}"); }
 tex.SetPixels32(px); tex.Apply(); File.WriteAllBytes(Path.GetFullPath("Screenshots/Fb2/b2_old_rects.png"), tex.EncodeToPNG()); return sb.ToString(); } }
