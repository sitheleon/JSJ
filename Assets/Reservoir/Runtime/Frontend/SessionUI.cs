using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Reservoir {
public sealed class SessionUI:MonoBehaviour {
 public GameStateManager manager;
 public GameObject main,pause,settings,gameOver,ending,overwrite,loading;
 public UnityEngine.UI.Button newGame,continueGame,mainSettings,quit,resume,save,pauseSettings,pauseMain,retry,deathMain,endingMain,endingQuit,confirmNew,cancelNew,settingsBack;
 public UnityEngine.UI.Slider masterSlider,sfxSlider,sensitivitySlider;
 public UnityEngine.UI.Button fullscreen,resolution,quality;
 public TMP_Text masterValue,sfxValue,sensitivityValue,fullscreenValue,resolutionValue,qualityValue,notice;
 public CanvasGroup endingFade,deathFade;
 Coroutine fade,toast;public bool SettingsOpen=>settings!=null&&settings.activeSelf;
 void Awake(){
  newGame?.onClick.AddListener(manager.NewGame);continueGame?.onClick.AddListener(manager.Continue);mainSettings?.onClick.AddListener(OpenSettings);quit?.onClick.AddListener(GameFlow.Quit);
  resume?.onClick.AddListener(manager.Resume);save?.onClick.AddListener(manager.SaveGame);pauseSettings?.onClick.AddListener(OpenSettings);pauseMain?.onClick.AddListener(manager.MainMenu);
  retry?.onClick.AddListener(manager.Retry);deathMain?.onClick.AddListener(manager.MainMenu);endingMain?.onClick.AddListener(manager.MainMenu);endingQuit?.onClick.AddListener(GameFlow.Quit);
  confirmNew?.onClick.AddListener(manager.ConfirmNewGame);cancelNew?.onClick.AddListener(()=>{overwrite.SetActive(false);Select(newGame);});settingsBack?.onClick.AddListener(CloseSettings);
  masterSlider.onValueChanged.AddListener(v=>{GameSettings.SetAudio(v,GameSettings.Sfx);RefreshSettings();});
  sfxSlider.onValueChanged.AddListener(v=>{GameSettings.SetAudio(GameSettings.Master,v);RefreshSettings();});
  sensitivitySlider.onValueChanged.AddListener(v=>{GameSettings.SetSensitivity(v);RefreshSettings();});
  fullscreen.onClick.AddListener(()=>{GameSettings.ToggleFullscreen();RefreshSettings();});resolution.onClick.AddListener(()=>{GameSettings.CycleResolution();RefreshSettings();});quality.onClick.AddListener(()=>{GameSettings.CycleQuality();RefreshSettings();});
 }
 public IEnumerator PlayCreatorIntro(){
  foreach(var panel in new[]{main,pause,settings,gameOver,ending,overwrite,loading})if(panel!=null)panel.SetActive(false);
  var root=new GameObject("CreatorIntro",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));root.transform.SetParent(transform,false);var rect=root.GetComponent<RectTransform>();rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.overrideSorting=true;canvas.sortingOrder=500;
  var group=root.GetComponent<CanvasGroup>();var shade=new GameObject("Background",typeof(RectTransform),typeof(UnityEngine.UI.Image));shade.transform.SetParent(root.transform,false);var shadeRect=shade.GetComponent<RectTransform>();shadeRect.anchorMin=Vector2.zero;shadeRect.anchorMax=Vector2.one;shadeRect.offsetMin=shadeRect.offsetMax=Vector2.zero;shade.GetComponent<UnityEngine.UI.Image>().color=new Color(.025f,.035f,.04f,1);
  var title=new GameObject("Credit",typeof(RectTransform),typeof(TextMeshProUGUI));title.transform.SetParent(root.transform,false);var titleRect=title.GetComponent<RectTransform>();titleRect.anchorMin=titleRect.anchorMax=new Vector2(.5f,.5f);titleRect.sizeDelta=new Vector2(1500,100);var text=title.GetComponent<TextMeshProUGUI>();text.font=newGame.GetComponentInChildren<TMP_Text>().font;text.text="Videogame by. Lee Si Hyeon";text.fontSize=34;text.alignment=TextAlignmentOptions.Center;text.color=new Color(.82f,.87f,.86f);text.characterSpacing=2;
  group.alpha=0;float elapsed=0;while(elapsed<.55f){elapsed+=Time.unscaledDeltaTime;group.alpha=Mathf.Clamp01(elapsed/.55f);yield return null;}group.alpha=1;yield return new WaitForSecondsRealtime(1.5f);elapsed=0;while(elapsed<.55f){elapsed+=Time.unscaledDeltaTime;group.alpha=1-Mathf.Clamp01(elapsed/.55f);yield return null;}Destroy(root);
 }
 void Select(UnityEngine.UI.Selectable element){if(EventSystem.current!=null&&element!=null&&element.IsInteractable())EventSystem.current.SetSelectedGameObject(element.gameObject);}
 public void RefreshContinue(){if(continueGame==null)return;continueGame.interactable=SaveManager.HasValidSave;if(SaveManager.Exists&&!continueGame.interactable&&SaveManager.TryRead(out _,out var error)==false)Notify(error);}
 public void ShowState(ReservoirGameState state){
  if(TryGetComponent(out NewsEnding playingNews))playingNews.Stop();
  if(state==ReservoirGameState.GameOver||state==ReservoirGameState.Ending||state==ReservoirGameState.MainMenu)notice.transform.parent.gameObject.SetActive(false);if(fade!=null)StopCoroutine(fade);foreach(var panel in new[]{main,pause,settings,gameOver,ending,overwrite,loading})if(panel!=null)panel.SetActive(false);
  switch(state){case ReservoirGameState.MainMenu:main.SetActive(true);RefreshContinue();Select(newGame);break;
   case ReservoirGameState.Paused:pause.SetActive(true);Select(resume);break;
   case ReservoirGameState.GameOver:gameOver.SetActive(true);fade=StartCoroutine(Fade(deathFade,retry));break;
   case ReservoirGameState.Ending:if(NewsEnding.Enabled)fade=StartCoroutine(NewsThenEnding());else{ending.SetActive(true);fade=StartCoroutine(Fade(endingFade,endingMain));}break;}
 }
 /// <summary>Escape: white-out, bodycam off, the news bulletin (NewsEnding) — then the black epilogue (EndingEpilogue).</summary>
 IEnumerator NewsThenEnding(){
  if(!TryGetComponent(out NewsEnding news))news=gameObject.AddComponent<NewsEnding>();
  TMP_FontAsset font=null;foreach(var t in ending.GetComponentsInChildren<TMP_Text>(true))if(t.name=="EndingText"){font=t.font;break;}
  if(font==null)font=newGame.GetComponentInChildren<TMP_Text>(true).font;
  yield return news.Play(font);
  ending.SetActive(true);yield return EndingEpilogue.Run(this);
 }
 IEnumerator Fade(CanvasGroup group,UnityEngine.UI.Selectable select){group.alpha=0;group.interactable=false;for(float t=0;t<.8f;t+=Time.unscaledDeltaTime){group.alpha=Mathf.Clamp01(t/.8f);yield return null;}group.alpha=1;group.interactable=true;Select(select);fade=null;}
 public void ShowLoading(){foreach(var panel in new[]{main,pause,settings,gameOver,ending,overwrite})if(panel!=null)panel.SetActive(false);loading.SetActive(true);}
 public void ShowOverwrite(){overwrite.SetActive(true);Select(cancelNew);}
 public void OpenSettings(){settings.SetActive(true);RefreshSettings();Select(masterSlider);}
 public void CloseSettings(){settings.SetActive(false);Select(manager.State==ReservoirGameState.MainMenu?mainSettings:pauseSettings);}
 void RefreshSettings(){GameSettings.Load();masterSlider.SetValueWithoutNotify(GameSettings.Master);sfxSlider.SetValueWithoutNotify(GameSettings.Sfx);sensitivitySlider.SetValueWithoutNotify(GameSettings.Sensitivity);masterValue.text=Mathf.RoundToInt(GameSettings.Master*100)+"%";sfxValue.text=Mathf.RoundToInt(GameSettings.Sfx*100)+"%";sensitivityValue.text=GameSettings.Sensitivity.ToString("F2");fullscreenValue.text="DISPLAY MODE   /   "+(GameSettings.Fullscreen?"FULLSCREEN WINDOW":"WINDOWED");resolutionValue.text="RESOLUTION   /   "+GameSettings.Width+" × "+GameSettings.Height;qualityValue.text="GRAPHICS   /   "+QualitySettings.names[GameSettings.Quality];}
 public void Notify(string message){notice.text=message;notice.transform.parent.gameObject.SetActive(true);notice.gameObject.SetActive(true);if(toast!=null)StopCoroutine(toast);toast=StartCoroutine(HideNotice());}
 IEnumerator HideNotice(){yield return new WaitForSecondsRealtime(5);notice.transform.parent.gameObject.SetActive(false);toast=null;}
}
}








