using System.Linq; using UnityEngine.InputSystem;
return string.Join("\n", InputSystem.devices.Select(d => $"{d.name} ({d.layout}) native {d.native} enabled {d.enabled} added {d.added}")) + $"\ncurrent mouse {Mouse.current?.name} kb {Keyboard.current?.name}";
