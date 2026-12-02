#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace Reservoir.Editor {
public static class FrontendBuilder {
 public const string FinalPath="Assets/_Game/Scenes/Level_Reservoir_Final.unity",MenuPath="Assets/_Game/Scenes/MainMenu.unity";
 const string FolderPath="Assets/_Game/Frontend";
 static TMP_FontAsset font;
 static Color Bg=Hex("11191D"),PanelColor=Hex("1D282D"),Primary=Hex("E1E6E5"),Secondary=Hex("88969B"),Accent=Hex("7CADA9"),Danger=Hex("AF474A");
 static Color Hex(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
 static void Folder(string path){if(AssetDatabase.IsValidFolder(path))return;var split=path.LastIndexOf('/');Folder(path.Substring(0,split));AssetDatabase.CreateFolder(path.Substring(0,split),path.Substring(split+1));}
 static RectTransform Rect(Transform parent,string name,Vector2 anchor,Vector2 position,Vector2 size){var g=new GameObject(name,typeof(RectTransform));var r=g.GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=r.anchorMax=r.pivot=anchor;r.anchoredPosition=position;r.sizeDelta=size;return r;}
 static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.pivot=Vector2.one*.5f;r.offsetMin=r.offsetMax=Vector2.zero;}
 static UnityEngine.UI.Image Image(RectTransform rect,Color color,bool ray=false){var image=rect.gameObject.AddComponent<UnityEngine.UI.Image>();image.color=color;image.raycastTarget=ray;return image;}
 static TMP_Text Text(Transform parent,string name,string value,Vector2 anchor,Vector2 pos,Vector2 size,float fontSize,Color color){var r=Rect(parent,name,anchor,pos,size);var text=r.gameObject.AddComponent<TextMeshProUGUI>();text.font=font;text.text=value;text.fontSize=fontSize;text.color=color;text.raycastTarget=false;text.textWrappingMode=TextWrappingModes.Normal;text.overflowMode=TextOverflowModes.Ellipsis;return text;}
 static UnityEngine.UI.Button Button(Transform parent,string name,string title,Vector2 position,float width=480){var r=Rect(parent,name,new Vector2(0,1),position,new Vector2(width,64));var image=Image(r,new Color(.13f,.19f,.21f),true);var b=r.gameObject.AddComponent<UnityEngine.UI.Button>();b.targetGraphic=image;var colors=b.colors;colors.normalColor=Color.white;colors.highlightedColor=Hex("A8CFCA");colors.selectedColor=Hex("A8CFCA");colors.pressedColor=Hex("5D8E8C");colors.disabledColor=new Color(.36f,.41f,.43f,.65f);colors.fadeDuration=.12f;b.colors=colors;
 var label=Text(r,"Label",title,Vector2.zero,Vector2.zero,Vector2.one,23,Primary);Stretch(label.rectTransform);label.rectTransform.offsetMin=new Vector2(24,0);label.rectTransform.offsetMax=new Vector2(-20,0);label.alignment=TextAlignmentOptions.MidlineLeft;return b;}
 static GameObject Overlay(Transform parent,string name){var r=Rect(parent,name,Vector2.zero,Vector2.zero,Vector2.one);Stretch(r);Image(r,new Color(.015f,.025f,.03f,.88f),true);return r.gameObject;}
 static RectTransform Card(Transform parent,string name,float width=620,float height=700){var r=Rect(parent,name,new Vector2(.5f,.5f),Vector2.zero,new Vector2(width,height));Image(r,PanelColor);var line=Rect(r,"AccentLine",new Vector2(0,1),Vector2.zero,new Vector2(width,3));Image(line,Accent);return r;}
 static void Header(Transform parent,string heading,string sub,float width=620){Text(parent,"Heading",heading,new Vector2(0,1),new Vector2(48,-42),new Vector2(width-96,56),38,Primary);Text(parent,"Subtitle",sub,new Vector2(0,1),new Vector2(48,-104),new Vector2(width-96,48),20,Secondary);}
 static UnityEngine.UI.Slider Slider(Transform parent,string name,string heading,float y,float min,float max,out TMP_Text value){Text(parent,name+"Label",heading,new Vector2(0,1),new Vector2(48,y),new Vector2(390,34),21,Primary);value=Text(parent,name+"Value","",new Vector2(0,1),new Vector2(490,y),new Vector2(110,34),20,Accent);value.alignment=TextAlignmentOptions.TopRight;
 var r=Rect(parent,name,new Vector2(0,1),new Vector2(48,y-47),new Vector2(552,28));Image(r,new Color(.07f,.1f,.12f),true);var slider=r.gameObject.AddComponent<UnityEngine.UI.Slider>();slider.minValue=min;slider.maxValue=max;
 var fill=Rect(r,"Fill",Vector2.zero,Vector2.zero,Vector2.one);Stretch(fill);var fillImage=Image(fill,Accent);slider.fillRect=fill;
 var handle=Rect(r,"Handle",new Vector2(.5f,.5f),Vector2.zero,new Vector2(18,34));var handleImage=Image(handle,Primary,true);slider.handleRect=handle;slider.targetGraphic=handleImage;return slider;}
 static SessionUI CreateUI(GameStateManager manager,bool menu){
 var go=new GameObject(menu?"MainMenuUI":"GameplayOverlay",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=100;
 var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
 var ui=go.AddComponent<SessionUI>();
 ui.main=Overlay(go.transform,"MainMenuPanel");ui.main.GetComponent<UnityEngine.UI.Image>().color=new Color(0,0,0,.16f);
 var strip=Rect(ui.main.transform,"TitleRail",new Vector2(0,0),Vector2.zero,new Vector2(720,1080));Image(strip,new Color(Bg.r,Bg.g,Bg.b,.94f));
 Text(ui.main.transform,"FacilityId","B2  /  급수 관리 시설",new Vector2(0,1),new Vector2(140,-100),new Vector2(530,40),20,Secondary);
 Text(ui.main.transform,"TitleKR","저수조",new Vector2(0,1),new Vector2(130,-170),new Vector2(560,180),100,Primary);
 var english=Text(ui.main.transform,"TitleEN","RESERVOIR",new Vector2(0,1),new Vector2(140,-325),new Vector2(560,65),34,Accent);english.characterSpacing=10;
 Text(ui.main.transform,"Tagline","지하에서 멈추지 않는 물소리.",new Vector2(0,1),new Vector2(140,-397),new Vector2(530,48),21,Secondary);
 ui.newGame=Button(ui.main.transform,"NewGameButton","NEW GAME",new Vector2(140,-510),430);ui.continueGame=Button(ui.main.transform,"ContinueButton","CONTINUE",new Vector2(140,-586),430);ui.mainSettings=Button(ui.main.transform,"SettingsButton","SETTINGS",new Vector2(140,-662),430);ui.quit=Button(ui.main.transform,"QuitButton","QUIT",new Vector2(140,-738),430);
 Text(ui.main.transform,"Footer","RESERVOIR   /   시설관리 기록 07",new Vector2(0,0),new Vector2(140,66),new Vector2(600,40),16,Secondary);
 Text(ui.main.transform,"ControlHint","WASD 이동   ·   MOUSE 시점   ·   E 상호작용\nR 재장전   ·   ESC 일시정지",new Vector2(1,0),new Vector2(-90,70),new Vector2(650,70),19,Primary).alignment=TextAlignmentOptions.BottomRight;
 ui.pause=Overlay(go.transform,"PausePanel");var card=Card(ui.pause.transform,"PauseCard");Header(card,"PAUSED","시설 점검을 잠시 중단했습니다.");ui.resume=Button(card,"ResumeButton","RESUME",new Vector2(48,-200),524);ui.save=Button(card,"SaveButton","SAVE GAME",new Vector2(48,-286),524);ui.pauseSettings=Button(card,"PauseSettingsButton","SETTINGS",new Vector2(48,-372),524);ui.pauseMain=Button(card,"PauseMainMenuButton","MAIN MENU",new Vector2(48,-458),524);Text(card,"SaveHint","저장 시 안전한 체크포인트에서 재개합니다.",new Vector2(0,1),new Vector2(48,-575),new Vector2(524,55),19,Secondary);
 ui.settings=Overlay(go.transform,"SettingsPanel");card=Card(ui.settings.transform,"SettingsCard",650,880);Header(card,"SETTINGS","변경 사항은 즉시 적용되고 자동 저장됩니다.",650);
 ui.masterSlider=Slider(card,"MasterVolume","MASTER VOLUME",-175,0,1,out ui.masterValue);ui.sfxSlider=Slider(card,"SfxVolume","SFX VOLUME",-285,0,1,out ui.sfxValue);ui.sensitivitySlider=Slider(card,"MouseSensitivity","MOUSE SENSITIVITY",-395,.02f,.3f,out ui.sensitivityValue);
 ui.fullscreen=Button(card,"FullscreenButton","",new Vector2(48,-510),554);ui.fullscreenValue=ui.fullscreen.GetComponentInChildren<TMP_Text>();ui.resolution=Button(card,"ResolutionButton","",new Vector2(48,-590),554);ui.resolutionValue=ui.resolution.GetComponentInChildren<TMP_Text>();ui.quality=Button(card,"QualityButton","",new Vector2(48,-670),554);ui.qualityValue=ui.quality.GetComponentInChildren<TMP_Text>();ui.settingsBack=Button(card,"SettingsBackButton","BACK",new Vector2(48,-778),554);
 ui.gameOver=Overlay(go.transform,"GameOverPanel");ui.deathFade=ui.gameOver.AddComponent<CanvasGroup>();card=Card(ui.gameOver.transform,"DeathCard",800,610);Header(card,"YOU DIED","오염된 시설에서 생존하지 못했습니다.",800);ui.retry=Button(card,"RetryButton","RETRY",new Vector2(48,-255),704);ui.deathMain=Button(card,"DeathMainMenuButton","MAIN MENU",new Vector2(48,-350),704);Text(card,"RetryHint","마지막 유효한 체크포인트에서 다시 시작합니다.",new Vector2(0,1),new Vector2(48,-475),new Vector2(704,56),20,Secondary);
 ui.ending=Overlay(go.transform,"EndingPanel");ui.ending.GetComponent<UnityEngine.UI.Image>().color=Bg;ui.endingFade=ui.ending.AddComponent<CanvasGroup>();card=Card(ui.ending.transform,"EndingCard",960,850);Header(card,"RESERVOIR","ESCAPE COMPLETE",960);Text(card,"EndingText","급수 공급이 차단되었습니다.\n\n당신은 지하 시설을 탈출했습니다.\n\n하지만 오염의 원인이\n완전히 밝혀진 것은 아닙니다.",new Vector2(0,1),new Vector2(48,-210),new Vector2(864,340),30,Primary);ui.endingMain=Button(card,"EndingMainMenuButton","MAIN MENU",new Vector2(48,-620),864);ui.endingQuit=Button(card,"EndingQuitButton","QUIT GAME",new Vector2(48,-710),864);
 ui.overwrite=Overlay(go.transform,"OverwriteConfirmation");card=Card(ui.overwrite.transform,"ConfirmCard",760,480);Header(card,"NEW GAME","기존 저장 데이터를 덮어쓰고 새로 시작할까요?",760);ui.confirmNew=Button(card,"ConfirmNewGameButton","START NEW GAME",new Vector2(48,-225),664);ui.cancelNew=Button(card,"CancelNewGameButton","CANCEL",new Vector2(48,-320),664);
 ui.loading=Overlay(go.transform,"LoadingPanel");ui.loading.GetComponent<UnityEngine.UI.Image>().color=Bg;Text(ui.loading.transform,"LoadingText","시설에 진입하는 중...",new Vector2(.5f,.5f),Vector2.zero,new Vector2(650,70),30,Primary).alignment=TextAlignmentOptions.Center;
 var notice=Rect(go.transform,"StatusNotice",new Vector2(.5f,0),new Vector2(0,25),new Vector2(1000,66));Image(notice,new Color(.06f,.09f,.10f,.98f));ui.notice=Text(notice,"Message","",Vector2.zero,Vector2.zero,Vector2.one,21,Accent);Stretch(ui.notice.rectTransform);ui.notice.alignment=TextAlignmentOptions.Center;ui.notice.gameObject.SetActive(false);notice.gameObject.SetActive(false);
 foreach(var panel in new[]{ui.main,ui.pause,ui.settings,ui.gameOver,ui.ending,ui.overwrite,ui.loading})panel.SetActive(false);if(menu)ui.main.SetActive(true);
 PrefabUtility.SaveAsPrefabAssetAndConnect(go,FolderPath+"/Prefabs/"+(menu?"PF_MainMenuUI":"PF_GameplayOverlay")+".prefab",InteractionMode.AutomatedAction);
 ui.manager=manager;PrefabUtility.RecordPrefabInstancePropertyModifications(ui);manager.UI=ui;
 var es=new GameObject("EventSystem",typeof(EventSystem),typeof(InputSystemUIInputModule));es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();return ui;
 }
 static T Ref<T>(Object component,string property)where T:Object=>new SerializedObject(component).FindProperty(property).objectReferenceValue as T;
 static CanvasGroup StyleHUD(ReservoirFirstPersonController player){
 var hud=Object.FindAnyObjectByType<CombatHUD>();var canvas=hud.GetComponent<Canvas>();var scaler=hud.GetComponent<CanvasScaler>();scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
 foreach(var label in hud.GetComponentsInChildren<TMP_Text>(true)){label.font=font;label.color=Primary;}
 foreach(var image in hud.GetComponentsInChildren<UnityEngine.UI.Image>(true))if(image.name.Contains("Panel")||image.name.Contains("Background"))image.color=new Color(PanelColor.r,PanelColor.g,PanelColor.b,.88f);
 var hp=Ref<TMP_Text>(hud,"healthText");var ammo=Ref<TMP_Text>(hud,"ammoText");var hydration=Ref<TMP_Text>(hud,"hydrationText");
 var wrapper=GameObject.Find("FinalHUDPresentation")??new GameObject("FinalHUDPresentation");hud.transform.SetParent(wrapper.transform,true);var bars=wrapper.GetComponent<FinalHudBars>()??wrapper.AddComponent<FinalHudBars>();bars.health=player.GetComponent<PlayerHealth>();bars.hydration=player.GetComponent<PlayerHydration>();bars.ammo=player.GetComponent<WeaponAmmo>();bars.healthText=hp;bars.ammoText=ammo;
 var fill=hp.transform.parent.Find("HealthGauge") as RectTransform;if(fill==null)fill=Rect(hp.transform.parent,"HealthGauge",new Vector2(0,0),new Vector2(18,13),new Vector2(250,9));var imageFill=fill.GetComponent<UnityEngine.UI.Image>()??Image(fill,Accent);imageFill.sprite=AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");imageFill.type=UnityEngine.UI.Image.Type.Filled;imageFill.fillMethod=UnityEngine.UI.Image.FillMethod.Horizontal;bars.healthFill=imageFill;
 var healthLabel=hp.transform.parent.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t=>t!=hp);if(healthLabel!=null)healthLabel.text="HEALTH";
 var weaponLabel=hud.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t=>t.name=="WeaponLabel");if(weaponLabel!=null)weaponLabel.text="9MM PISTOL   /   [R] RELOAD";
 var objective=Ref<TMP_Text>(Object.FindAnyObjectByType<MissionHUD>(),"objective");objective.color=Primary;var group=wrapper.GetComponent<CanvasGroup>();if(group==null)group=wrapper.AddComponent<CanvasGroup>();return group;
 }
 static FinalCheckpoint Checkpoint(Transform parent,string name,Vector3 trigger,Vector3 spawn,MissionStage stage){var g=new GameObject(name);g.transform.SetParent(parent);g.transform.position=trigger;var box=g.AddComponent<BoxCollider>();box.isTrigger=true;box.size=new Vector3(3.2f,2.6f,1.5f);var body=g.AddComponent<Rigidbody>();body.isKinematic=true;body.useGravity=false;g.AddComponent<StableSaveId>().Assign(Guid.NewGuid().ToString("N"));var point=g.AddComponent<FinalCheckpoint>();point.spawn=spawn;point.minimumStage=stage;return point;}
 static void FinalScene(){
 if(System.IO.File.Exists(FinalPath))throw new InvalidOperationException("Final Scene already exists; refusing overwrite.");
 AssetDatabase.CopyAsset("Assets/_Game/Scenes/Level_Reservoir_ArtPass.unity",FinalPath);EditorSceneManager.OpenScene(FinalPath);
 var player=Object.FindAnyObjectByType<ReservoirFirstPersonController>();player.gameObject.layer=LayerMask.NameToLayer("Ignore Raycast");PrefabUtility.RecordPrefabInstancePropertyModifications(player.gameObject);var mission=Object.FindAnyObjectByType<MissionManager>();
 var root=new GameObject("FinalGameSession");var manager=root.AddComponent<GameStateManager>();manager.player=player;manager.mission=mission;
 var session=root.AddComponent<FinalSession>();session.player=player;session.mission=mission;session.pump=Object.FindAnyObjectByType<MainPumpController>();manager.session=session;
 foreach(var target in Object.FindObjectsByType<MonoBehaviour>().Where(b=>b is RecoveryPickup||b is EnemyHealth||b is ValveController||b is MainPumpController||b is HorrorEventTrigger).Select(b=>b.gameObject).Distinct())if(target.GetComponent<StableSaveId>()==null)target.AddComponent<StableSaveId>().Assign(Guid.NewGuid().ToString("N"));
 session.checkpoints=new[]{Checkpoint(root.transform,"Checkpoint_Entrance",new Vector3(0,1.3f,5),new Vector3(0,.05f,2),MissionStage.Investigate),Checkpoint(root.transform,"Checkpoint_ControlRoom",new Vector3(0,1.3f,44.5f),new Vector3(0,.05f,44.5f),MissionStage.CloseValves),Checkpoint(root.transform,"Checkpoint_ExitApproach",new Vector3(0,1.3f,61),new Vector3(0,.05f,60),MissionStage.Escape)};
 manager.hud=StyleHUD(player);CreateUI(manager,false);
 EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
 }
 static GameObject Part(string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material){var g=GameObject.CreatePrimitive(type);g.name=name;g.transform.position=position;g.transform.localScale=scale;g.GetComponent<Renderer>().sharedMaterial=material;Object.DestroyImmediate(g.GetComponent<Collider>());return g;}
 static void MenuScene(){
 if(System.IO.File.Exists(MenuPath))throw new InvalidOperationException("MainMenu already exists; refusing overwrite.");
 EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
 var damp=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Concrete_Damp.mat");var pipe=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Pipe_Old.mat");var water=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/ArtPass/Materials/M_Water_Dirty.mat");
 Part("Floor",PrimitiveType.Cube,new Vector3(0,-.2f,10),new Vector3(7,.4f,30),damp);Part("Ceiling",PrimitiveType.Cube,new Vector3(0,3.5f,10),new Vector3(7,.3f,30),damp);
 foreach(var side in new[]{-1,1}){Part("ConcreteWall",PrimitiveType.Cube,new Vector3(side*3.5f,1.7f,10),new Vector3(.3f,3.5f,30),damp);var p=Part("SupplyPipe",PrimitiveType.Cylinder,new Vector3(side*3.1f,2.7f,10),new Vector3(.15f,15,.15f),pipe);p.transform.rotation=Quaternion.Euler(90,0,0);}
 Part("EndWall",PrimitiveType.Cube,new Vector3(0,1.7f,25),new Vector3(7,3.5f,.3f),damp);
 var wet=Part("MovingWater",PrimitiveType.Cube,new Vector3(0,.018f,9),new Vector3(6.4f,.025f,22),water);wet.AddComponent<WaterSurfaceMotion>().surface=wet.GetComponent<Renderer>();
 foreach(var z in new[]{1f,9f,19f}){var g=new GameObject("Fluorescent");g.transform.position=new Vector3(0,3,z);var light=g.AddComponent<Light>();light.type=LightType.Point;light.color=z>15?new Color(.65f,.22f,.18f):new Color(.5f,.66f,.65f);light.intensity=2.4f;light.range=9;light.shadows=LightShadows.None;}
 var cameraObject=new GameObject("MenuCamera",typeof(Camera),typeof(AudioListener));cameraObject.tag="MainCamera";cameraObject.transform.position=new Vector3(1.2f,1.5f,-4);cameraObject.transform.rotation=Quaternion.Euler(1,-4,0);cameraObject.GetComponent<Camera>().fieldOfView=62;
 var ambient=new GameObject("MenuAmbience",typeof(AudioSource),typeof(ArtAudioCue));ambient.transform.position=new Vector3(0,2,10);var source=ambient.GetComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=1;source.minDistance=4;source.maxDistance=20;var cue=ambient.GetComponent<ArtAudioCue>();cue.source=source;cue.loop=true;
 RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.08f,.12f,.13f);RenderSettings.skybox=null;RenderSettings.fog=true;RenderSettings.fogColor=new Color(.035f,.05f,.055f);RenderSettings.fogDensity=.018f;
 var root=new GameObject("MainMenuSession");var manager=root.AddComponent<GameStateManager>();manager.mainMenu=true;CreateUI(manager,true);
 EditorSceneManager.SaveScene(SceneManager.GetActiveScene(),MenuPath);
 }
 public static string RepairFinalHud(){font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset");EditorSceneManager.OpenScene(FinalPath);var manager=Object.FindAnyObjectByType<GameStateManager>();manager.hud=StyleHUD(manager.player);EditorUtility.SetDirty(manager);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();return "Final HUD wrapper saved; visibility and live gauge references retained.";}
 public static string Build(){
 if(EditorApplication.isPlaying||SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Stop Play Mode and save the current Scene.");
 font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Reservoir/Fonts/SurvivalKoreanSDF.asset");if(font==null)throw new InvalidOperationException("Korean font missing.");
 Folder(FolderPath);Folder(FolderPath+"/Prefabs");FinalScene();MenuScene();
 EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(MenuPath,true),new EditorBuildSettingsScene(FinalPath,true)};
 PlayerSettings.productName="Reservoir";PlayerSettings.defaultScreenWidth=1920;PlayerSettings.defaultScreenHeight=1080;PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;PlayerSettings.runInBackground=true;
 AssetDatabase.SaveAssets();return "MainMenu and Final saved. MainMenu first in Build Settings; UI prefabs, EventSystems, stable save IDs, and checkpoints created.";
 }
}
}
#endif






