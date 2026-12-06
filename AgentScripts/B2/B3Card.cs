var g = Reservoir.GameStateManager.Instance; var n = UnityEngine.Object.FindAnyObjectByType<Reservoir.NewsEnding>();
UnityEngine.ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Screenshots/Ending/9_card_after.png"));
return $"state {g.State} card {g.UI.ending.activeSelf} alpha {g.UI.endingFade.alpha:F2} news {(n ? n.Playing.ToString() : "none")} listener {UnityEngine.AudioListener.volume:F2} newsRoot {UnityEngine.GameObject.Find("NewsEnding") != null}";
