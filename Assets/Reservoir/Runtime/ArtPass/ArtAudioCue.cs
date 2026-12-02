using UnityEngine;
namespace Reservoir {
[DisallowMultipleComponent]
public sealed class ArtAudioCue : MonoBehaviour {
 public AudioSource source;
 public AudioClip clip;
 public bool loop;
 public bool stopWithPump;
 [Tooltip("Loops start at a random point so identical ambiences around the level do not play in lockstep.")] public bool randomStart = true;
 public int RequestedCount { get; private set; }
 void Start(){if(loop && clip != null){source.clip=clip;source.loop=true;if(randomStart && clip.length>2f && clip.loadType!=AudioClipLoadType.Streaming)source.time=Random.Range(0f,clip.length*.95f);source.Play();}}
 public void Play(){RequestedCount++;if(source!=null && clip!=null)source.PlayOneShot(clip);}
 public void Stop(){if(source!=null)source.Stop();}
}}
