using System;
using System.Collections;
using System.IO;
using System.Linq;
using LastLight.UIKit;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LastLight.Tests
{
    public class SliceTests
    {
        private string savePath, telemetryPath;
        private GameObject rootObject;
        private const string ShotDir = "/tmp/claude-501/shots2";

        [SetUp]
        public void SetUp()
        {
            string id = Guid.NewGuid().ToString("N");
            savePath = Path.Combine(Path.GetTempPath(), "ll_save_" + id + ".json");
            telemetryPath = Path.Combine(Path.GetTempPath(), "ll_tel_" + id + ".jsonl");
            GameState.SavePathOverride = savePath;
            Telemetry.PathOverride = telemetryPath;
            GameState.TimeOffset = 0;
            Directory.CreateDirectory(ShotDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (rootObject != null)
            {
                UnityEngine.Object.Destroy(rootObject);
            }

            GameState.SavePathOverride = null;
            Telemetry.PathOverride = null;
            if (File.Exists(savePath))
            {
                File.Delete(savePath);
            }

            if (File.Exists(telemetryPath))
            {
                File.Delete(telemetryPath);
            }
        }

        // ------------------------------------------------------------------ helpers

        private IEnumerator Boot(bool skipIntro = true)
        {
            rootObject = new GameObject("GameRoot");
            rootObject.AddComponent<GameRoot>();
            yield return null;
            yield return null;
            if (skipIntro)
            {
                GameState.Data.introSeen = true;
                yield return CloseAllDialogs();
            }
        }

        private static IEnumerator Shot(string name)
        {
            yield return null;
            Camera cam = Camera.main;
            Canvas[] canvases = { UIRoots.Hud, UIRoots.Dialogs, UIRoots.AlertsCanvas };
            foreach (Canvas canvase in canvases)
            {
                canvase.renderMode = RenderMode.ScreenSpaceCamera;
                canvase.worldCamera = cam;
                canvase.planeDistance = 5f;
                canvase.sortingOrder += 100;
            }
            RenderTexture rt = new RenderTexture(1600, 900, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(ShotDir, name + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            UnityEngine.Object.Destroy(rt);
            foreach (Canvas canvase in canvases)
            {
                canvase.renderMode = RenderMode.ScreenSpaceOverlay;
                canvase.sortingOrder -= 100;
            }
        }

        private static IEnumerator WaitFor(Func<bool> cond, string what, float timeout = 8f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!cond() && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }

            Assert.IsTrue(cond(), "timed out waiting for: " + what);
        }

        private static IEnumerator Idle()
        {
            yield return WaitFor(() => !GameDialogManager.Instance.IsTransitioning && GameAlertManager.Instance.IsAlertAnimationCompleted, "UI idle");
            yield return null;
        }

        private static IEnumerator CloseAllAlerts()
        {
            for (int guard = 0; guard < 10 && GameAlertManager.Instance.AlertCount > 0; guard++)
            {
                yield return WaitFor(() => GameAlertManager.Instance.IsAlertAnimationCompleted, "alert idle");
                GameAlertManager.Instance.HandleBackButton();
                yield return new WaitForSeconds(0.35f);
            }
        }

        private static IEnumerator CloseAllDialogs()
        {
            yield return CloseAllAlerts();
            for (int guard = 0; guard < 20 && GameDialogManager.Instance.DialogDisplayInExecution; guard++)
            {
                yield return WaitFor(() => !GameDialogManager.Instance.IsTransitioning, "idle before close");
                if (GameDialogManager.Instance.CurrentDialog == null)
                {
                    break;
                }

                GameDialogManager.Instance.CurrentDialog.OnCloseDialog();
                yield return new WaitForSeconds(0.4f);
            }
        }

        private static string ButtonLabels(Component root)
        {
            return string.Join(" | ", root.GetComponentsInChildren<Button>(false)
                .Select(button =>
                {
                    Text label = button.GetComponentInChildren<Text>();
                    return (label != null ? label.text : "?") + (button.interactable ? "" : "(off)");
                }).ToArray());
        }

        private static bool ClickButton(Component root, string label)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(false))
            {
                Text buttonLabel = button.GetComponentInChildren<Text>();
                if (button.transition != Selectable.Transition.None && buttonLabel != null && buttonLabel.text.StartsWith(label) && button.interactable)
                {
                    button.onClick.Invoke();
                    return true;
                }
            }
            return false;
        }

        /// <summary>Waits for the director to show a decision, then picks an option through the real UI.</summary>
        private static IEnumerator Decide(string decisionId, string optionLabel)
        {
            GameRoot.Instance.ForceDirectorTick();
            yield return WaitFor(() => DecisionEngine.Pending(decisionId) != null, "decision pending: " + decisionId);
            // Other decisions may be waiting too (they queue); dismiss whatever the director opened and open the wanted one.
            yield return WaitFor(() => !GameDialogManager.Instance.IsTransitioning, "idle");
            DecisionDialog shown = GameDialogManager.Instance.CurrentDialog as DecisionDialog;
            if (shown == null || shown.Data_ForTests() != decisionId)
            {
                yield return CloseAllDialogs();
                GameDialogManager.Instance.ShowDialog<DecisionDialog>(decisionId);
                yield return WaitFor(() => GameDialogManager.Instance.CurrentDialog is DecisionDialog && !GameDialogManager.Instance.IsTransitioning, "decision dialog " + decisionId);
            }
            yield return Idle();
            DecisionDialog dialog = (DecisionDialog)GameDialogManager.Instance.CurrentDialog;
            Assert.AreEqual(decisionId, dialog.Data_ForTests(), "unexpected decision shown");
            Assert.IsTrue(ClickOption(dialog, decisionId, optionLabel), "option '" + optionLabel + "' not clickable. Buttons: " + ButtonLabels(dialog));
            yield return Idle();
            yield return CloseAllDialogs();
        }

        private static bool ClickOption(Component dialog, string decisionId, string optionLabel)
        {
            // Option cards: each has a label text starting with the option label and a "Choose" button in the same card.
            foreach (Image card in dialog.GetComponentsInChildren<Image>(false).Where(image => image.name == "Option"))
            {
                Text[] texts = card.GetComponentsInChildren<Text>();
                if (texts.Any(textLabel => textLabel.text.StartsWith(optionLabel)))
                {
                    Button button = card.GetComponentsInChildren<Button>().FirstOrDefault(candidate => candidate.GetComponentInChildren<Text>() != null && candidate.GetComponentInChildren<Text>().text == "Choose");
                    if (button != null && button.interactable)
                    {
                        button.onClick.Invoke();
                        return true;
                    }
                }
            }
            return false;
        }

        private static void Skip(double seconds)
        {
            GameRoot.Instance.Skip(seconds);
            GameRoot.Instance.ForceDirectorTick();
        }

        private static void BuildAll()
        {
            RoomState roomState;
            Assert.IsNull(Simulation.Build(0, 1, "generator", out roomState));
            Assert.IsNull(Simulation.Build(0, 2, "habitat", out roomState));
            Assert.IsNull(Simulation.Build(1, 0, "hydroponics", out roomState));
            Assert.IsNull(Simulation.Build(1, 1, "recycler", out roomState));
            Assert.IsNull(Simulation.Build(0, 3, "workshop", out roomState));
        }

        /// <summary>Builds everything, lets it finish and staffs the rooms the auto-assignment leaves empty.</summary>
        private static void BuildAndStaff()
        {
            BuildAll();
            Skip(20);
            Simulation.Assign(GameState.Specialist("iris"), GameState.FirstRoomOf("recycler"));
            Simulation.Assign(GameState.Specialist("elena"), GameState.FirstRoomOf("workshop"));
        }

        // ------------------------------------------------------------------ tests

        [UnityTest]
        public IEnumerator Onboarding_IntroThenBuildRoomsAndAutoAssign()
        {
            yield return Boot(false);
            yield return WaitFor(() => GameDialogManager.Instance.CurrentDialog is IntroDialog, "intro");
            yield return Idle();
            yield return Shot("01_intro");
            for (int introIndex = 0; introIndex < SliceConfig.Data.intro.Count; introIndex++)
            {
                yield return Idle();
                GameDialogManager.Instance.HandleBackButton();
                yield return new WaitForSeconds(0.1f);
            }
            yield return WaitFor(() => GameDialogManager.Instance.DialogCount == 0, "intro closed");
            Assert.IsTrue(GameState.Data.introSeen);

            yield return new WaitForSeconds(0.5f);
            yield return Shot("02_start");

            BuildAll();
            Skip(20);
            foreach (string id in new[] { "generator", "habitat", "hydroponics" })
            {
                Assert.Greater(Simulation.Workers(GameState.FirstRoomOf(id).uid).Count, 0, id + " should have been auto-assigned");
            }

            Assert.AreEqual(RoomStatus.Unstaffed, Simulation.StatusOf(GameState.FirstRoomOf("recycler")), "the recycler is left for the player to staff");
            yield return new WaitForSeconds(1.0f);
            yield return Shot("03_built");
            Assert.Greater(Simulation.Rates[Res.Energy], -20f);
        }

        [UnityTest]
        public IEnumerator FullScenario_ReactorActivated_ExpeditionKnowledge_Callback_Memory_Restart()
        {
            yield return Boot();
            BuildAndStaff();

            // --- pressure: energy shortage (fallback after 300s)
            Skip(300);
            yield return Decide("energy_shortage", "Push the generator");
            Assert.IsTrue(GameState.HasFlag("generator_pushed"));

            // --- reactor
            Skip(80);
            yield return Idle();
            GameRoot.Instance.ForceDirectorTick();
            yield return WaitFor(() => GameDialogManager.Instance.CurrentDialog is DecisionDialog, "reactor decision");
            yield return Idle();
            yield return Shot("04_reactor_decision");
            yield return Decide("reactor_found", "Activate it");
            MemoryEntry activated = GameState.Data.memory.First(memoryEntry => memoryEntry.decisionId == "reactor_found");
            Assert.AreEqual("activate", activated.optionId);
            Assert.IsTrue(GameState.HasFlag("expedition_unlocked"));
            Assert.AreEqual("activate", GameState.Data.firstRunReactorChoice);

            // --- expedition 1: search the archive
            Assert.IsNull(Expedition.Launch(new System.Collections.Generic.List<string> { "elena" }));
            Assert.IsTrue(Expedition.IsTravelling);
            yield return null;
            Skip(Expedition.TravelSeconds + 2);
            yield return Decide("facility_visit", "Search the archive");
            Assert.IsTrue(GameState.HasFlag("archive_found"));

            // --- expedition 2: decode stabilization data (unlocked by the first visit)
            Skip(200); // let Elena recover
            GameState.Specialist("elena").stamina = 100f;
            Assert.IsNull(Expedition.Launch(new System.Collections.Generic.List<string> { "elena" }));
            Skip(Expedition.TravelSeconds + 2);
            yield return Decide("facility_revisit", "Decode the stabilization data");
            Assert.IsTrue(GameState.HasFlag("reactor_stabilization_known"));

            // --- consequence of the reactor, 9 minutes after activation
            double age = GameState.FlagAge("reactor_activated");
            Skip(Math.Max(0, 545 - age));
            GameRoot.Instance.ForceDirectorTick();
            yield return WaitFor(() => GameDialogManager.Instance.CurrentDialog is DecisionDialog, "surge decision");
            yield return Idle();
            yield return Shot("05_surge_callback");
            MemoryEntry surge = GameState.Data.memory.First(memoryEntry => memoryEntry.decisionId == "reactor_surge");
            Assert.AreEqual(activated.id, surge.causeId, "the surge must link to the activation memory");
            Assert.AreEqual("active", surge.state);
            yield return Decide("reactor_surge", "Investigate with the stabilization data");
            Assert.IsTrue(GameState.HasFlag("reactor_stabilized"));
            Assert.AreEqual("permanent", GameState.Memory(surge.id).state);
            Assert.IsTrue(GameState.Data.mods.Any(mod => mod.label == "Stabilized reactor"));
            Assert.IsFalse(GameState.Data.mods.Any(mod => mod.label == "Experimental reactor online"));

            // --- Colony Memory shows the causal link
            GameDialogManager.Instance.ShowDialog<MemoryDialog>(surge.id);
            yield return Idle();
            yield return new WaitForSeconds(0.2f);
            yield return Shot("06_memory");
            string allText = string.Join("\n", GameDialogManager.Instance.CurrentDialog.GetComponentsInChildren<Text>().Select(textLabel => textLabel.text).ToArray());
            StringAssert.Contains("enabled by your earlier choice", allText);
            StringAssert.Contains(activated.title, allText);
            yield return CloseAllDialogs();

            // --- second chain: food vs water
            Skip(Math.Max(0, 545 - GameState.RunSeconds));
            yield return Decide("water_scarce", "Irrigate the crops");
            Skip(485);
            yield return Decide("water_crisis", "Divert power to the recycler");
            Assert.IsTrue(GameState.Data.runComplete);

            // --- summary, then a different decision on a second run
            GameRoot.Instance.ForceDirectorTick();
            yield return WaitFor(() => GameDialogManager.Instance.CurrentDialog is RunSummaryDialog, "run summary");
            yield return Idle();
            yield return Shot("07_summary");
            Assert.IsTrue(ClickButton(GameDialogManager.Instance.CurrentDialog, "Try a different decision"));
            yield return new WaitForSeconds(0.6f);
            Assert.AreEqual(2, GameState.Data.runNumber);
            Assert.AreEqual("activate", GameState.Data.firstRunReactorChoice);
            Assert.AreEqual(0, GameState.Data.memory.Count);

            BuildAndStaff();
            Skip(300);
            yield return Decide("energy_shortage", "Reduce production");
            Skip(80);
            yield return Decide("reactor_found", "Study it first");
            string log = File.ReadAllText(telemetryPath);
            StringAssert.Contains("changed_from_first_run=true", log);
            StringAssert.Contains("run_complete", log);
            StringAssert.Contains("callback_eligible", log);
        }

        [UnityTest]
        public IEnumerator Offline_MajorConsequencesAreQueuedNeverAutoResolved()
        {
            yield return Boot();
            BuildAndStaff();
            Skip(300);
            yield return Decide("energy_shortage", "Push the generator");
            Skip(80);
            yield return Decide("reactor_found", "Activate it");

            float materialsBefore = GameState.Get(Res.Materials);
            GameRoot.Instance.SimulateAway(3600);
            yield return WaitFor(() => GameAlertManager.Instance.CurrentAlert != null && GameAlertManager.Instance.IsAlertAnimationCompleted, "welcome back alert");
            yield return Shot("08_away_alert");
            string alertText = string.Join(" ", GameAlertManager.Instance.CurrentAlert.GetComponentsInChildren<Text>().Select(label => label.text).ToArray());
            StringAssert.Contains("nothing was lost", alertText);
            StringAssert.Contains("became eligible while you were away", alertText);

            PendingEvent surge = DecisionEngine.Pending("reactor_surge");
            Assert.IsNotNull(surge, "the surge must be queued");
            Assert.IsNull(GameState.Record("reactor_surge"), "the surge must not be resolved automatically");
            MemoryEntry memoryEntry = GameState.Memory(surge.memoryId);
            Assert.IsTrue(memoryEntry.awayEligible);
            Assert.AreEqual("active", memoryEntry.state);
            Assert.GreaterOrEqual(GameState.Get(Res.Energy), 0f);
            Assert.GreaterOrEqual(GameState.Get(Res.Materials), materialsBefore - 1f, "materials must not be destroyed while away");

            yield return CloseAllDialogs();
            GameRoot.Instance.ForceDirectorTick();
            yield return WaitFor(() => GameDialogManager.Instance.CurrentDialog is DecisionDialog, "queued surge is presented after returning");
            yield return Idle();
            yield return Shot("09_after_return");
        }

        [Test]
        public void Branches_LeadToDifferentFutures()
        {
            SliceConfig.Load();
            foreach (string[] path in new[] { new[] { "activate", "reactor_surge" }, new[] { "study", "reactor_breakthrough" }, new[] { "seal", "reactor_safe" } })
            {
                GameState.SavePathOverride = savePath;
                GameState.NewRun(true);
                GameState.SetFlag("done:energy_shortage", 1);
                GameState.Data.pending.Add(new PendingEvent { decisionId = "reactor_found", eligibleAt = GameState.NowD });
                Assert.IsNotNull(DecisionEngine.Choose("reactor_found", path[0]));
                GameState.TimeOffset += 700;
                DecisionEngine.Evaluate();
                Assert.IsNotNull(DecisionEngine.Pending(path[1]), path[0] + " should lead to " + path[1]);
                foreach (string other in new[] { "reactor_surge", "reactor_breakthrough", "reactor_safe" })
                {
                    if (other != path[1])
                    {
                        Assert.IsNull(DecisionEngine.Pending(other), path[0] + " must not trigger " + other);
                    }
                }

                GameState.TimeOffset = 0;
            }
        }

        [Test]
        public void ChoiceRules_CostsRequirementsAndRolls()
        {
            SliceConfig.Load();
            GameState.NewRun(true);
            GameState.Data.materials = 10;
            GameState.SetFlag("reactor_activated", 1);
            GameState.SetFlag("done:x", 1);
            GameState.Data.pending.Add(new PendingEvent { decisionId = "reactor_surge", eligibleAt = GameState.NowD });
            Assert.IsNull(DecisionEngine.Choose("reactor_surge", "repair"), "repair needs 40 materials");
            Assert.IsNull(DecisionEngine.Choose("reactor_surge", "investigate_known"), "needs the stabilization flag");
            GameState.SetFlag("reactor_stabilization_known", 1);
            Assert.IsNull(DecisionEngine.Choose("reactor_surge", "investigate_blind"), "hidden once the data is known");
            Assert.IsNotNull(DecisionEngine.Choose("reactor_surge", "investigate_known"));
        }

        [UnityTest]
        public IEnumerator SaveLoad_KeepsFlagsMemoryAndPendingEvents()
        {
            yield return Boot();
            BuildAndStaff();
            Skip(300);
            yield return Decide("energy_shortage", "Reduce production");
            Skip(80);
            yield return Decide("reactor_found", "Seal it again");
            GameState.Save();
            int memory = GameState.Data.memory.Count, flags = GameState.Data.flags.Count, rooms = GameState.Data.rooms.Count;
            string choice = GameState.Data.thisRunReactorChoice;
            GameState.LoadOrCreate();
            Assert.AreEqual(memory, GameState.Data.memory.Count);
            Assert.AreEqual(flags, GameState.Data.flags.Count);
            Assert.AreEqual(rooms, GameState.Data.rooms.Count);
            Assert.AreEqual(choice, GameState.Data.thisRunReactorChoice);
            Assert.IsTrue(GameState.HasFlag("reactor_shutdown"));
        }
    }
}
