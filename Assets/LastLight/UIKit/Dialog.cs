using System;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight.UIKit
{
    public enum DialogPreDisplayAction
    {
        eNone,
        eCloseAllPreviousDialog,
        eClosePreviousDialog
    }

    public enum CloseDialogType
    {
        /// <summary>Close only this dialog.</summary>
        eCloseCurrentDialog,
        /// <summary>Close this dialog and every dialog beneath it.</summary>
        eCloseAllDialogs
    }

    /// <summary>Data handed to the dialog that is revealed when the dialog above it closes.</summary>
    public class DialogInteractionData
    {
        public uint DialogId { get; private set; }
        public object Data { get; private set; }

        public DialogInteractionData(uint dialogId, object data)
        {
            DialogId = dialogId;
            Data = data;
        }
    }

    /// <summary>
    /// Base class of every dialog. Derive, put the derived class name into the DialogDataHolder (or let it be
    /// auto-registered) and show it with <see cref="DialogManager.ShowDialog{T}"/>.
    /// </summary>
    [RequireComponent(typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster))]
    public class Dialog : MonoBehaviour
    {
        private DialogManager owner;
        private Canvas canvas;
        private CanvasGroup canvasGroup;
        private GraphicRaycaster raycaster;
        private RectTransform rectTransform;
        private object dataToPreviousDialog;

        public uint ID { get; private set; }
        public uint PriorityOrder { get; private set; }
        public bool DestoryStatus { get; private set; }
        public DialogCanvasType CanvasType { get; private set; }
        public uint EntryAnimation { get; private set; }
        public uint ExitAnimation { get; private set; }
        public string DialogScriptName { get; private set; }
        public DialogPreDisplayAction DialogPreAction { get; internal set; }
        public Vector2 DialogInitialPosition { get; private set; }
        public Vector3 DialogInitialLocalScale { get; private set; }

        /// <summary>True from the moment the exit animation starts until the dialog is removed.</summary>
        public bool IsClosing { get; internal set; }

        /// <summary>True while the dialog is part of the display stack.</summary>
        public bool IsShown { get; internal set; }

        public object DataToPreviousDialog { get { return dataToPreviousDialog; } }
        public Canvas DialogCanvas { get { return canvas; } }
        public CanvasGroup DialogCanvasGroup { get { return canvasGroup; } }
        public GraphicRaycaster DialogEventSystem { get { return raycaster; } }
        public RectTransform DialogRectTransform { get { return rectTransform; } }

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
        /// <summary>Called once by the manager right after the dialog was created.</summary>
        internal void Initialize(DialogManager manager, DialogDataHolder.DialogInfo info)
        {
            owner = manager;
            DialogScriptName = info.scriptName;
            ID = info.id;
            PriorityOrder = info.priority;
            DestoryStatus = info.destroyOnClose;
            CanvasType = info.canvasType;
            EntryAnimation = info.entryAnimation;
            ExitAnimation = info.exitAnimation;

            canvas = GetComponent<Canvas>();
            canvasGroup = GetComponent<CanvasGroup>();
            raycaster = GetComponent<GraphicRaycaster>();
            rectTransform = GetComponent<RectTransform>();
            DialogInitialPosition = rectTransform.anchoredPosition;
            DialogInitialLocalScale = rectTransform.localScale;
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
            UIAnimations.Reset(rectTransform, canvasGroup, DialogInitialPosition, DialogInitialLocalScale);
        }

        /// <summary>Stores data that will be delivered to the previous dialog via <see cref="OnDialogAboveClosed"/>.</summary>
        public void SetDataToPreviouDialogOnClose(object data)
        {
            dataToPreviousDialog = data;
        }

        // ------------------------------------------------------------------ overridable behaviour

        /// <summary>Receives the data passed to ShowDialog. Called before the entry animation.</summary>
        public virtual void UpdateDetails(object data)
        { }

        /// <summary>Called every frame while this dialog is the top-most one.</summary>
        public virtual void UpdateCall()
        { }

        /// <summary>Back button / Escape. Default: close this dialog.</summary>
        public virtual void OnBackButtonClicked()
        {
            OnCloseDialog();
        }

        /// <summary>Convenience for a close button's onClick.</summary>
        public virtual void OnClickClose()
        {
            OnCloseDialog();
        }

        /// <summary>Closes the dialog with its exit animation. Call the base implementation when overriding.</summary>
        public virtual void OnCloseDialog(CloseDialogType closeType = CloseDialogType.eCloseCurrentDialog)
        {
            if (owner == null)
            {
                Debug.LogError("Dialog '" + name + "' is not managed by a DialogManager.", this);
                return;
            }
            owner.RequestClose(this, closeType);
        }

        /// <summary>The dialog that was above this one has closed. Data may be null.</summary>
        public virtual void OnDialogAboveClosed(DialogInteractionData data)
        { }

        protected internal virtual void OnEntryAnimationStart()
        {
            if (canvas != null)
            {
                canvas.enabled = true;
            }
        }
        protected internal virtual void OnEntryAnimationComplete()
        {
            SetInteractable(true);
        }
        protected internal virtual void OnExitAnimationStart()
        { }
        protected internal virtual void OnExitAnimationComplete(CloseDialogType closeType)
        { }
    }
}
