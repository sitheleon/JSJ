using UnityEngine; using Reservoir; using System.Reflection;
var player = Object.FindAnyObjectByType<PlayerInteractor>();
var bf = BindingFlags.NonPublic | BindingFlags.Instance;
var target = typeof(PlayerInteractor).GetMethod("FindTarget", bf).Invoke(player, null);
typeof(PlayerInteractor).GetField("current", bf).SetValue(player, target);
string prompt = player.CurrentPrompt; bool ok = player.InteractCurrent();
return $"target {(target as Component)?.name} prompt '{prompt}' interact {ok}";
