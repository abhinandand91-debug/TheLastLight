using LastLight.UIKit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>Game specific dialog manager: registers every dialog (with priority / animations) once.</summary>
    public class GameDialogManager : DialogManager
    {
        public static GameDialogManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Instance = null;
        }

        public static GameDialogManager Create(CanvasReferenceHolder canvases, Transform parent)
        {
            GameObject go = new GameObject("GameDialogManager");
            go.transform.SetParent(parent, false);
            GameDialogManager manager = go.AddComponent<GameDialogManager>();
            Instance = manager;
            manager.SetUpDialogManager(null, canvases);
            manager.SetDefaultValues(0.25f);

            manager.RegisterDialog(GameDialog.Create<IntroDialog>, 0, true, UIAnimationType.Fade, UIAnimationType.Fade);
            manager.RegisterDialog(GameDialog.Create<DecisionDialog>, 0, true, UIAnimationType.Pop, UIAnimationType.Fade);
            manager.RegisterDialog(GameDialog.Create<MemoryDialog>);
            manager.RegisterDialog(GameDialog.Create<BuildRoomDialog>);
            manager.RegisterDialog(GameDialog.Create<RoomDialog>);
            manager.RegisterDialog(GameDialog.Create<SpecialistPickerDialog>);
            manager.RegisterDialog(GameDialog.Create<SpecialistsDialog>);
            manager.RegisterDialog(GameDialog.Create<ExpeditionDialog>);
            manager.RegisterDialog(GameDialog.Create<StatusDialog>);
            manager.RegisterDialog(GameDialog.Create<SettingsDialog>, 0, true, UIAnimationType.SlideUp, UIAnimationType.SlideUp);
            manager.RegisterDialog(GameDialog.Create<RunSummaryDialog>, 0, true, UIAnimationType.Fade, UIAnimationType.Fade);
            return manager;
        }
    }

    /// <summary>Game specific alert manager.</summary>
    public class GameAlertManager : AlertManager
    {
        public static GameAlertManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Instance = null;
        }

        public static GameAlertManager Create(Canvas alertCanvas, Transform parent)
        {
            GameObject go = new GameObject("GameAlertManager");
            go.transform.SetParent(parent, false);
            GameAlertManager manager = go.AddComponent<GameAlertManager>();
            Instance = manager;
            manager.SetUpAlertManager(alertCanvas, null, null);
            manager.RegisterAlert(GameAlert.Create<MessageAlert>);
            manager.RegisterAlert(GameAlert.Create<ConfirmAlert>);
            return manager;
        }
    }

    /// <summary>Creates camera-independent canvases: HUD (low), dialogs (middle) and alerts (top).</summary>
    public static class UIRoots
    {
        public static Canvas Hud, Dialogs, AlertsCanvas;
        public static CanvasReferenceHolder DialogHolder;

        public static void Create(Transform parent)
        {
            if (Object.FindObjectOfType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(parent, false);
            }
            Hud = MakeCanvas("HUD Canvas", 10, parent);
            Dialogs = MakeCanvas("Dialog Canvas", 20, parent);
            AlertsCanvas = MakeCanvas("Alert Canvas", 30, parent);
            DialogHolder = Dialogs.gameObject.AddComponent<CanvasReferenceHolder>();
            DialogHolder.m_OverlayCanvas = Dialogs;
            DialogHolder.m_ScreenSpaceCamera = Dialogs;
        }

        private static Canvas MakeCanvas(string name, int order, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }
    }
}
