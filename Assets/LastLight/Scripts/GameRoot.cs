using LastLight.UIKit;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Entry point and "director": ticks the simulation, evaluates decisions, delivers events to the player when no other
    /// dialog is open, handles offline return and run restarts. Drop on an empty GameObject or let it bootstrap itself.
    /// </summary>
    public class GameRoot : MonoBehaviour
    {
        private static GameRoot activeRoot;
        public GameServices Services { get; private set; }
        public ColonyView Colony { get; private set; }
        public CameraController CameraControl { get; private set; }

        private float secondTimer, saveTimer;
        private double awayOnStart;

        //--------- Unity Methods ------
        private void Awake()
        {
            if (activeRoot != null && activeRoot != this)
            {
                Destroy(gameObject);
                return;
            }
            activeRoot = this;
            Application.targetFrameRate = 60;
            Application.runInBackground = true;

            SliceConfig.Load();
            GameState.LoadOrCreate();
            awayOnStart = GameState.NowD - GameState.Data.lastSaveAt;

            BuildCamera();
            UIRoots.Create(transform);
            GameAudio.Create(transform);
            Services = new GameServices(this);
            Services.Dialogs = GameDialogManager.Create(UIRoots.DialogHolder, transform, Services);
            Services.Alerts = GameAlertManager.Create(UIRoots.AlertsCanvas, transform);
            HudView.Create(UIRoots.Hud, Services);
            Toast.Create(UIRoots.AlertsCanvas.transform);

            Colony = new GameObject("Colony").AddComponent<ColonyView>();
            Colony.Initialize(Services);
            Colony.transform.SetParent(transform, false);
            CameraControl.SetBounds(ColonyView.WorldBounds, new Vector2(8.2f, -3.4f));
            GameAudio.ApplySettings();
            Telemetry.Log("session_start", "away=" + awayOnStart.ToString("0"));
        }

        private void Start()
        {
            DecisionEngine.Evaluate();
            if (!GameState.Data.introSeen)
            {
                Services.Dialogs.ShowDialog<IntroDialog>();
            }
            else if (awayOnStart >= 60)
            {
                HandleReturn(awayOnStart);
            }
        }

        // ------------------------------------------------------------------ loop

        private void Update()
        {
            if (GameState.Data == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.5f);
            Simulation.Step(dt);

            secondTimer += dt;
            if (secondTimer >= 1f)
            {
                secondTimer = 0f;
                OneSecond();
            }

            saveTimer += dt;
            if (saveTimer >= 10f)
            {
                saveTimer = 0f;
                GameState.Save();
            }

            CameraControl.InputBlocked = Services.Dialogs.DialogDisplayInExecution || AlertManager.HasActiveAlert;
        }

        private void OnDestroy()
        {
            if (activeRoot == this)
            {
                GameState.Save();
                activeRoot = null;
            }
        }

        //--------- Unity Methods ------
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            activeRoot = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("InitTestScene"))
            {
                return;
                // tests never touch real saves
            }

            if (activeRoot == null && FindObjectOfType<GameRoot>() == null)
            {
                new GameObject("GameRoot").AddComponent<GameRoot>();
            }
        }

        private void BuildCamera()
        {
            Camera cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("Main Camera") { tag = "MainCamera" };
                go.transform.SetParent(transform, false);
                cam = go.AddComponent<Camera>();
            }
            if (cam.GetComponent<AudioListener>() == null && FindObjectOfType<AudioListener>() == null)
            {
                cam.gameObject.AddComponent<AudioListener>();
            }

            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            cam.transform.position = new Vector3(8f, -3.4f, -10f);
            CameraControl = cam.GetComponent<CameraController>();
            if (CameraControl == null)
            {
                CameraControl = cam.gameObject.AddComponent<CameraController>();
            }

            CameraControl.MaxSize = 9f;
        }

        /// <summary>Runs one director tick immediately (used by tests and the debug tools).</summary>
        public void ForceDirectorTick()
        {
            OneSecond();
        }

        private void OneSecond()
        {
            Expedition.Tick();
            DecisionEngine.Evaluate();
            AutoAssignBuiltRooms();
            Deliver();
        }

        private static void AutoAssignBuiltRooms()
        {
            foreach (RoomState room in GameState.Data.rooms)
            {
                if (room.autoAssigned || !Simulation.IsBuilt(room))
                {
                    continue;
                }

                room.autoAssigned = true;
                Simulation.AutoAssign(room);
            }
        }

        /// <summary>Shows the next decision, or the run summary, when nothing else is on screen.</summary>
        private void Deliver()
        {
            if (AlertManager.HasActiveAlert)
            {
                return;
            }

            GameDialogManager dialogs = Services.Dialogs;
            if (dialogs.DialogDisplayInExecution || !GameState.Data.introSeen)
            {
                return;
            }

            foreach (PendingEvent pendingEvent in GameState.Data.pending)
            {
                if (pendingEvent.shown)
                {
                    continue;
                }

                pendingEvent.shown = true;
                pendingEvent.shownAt = GameState.NowD;
                dialogs.ShowDialog<DecisionDialog>(pendingEvent.decisionId);
                return;
            }

            if (GameState.Data.runComplete && !GameState.Data.summaryShown && GameState.Data.pending.Count == 0)
            {
                GameState.Data.summaryShown = true;
                dialogs.ShowDialog<RunSummaryDialog>();
            }
        }

        // ------------------------------------------------------------------ offline / debug

        /// <summary>Applies the effect of time spent away and explains what became eligible. Events are queued, never auto-resolved.</summary>
        public void HandleReturn(double away)
        {
            Simulation.CatchUp(away);
            int queued = DecisionEngine.Evaluate(true);
            Telemetry.Log("offline_return", "away=" + away.ToString("0") + ",queued=" + queued);
            string text = "You were away for " + UIB.Duration((long)away) + ". Production continued and nothing was lost.";
            if (queued > 0)
            {
                text += "\n\n" + queued + " situation" + (queued == 1 ? "" : "s") + " became eligible while you were away. They are waiting for your decision, and Colony Memory explains why.";
            }

            Services.Alerts.Message("Welcome back", text);
            GameState.RaiseChanged();
        }

        public void SimulateAway(double seconds)
        {
            GameState.TimeOffset += seconds;
            HandleReturn(seconds);
        }

        public void Skip(double seconds)
        {
            GameState.TimeOffset += seconds;
            Simulation.CatchUp(seconds);
            DecisionEngine.Evaluate();
            GameState.RaiseChanged();
        }

        public void RestartRun(bool differentDecision = false)
        {
            Services.Dialogs.CloseAllImmediately();
            Telemetry.Log("restart", "different=" + differentDecision);
            GameState.NewRun(false);
            if (differentDecision)
            {
                GameState.Data.introSeen = true;
            }

            Colony.ForceRebuild();
            GameState.Save();
            GameState.RaiseChanged();
            if (!GameState.Data.introSeen)
            {
                Services.Dialogs.ShowDialog<IntroDialog>();
            }
        }
    }
}
