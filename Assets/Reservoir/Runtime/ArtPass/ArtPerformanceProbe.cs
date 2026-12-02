using System.Collections;
using UnityEngine;
namespace Reservoir {
public sealed class ArtPerformanceProbe:MonoBehaviour{
 public float MeanFrameMilliseconds{get;private set;}public int Samples{get;private set;}
 IEnumerator Start(){yield return new WaitForSeconds(1);float total=0;for(int i=0;i<180;i++){total+=Time.unscaledDeltaTime*1000;Samples++;yield return null;}MeanFrameMilliseconds=total/Samples;Debug.Log("[STEP06 PERF] "+Samples+" frames, average="+MeanFrameMilliseconds.ToString("F2")+" ms (Editor; not a hardware benchmark).");}
}}
