using UnityEngine; using Reservoir;
var pf = Resources.Load<ThrownChemlight>("Chemlight_Thrown");
var s = Object.Instantiate(pf, new Vector3(-.6f, .15f, 3.2f), Quaternion.Euler(90, 30, 0)); s.name = "DryStick";
return "dry " + s.transform.position;
