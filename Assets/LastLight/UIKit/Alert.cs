using UnityEngine;
using UnityEngine.UI;

namespace LastLight.UIKit
{
    public enum AlertPreDisplayAction
    {
        eNone,
        eCloseAllPrevious,
        eClosePrevious
    }

    public enum AlertState
    {
        eActive,
        eClosed
    }

    public enum AlertCloseStatus
    {
        eAccepted,
        eDeclined,
        eNotSpecified
    }

    /// <summary>
    /// Base class of every alert (small modal box on top of everything). Close it with
    /// <see cref="CloseAlert"/>; the accept / decline / unspecified outcome is reported through the virtual
    /// OnAccept / OnDecline / OnCloseStatusNotSpecified hooks and the optional callback given to ShowAlert.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster))]
    public class Alert : MonoBehaviour
    {
        private AlertManager owner;
        private Canvas canvas;
        private CanvasGroup canvasGroup;
        private GraphicRaycaster raycaster;
        private RectTransform rectTransform;

        public uint AlertID { get; private set; }
        public uint EntryAnimationType { get; private set; }
        public uint ExitAnimationType { get; private set; }
        public AlertState AlertState { get; internal set; }
        public AlertCloseStatus AlertCloseStatus { get; private set; }
        public Vector2 AlertInitialPosition { get; private set; }
        public Vector3 AlertInitialScale { get; private set; }

        /// <summary>True from the moment the exit animation starts until the alert is removed.</summary>
        public bool IsClosing { get; internal set; }

        public Canvas AlertCanvas { get { return canvas; } }
        public CanvasGroup AlertCanvasGroup { get { return canvasGroup; } }
        public GraphicRaycaster AlertEventSystem { get { return raycaster; } }
        public RectTransform AlertRectTransform { get { return rectTransform; } }

        internal System.Action<AlertCloseStatus> ClosedCallback;
        private bool closeRequested;

        //--------- Unity Methods ------
        protected virtual void OnDestroy()
        {
            if (rectTransform != null)
            {
                DG.Tweening.DOTween.Kill(rectTransform);
            }

            if (canvasGroup != null)
            {
                DG.Tweening.DOTween.Kill(canvasGroup);
            }
        }

        //--------- Unity Methods ------
        internal void Initialize(AlertManager manager, AlertDataHolder.AlertInfo info)
        {
            owner = manager;
            AlertID = info.id;
            EntryAnimationType = info.entryAnimation;
            ExitAnimationType = info.exitAnimation;

            canvas = GetComponent<Canvas>();
            canvasGroup = GetComponent<CanvasGroup>();
            raycaster = GetComponent<GraphicRaycaster>();
            rectTransform = GetComponent<RectTransform>();
            AlertInitialPosition = rectTransform.anchoredPosition;
            AlertInitialScale = rectTransform.localScale;
            SetInteractable(false);
        }

        internal void SetInteractable(bool state)
        {
            if (raycaster != null)
            {
                raycaster.enabled = state;
            }

            if (canvasGroup != null)
            {
                canvasGroup.interactable = state;
            }
        }

        internal void ResetVisualState()
        {
            UIAnimations.Reset(rectTransform, canvasGroup, AlertInitialPosition, AlertInitialScale);
        }

        internal void Begin()
        {
            AlertCloseStatus = AlertCloseStatus.eNotSpecified;
            IsClosing = false;
            closeRequested = false;
            AlertState = AlertState.eActive;
        }

        internal void Finish()
        {
            switch (AlertCloseStatus)
            {
                case AlertCloseStatus.eAccepted:
                    OnAccept();
                    break;
                case AlertCloseStatus.eDeclined:
                    OnDecline();
                    break;
                default:
                    OnCloseStatusNotSpecified();
                    break;
            }
        }

        // ------------------------------------------------------------------ overridable behaviour

        /// <summary>Receives the data passed to ShowAlert. Called before the entry animation.</summary>
        public virtual void SetDetails(object data)
        { }

        /// <summary>Back button / Escape. Default: close with "not specified".</summary>
        public virtual void OnClickBackButton()
        {
            CloseAlert();
        }

        /// <summary>Closes the alert with its exit animation. Call the base implementation when overriding.</summary>
        public virtual void CloseAlert(AlertCloseStatus closeStatus = AlertCloseStatus.eNotSpecified)
        {
            if (owner == null)
            {
                Debug.LogError("Alert '" + name + "' is not managed by an AlertManager.", this);
                return;
            }
            if (IsClosing || closeRequested)
            {
                return;
            }

            closeRequested = true;
            AlertCloseStatus = closeStatus;
            owner.RequestClose(this);
        }

        protected internal virtual void OnAlertEntryAnimStarted()
        {
            if (canvas != null)
            {
                canvas.enabled = true;
            }
        }
        protected internal virtual void OnAlertEntryAnimCompleted()
        {
            SetInteractable(true);
        }
        protected internal virtual void OnAlertExitAnimStarted()
        { }
        protected internal virtual void OnAlertExitAnimCompleted()
        { }

        protected virtual void OnAccept()
        { }
        protected virtual void OnDecline()
        { }
        protected virtual void OnCloseStatusNotSpecified()
        { }
    }
}
