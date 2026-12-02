using System.Linq; using System.Text; using System.Threading.Tasks; using UnityEngine; using Reservoir;
var sb = new StringBuilder(); var gsm = GameStateManager.Instance;
for (int i = 0; i < 60; i++) { if (gsm != null && gsm.IsReady && gsm.State != ReservoirGameState.Playing) gsm.SetState(ReservoirGameState.Playing); await Task.Yield(); }
var f = Object.FindAnyObjectByType<PlayerFoley>();
sb.AppendLine($"steps {f.stepsConcrete.Length} ({f.stepsConcrete[0].name}) water {f.stepsWater.Length} drink {f.drinkWater.name} pickup {f.pickupBottle.name} death {f.death.name} breath {f.breathLoop.clip.name} playing={f.breathLoop.isPlaying}");
var bed = GameObject.Find("AmbientBed_Audio")?.GetComponent<AudioSource>();
sb.AppendLine($"bed {bed?.clip.name} playing={bed?.isPlaying} vol={bed?.volume}");
var drips = Object.FindObjectsByType<ArtAudioCue>().Where(c => c.clip && c.clip.name.StartsWith("물 떨어")).ToArray();
sb.AppendLine($"drips {drips.Length} playing {drips.Count(d => d.source.isPlaying)} times {string.Join(",", drips.Select(d => d.source.time.ToString("0.0")))}");
var v = Object.FindObjectsByType<EnemyVoice>(FindObjectsInactive.Include).First(); sb.AppendLine("alert " + v.alert[0].name);
var vm = Object.FindAnyObjectByType<PistolViewModel>(); sb.AppendLine("reload events " + string.Join(",", vm.eventClips.Select(c => c.name)));
return sb.ToString();
