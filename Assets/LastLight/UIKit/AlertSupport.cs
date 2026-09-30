using System;
using UnityEngine;

namespace LastLight.UIKit
{
    /// <summary>Custom animation hooks for alerts. Both callbacks MUST be invoked (start first, then complete).</summary>
    public interface IAlertAnimator
    {
        void PerformEntryAnimation(Alert alert, uint animationType, Action startCallback, Action completeCallback);
        void PerformExitAnimation(Alert alert, uint animationType, Action startCallback, Action completeCallback);
    }

    /// <summary>Custom loading hooks for alert prefabs and the alert database.</summary>
    public interface IAlertLoader
    {
        Alert LoadAlertFromPath<T>() where T : Alert;
        AlertDataHolder LoadAlertDataFromPath();
    }

    /// <summary>Default DOTween animations, prefabs from Resources/Alerts, database from Resources/AlertData.</summary>
    public class DefaultAlertUtility : IAlertAnimator, IAlertLoader
    {
        public string PrefabFolder = "Alerts";
        public string DatabasePath = "AlertData/AlertDataHolder";

        public virtual void PerformEntryAnimation(Alert alert, uint animationType, Action startCallback, Action completeCallback)
        {
            UIAnimations.Entry(alert.AlertRectTransform, alert.AlertCanvasGroup, animationType,
                alert.AlertInitialPosition, alert.AlertInitialScale, startCallback, completeCallback);
        }

        public virtual void PerformExitAnimation(Alert alert, uint animationType, Action startCallback, Action completeCallback)
        {
            UIAnimations.Exit(alert.AlertRectTransform, alert.AlertCanvasGroup, animationType,
                alert.AlertInitialPosition, alert.AlertInitialScale, startCallback, completeCallback);
        }

        public virtual Alert LoadAlertFromPath<T>() where T : Alert
        {
            GameObject prefab = Resources.Load<GameObject>(PrefabFolder + "/" + typeof(T).Name);
            return prefab != null ? prefab.GetComponent<Alert>() : null;
        }

        public virtual AlertDataHolder LoadAlertDataFromPath()
        {
            return Resources.Load<AlertDataHolder>(DatabasePath);
        }
    }
}
