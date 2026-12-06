using System.Linq; using UnityEngine.InputSystem;
var leaked = InputSystem.devices.Where(d => !d.native && d.name.Contains("Test")).ToList();
foreach (var d in leaked) InputSystem.RemoveDevice(d);
foreach (var d in InputSystem.devices.Where(d => d.native)) d.MakeCurrent();
return $"removed {leaked.Count}; current mouse {Mouse.current?.name} kb {Keyboard.current?.name}; devices {string.Join(", ", InputSystem.devices.Select(d => d.name))}";
