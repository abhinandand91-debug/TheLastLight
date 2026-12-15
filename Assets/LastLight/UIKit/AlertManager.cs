using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight.UIKit
{
    /// <summary>
    /// Manages modal alerts. Like the DialogManager every show/close runs as one operation at a time.
    /// Derive from it, call <see cref="SetUpAlertManager"/> and use <see cref="ShowAlert{T}"/>.
    /// </summary>
    public class AlertManager : MonoBehaviour
    {
        private static int activeAlerts;

        //--------- Unity Methods ------
        // ------------------------------------------------------------------ per frame

        protected virtual void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape))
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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            activeAlerts = 0;
        }

        /// <summary>True while at least one alert is visible or being shown (dialogs then ignore the back button).</summary>
        public static bool HasActiveAlert { get { return activeAlerts > 0; } }

        /// <summary>Safety net: an animation whose callbacks never fire is abandoned after this many seconds.</summary>
        public float AnimationTimeout = 3f;

        private readonly List<Alert> stack = new List<Alert>();
        private readonly List<Alert> pool = new List<Alert>();
        private readonly Dictionary<Type, Func<Alert>> factories = new Dictionary<Type, Func<Alert>>();
        private readonly Queue<IEnumerator> operations = new Queue<IEnumerator>();

        private Canvas alertCanvas;
        private IAlertAnimator animator;
        private IAlertLoader loader;
        private AlertDataHolder database;
        private Transform inactiveRoot;
        private bool running;
        private bool transitioning;

        public bool IsInitialized { get { return alertCanvas != null && database != null; } }
        public Alert CurrentAlert { get { return stack.Count > 0 ? stack[stack.Count - 1] : null; } }
        public int AlertCount { get { return stack.Count; } }
        public bool IsAlertAnimationCompleted { get { return !transitioning && operations.Count == 0; } }

        /// <param name="canvas">Canvas with the highest sorting order. Required.</param>
        /// <param name="alertAnimator">Custom animations or null for <see cref="DefaultAlertUtility"/>.</param>
        /// <param name="alertLoader">Custom prefab/database loading or null for <see cref="DefaultAlertUtility"/>.</param>
        protected void SetUpAlertManager(Canvas canvas, IAlertAnimator alertAnimator, IAlertLoader alertLoader)
        {
            if (canvas == null)
            {
                Debug.LogError("AlertManager: an alert canvas is required.", this);
                return;
            }

            DefaultAlertUtility fallback = new DefaultAlertUtility();
            alertCanvas = canvas;
            animator = alertAnimator ?? fallback;
            loader = alertLoader ?? fallback;

            database = loader.LoadAlertDataFromPath();
            if (database == null)
            {
                Debug.Log("AlertManager: no AlertDataHolder found, alerts are registered on demand with defaults.", this);
                database = AlertDataHolder.CreateRuntime();
            }

            if (inactiveRoot == null)
            {
                inactiveRoot = new GameObject("InactiveAlertRoot").transform;
                inactiveRoot.SetParent(transform, false);
                inactiveRoot.gameObject.SetActive(false);
            }
        }

        /// <summary>Registers a code-built alert. The factory must return a new instance each time it is called.</summary>
        public void RegisterAlert<T>(Func<T> factory, UIAnimationType entry = UIAnimationType.Pop,
            UIAnimationType exit = UIAnimationType.Pop) where T : Alert
        {
            factories[typeof(T)] = factory;
            if (database != null)
            {
                database.Register(typeof(T).Name, entry, exit);
            }
        }

        // ------------------------------------------------------------------ public API

        public void ShowAlert<T>(AlertPreDisplayAction preDisplayAction = AlertPreDisplayAction.eNone,
            object data = null) where T : Alert
        {
            ShowAlert<T>(null, preDisplayAction, data);
        }

        /// <param name="onClosed">Invoked once the alert has finished closing, with the close status.</param>
        public void ShowAlert<T>(Action<AlertCloseStatus> onClosed, AlertPreDisplayAction preDisplayAction = AlertPreDisplayAction.eNone,
            object data = null) where T : Alert
        {
            if (!IsInitialized)
            {
                Debug.LogError("AlertManager: call SetUpAlertManager before showing alerts.", this);
                return;
            }

            activeAlerts++;
            operations.Enqueue(ShowRoutine(typeof(T), preDisplayAction, data, onClosed));
            EnsureRunning();
        }

        public bool IsAlertShown<T>() where T : Alert
        {
            for (int stackIndex = 0; stackIndex < stack.Count; stackIndex++)
            {
                if (stack[stackIndex].GetType() == typeof(T))
                {
                    return true;
                }
            }

            return false;
        }

        internal void RequestClose(Alert alert)
        {
            if (alert == null)
            {
                return;
            }

            operations.Enqueue(CloseRoutine(alert));
            EnsureRunning();
        }

        /// <summary>Back button / Escape. Returns true when consumed. Ignored while an animation runs.</summary>
        public bool HandleBackButton()
        {
            Alert top = CurrentAlert;
            if (top == null)
            {
                return false;
            }

            if (!IsAlertAnimationCompleted || top.IsClosing)
            {
                return true;
            }

            top.OnClickBackButton();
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
            while (operations.Count > 0)
            {
                transitioning = true;
                yield return operations.Dequeue();
                transitioning = false;
            }
            running = false;
        }

        private IEnumerator ShowRoutine(Type type, AlertPreDisplayAction preAction, object data, Action<AlertCloseStatus> onClosed)
        {
            Alert alert = Acquire(type);
            if (alert == null)
            {
                activeAlerts = Mathf.Max(0, activeAlerts - 1);
                yield break;
            }

            ApplyPreDisplayAction(preAction);
            if (CurrentAlert != null)
            {
                CurrentAlert.SetInteractable(false);
            }

            alert.ClosedCallback = onClosed;
            alert.Begin();
            stack.Add(alert);

            alert.gameObject.SetActive(true);
            alert.AlertCanvas.enabled = false;
            alert.transform.SetAsLastSibling();
            alert.SetDetails(data);

            bool done = false;
            animator.PerformEntryAnimation(alert, alert.EntryAnimationType,
                () =>
                {
                    if (alert != null)
                    {
                        alert.OnAlertEntryAnimStarted();
                    }
                },
                () => done = true);
            yield return WaitUntilDone(() => done || alert == null);

            if (alert != null)
            {
                alert.AlertCanvas.enabled = true;
                alert.ResetVisualState();
                if (CurrentAlert == alert)
                {
                    alert.OnAlertEntryAnimCompleted();
                }
            }
        }

        private IEnumerator CloseRoutine(Alert alert)
        {
            if (alert == null || alert.IsClosing || !stack.Contains(alert))
            {
                yield break;
            }

            alert.IsClosing = true;
            alert.SetInteractable(false);

            bool done = false;
            animator.PerformExitAnimation(alert, alert.ExitAnimationType,
                () =>
                {
                    if (alert != null)
                    {
                        alert.OnAlertExitAnimStarted();
                    }
                },
                () => done = true);
            yield return WaitUntilDone(() => done || alert == null);

            if (alert != null)
            {
                FinishClose(alert);
            }
        }

        private IEnumerator WaitUntilDone(Func<bool> predicate)
        {
            float deadline = Time.realtimeSinceStartup + AnimationTimeout;
            while (!predicate())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Debug.LogWarning("AlertManager: animation callbacks never fired, continuing.", this);
                    yield break;
                }
                yield return null;
            }
        }

        private void ApplyPreDisplayAction(AlertPreDisplayAction action)
        {
            switch (action)
            {
                case AlertPreDisplayAction.eCloseAllPrevious:
                    while (stack.Count > 0)
                    {
                        FinishClose(stack[stack.Count - 1]);
                    }

                    break;
                case AlertPreDisplayAction.eClosePrevious:
                    if (stack.Count > 0)
                    {
                        FinishClose(stack[stack.Count - 1]);
                    }

                    break;
            }
        }

        /// <summary>Removes an alert from the stack (no animation), fires its outcome hooks and reveals the one beneath.</summary>
        private void FinishClose(Alert alert)
        {
            if (alert == null || !stack.Remove(alert))
            {
                return;
            }

            activeAlerts = Mathf.Max(0, activeAlerts - 1);

            alert.AlertCanvas.enabled = false;
            alert.SetInteractable(false);
            alert.AlertState = AlertState.eClosed;
            alert.IsClosing = false;
            alert.OnAlertExitAnimCompleted();

            Action<AlertCloseStatus> callback = alert.ClosedCallback;
            alert.ClosedCallback = null;
            AlertCloseStatus status = alert.AlertCloseStatus;

            // Keep at most one idle copy per alert type in the pool.
            bool duplicateIdle = false;
            for (int poolIndex = 0; poolIndex < pool.Count; poolIndex++)
            {
                if (pool[poolIndex] != alert && pool[poolIndex] != null && pool[poolIndex].AlertID == alert.AlertID && pool[poolIndex].AlertState == AlertState.eClosed)
                {
                    duplicateIdle = true;
                    break;
                }
            }

            alert.ResetVisualState();
            if (duplicateIdle)
            {
                pool.Remove(alert);
                Destroy(alert.gameObject);
            }
            else
            {
                alert.gameObject.SetActive(false);
            }

            Alert top = CurrentAlert;
            if (top != null)
            {
                top.transform.SetAsLastSibling();
                top.SetInteractable(true);
            }

            // Outcome hooks run last so they may safely open the next alert.
            alert.Finish();
            if (callback != null)
            {
                callback(status);
            }
        }

        // ------------------------------------------------------------------ creation

        private Alert Acquire(Type type)
        {
            AlertDataHolder.AlertInfo info;
            if (!database.TryGetByName(type.Name, out info))
            {
                Debug.LogWarning("AlertManager: '" + type.Name + "' is not in the alert database, registering defaults.", this);
                info = database.Register(type.Name);
            }

            for (int index = pool.Count - 1; index >= 0; index--)
            {
                if (pool[index] == null)
                {
                    pool.RemoveAt(index);
                    continue;
                }
                if (pool[index].AlertID == info.id && pool[index].AlertState == AlertState.eClosed && !stack.Contains(pool[index]))
                {
                    return pool[index];
                }
            }

            Alert alert;
            Func<Alert> factory;
            if (factories.TryGetValue(type, out factory))
            {
                alert = factory();
            }
            else
            {
                var method = typeof(IAlertLoader).GetMethod("LoadAlertFromPath").MakeGenericMethod(type);
                Alert prefab = method.Invoke(loader, null) as Alert;
                if (prefab == null)
                {
                    Debug.LogError("AlertManager: could not find prefab for alert '" + type.Name + "'.", this);
                    return null;
                }
                GameObject instance = Instantiate(prefab.gameObject, inactiveRoot, false);
                instance.SetActive(false);
                alert = instance.GetComponent<Alert>();
            }

            if (alert == null)
            {
                Debug.LogError("AlertManager: could not create alert '" + type.Name + "'.", this);
                return null;
            }

            alert.gameObject.SetActive(false);
            alert.transform.SetParent(alertCanvas.transform, false);
            alert.Initialize(this, info);
            alert.AlertState = AlertState.eClosed;
            pool.Add(alert);
            return alert;
        }
    }
}
