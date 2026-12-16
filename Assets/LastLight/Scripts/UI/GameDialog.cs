using System;
using System.Collections.Generic;
using LastLight.UIKit;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>
    /// Base class of all game dialogs. Builds a dimmed screen with a titled panel and a content area in code;
    /// derived classes fill <see cref="Body"/> in <see cref="Refresh"/>.
    /// </summary>
    public abstract class GameDialog : Dialog
    {
        protected RectTransform Body;
        protected Text TitleLabel;
        protected object Data;
        protected GameServices Services;

        private readonly List<Action> tickers = new List<Action>();
        private float tickTimer;
        private bool subscribed;

        protected virtual Vector2 PanelSize { get { return new Vector2(920, 720); } }
        protected virtual string Title { get { return GetType().Name; } }
        protected virtual bool CloseOnDimTap { get { return true; } }

        //--------- Unity Methods ------
        protected override void OnDestroy()
        {
            Unsubscribe();
            base.OnDestroy();
        }

        //--------- Unity Methods ------
        /// <summary>Creates a dialog instance of type T with its UI built. Used as DialogManager factory.</summary>
        public static T Create<T>(GameServices services) where T : GameDialog
        {
            GameObject go = new GameObject(typeof(T).Name, typeof(RectTransform));
            T dialog = go.AddComponent<T>();
            dialog.Services = services;
            dialog.BuildFrame();
            return dialog;
        }

        private void BuildFrame()
        {
            RectTransform root = (RectTransform)transform;
            UIB.Stretch(root);

            Image dim = new GameObject("Dim", typeof(RectTransform)).AddComponent<Image>();
            dim.transform.SetParent(root, false);
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            UIB.Stretch(dim.rectTransform);
            Button dimButton = dim.gameObject.AddComponent<Button>();
            dimButton.transition = Selectable.Transition.None;
            dimButton.onClick.AddListener(() =>
            {
                if (CloseOnDimTap)
                {
                    OnBackButtonClicked();
                }
            });

            Image panel = UIB.Box(root, UIB.Panel, "Panel");
            UIB.Fixed(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, PanelSize);
            panel.gameObject.AddComponent<Button>().transition = Selectable.Transition.None; // swallows taps on the panel

            Image header = UIB.Box(panel.transform, UIB.PanelDark, "Header");
            UIB.Anchor(header.rectTransform, 0, 1, 1, 1, 0, -70, 0, 0);
            TitleLabel = UIB.Label(header.transform, Title, 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Stretch(TitleLabel.rectTransform, 70, 0, 70, 0);

            Button close = UIB.Button(header.transform, "X", UIB.Red, OnClickClose, 28);
            UIB.Fixed((RectTransform)close.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(54, 54));

            Body = UIB.NewRect(panel.transform, "Body");
            UIB.Stretch(Body, 16, 16, 16, 86);

            Build();
        }

        /// <summary>Optional one-time content setup (called once after the frame is built).</summary>
        protected virtual void Build()
        { }

        /// <summary>Rebuild the content from the current game state.</summary>
        protected abstract void Refresh();

        protected void AddTicker(Action action)
        {
            tickers.Add(action);
        }
        protected void ClearTickers()
        {
            tickers.Clear();
        }

        public override void UpdateDetails(object data)
        {
            Data = data;
            Refresh();
        }

        public override void OnDialogAboveClosed(DialogInteractionData data)
        {
            Refresh();
        }

        public override void UpdateCall()
        {
            tickTimer += Time.unscaledDeltaTime;
            if (tickTimer < 0.25f)
            {
                return;
            }

            tickTimer = 0f;
            for (int tickerIndex = 0; tickerIndex < tickers.Count; tickerIndex++)
            {
                tickers[tickerIndex]();
            }
        }

        protected override void OnEntryAnimationStart()
        {
            base.OnEntryAnimationStart();
            if (!subscribed)
            {
                GameState.Changed += OnStateChanged;
                subscribed = true;
            }
            GameAudio.Play(GameAudio.Sfx.Open);
        }

        protected override void OnExitAnimationComplete(CloseDialogType closeType)
        {
            base.OnExitAnimationComplete(closeType);
            Unsubscribe();
        }

        private void Unsubscribe()
        {
            if (subscribed)
            {
                GameState.Changed -= OnStateChanged;
                subscribed = false;
            }
        }

        private void OnStateChanged()
        {
            if (IsShown && !IsClosing && Body != null)
            {
                Refresh();
            }
        }

        protected void ClearBody()
        {
            ClearTickers();
            UIB.Clear(Body);
        }

        protected void Fail(string error)
        {
            if (error == null)
            {
                return;
            }

            Toast.Show(error);
            GameAudio.Play(GameAudio.Sfx.Error);
        }

        // ------------------------------------------------------------------ shared widgets

        /// <summary>Row card: colour chip, title/subtitle and an optional right-hand button. Returns the row.</summary>
        protected RectTransform Row(Transform parent, Color chip, string title, string subtitle, out Button button,
            string buttonText = null, Color? buttonColor = null, UnityEngine.Events.UnityAction onClick = null, float height = 96)
        {
            Image card = UIB.Box(parent, UIB.Card, "Row");
            UIB.Size(card.gameObject, -1, height);
            UIB.HGroup(card.gameObject, 12, 10);

            Image icon = UIB.Box(card.transform, chip, "Chip");
            UIB.Size(icon.gameObject, 64, 64);
            Text initial = UIB.Label(icon.transform, title.Length > 0 ? title.Substring(0, 1) : "?", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Stretch(initial.rectTransform);

            RectTransform texts = UIB.NewRect(card.transform, "Texts");
            UIB.Size(texts.gameObject, -1, -1, 1);
            UIB.VGroup(texts.gameObject, 2, 0, true, false).childAlignment = TextAnchor.MiddleLeft;
            Text label = UIB.Label(texts, title, 24, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text subtitleLabel = UIB.Label(texts, subtitle, 19, new Color(0.3f, 0.3f, 0.35f), TextAnchor.MiddleLeft);
            subtitleLabel.verticalOverflow = VerticalWrapMode.Overflow;
            _ = label;

            button = null;
            if (buttonText != null)
            {
                button = UIB.Button(card.transform, buttonText, buttonColor ?? UIB.Green, onClick, 21);
                UIB.Size(button.gameObject, 170, 60);
            }
            return (RectTransform)card.transform;
        }

        protected Text RowSubtitle(RectTransform row)
        {
            Text[] labels = row.GetComponentsInChildren<Text>();
            return labels.Length > 2 ? labels[2] : null;
        }
    }
}
