#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object=UnityEngine.Object;
namespace Reservoir.Tests {
public sealed class FrontendSystemTests {
 const string Menu="Assets/_Game/Scenes/MainMenu.unity",Final="Assets/_Game/Scenes/Level_Reservoir_Final.unity";
 string directory;Keyboard keyboard;Mouse mouse;Key[] held=Array.Empty<Key>();
 InputSettings.BackgroundBehavior oldBackground;InputSettings.EditorInputBehaviorInPlayMode oldInput;float oldMaxDelta;
 [UnitySetUp] public IEnumerator Setup(){
  directory=Path.Combine(Application.temporaryCachePath,"ReservoirStep07Tests",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);SaveManager.TestDirectory=directory;
  oldBackground=InputSystem.settings.backgroundBehavior;oldInput=InputSystem.settings.editorInputBehaviorInPlayMode;oldMaxDelta=Time.maximumDeltaTime;Time.maximumDeltaTime=.05f;
  InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
  keyboard=InputSystem.AddDevice<Keyboard>("FrontendTestKeyboard");mouse=InputSystem.AddDevice<Mouse>("FrontendTestMouse");InputSystem.onBeforeUpdate+=Queue;
  GameFlow.ContinueRequested=false;Time.timeScale=1;yield return Load(Menu);
 }
 void Queue(){if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;keyboard.MakeCurrent();mouse.MakeCurrent();InputSystem.QueueStateEvent(keyboard,new KeyboardState(held));InputSystem.QueueStateEvent(mouse,new MouseState());}
 ReservoirLevelTests nested;
 [UnityTearDown] public IEnumerator Cleanup(){NewsEnding.Enabled=true;
  // the nested ReservoirLevelTests fixture (FullFinalLevel…) never reaches its own TearDown when it fails: run it here,
  // or its virtual keyboard/mouse (and input hook) stay behind and Mouse.current is a dead test mouse in the editor
  if(nested!=null){var n=nested;nested=null;yield return n.TearDown();}
  held=Array.Empty<Key>();InputSystem.onBeforeUpdate-=Queue;if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
  InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldInput;Time.maximumDeltaTime=oldMaxDelta;Time.timeScale=1;SaveManager.TestDirectory=null;
  if(directory!=null&&Path.GetFullPath(directory).StartsWith(Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"ReservoirStep07Tests"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))Directory.Delete(directory,true);
  yield return null;
 }
 IEnumerator Load(string path){Time.timeScale=1;yield return EditorSceneManager.LoadSceneAsyncInPlayMode(path,new LoadSceneParameters(LoadSceneMode.Single));yield return Ready();}
 IEnumerator Ready(){float deadline=Time.realtimeSinceStartup+8;while(GameStateManager.Instance==null||!GameStateManager.Instance.IsReady){Assert.Less(Time.realtimeSinceStartup,deadline,"Scene initialization did not finish.");yield return null;}yield return null;yield return null;}
 IEnumerator NewGame(){GameStateManager.Instance.UI.newGame.onClick.Invoke();yield return Ready();Assert.AreEqual("Level_Reservoir_Final",SceneManager.GetActiveScene().name);}
 IEnumerator EscapeKey(){held=new[]{Key.Escape};yield return null;yield return null;held=Array.Empty<Key>();yield return null;}
 [UnityTest,Category("FrontendEditor")] public IEnumerator MenuButtonsOverwriteContinueAndSceneIsolation(){
  var manager=GameStateManager.Instance;Assert.AreEqual(ReservoirGameState.MainMenu,manager.State);Assert.AreEqual(1,Object.FindObjectsByType<EventSystem>().Length);Assert.IsFalse(manager.UI.continueGame.interactable);
  manager.UI.mainSettings.onClick.Invoke();Assert.IsTrue(manager.UI.SettingsOpen);manager.UI.settingsBack.onClick.Invoke();Assert.IsFalse(manager.UI.SettingsOpen);
  manager.UI.quit.onClick.Invoke();Assert.IsTrue(Application.isPlaying,"QUIT must not stop the Editor.");
  yield return NewGame();Assert.IsTrue(SaveManager.HasValidSave);Assert.AreEqual(1,Object.FindObjectsByType<CombatHUD>().Length);Assert.AreEqual(1,Object.FindObjectsByType<EventSystem>().Length);
  GameStateManager.Instance.MainMenu();yield return Ready();manager=GameStateManager.Instance;Assert.AreEqual(1,Time.timeScale);Assert.IsTrue(manager.UI.continueGame.interactable);
  string before=File.ReadAllText(SaveManager.FilePath);manager.UI.newGame.onClick.Invoke();Assert.IsTrue(manager.UI.overwrite.activeSelf);manager.UI.cancelNew.onClick.Invoke();Assert.AreEqual(before,File.ReadAllText(SaveManager.FilePath));Assert.IsFalse(manager.UI.overwrite.activeSelf);
  manager.UI.newGame.onClick.Invoke();manager.UI.confirmNew.onClick.Invoke();yield return Ready();Assert.AreEqual(MissionStage.Investigate,Object.FindAnyObjectByType<MissionManager>().Stage);Assert.AreEqual(100,Object.FindAnyObjectByType<PlayerHealth>().CurrentHealth);
 }
 [UnityTest] public IEnumerator EscapePausesEveryGameplayInputAndResumeWorks(){
  yield return NewGame();var manager=GameStateManager.Instance;var player=manager.player;var enemy=Object.FindObjectsByType<EnemyAI>().First(e=>e.name=="Reservoir_Enemy_01");
  var controller=player.GetComponent<CharacterController>();controller.enabled=false;player.transform.position=new Vector3(-1.5f,.05f,24);controller.enabled=true;Physics.SyncTransforms();yield return new WaitForSeconds(2);
  yield return EscapeKey();Assert.AreEqual(ReservoirGameState.Paused,manager.State);Assert.AreEqual(0,Time.timeScale);Assert.IsTrue(Cursor.visible);Assert.IsFalse(player.enabled);Assert.IsFalse(player.GetComponent<PlayerWeapon>().TryFire());Assert.IsTrue(Object.FindObjectsByType<EnemyAI>().All(e=>!e.enabled));Assert.AreEqual(0,manager.hud.alpha);
  int health=player.GetComponent<PlayerHealth>().CurrentHealth;Vector3 position=player.transform.position;var enemyPosition=enemy.transform.position;held=new[]{Key.W};yield return new WaitForSecondsRealtime(1.4f);held=Array.Empty<Key>();Assert.AreEqual(health,player.GetComponent<PlayerHealth>().CurrentHealth);Assert.AreEqual(position,player.transform.position);Assert.AreEqual(enemyPosition,enemy.transform.position);
  manager.UI.pauseSettings.onClick.Invoke();yield return EscapeKey();Assert.IsFalse(manager.UI.SettingsOpen);Assert.AreEqual(ReservoirGameState.Paused,manager.State);
  yield return EscapeKey();Assert.AreEqual(ReservoirGameState.Playing,manager.State);Assert.AreEqual(1,Time.timeScale);Assert.IsTrue(player.InputCaptured);Assert.AreEqual(CursorLockMode.Locked,Cursor.lockState);held=new[]{Key.W};yield return new WaitForSeconds(.15f);held=Array.Empty<Key>();Assert.Greater(Vector3.Distance(position,player.transform.position),.1f);
  enemy.GetComponent<EnemyHealth>().TakeDamage(3,HitRegion.Head,enemy.transform.position);Assert.AreEqual(EnemyState.Dead,enemy.State,"Pause/Resume must preserve death subscriptions.");Assert.IsFalse(enemy.Agent.enabled);
 }
 [UnityTest] public IEnumerator SaveContinueRestoresItemsEnemiesValvesVitalsAndRetry(){
  yield return NewGame();var manager=GameStateManager.Instance;var player=manager.player;var hp=player.GetComponent<PlayerHealth>();var water=player.GetComponent<PlayerHydration>();var ammo=player.GetComponent<WeaponAmmo>();var mission=manager.mission;
  hp.TakeDamage(15);water.SetHydration(42);ammo.RestoreSavedAmmo(3,17);
  var item=Object.FindObjectsByType<RecoveryPickup>().First(i=>i.ItemType==RecoveryItemType.WaterBottle);string itemId=item.GetComponent<StableSaveId>().Id;Assert.IsTrue(item.TryInteract(hp,water,out _));Object.Destroy(item.gameObject);
  var enemy=Object.FindObjectsByType<EnemyAI>().First(e=>e.name=="Reservoir_Enemy_01");string enemyId=enemy.GetComponent<StableSaveId>().Id;enemy.GetComponent<EnemyHealth>().TakeDamage(3,HitRegion.Head,enemy.transform.position);
  var valves=Object.FindObjectsByType<ValveController>().OrderBy(v=>v.name).ToArray();valves[0].RestoreSavedState(true);mission.RestoreSavedStage(MissionStage.CloseValves);
  yield return null;manager.SetState(ReservoirGameState.Paused);manager.UI.save.onClick.Invoke();Assert.IsTrue(SaveManager.TryRead(out var saved,out var error),error);Assert.AreEqual(85,saved.health);Assert.AreEqual(3,saved.magazine);Assert.AreEqual(17,saved.reserve);Assert.Contains(itemId,saved.collected);Assert.Contains(enemyId,saved.deadEnemies);Assert.IsFalse(File.Exists(SaveManager.FilePath+".tmp"));
  manager.MainMenu();yield return Ready();GameStateManager.Instance.UI.continueGame.onClick.Invoke();yield return Ready();manager=GameStateManager.Instance;player=manager.player;
  Assert.AreEqual(85,player.GetComponent<PlayerHealth>().CurrentHealth);Assert.That(player.GetComponent<PlayerHydration>().CurrentHydration,Is.EqualTo(saved.hydration).Within(.2f));Assert.AreEqual(3,player.GetComponent<WeaponAmmo>().Magazine);Assert.AreEqual(17,player.GetComponent<WeaponAmmo>().Reserve);Assert.AreEqual(MissionStage.CloseValves,manager.mission.Stage);
  Assert.IsFalse(Object.FindObjectsByType<StableSaveId>(FindObjectsInactive.Include).First(i=>i.Id==itemId).gameObject.activeSelf);Assert.IsFalse(Object.FindObjectsByType<StableSaveId>(FindObjectsInactive.Include).First(i=>i.Id==enemyId).gameObject.activeSelf);Assert.AreEqual(1,manager.mission.ClosedValveCount);Assert.That(Vector3.Distance(player.transform.position,saved.position),Is.LessThan(.15f));
  player.GetComponent<PlayerHealth>().RestoreSavedHealth(1000);player.GetComponent<PlayerHydration>().SetHydration(1000);Assert.AreEqual(100,player.GetComponent<PlayerHealth>().CurrentHealth);Assert.AreEqual(100,player.GetComponent<PlayerHydration>().CurrentHydration);
  player.GetComponent<PlayerHealth>().TakeDamage(999);Assert.AreEqual(ReservoirGameState.GameOver,manager.State);Assert.AreEqual(0,Time.timeScale);Assert.AreEqual(0,manager.hud.alpha);Assert.IsFalse(player.GetComponent<PlayerWeapon>().TryFire());yield return new WaitForSecondsRealtime(.9f);Assert.IsTrue(manager.UI.gameOver.activeSelf);Assert.AreEqual(1,manager.UI.deathFade.alpha);
  manager.UI.retry.onClick.Invoke();yield return Ready();manager=GameStateManager.Instance;Assert.AreEqual(ReservoirGameState.Playing,manager.State);Assert.AreEqual(85,manager.player.GetComponent<PlayerHealth>().CurrentHealth);Assert.AreEqual(MissionStage.CloseValves,manager.mission.Stage);Assert.AreEqual(1,Time.timeScale);Assert.IsTrue(manager.player.InputCaptured);
 }
 [UnityTest] public IEnumerator PumpAutosaveRestoresStoppedVisualsAndEndingIsGated(){
  yield return NewGame();var manager=GameStateManager.Instance;Assert.IsFalse(manager.mission.TryEscape(manager.player.GetComponent<PlayerHealth>()));
  foreach(var valve in Object.FindObjectsByType<ValveController>())valve.RestoreSavedState(true);manager.mission.RestoreSavedStage(MissionStage.StopPump);var pump=Object.FindAnyObjectByType<MainPumpController>();Assert.IsTrue(pump.TryInteract(manager.player.GetComponent<PlayerHealth>(),manager.player.GetComponent<PlayerHydration>(),out _));
  Assert.IsTrue(SaveManager.TryRead(out var saved,out _));Assert.IsFalse(saved.pumpRunning);Assert.AreEqual((int)MissionStage.Escape,saved.mission);Assert.IsFalse(Object.FindAnyObjectByType<PumpPresentation>().IsRotating);
  manager.MainMenu();yield return Ready();GameStateManager.Instance.UI.continueGame.onClick.Invoke();yield return Ready();manager=GameStateManager.Instance;Assert.IsFalse(Object.FindAnyObjectByType<MainPumpController>().IsRunning);Assert.IsFalse(Object.FindAnyObjectByType<PumpPresentation>().IsRotating);Assert.AreEqual(2,manager.mission.ClosedValveCount);Assert.AreEqual(MissionStage.Escape,manager.mission.Stage);
  NewsEnding.Enabled=false;// this test times the ending card itself
  var shot=Object.FindAnyObjectByType<StorySubtitles>().PlayedCount;Assert.IsTrue(manager.mission.TryEscape(manager.player.GetComponent<PlayerHealth>()));Assert.IsFalse(manager.mission.TryEscape(manager.player.GetComponent<PlayerHealth>()));Assert.AreEqual(ReservoirGameState.Ending,manager.State);Assert.AreEqual(0,Time.timeScale);Assert.IsFalse(manager.player.enabled);Assert.AreEqual(0,manager.hud.alpha);yield return new WaitForSecondsRealtime(.9f);Assert.AreEqual(1,manager.UI.endingFade.alpha);Assert.IsTrue(manager.UI.ending.activeSelf);manager.UI.endingMain.onClick.Invoke();yield return Ready();Assert.AreEqual(1,Time.timeScale);Assert.AreEqual(ReservoirGameState.MainMenu,GameStateManager.Instance.State);
 }
 [UnityTest,Category("FrontendEditor")] public IEnumerator CorruptVersionAndMissingSaveRecoverWithoutCrash(){
  File.WriteAllText(SaveManager.FilePath,"{invalid");Assert.IsFalse(SaveManager.TryRead(out _,out var message));Assert.IsNotEmpty(message);GameStateManager.Instance.UI.RefreshContinue();Assert.IsFalse(GameStateManager.Instance.UI.continueGame.interactable);GameStateManager.Instance.Continue();Assert.AreEqual("MainMenu",SceneManager.GetActiveScene().name);
  GameStateManager.Instance.NewGame();Assert.IsTrue(GameStateManager.Instance.UI.overwrite.activeSelf);GameStateManager.Instance.UI.confirmNew.onClick.Invoke();yield return Ready();Assert.IsTrue(SaveManager.TryRead(out var valid,out _));valid.version=99;File.WriteAllText(SaveManager.FilePath,JsonUtility.ToJson(valid));Assert.IsFalse(SaveManager.TryRead(out _,out message));Assert.IsTrue(message.Contains("버전"));SaveManager.Clear(out _);GameStateManager.Instance.player.GetComponent<PlayerHealth>().TakeDamage(999);GameStateManager.Instance.Retry();yield return Ready();Assert.AreEqual(100,GameStateManager.Instance.player.GetComponent<PlayerHealth>().CurrentHealth);Assert.AreEqual(MissionStage.Investigate,GameStateManager.Instance.mission.Stage);
 }
 [UnityTest] public IEnumerator FullFinalLevelFromMovementToEnding(){
  InputSystem.onBeforeUpdate-=Queue;var fixture=nested=new ReservoirLevelTests(Final);yield return fixture.SetUp();yield return fixture.CompleteLevel_RealMovementCombatEInteractionsAndEscape();Assert.AreEqual(ReservoirGameState.Ending,GameStateManager.Instance.State);yield return fixture.TearDown();
 }
 [UnityTest,Category("FrontendEditor")] public IEnumerator SettingsApplyImmediatelyAndSurviveSceneLoad(){
  var ui=GameStateManager.Instance.UI;float master=GameSettings.Master,sfx=GameSettings.Sfx,sens=GameSettings.Sensitivity;int quality=GameSettings.Quality;int width=GameSettings.Width,height=GameSettings.Height;bool fullscreen=GameSettings.Fullscreen;
  ui.OpenSettings();ui.masterSlider.value=.37f;ui.sfxSlider.value=.52f;ui.sensitivitySlider.value=.14f;
  Assert.That(AudioListener.volume,Is.EqualTo(.37f).Within(.001f));Assert.That(PlayerPrefs.GetFloat("Reservoir.Settings.Sensitivity"),Is.EqualTo(.14f).Within(.001f));
  ui.fullscreen.onClick.Invoke();Assert.AreEqual(!fullscreen,GameSettings.Fullscreen);ui.resolution.onClick.Invoke();Assert.Contains(new Vector2Int(GameSettings.Width,GameSettings.Height),GameSettings.Resolutions);ui.quality.onClick.Invoke();Assert.AreEqual(GameSettings.Quality,QualitySettings.GetQualityLevel());ui.CloseSettings();
  yield return NewGame();Assert.That(GameStateManager.Instance.player.MouseSensitivity,Is.EqualTo(.14f).Within(.001f));
  GameSettings.SetAudio(master,sfx);GameSettings.SetSensitivity(sens);if(GameSettings.Fullscreen!=fullscreen)GameSettings.ToggleFullscreen();for(int i=0;i<QualitySettings.names.Length&&GameSettings.Quality!=quality;i++)GameSettings.CycleQuality();for(int i=0;i<GameSettings.Resolutions.Length&&(GameSettings.Width!=width||GameSettings.Height!=height);i++)GameSettings.CycleResolution();
 }
}
}
#endif



