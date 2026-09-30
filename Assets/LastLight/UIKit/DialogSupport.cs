using System;
using UnityEngine;

namespace LastLight.UIKit
{
    /// <summary>Holds the root canvases dialogs are parented to. Camera canvas falls back to the overlay canvas.</summary>
    public class CanvasReferenceHolder : MonoBehaviour
    {
        public Canvas m_OverlayCanvas;
        public Canvas m_ScreenSpaceCamera;
    }

    /// <summary>
    /// Customisation point for the dialog manager: animations and where prefabs / the database come from.
    /// Every callback passed to the Perform* methods MUST be invoked (start first, then complete).
    /// </summary>
    public interface IDialogManagerUtility
    {
        void PerformEntryAnimation(Dialog dialog, uint animationType, Action startCallback, Action completeCallback);
        void PerformExitAnimation(Dialog dialog, uint animationType, Action startCallback, Action completeCallback);
        Dialog LoadDialogFromPath<T>() where T : Dialog;
        DialogDataHolder LoadDialogDataFromPath();
    }

    /// <summary>Default utility: DOTween animations, prefabs from Resources/UserInterfaces, database from Resources/DialogData.</summary>
    public class DefaultDialogUtility : IDialogManagerUtility
    {
        public string PrefabFolder = "UserInterfaces";
        public string DatabasePath = "DialogData/DialogDataHolder";

        public virtual void PerformEntryAnimation(Dialog dialog, uint animationType, Action startCallback, Action completeCallback)
        {
            UIAnimations.Entry(dialog.DialogRectTransform, dialog.DialogCanvasGroup, animationType,
                dialog.DialogInitialPosition, dialog.DialogInitialLocalScale, startCallback, completeCallback);
        }

        public virtual void PerformExitAnimation(Dialog dialog, uint animationType, Action startCallback, Action completeCallback)
        {
            UIAnimations.Exit(dialog.DialogRectTransform, dialog.DialogCanvasGroup, animationType,
                dialog.DialogInitialPosition, dialog.DialogInitialLocalScale, startCallback, completeCallback);
        }

        public virtual Dialog LoadDialogFromPath<T>() where T : Dialog
        {
            GameObject prefab = Resources.Load<GameObject>(PrefabFolder + "/" + typeof(T).Name);
            return prefab != null ? prefab.GetComponent<Dialog>() : null;
        }

        public virtual DialogDataHolder LoadDialogDataFromPath()
        {
            return Resources.Load<DialogDataHolder>(DatabasePath);
        }
    }
}
