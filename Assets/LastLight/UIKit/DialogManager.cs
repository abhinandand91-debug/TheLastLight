using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight.UIKit
{
    /// <summary>
    /// Stack based dialog manager with priority queueing.
    ///
    /// All show/close work is executed one operation at a time by a single runner coroutine, so animations can
    /// never overlap and no flag juggling is needed. Derive from it (see the game's GameDialogManager), call
    /// <see cref="SetUpDialogManager"/> once and use <see cref="ShowDialog{T}"/>.
    /// </summary>
    public class DialogManager : MonoBehaviour
    {

        //--------- Unity Methods ------
        // ------------------------------------------------------------------ per frame

        protected virtual void Update()
        {
            Dialog top = CurrentDialog;
            if (top != null && !top.IsClosing)
            {
                top.UpdateCall();
            }

#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape) && !AlertManager.HasActiveAlert)
            {
                HandleBackButton();
            }
#endif
        }

        protected virtual void OnDestroy()
        {
            StopAllCoroutines();
        }
        //--------- Unity Methods ------
        private struct ShowRequest
        {
            public Type Type;
            public object Data;
            public DialogPreDisplayAction PreAction;
            public uint Priority;
            public long Sequence;
        }

        /// <summary>Safety net: an animation whose callbacks never fire is abandoned after this many seconds.</summary>
        public float AnimationTimeout = 3f;

        private readonly List<Dialog> stack = new List<Dialog>();
        private readonly Dictionary<Type, Dialog> pool = new Dictionary<Type, Dialog>();
        private readonly Dictionary<Type, Func<Dialog>> factories = new Dictionary<Type, Func<Dialog>>();
        private readonly Queue<IEnumerator> operations = new Queue<IEnumerator>();
        private readonly List<ShowRequest> priorityQueue = new List<ShowRequest>();

        private IDialogManagerUtility utility;
        private DialogDataHolder database;
        private CanvasReferenceHolder canvases;
        private Transform inactiveRoot;
        private WaitForSecondsRealtime priorityDelay = new WaitForSecondsRealtime(0.1f);
        private bool running;
        private bool transitioning;
        private long sequence;

        // ------------------------------------------------------------------ state

        public bool IsInitialized { get { return canvases != null && database != null; } }

        /// <summary>The top-most dialog or null.</summary>
        public Dialog CurrentDialog { get { return stack.Count > 0 ? stack[stack.Count - 1] : null; } }

        public int DialogCount { get { return stack.Count; } }

        /// <summary>True while any dialog is visible, queued or an operation is in flight.</summary>
        public bool DialogDisplayInExecution { get { return stack.Count > 0 || priorityQueue.Count > 0 || running; } }

        /// <summary>True while a show/close operation (animation) is running.</summary>
        public bool IsTransitioning { get { return transitioning || operations.Count > 0; } }

        // ------------------------------------------------------------------ setup

        /// <param name="utilityInterface">Custom animation/loading hooks or null for <see cref="DefaultDialogUtility"/>.</param>
        /// <param name="canvasReference">Root canvases. Required.</param>
        protected void SetUpDialogManager(IDialogManagerUtility utilityInterface, CanvasReferenceHolder canvasReference)
        {
            utility = utilityInterface ?? new DefaultDialogUtility();

            if (canvasReference == null)
            {
                Debug.LogError("DialogManager: a CanvasReferenceHolder is required.", this);
                return;
            }
            canvases = canvasReference;

            database = utility.LoadDialogDataFromPath();
            if (database == null)
            {
                Debug.Log("DialogManager: no DialogDataHolder found, dialogs are registered on demand with defaults.", this);
                database = DialogDataHolder.CreateRuntime();
            }

            if (inactiveRoot == null)
            {
                inactiveRoot = new GameObject("InactiveDialogRoot").transform;
                inactiveRoot.SetParent(transform, false);
                inactiveRoot.gameObject.SetActive(false);
            }
        }

        protected void SetDefaultValues(float delayBetweenQueuedDialogs)
        {
            priorityDelay = new WaitForSecondsRealtime(Mathf.Max(0f, delayBetweenQueuedDialogs));
        }

        /// <summary>
        /// Registers a code-built dialog. The factory must return a new (scene) instance each time it is called.
        /// Optionally provide database defaults for the dialog.
        /// </summary>
        public void RegisterDialog<T>(Func<T> factory, uint priority = 0, bool destroyOnClose = true,
            UIAnimationType entry = UIAnimationType.Pop, UIAnimationType exit = UIAnimationType.Pop,
            DialogCanvasType canvasType = DialogCanvasType.ScreenSpaceOverlay) where T : Dialog
        {
            factories[typeof(T)] = factory;
            if (database != null)
            {
                database.Register(typeof(T).Name, priority, destroyOnClose, entry, exit, canvasType);
            }
        }

        // ------------------------------------------------------------------ public API

        public void ShowDialog<T>(object dataToDialog = null,
            DialogPreDisplayAction preDisplayAction = DialogPreDisplayAction.eNone) where T : Dialog
        {
            ShowDialog(typeof(T), dataToDialog, preDisplayAction);
        }

        public void ShowDialog(Type dialogType, object dataToDialog = null,
            DialogPreDisplayAction preDisplayAction = DialogPreDisplayAction.eNone)
        {
            if (!IsInitialized)
            {
                Debug.LogError("DialogManager: call SetUpDialogManager before showing dialogs.", this);
                return;
            }
            if (dialogType == null || !typeof(Dialog).IsAssignableFrom(dialogType))
            {
                Debug.LogError("DialogManager: " + dialogType + " is not a Dialog.", this);
                return;
            }

            DialogDataHolder.DialogInfo info = GetOrRegisterInfo(dialogType);
            ShowRequest request = new ShowRequest
            {
                Type = dialogType,
                Data = dataToDialog,
                PreAction = preDisplayAction,
                Priority = info.priority,
                Sequence = sequence++
            };

            if (info.priority == 0)
            {
                operations.Enqueue(ShowRoutine(request));
            }
            else
            {
                InsertPriorityRequest(request);
            }

            EnsureRunning();
        }

        public T GetDialogFromDisplayStack<T>() where T : Dialog
        {
            for (int index = stack.Count - 1; index >= 0; index--)
            {
                T match = stack[index] as T;
                if (match != null && match.GetType() == typeof(T))
                {
                    return match;
                }
            }
            return null;
        }

        public bool IsDialogShown<T>() where T : Dialog
        {
            return GetDialogFromDisplayStack<T>() != null;
        }

        /// <summary>Requests closing a dialog (normally reached through <see cref="Dialog.OnCloseDialog"/>).</summary>
        public void RequestClose(Dialog dialog, CloseDialogType closeType)
        {
            if (dialog == null)
            {
                return;
            }

            operations.Enqueue(CloseRoutine(dialog, closeType));
            EnsureRunning();
        }

        /// <summary>Closes everything immediately without animation and drops queued dialogs.</summary>
        public void CloseAllImmediately()
        {
            priorityQueue.Clear();
            while (stack.Count > 0)
            {
                FinishClose(stack[stack.Count - 1], CloseDialogType.eCloseCurrentDialog, false);
            }
        }

        /// <summary>
        /// Back button / Escape handling. Returns true when the event was consumed. Ignored while an animation runs.
        /// </summary>
        public bool HandleBackButton()
        {
            Dialog top = CurrentDialog;
            if (top == null)
            {
                return false;
            }

            if (IsTransitioning || top.IsClosing)
            {
                return true;
            }

            top.OnBackButtonClicked();
            return true;
        }

        // ------------------------------------------------------------------ runner

        private void EnsureRunning()
        {
            if (!running && isActiveAndEnabled)
            {
                StartCoroutine(Run());
            }
        }

        private IEnumerator Run()
        {
            running = true;
            bool firstQueued = true;
            while (true)
            {
                if (operations.Count > 0)
                {
                    transitioning = true;
                    yield return operations.Dequeue();
                    transitioning = false;
                    continue;
                }

                if (stack.Count == 0 && priorityQueue.Count > 0)
                {
                    ShowRequest next = priorityQueue[0];
                    priorityQueue.RemoveAt(0);
                    if (!firstQueued)
                    {
                        yield return priorityDelay;
                    }

                    firstQueued = false;
                    transitioning = true;
                    yield return ShowRoutine(next);
                    transitioning = false;
                    continue;
                }
                break;
            }
            running = false;
        }

        private void InsertPriorityRequest(ShowRequest request)
        {
            // Stable insert: lower priority number first, then arrival order.
            int index = priorityQueue.Count;
            for (int priorityQueueIndex = 0; priorityQueueIndex < priorityQueue.Count; priorityQueueIndex++)
            {
                if (priorityQueue[priorityQueueIndex].Priority > request.Priority)
                {
                    index = priorityQueueIndex;
                    break;
                }
            }
            priorityQueue.Insert(index, request);
        }

        // ------------------------------------------------------------------ show / close

        private IEnumerator ShowRoutine(ShowRequest request)
        {
            Dialog dialog = GetOrCreate(request.Type);
            if (dialog == null)
            {
                yield break;
            }

            if (stack.Contains(dialog))
            {
                // Already visible: refresh its data instead of stacking it twice.
                dialog.UpdateDetails(request.Data);
                yield break;
            }

            ApplyPreDisplayAction(request.PreAction);
            if (CurrentDialog != null)
            {
                CurrentDialog.SetInteractable(false);
            }

            dialog.DialogPreAction = request.PreAction;
            dialog.IsClosing = false;
            dialog.IsShown = true;
            dialog.SetDataToPreviouDialogOnClose(null);
            stack.Add(dialog);

            dialog.gameObject.SetActive(true);
            dialog.DialogCanvas.enabled = false;
            dialog.transform.SetAsLastSibling();
            dialog.UpdateDetails(request.Data);

            bool done = false;
            utility.PerformEntryAnimation(dialog, dialog.EntryAnimation,
                () =>
                {
                    if (dialog != null)
                    {
                        dialog.OnEntryAnimationStart();
                    }
                },
                () => done = true);
            yield return WaitUntilDone(() => done || dialog == null);

            if (dialog != null)
            {
                // A timed out / interrupted animation must still leave a usable dialog behind.
                dialog.DialogCanvas.enabled = true;
                dialog.ResetVisualState();
                if (stack.Contains(dialog) && CurrentDialog == dialog)
                {
                    dialog.OnEntryAnimationComplete();
                }
            }
        }

        private IEnumerator CloseRoutine(Dialog dialog, CloseDialogType closeType)
        {
            if (dialog == null || dialog.IsClosing || !stack.Contains(dialog))
            {
                yield break;
            }

            dialog.IsClosing = true;
            dialog.SetInteractable(false);

            bool done = false;
            utility.PerformExitAnimation(dialog, dialog.ExitAnimation,
                () =>
                {
                    if (dialog != null)
                    {
                        dialog.OnExitAnimationStart();
                    }
                },
                () => done = true);
            yield return WaitUntilDone(() => done || dialog == null);

            if (dialog != null)
            {
                FinishClose(dialog, closeType, true);
            }
        }

        private IEnumerator WaitUntilDone(Func<bool> predicate)
        {
            float deadline = Time.realtimeSinceStartup + AnimationTimeout;
            while (!predicate())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Debug.LogWarning("DialogManager: animation callbacks never fired, continuing.", this);
                    yield break;
                }
                yield return null;
            }
        }

        private void ApplyPreDisplayAction(DialogPreDisplayAction action)
        {
            switch (action)
            {
                case DialogPreDisplayAction.eCloseAllPreviousDialog:
                    while (stack.Count > 0)
                    {
                        FinishClose(stack[stack.Count - 1], CloseDialogType.eCloseCurrentDialog, true);
                    }

                    break;
                case DialogPreDisplayAction.eClosePreviousDialog:
                    if (stack.Count > 0)
                    {
                        FinishClose(stack[stack.Count - 1], CloseDialogType.eCloseCurrentDialog, true);
                    }

                    break;
            }
        }

        /// <summary>Removes a dialog from the stack (no animation) and reveals / notifies the one beneath.</summary>
        private void FinishClose(Dialog dialog, CloseDialogType closeType, bool notifyPrevious)
        {
            if (dialog == null)
            {
                return;
            }

            bool wasTop = CurrentDialog == dialog;
            DialogInteractionData data = new DialogInteractionData(dialog.ID, dialog.DataToPreviousDialog);

            stack.Remove(dialog);
            dialog.IsShown = false;
            dialog.IsClosing = false;
            dialog.SetInteractable(false);
            dialog.DialogCanvas.enabled = false;
            dialog.OnExitAnimationComplete(closeType);

            if (dialog.DestoryStatus)
            {
                pool.Remove(dialog.GetType());
                Destroy(dialog.gameObject);
            }
            else
            {
                dialog.ResetVisualState();
                dialog.gameObject.SetActive(false);
            }

            if (closeType == CloseDialogType.eCloseAllDialogs)
            {
                while (stack.Count > 0)
                {
                    FinishClose(stack[stack.Count - 1], CloseDialogType.eCloseCurrentDialog, false);
                }

                return;
            }

            Dialog top = CurrentDialog;
            if (top != null && wasTop)
            {
                top.transform.SetAsLastSibling();
                top.SetInteractable(true);
                if (notifyPrevious)
                {
                    top.OnDialogAboveClosed(data);
                }
            }
        }

        // ------------------------------------------------------------------ creation / loading

        private DialogDataHolder.DialogInfo GetOrRegisterInfo(Type type)
        {
            DialogDataHolder.DialogInfo info;
            if (database.TryGetByName(type.Name, out info))
            {
                return info;
            }

            Debug.LogWarning("DialogManager: '" + type.Name + "' is not in the dialog database, registering defaults.", this);
            return database.Register(type.Name);
        }

        private Dialog GetOrCreate(Type type)
        {
            Dialog dialog;
            if (pool.TryGetValue(type, out dialog) && dialog != null)
            {
                return dialog;
            }

            DialogDataHolder.DialogInfo info = GetOrRegisterInfo(type);

            Func<Dialog> factory;
            if (factories.TryGetValue(type, out factory))
            {
                dialog = factory();
                if (dialog != null)
                {
                    dialog.gameObject.SetActive(false);
                }
            }
            else
            {
                dialog = LoadPrefab(type);
                if (dialog != null)
                {
                    // Instantiate below an inactive parent so Awake/OnEnable do not run and the prefab asset is never touched.
                    GameObject instance = Instantiate(dialog.gameObject, inactiveRoot, false);
                    instance.SetActive(false);
                    dialog = instance.GetComponent<Dialog>();
                }
            }

            if (dialog == null)
            {
                Debug.LogError("DialogManager: could not create dialog '" + type.Name + "' (no factory or prefab found).", this);
                return null;
            }

            dialog.transform.SetParent(GetCanvasTransform(info.canvasType), false);
            dialog.Initialize(this, info);
            pool[type] = dialog;
            return dialog;
        }

        private Dialog LoadPrefab(Type type)
        {
            // IDialogManagerUtility.LoadDialogFromPath<T> is generic, so call it through reflection for runtime types.
            var method = typeof(IDialogManagerUtility).GetMethod("LoadDialogFromPath").MakeGenericMethod(type);
            return method.Invoke(utility, null) as Dialog;
        }

        private Transform GetCanvasTransform(DialogCanvasType type)
        {
            Canvas canvas = type == DialogCanvasType.ScreenSpaceCamera ? canvases.m_ScreenSpaceCamera : canvases.m_OverlayCanvas;
            if (canvas == null)
            {
                canvas = canvases.m_OverlayCanvas != null ? canvases.m_OverlayCanvas : canvases.m_ScreenSpaceCamera;
            }

            return canvas.transform;
        }
    }
}
