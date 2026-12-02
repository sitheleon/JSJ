#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Reservoir.Tests
{
    [TestFixture("Assets/_Game/Scenes/Level_Reservoir_Blockout.unity")]
    [TestFixture("Assets/_Game/Scenes/Level_Reservoir_ArtPass.unity")]
    public sealed class ReservoirLevelTests
    {
        readonly string Path;
        public ReservoirLevelTests(string scenePath) { Path = scenePath; }
        ReservoirFirstPersonController movement;
        PlayerHealth health;
        PlayerHydration hydration;
        PlayerInteractor interactor;
        PlayerWeapon weapon;
        MissionManager mission;
        Keyboard keyboard;
        InputSettings.EditorInputBehaviorInPlayMode oldInput;
        bool oldBackground;
        InputSettings.BackgroundBehavior oldDeviceBackground;
        Mouse mouse;
        Key[] held = new Key[0];
        float oldMaxDelta;
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1;
            oldMaxDelta = Time.maximumDeltaTime;
            Time.maximumDeltaTime = .05f;
            oldDeviceBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            held = new Key[0];
            oldBackground = Application.runInBackground;
            Application.runInBackground = true;
            oldInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>("Step05TestKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("Step05TestMouse");
            InputSystem.onBeforeUpdate += QueueInput;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(Path,new LoadSceneParameters(LoadSceneMode.Single));
            movement = Object.FindAnyObjectByType<ReservoirFirstPersonController>();
            health = movement.GetComponent<PlayerHealth>();
            hydration = movement.GetComponent<PlayerHydration>();
            interactor = movement.GetComponent<PlayerInteractor>();
            weapon = movement.GetComponent<PlayerWeapon>();
            mission = Object.FindAnyObjectByType<MissionManager>();
            movement.SetCursorCaptured(true);
            yield return null;
            yield return null;
        }
        void QueueInput()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
            InputSystem.QueueStateEvent(mouse, new MouseState());
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1;
            if (movement != null) movement.SetCursorCaptured(false);
            InputSystem.onBeforeUpdate -= QueueInput;
            if(keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            if(mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            InputSystem.settings.backgroundBehavior = oldDeviceBackground;
            Time.maximumDeltaTime = oldMaxDelta;
            InputSystem.settings.editorInputBehaviorInPlayMode = oldInput;
            Application.runInBackground = oldBackground;
            yield return null;
        }

        [UnityTest]
        public IEnumerator CompleteLevel_RealMovementCombatEInteractionsAndEscape()
        {
            Assert.AreEqual(MissionStage.Investigate,mission.Stage);
            Assert.AreEqual(1,Object.FindObjectsByType<CombatHUD>().Length);
            Assert.AreEqual(1,Object.FindObjectsByType<MissionHUD>().Length);
            Assert.AreEqual(2.5f,interactor.InteractionDistance);
            yield return Walk(new Vector3(0,0,20),true);
            Assert.AreEqual(MissionStage.CrossReservoir,mission.Stage);
            yield return Walk(new Vector3(0,0,25),true);
            Assert.IsTrue(hydration.IsInWater);
            Assert.AreEqual(.6f,movement.WaterZoneMultiplier);
            yield return Walk(new Vector3(0,0,40.5f),true);
            Assert.AreEqual(MissionStage.FindControlRoom,mission.Stage);
            yield return Walk(new Vector3(0,0,46),true);
            Assert.AreEqual(MissionStage.CloseValves,mission.Stage);
            var pump=Object.FindAnyObjectByType<MainPumpController>();
            var valves=Object.FindObjectsByType<ValveController>().OrderBy(v=>v.name).ToArray();
            Assert.IsFalse(pump.TryInteract(health,hydration,out string denial));
            Assert.AreEqual("모든 급수 밸브를 먼저 차단해야 합니다.",denial);
            yield return Walk(new Vector3(-3.2f,0,47.2f),true);
            Quaternion initial=valves[0].Handle.localRotation;
            yield return Interact(valves[0].transform.position);
            Assert.IsTrue(valves[0].IsTurning || valves[0].IsClosed);
            Assert.IsFalse(valves[0].TryInteract(health,hydration,out _));
            yield return new WaitForSeconds(.85f);
            Assert.IsTrue(valves[0].IsClosed);
            Assert.That(Quaternion.Angle(initial,valves[0].Handle.localRotation),Is.EqualTo(90).Within(.1f));
            Assert.AreEqual(1,mission.ClosedValveCount);
            Assert.IsFalse(valves[0].TryInteract(health,hydration,out _));
            Assert.IsFalse(pump.TryInteract(health,hydration,out _));
            Assert.IsNotNull(GameObject.Find("Valve_A"));
            yield return Walk(new Vector3(3.2f,0,47.2f),true);
            yield return Interact(valves[1].transform.position);
            yield return new WaitForSeconds(.85f);
            Assert.AreEqual(MissionStage.StopPump,mission.Stage);
            Assert.AreEqual(2,mission.ClosedValveCount);
            Assert.AreEqual("VALVES CLOSED   2 / 2",Object.FindAnyObjectByType<MissionHUD>().ValveLabel);
            yield return Walk(new Vector3(0,0,53),true);
            yield return Interact(pump.transform.position+Vector3.up*1.2f);
            Assert.IsFalse(pump.IsRunning);
            Assert.AreEqual(MissionStage.Escape,mission.Stage);
            Assert.IsTrue(Object.FindAnyObjectByType<WaterZone>().isActiveAndEnabled);
            Assert.IsFalse(pump.TryInteract(health,hydration,out _));
            yield return Walk(new Vector3(-3,0,53),true);
            yield return Walk(new Vector3(-3,0,57),true);
            yield return Walk(new Vector3(0,0,57),true);
            yield return Walk(new Vector3(0,0,61),true);
            yield return Walk(new Vector3(0,0,75),true);
            yield return Walk(new Vector3(0,0,83),true);
            Assert.IsTrue(Object.FindAnyObjectByType<EscapeDoor>().IsOpen);
            yield return Walk(new Vector3(0,0,87),true);
            Assert.AreEqual(MissionStage.Complete,mission.Stage);
            Assert.IsTrue(Object.FindAnyObjectByType<MissionHUD>().SuccessVisible);
            Assert.AreEqual("탈출 성공",Object.FindAnyObjectByType<MissionHUD>().ObjectiveLabel);
            Assert.AreEqual(0,Time.timeScale);
            Assert.IsTrue(Cursor.visible);
            Assert.IsFalse(movement.enabled);
            Assert.IsFalse(interactor.enabled);
            Assert.IsFalse(weapon.enabled);
            Assert.GreaterOrEqual(weapon.ShotsFired,4);
            Assert.Less(weapon.Ammo.Reserve,24,"Integrated traversal must exercise reload.");
            Assert.IsFalse(health.IsDead);
            Assert.AreEqual(5,Object.FindAnyObjectByType<StorySubtitles>().PlayedCount,"Each story event fires once.");
            Debug.Log("[STEP05 PASS] Start -> water -> combat -> valves A/B -> pump OFF -> corridor combat -> exit; real W/E input, no teleport, no recovery items; shots="+weapon.ShotsFired+" HP="+health.CurrentHealth);
        }

        [UnityTest]
        public IEnumerator OutOfOrderZonesAndEscapeCannotSkipRequiredConditions()
        {
            Warp(new Vector3(0,0,44));
            yield return new WaitForSeconds(.15f);
            Assert.AreEqual(MissionStage.Investigate,mission.Stage);
            Assert.IsFalse(mission.ReachZone(MissionStage.FindControlRoom,health));
            Assert.IsFalse(Object.FindAnyObjectByType<ValveController>().TryInteract(health,hydration,out _));
            Warp(new Vector3(0,0,82));
            yield return new WaitForSeconds(.15f);
            Assert.IsFalse(Object.FindAnyObjectByType<EscapeDoor>().IsOpen);
            Assert.IsTrue(Object.FindAnyObjectByType<CombatHUD>().ItemMessage.Contains("급수 공급"));
            Warp(new Vector3(0,0,87));
            yield return new WaitForSeconds(.15f);
            Assert.AreEqual(MissionStage.Investigate,mission.Stage);
            Assert.IsFalse(mission.TryEscape(health));
            Assert.IsFalse(Object.FindAnyObjectByType<MissionHUD>().SuccessVisible);
            Warp(new Vector3(0,0,17));
            yield return new WaitForSeconds(.15f);
            Assert.AreEqual(MissionStage.CrossReservoir,mission.Stage);
            Assert.IsFalse(mission.ReachZone(MissionStage.Investigate,health));
            Warp(new Vector3(0,0,44));
            yield return new WaitForSeconds(.15f);
            Assert.AreEqual(MissionStage.CrossReservoir,mission.Stage);
            Warp(new Vector3(0,0,39.7f));
            yield return new WaitForSeconds(.15f);
            Assert.AreEqual(MissionStage.FindControlRoom,mission.Stage);
            Warp(new Vector3(0,0,44));
            yield return new WaitForSeconds(.15f);
            Assert.AreEqual(MissionStage.CloseValves,mission.Stage);
        }

        [UnityTest]
        public IEnumerator WaterRatesMovementAndAllRecoveryPrefabsUseExistingInteractor()
        {
            foreach(var enemy in Object.FindObjectsByType<EnemyAI>()) enemy.enabled=false;
            float dryBefore=hydration.CurrentHydration;
            yield return new WaitForSeconds(1);
            float dryLoss=dryBefore-hydration.CurrentHydration;
            Assert.That(dryLoss,Is.EqualTo(0f).Within(.001f),"Thirst only builds while moving: standing still costs nothing.");
            Warp(new Vector3(-3,0,24));
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(hydration.IsInWater);
            Assert.AreEqual(2.4f,movement.EffectiveWalkSpeed,.001f);
            float wetBefore=hydration.CurrentHydration;
            float beforeZ;
            movement.transform.rotation=Quaternion.identity;
            held = new[] { Key.W };
            yield return null;
            beforeZ = movement.transform.position.z;
            float started=Time.time;
            yield return new WaitForSeconds(1);
            held = new Key[0];
            float elapsed=Time.time-started;
            Assert.That((movement.transform.position.z-beforeZ)/elapsed,Is.InRange(2.2f,2.6f));
            Assert.That((wetBefore-hydration.CurrentHydration)/elapsed,Is.InRange(.45f,.55f));
            var flooded=Object.FindObjectsByType<EnemyAI>().Single(e=>e.name=="Reservoir_Enemy_01");
            Assert.IsTrue(flooded.IsInWater);
            Assert.AreEqual(4,flooded.CurrentSpeed,.001f);
            Warp(new Vector3(0,0,5));
            yield return new WaitForSeconds(.2f);
            Assert.IsFalse(hydration.IsInWater);
            Assert.AreEqual(1,movement.WaterZoneMultiplier);
            hydration.SetHydration(30);
            health.TakeDamage(65);
            foreach(var type in new[]{RecoveryItemType.WaterBottle,RecoveryItemType.Bacchus,RecoveryItemType.Vita500})
            {
                var pickup=Object.FindObjectsByType<RecoveryPickup>().First(i=>i.ItemType==type);
                Warp(pickup.transform.position+Vector3.back*1.5f);
                float waterBefore=hydration.CurrentHydration;
                int hpBefore=health.CurrentHealth;
                yield return Interact(pickup.transform.position+Vector3.up*.7f);
                yield return null;
                Assert.IsTrue(pickup==null,"Picked-up item must be destroyed; persistent devices must not.");
                // [E] only bags the drink; it is drunk from the HUD quickbar (number key)
                var bag=movement.GetComponent<PlayerInventory>();
                if(bag!=null)
                {
                    Assert.AreEqual(waterBefore,hydration.CurrentHydration,.5f,"Picking up must not drink.");
                    Assert.AreEqual(1,bag.Count(type));
                    var bar=movement.GetComponent<ItemQuickbar>();
                    Assert.IsTrue(bar!=null?bar.Use(type):bag.TryUseType(type,out _));
                    Assert.AreEqual(0,bag.Count(type));
                }
                if(type==RecoveryItemType.WaterBottle)Assert.Greater(hydration.CurrentHydration,waterBefore+30);
                else Assert.Greater(health.CurrentHealth,hpBefore);
            }
        }

        [UnityTest]
        public IEnumerator EnemyPursuesAttacksAndPistolBodyDamageAndReloadWork()
        {
            var enemy=Object.FindObjectsByType<EnemyAI>().Single(e=>e.name=="Reservoir_Enemy_01");
            Warp(new Vector3(-1.5f,0,24));
            Vector3 start=enemy.transform.position;
            int initial=health.CurrentHealth;
            yield return new WaitForSeconds(2.5f);
            Assert.Greater(Vector3.Distance(start,enemy.transform.position),1f);
            Assert.Less(health.CurrentHealth,initial);
            Assert.That(enemy.State,Is.EqualTo(EnemyState.Attack));
            Assert.IsTrue(enemy.Agent.isOnNavMesh);
            var body=enemy.GetComponentsInChildren<EnemyHitbox>().First(h=>h.Region==HitRegion.Body).GetComponent<Collider>();
            for(int i=0;i<3;i++)
            {
                Aim(body.bounds.center);
                yield return null;
                Assert.IsTrue(weapon.TryFire());
                Assert.IsNotNull(weapon.LastHitCollider);
                yield return new WaitForSeconds(.28f);
            }
            Assert.IsTrue(enemy==null || enemy.GetComponent<EnemyHealth>().IsDead);
            int reserve=weapon.Ammo.Reserve;
            held = new[] { Key.R };
            yield return null;yield return null;
            held = new Key[0];
            Assert.IsTrue(weapon.Ammo.IsReloading);
            yield return new WaitForSeconds(1.7f);
            Assert.AreEqual(8,weapon.Ammo.Magazine);
            Assert.AreEqual(reserve-3,weapon.Ammo.Reserve);
        }


        [UnityTest]
        public IEnumerator ArtPassVisualsParticlesHeadshotDeathAndHorrorEvents()
        {
            if(!Path.Contains("ArtPass")) Assert.Ignore("Presentation belongs to ArtPass.");
            var presentation=Object.FindObjectsByType<EnemyPresentation>().First(e=>e.name=="Reservoir_Enemy_01");
            Assert.AreEqual(4,Object.FindObjectsByType<EnemyPresentation>().Length);
            var idle=presentation.torso.localRotation;
            yield return new WaitForSeconds(.4f);
            Assert.Greater(Quaternion.Angle(idle,presentation.torso.localRotation),.01f);
            foreach(var e in Object.FindObjectsByType<HorrorEventTrigger>()){e.Fire();e.Fire();Assert.AreEqual(1,e.FiredCount);}
            int systems=Object.FindObjectsByType<ParticleSystem>().Length;
            Warp(new Vector3(-1.5f,0,24));
            yield return new WaitForSeconds(.5f);
            Assert.Greater(presentation.GaitPhase,.01f);
            var ep=Object.FindAnyObjectByType<WeaponPresentation>();
            var body=presentation.GetComponentsInChildren<EnemyHitbox>().First(h=>h.Region==HitRegion.Body).GetComponent<Collider>();
            movement.SetCursorCaptured(true);Aim(body.bounds.center);yield return null;
            Assert.IsTrue(weapon.TryFire());
            Assert.AreEqual(1,ep.ShotEffectsCount);
            Assert.Greater(ep.ImpactCount,0);
            Assert.Greater(ep.casingParticles.particleCount,0);
            Assert.AreEqual(2,presentation.health.CurrentHealth);
            yield return new WaitForSeconds(.28f);
            var head=presentation.GetComponentsInChildren<EnemyHitbox>().First(h=>h.Region==HitRegion.Head).GetComponent<Collider>();
            Aim(head.bounds.center);yield return null;
            Assert.IsTrue(weapon.TryFire());
            Assert.AreSame(head,weapon.LastHitCollider);
            yield return new WaitForSeconds(.08f);
            Assert.IsTrue(presentation.DeathStarted);
            Assert.IsFalse(presentation.ai.Agent.enabled);
            Assert.IsTrue(presentation.GetComponentsInChildren<Collider>().All(c=>!c.enabled));
            Assert.AreEqual(systems,Object.FindObjectsByType<ParticleSystem>().Length);
            Assert.Greater(ep.impacts.Sum(p=>p.particleCount),0);
            var water=Object.FindAnyObjectByType<WaterSurfaceMotion>();
            Assert.IsNotNull(water.surface.sharedMaterial.GetTexture("_BaseMap"));
            Debug.Log("[STEP06 PASS] procedural idle/chase/death, body/head hits, casing/impact pool, one-shot horror events.");
        }

        IEnumerator Walk(Vector3 destination,bool combat)
        {
            float deadline=Time.time+30;
            while(Vector2.Distance(new Vector2(movement.transform.position.x,movement.transform.position.z),new Vector2(destination.x,destination.z))>.22f)
            {
                if(mission.Stage==MissionStage.Complete)break;
                Assert.Less(Time.time,deadline,"Movement blocked at "+movement.transform.position+" toward "+destination);
                Assert.IsFalse(health.IsDead);
                Vector3 direction=destination-movement.transform.position;direction.y=0;
                movement.transform.rotation=Quaternion.LookRotation(direction);
                typeof(ReservoirFirstPersonController).GetField("pitch",Private).SetValue(movement,0f);
                movement.PlayerCamera.transform.localRotation=Quaternion.identity;
                if(!movement.InputCaptured)movement.SetCursorCaptured(true);
                bool reload=weapon.Ammo.Magazine==0 && !weapon.Ammo.IsReloading;
                held = reload ? new[] {Key.W,Key.R} : new[] {Key.W};
                if(combat) FightVisibleEnemy();
                yield return null;
            }
            held = new Key[0];
            yield return null;yield return null;
        }
        void FightVisibleEnemy()
        {
            foreach(var enemy in Object.FindObjectsByType<EnemyAI>().OrderBy(e=>Vector3.Distance(e.transform.position,movement.transform.position)))
            {
                if(enemy.GetComponent<EnemyHealth>().IsDead)continue;
                var body=enemy.GetComponentsInChildren<EnemyHitbox>().First(h=>h.Region==HitRegion.Body).GetComponent<Collider>();
                Vector3 delta=body.bounds.center-movement.PlayerCamera.transform.position;
                if(delta.magnitude>12)continue;
                if(!Physics.Raycast(movement.PlayerCamera.transform.position,delta,out var hit,delta.magnitude+.2f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<EnemyAI>()!=enemy)continue;
                var old=movement.PlayerCamera.transform.rotation;
                movement.PlayerCamera.transform.LookAt(body.bounds.center);
                weapon.TryFire();
                movement.PlayerCamera.transform.rotation=old;
                break;
            }
        }
        IEnumerator Interact(Vector3 point)
        {
            held = new Key[0];
            movement.SetCursorCaptured(true);
            Aim(point);
            yield return null;yield return null;
            Assert.IsNotEmpty(interactor.CurrentPrompt,"No interaction ray target at "+point);
            held = new[] { Key.E };
            yield return null;yield return null;
            held = new Key[0];
            yield return null;
        }
        void Aim(Vector3 point)
        {
            Vector3 direction=point-movement.PlayerCamera.transform.position;
            float yaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
            float pitch=-Mathf.Atan2(direction.y,new Vector2(direction.x,direction.z).magnitude)*Mathf.Rad2Deg;
            movement.transform.rotation=Quaternion.Euler(0,yaw,0);
            typeof(ReservoirFirstPersonController).GetField("pitch",Private).SetValue(movement,pitch);
            movement.PlayerCamera.transform.localRotation=Quaternion.Euler(pitch,0,0);
        }
        void Warp(Vector3 point)
        {
            var controller=movement.GetComponent<CharacterController>();
            controller.enabled=false;movement.transform.position=point+Vector3.up*.05f;controller.enabled=true;
            Physics.SyncTransforms();
            movement.SetCursorCaptured(true);
        }
    }
}
#endif