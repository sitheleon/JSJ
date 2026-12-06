var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
return s.path + " dirty " + s.isDirty + " type " + (System.Type.GetType("Reservoir.FearDirector, Reservoir.Runtime") != null) + " play " + UnityEngine.Application.isPlaying;
