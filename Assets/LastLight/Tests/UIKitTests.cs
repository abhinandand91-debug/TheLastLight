using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace LastLight.UIKit.Tests
{
    public class TestDialogManager : DialogManager
    {
        //--------- Unity Methods ------
        protected override void Update()
        {
            base.Update();
        }
        //--------- Unity Methods ------
        public void Init(CanvasReferenceHolder canvases, IDialogManagerUtility util = null)
        {
            SetUpDialogManager(util, canvases);
        }
    }

    public class TestAlertManager : AlertManager
    {
        public void Init(Canvas canvas)
        {
            SetUpAlertManager(canvas, null, null);
        }
    }

    public class DialogA : Dialog
    {
        public static List<string> Log = new List<string>();
        public object Received;
        public DialogInteractionData Above;
        public bool BackPressed;
        public override void UpdateDetails(object data)
        {
            Received = data;
            Log.Add("A.details");
        }
        public override void OnDialogAboveClosed(DialogInteractionData data)
        {
            Above = data;
            Log.Add("A.above");
        }
        public override void OnBackButtonClicked()
        {
            BackPressed = true;
            base.OnBackButtonClicked();
        }
    }
    public class DialogB : Dialog { }
    public class DialogPriorityLow : Dialog
    {
        public static List<string> Order = new List<string>();

        public override void UpdateDetails(object details)
        {
            Order.Add("low");
        }
    }

    public class DialogPriorityHigh : Dialog
    {
        public override void UpdateDetails(object details)
        {
            DialogPriorityLow.Order.Add("high");
        }
    }
    public class DialogNoPrefab : Dialog { }

    public class AlertA : Alert
    {
        public static List<string> Log = new List<string>();
        protected override void OnAccept()
        {
            Log.Add("accept");
        }
        protected override void OnDecline()
        {
            Log.Add("decline");
        }
        protected override void OnCloseStatusNotSpecified()
        {
            Log.Add("none");
        }
    }

    public class HangingUtility : DefaultDialogUtility
    {
        public override void PerformEntryAnimation(Dialog dialog, uint animationType, Action startCallback, Action completeCallback)
        {
            // never calls back
        }
    }

    public class UIKitTests
    {
        private GameObject root;
        private TestDialogManager dialogs;
        private TestAlertManager alerts;

        private static T MakeUI<T>(string name) where T : MonoBehaviour
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            return go.AddComponent<T>();
        }

        [SetUp]
        public void SetUp()
        {
            DialogA.Log.Clear();
            DialogPriorityLow.Order.Clear();
            AlertA.Log.Clear();

            root = new GameObject("Root");
            GameObject canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(root.transform, false);
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasReferenceHolder holder = canvasGo.AddComponent<CanvasReferenceHolder>();
            holder.m_OverlayCanvas = canvas;

            dialogs = new GameObject("Dialogs").AddComponent<TestDialogManager>();
            dialogs.transform.SetParent(root.transform, false);
            dialogs.Init(holder);
            dialogs.RegisterDialog(() => MakeUI<DialogA>("A"), 0, true);
            dialogs.RegisterDialog(() => MakeUI<DialogB>("B"), 0, false);
            dialogs.RegisterDialog(() => MakeUI<DialogPriorityLow>("Low"), 2, true);
            dialogs.RegisterDialog(() => MakeUI<DialogPriorityHigh>("High"), 1, true);

            alerts = new GameObject("Alerts").AddComponent<TestAlertManager>();
            alerts.transform.SetParent(root.transform, false);
            alerts.Init(canvas);
            alerts.RegisterAlert(() => MakeUI<AlertA>("AlertA"));
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.Destroy(root);
        }

        private static IEnumerator WaitFor(Func<bool> condition, float timeout = 5f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }

            Assert.IsTrue(condition(), "condition not reached in time");
        }

        [UnityTest]
        public IEnumerator ShowDialog_PassesDataAndBecomesInteractive()
        {
            dialogs.ShowDialog<DialogA>("hello");
            yield return WaitFor(() => dialogs.CurrentDialog is DialogA && !dialogs.IsTransitioning);
            DialogA dialogA = (DialogA)dialogs.CurrentDialog;
            Assert.AreEqual("hello", dialogA.Received);
            Assert.IsTrue(dialogA.DialogEventSystem.enabled);
            Assert.IsTrue(dialogA.DialogCanvas.enabled);
        }

        [UnityTest]
        public IEnumerator ShowSameDialogTwice_DoesNotStackDuplicates()
        {
            dialogs.ShowDialog<DialogA>(1);
            dialogs.ShowDialog<DialogA>(2);
            yield return WaitFor(() => !dialogs.IsTransitioning);
            Assert.AreEqual(1, dialogs.DialogCount);
            Assert.AreEqual(2, ((DialogA)dialogs.CurrentDialog).Received);
        }

        [UnityTest]
        public IEnumerator CloseDialog_DeliversDataToPreviousDialog()
        {
            dialogs.ShowDialog<DialogA>();
            dialogs.ShowDialog<DialogB>();
            yield return WaitFor(() => dialogs.CurrentDialog is DialogB && !dialogs.IsTransitioning);
            DialogA dialogA = dialogs.GetDialogFromDisplayStack<DialogA>();
            Assert.IsFalse(dialogA.DialogEventSystem.enabled, "dialog beneath must not be interactive");

            dialogs.CurrentDialog.SetDataToPreviouDialogOnClose("result");
            dialogs.CurrentDialog.OnCloseDialog();
            yield return WaitFor(() => dialogs.CurrentDialog is DialogA && !dialogs.IsTransitioning);

            Assert.IsNotNull(dialogA.Above);
            Assert.AreEqual("result", dialogA.Above.Data);
            Assert.IsTrue(dialogA.DialogEventSystem.enabled);
        }

        [UnityTest]
        public IEnumerator BackButton_CallsOnBackButtonClickedAndClosesWithAnimation()
        {
            dialogs.ShowDialog<DialogA>();
            yield return WaitFor(() => !dialogs.IsTransitioning && dialogs.CurrentDialog != null);
            DialogA dialogA = (DialogA)dialogs.CurrentDialog;
            Assert.IsTrue(dialogs.HandleBackButton());
            yield return WaitFor(() => dialogs.DialogCount == 0);
            Assert.IsTrue(dialogA == null || dialogA.BackPressed);
        }

        [UnityTest]
        public IEnumerator BackButton_IsIgnoredWhileAnimating()
        {
            dialogs.ShowDialog<DialogA>();
            yield return null;
            Assert.IsTrue(dialogs.HandleBackButton()); // consumed but ignored
            yield return WaitFor(() => !dialogs.IsTransitioning && dialogs.CurrentDialog != null);
            Assert.AreEqual(1, dialogs.DialogCount);
        }

        [UnityTest]
        public IEnumerator CloseAllPreviousDialog_ClearsStack()
        {
            dialogs.ShowDialog<DialogA>();
            yield return WaitFor(() => !dialogs.IsTransitioning && dialogs.DialogCount == 1);
            dialogs.ShowDialog<DialogB>(null, DialogPreDisplayAction.eCloseAllPreviousDialog);
            yield return WaitFor(() => !dialogs.IsTransitioning && dialogs.DialogCount == 1 && dialogs.CurrentDialog is DialogB);
        }

        [UnityTest]
        public IEnumerator PriorityDialogs_AreQueuedAndShownLowestNumberFirst()
        {
            dialogs.ShowDialog<DialogB>();
            dialogs.ShowDialog<DialogPriorityLow>();
            dialogs.ShowDialog<DialogPriorityHigh>();
            yield return WaitFor(() => !dialogs.IsTransitioning && dialogs.DialogCount == 1);
            Assert.AreEqual(0, DialogPriorityLow.Order.Count, "priority dialogs wait while another dialog is open");

            dialogs.CurrentDialog.OnCloseDialog();
            yield return WaitFor(() => DialogPriorityLow.Order.Count == 1);
            Assert.AreEqual("high", DialogPriorityLow.Order[0]);
            dialogs.CurrentDialog.OnCloseDialog();
            yield return WaitFor(() => DialogPriorityLow.Order.Count == 2);
            Assert.AreEqual("low", DialogPriorityLow.Order[1]);
        }

        [UnityTest]
        public IEnumerator UnknownDialogWithoutPrefab_LogsErrorAndDoesNotThrow()
        {
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("not in the dialog database"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("could not create dialog"));
            dialogs.ShowDialog<DialogNoPrefab>();
            yield return WaitFor(() => !dialogs.IsTransitioning && !dialogs.DialogDisplayInExecution);
            Assert.AreEqual(0, dialogs.DialogCount);
        }

        [UnityTest]
        public IEnumerator HangingAnimation_TimesOutInsteadOfBlockingForever()
        {
            GameObject go = new GameObject("Dialogs2");
            go.transform.SetParent(root.transform, false);
            TestDialogManager hanging = go.AddComponent<TestDialogManager>();
            hanging.AnimationTimeout = 0.3f;
            hanging.Init(root.GetComponentInChildren<CanvasReferenceHolder>(), new HangingUtility());
            hanging.RegisterDialog(() => MakeUI<DialogA>("A2"), 0, true);
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("animation callbacks never fired"));
            hanging.ShowDialog<DialogA>();
            yield return WaitFor(() => !hanging.IsTransitioning && hanging.DialogCount == 1);
            Assert.IsTrue(hanging.CurrentDialog.DialogCanvas.enabled);
        }

        [UnityTest]
        public IEnumerator Alert_AcceptReportsStatusAndCallback()
        {
            AlertCloseStatus? result = null;
            alerts.ShowAlert<AlertA>(alertCloseStatus => result = alertCloseStatus);
            yield return WaitFor(() => alerts.CurrentAlert != null && alerts.IsAlertAnimationCompleted);
            Assert.IsTrue(AlertManager.HasActiveAlert);
            alerts.CurrentAlert.CloseAlert(AlertCloseStatus.eAccepted);
            yield return WaitFor(() => result.HasValue);
            Assert.AreEqual(AlertCloseStatus.eAccepted, result.Value);
            CollectionAssert.AreEqual(new[] { "accept" }, AlertA.Log);
            yield return WaitFor(() => !AlertManager.HasActiveAlert);
        }

        [UnityTest]
        public IEnumerator Alert_BackButtonRunsExitAndNotSpecifiedHook()
        {
            alerts.ShowAlert<AlertA>();
            yield return WaitFor(() => alerts.CurrentAlert != null && alerts.IsAlertAnimationCompleted);
            Assert.IsTrue(alerts.HandleBackButton());
            yield return WaitFor(() => alerts.AlertCount == 0);
            CollectionAssert.AreEqual(new[] { "none" }, AlertA.Log);
        }

        [UnityTest]
        public IEnumerator Alert_TwoOfSameTypeCanBeShownAndClosedInOrder()
        {
            alerts.ShowAlert<AlertA>();
            alerts.ShowAlert<AlertA>();
            yield return WaitFor(() => alerts.AlertCount == 2 && alerts.IsAlertAnimationCompleted);
            Alert top = alerts.CurrentAlert;
            top.CloseAlert(AlertCloseStatus.eDeclined);
            yield return WaitFor(() => alerts.AlertCount == 1);
            Assert.AreNotSame(top, alerts.CurrentAlert);
            alerts.CurrentAlert.CloseAlert(AlertCloseStatus.eAccepted);
            yield return WaitFor(() => alerts.AlertCount == 0);
            CollectionAssert.AreEqual(new[] { "decline", "accept" }, AlertA.Log);
        }

        [UnityTest]
        public IEnumerator Alert_DoubleCloseOnlyFiresOnce()
        {
            alerts.ShowAlert<AlertA>();
            yield return WaitFor(() => alerts.CurrentAlert != null && alerts.IsAlertAnimationCompleted);
            Alert alert = alerts.CurrentAlert;
            alert.CloseAlert(AlertCloseStatus.eAccepted);
            alert.CloseAlert(AlertCloseStatus.eDeclined);
            yield return WaitFor(() => alerts.AlertCount == 0);
            yield return null;
            CollectionAssert.AreEqual(new[] { "accept" }, AlertA.Log);
        }
    }
}
