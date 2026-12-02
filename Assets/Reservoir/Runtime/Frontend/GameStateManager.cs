using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
namespace Reservoir {
public enum ReservoirGameState {MainMenu,Playing,Paused,GameOver,Ending}
public static class GameFlow {
 public static bool ContinueRequested;
 public static void EnterFinal(bool load){ContinueRequested=load;Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;SceneManager.LoadScene("Level_Reservoir_Final");}
 public static void EnterMenu(){ContinueRequested=false;Time.timeScale=1;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;SceneManager.LoadScene("MainMenu");}
 public static void Quit(){
#if UNITY_EDITOR
  GameStateManager.Instance?.UI.Notify("Editor에서는 종료하지 않습니다. Windows 게임에서는 종료됩니다.");
#else
  Application.Quit();
#endif
 }
}
[DefaultExecutionOrder(-500)]
public sealed class GameStateManager:MonoBehaviour {
 public static GameStateManager Instance{get;private set;}
 public bool mainMenu;public SessionUI UI;public CanvasGroup hud;
 public ReservoirFirstPersonController player;public MissionManager mission;public FinalSession session;
 public ReservoirGameState State{get;private set;}=ReservoirGameState.MainMenu;
 public bool IsReady{get;private set;}
 bool transitioning,escapeHeld;static bool creatorIntroShown;
 void Awake(){if(Instance!=null&&Instance!=this&&Instance.gameObject.scene==gameObject.scene){Destroy(gameObject);return;}Instance=this;Time.timeScale=1;if(player!=null)player.ExternalPauseControl=true;}
 IEnumerator Start(){
  GameSettings.Apply(true);
  if(mainMenu){if(!creatorIntroShown){creatorIntroShown=true;yield return UI.PlayCreatorIntro();}SetState(ReservoirGameState.MainMenu);IsReady=true;yield break;}
  player.GetComponent<PlayerHealth>().Died+=OnDeath;mission.StageChanged+=OnMission;IncidentLog.Attach(player.gameObject);
  LockGameplay(false);UI.ShowLoading();
  bool load=GameFlow.ContinueRequested;GameFlow.ContinueRequested=false;
  yield return session.Initialize(load);IsReady=true;
 }
 void OnDestroy(){if(player!=null)player.GetComponent<PlayerHealth>().Died-=OnDeath;if(mission!=null)mission.StageChanged-=OnMission;if(Instance==this)Instance=null;Time.timeScale=1;}
 void Update(){bool pressed=Keyboard.current!=null&&Keyboard.current.escapeKey.isPressed;bool edge=pressed&&!escapeHeld;escapeHeld=pressed;if(!IsReady||transitioning||!edge)return;if(UI.SettingsOpen){UI.CloseSettings();return;}if(DebugMenu.CloseIfOpen())return;if(State==ReservoirGameState.Playing&&(InventoryWindow.CloseIfOpen()||ExitKeypad.CloseIfOpen()||IncidentLog.CloseIfOpen()))return;if(State==ReservoirGameState.Playing)SetState(ReservoirGameState.Paused);else if(State==ReservoirGameState.Paused)SetState(ReservoirGameState.Playing);}
 void OnDeath(){if(State==ReservoirGameState.Playing)SetState(ReservoirGameState.GameOver);}
 void OnMission(MissionStage stage){if(stage==MissionStage.Complete&&State!=ReservoirGameState.Ending)SetState(ReservoirGameState.Ending);}
 public void SetState(ReservoirGameState value){
  State=value;Debug.Log("[RESERVOIR] "+gameObject.scene.name+" state="+value);bool playing=value==ReservoirGameState.Playing;
  Time.timeScale=value==ReservoirGameState.MainMenu||playing?1:0;
  LockGameplay(playing);if(hud!=null){hud.alpha=playing?1:0;hud.interactable=false;hud.blocksRaycasts=false;}
  Cursor.lockState=playing?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!playing;
  UI.ShowState(value);
 }
 void LockGameplay(bool playing){
  if(player==null)return;
  bool alive=!player.GetComponent<PlayerHealth>().IsDead;bool enabled=playing&&alive;
  player.enabled=enabled;player.GetComponent<PlayerWeapon>().enabled=enabled;player.GetComponent<PlayerInteractor>().enabled=enabled;
  player.SetCursorCaptured(enabled);
  foreach(var enemy in Object.FindObjectsByType<EnemyAI>()){
   bool active=playing&&alive&&enemy.State!=EnemyState.Dead;enemy.enabled=active;
   if(enemy.Agent!=null&&enemy.Agent.enabled&&enemy.Agent.isOnNavMesh)enemy.Agent.isStopped=!active;
  }
 }
 public void NewGame(){if(SaveManager.Exists){UI.ShowOverwrite();return;}ConfirmNewGame();}
 public void ConfirmNewGame(){if(!SaveManager.Clear(out var error)){UI.Notify(error);return;}LoadFinal(false);}
 public void Continue(){if(!SaveManager.TryRead(out _,out var error)){UI.Notify(error);UI.RefreshContinue();return;}LoadFinal(true);}
 public void Retry(){LoadFinal(SaveManager.HasValidSave);}
 void LoadFinal(bool load){if(transitioning)return;transitioning=true;Time.timeScale=1;UI.ShowLoading();GameFlow.EnterFinal(load);}
 public void Resume(){if(State==ReservoirGameState.Paused)SetState(ReservoirGameState.Playing);}
 public void SaveGame(){if(State==ReservoirGameState.Paused)session.Save(out _);}
 public void MainMenu(){if(transitioning)return;transitioning=true;Time.timeScale=1;UI.ShowLoading();GameFlow.EnterMenu();}
}
}




