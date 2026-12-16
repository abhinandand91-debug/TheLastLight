using System;
using LastLight.UIKit;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    public class AlertData
    {
        public string Title = "";
        public string Message = "";
        public string OkText = "OK";
        /// <summary>null = single button alert.</summary>
        public string CancelText;
    }

    /// <summary>Base for code-built alerts: dim screen, small panel, title, message and buttons.</summary>
    public abstract class GameAlert : Alert
    {
        private Text title, message;
        private RectTransform buttons;

        public static T Create<T>() where T : GameAlert
        {
            GameObject go = new GameObject(typeof(T).Name, typeof(RectTransform));
            T alert = go.AddComponent<T>();
            alert.BuildFrame();
            return alert;
        }

        private void BuildFrame()
        {
            RectTransform root = (RectTransform)transform;
            UIB.Stretch(root);

            Image dim = new GameObject("Dim", typeof(RectTransform)).AddComponent<Image>();
            dim.transform.SetParent(root, false);
            dim.color = new Color(0f, 0f, 0f, 0.6f);
            UIB.Stretch(dim.rectTransform);

            Image panel = UIB.Box(root, UIB.Panel, "Panel");
            UIB.Fixed(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 380));

            Image header = UIB.Box(panel.transform, UIB.PanelDark, "Header");
            UIB.Anchor(header.rectTransform, 0, 1, 1, 1, 0, -64, 0, 0);
            title = UIB.Label(header.transform, "", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Stretch(title.rectTransform, 16, 0, 16, 0);

            message = UIB.Label(panel.transform, "", 26, UIB.Ink, TextAnchor.MiddleCenter);
            UIB.Anchor(message.rectTransform, 0, 0, 1, 1, 30, 110, 30, 84);

            buttons = UIB.NewRect(panel.transform, "Buttons");
            UIB.Anchor(buttons, 0, 0, 1, 0, 30, 20, 30, -90);
            UIB.HGroup(buttons.gameObject, 20, 0, true, true).childAlignment = TextAnchor.MiddleCenter;
        }

        public override void SetDetails(object data)
        {
            AlertData alertData = data as AlertData ?? new AlertData { Message = data != null ? data.ToString() : "" };
            title.text = alertData.Title;
            message.text = alertData.Message;
            UIB.Clear(buttons);
            if (alertData.CancelText != null)
            {
                UIB.Button(buttons, alertData.CancelText, UIB.Red, () => CloseAlert(AlertCloseStatus.eDeclined), 26);
            }

            UIB.Button(buttons, alertData.OkText, UIB.Green, () => CloseAlert(AlertCloseStatus.eAccepted), 26);
        }

        protected override void OnAlertEntryAnimStarted()
        {
            base.OnAlertEntryAnimStarted();
            GameAudio.Play(GameAudio.Sfx.Open);
        }
    }

    /// <summary>Single "OK" alert.</summary>
    public class MessageAlert : GameAlert { }

    /// <summary>OK / Cancel alert.</summary>
    public class ConfirmAlert : GameAlert { }

    /// <summary>Convenience wrappers around the alert manager.</summary>
    public static class GameAlertExtensions
    {
        public static void Message(this GameAlertManager manager, string title, string message, string ok = "OK")
        {
            manager.ShowAlert<MessageAlert>(null, AlertPreDisplayAction.eNone,
                new AlertData { Title = title, Message = message, OkText = ok });
        }

        public static void Confirm(this GameAlertManager manager, string title, string message, Action onAccepted, string ok = "Yes", string cancel = "No")
        {
            manager.ShowAlert<ConfirmAlert>(
                status =>
                {
                    if (status == AlertCloseStatus.eAccepted && onAccepted != null)
                    {
                        onAccepted();
                    }
                },
                AlertPreDisplayAction.eNone,
                new AlertData { Title = title, Message = message, OkText = ok, CancelText = cancel });
        }
    }
}
