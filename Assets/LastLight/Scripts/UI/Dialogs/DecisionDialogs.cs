using System.Collections.Generic;
using LastLight.UIKit;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>Simple story text shown at the start of a run.</summary>
    public class IntroDialog : GameDialog
    {
        private int index;
        protected override Vector2 PanelSize { get { return new Vector2(880, 460); } }
        protected override bool CloseOnDimTap { get { return false; } }
        protected override string Title { get { return "The Last Light"; } }

        public override void UpdateDetails(object data)
        {
            index = 0;
            base.UpdateDetails(data);
        }
        public override void OnBackButtonClicked()
        {
            Advance();
        }

        private void Advance()
        {
            List<StoryLine> lines = SliceConfig.Data.intro;
            if (index < lines.Count - 1)
            {
                index++;
                Refresh();
            }
            else
            {
                GameState.Data.introSeen = true;
                OnCloseDialog();
            }
        }

        protected override void Refresh()
        {
            ClearBody();
            List<StoryLine> lines = SliceConfig.Data.intro;
            StoryLine line = lines[Mathf.Clamp(index, 0, lines.Count - 1)];
            TitleLabel.text = line.speaker;
            Text label = UIB.Label(Body, line.text, 30, UIB.Ink);
            UIB.Anchor(label.rectTransform, 0, 0, 1, 1, 30, 100, 30, 10);
            bool last = index >= lines.Count - 1;
            Button next = UIB.Button(Body, last ? "Begin" : "Next", UIB.Green, Advance, 28);
            UIB.Fixed((RectTransform)next.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(260, 70));
        }
    }

    /// <summary>
    /// A decision or the callback of an earlier one. Data = decision id. Choosing records it in Colony Memory and the
    /// dialog then shows what was recorded.
    /// </summary>
    public class DecisionDialog : GameDialog
    {
        private List<string> result;
        private int resultMemoryId;
        private double shownAt;
        private string currentId;

        protected override Vector2 PanelSize { get { return new Vector2(1060, 820); } }
        protected override bool CloseOnDimTap { get { return false; } }

        /// <summary>The decision id currently shown (exposed for tests).</summary>
        public string Data_ForTests()
        {
            return currentId;
        }

        public override void UpdateDetails(object data)
        {
            string id = data as string;
            if (id != currentId)
            {
                result = null;
                shownAt = GameState.NowD;
                currentId = id;
                Telemetry.Log("decision_shown", id);
            }
            base.UpdateDetails(data);
        }

        public override void OnCloseDialog(CloseDialogType closeType = CloseDialogType.eCloseCurrentDialog)
        {
            if (result == null)
            {
                Telemetry.Log("decision_dismissed", currentId);
            }

            base.OnCloseDialog(closeType);
        }

        protected override void Refresh()
        {
            ClearBody();
            string id = Data as string;
            DecisionDef decisionDef = SliceConfig.Decision(id);
            PendingEvent pending = decisionDef != null ? DecisionEngine.Pending(id) : null;
            if (decisionDef == null)
            {
                if (!IsClosing)
                {
                    OnCloseDialog();
                }

                return;
            }
            TitleLabel.text = decisionDef.title;

            if (result != null)
            {
                ShowResult(decisionDef);
                return;
            }
            if (pending == null)
            {
                return;
                // being resolved this frame
            }

            bool callback = decisionDef.kind == "callback";
            Text body = UIB.Label(Body, DecisionEngine.BodyFor(decisionDef, pending), 24, UIB.Ink, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            UIB.Anchor(body.rectTransform, 0, 1, 1, 1, 8, -200, 8, callback ? 46 : 0);

            if (callback)
            {
                Image tag = UIB.Box(Body, new Color(0.95f, 0.6f, 0.2f), "Tag");
                UIB.Fixed(tag.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -4), new Vector2(360, 34));
                Text tagText = UIB.Label(tag.transform, "CONSEQUENCE OF AN EARLIER CHOICE", 15, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIB.Stretch(tagText.rectTransform);
            }

            ScrollRect scroll;
            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Anchor((RectTransform)scroll.transform, 0, 0, 1, 1, 0, 0, 0, 210);

            foreach (OptionDef opt in DecisionEngine.VisibleOptions(decisionDef))
            {
                OptionCard(content, decisionDef, opt);
            }
        }

        private void OptionCard(RectTransform content, DecisionDef decisionDef, OptionDef opt)
        {
            Color risk = opt.risk == "risky" ? UIB.Red : (opt.risk == "trade" ? UIB.Blue : UIB.Green);
            string riskName = opt.risk == "risky" ? "RISKY" : (opt.risk == "trade" ? "TRADE-OFF" : "SAFE");
            string blocked = DecisionEngine.CostFailure(opt);
            string preview = DecisionEngine.Preview(opt);

            Image card = UIB.Box(content, UIB.Card, "Option");
            UIB.Size(card.gameObject, -1, 132);
            UIB.HGroup(card.gameObject, 12, 10);

            Image stripe = UIB.Box(card.transform, risk, "Risk");
            UIB.Size(stripe.gameObject, 12, -1);

            RectTransform texts = UIB.NewRect(card.transform, "Texts");
            UIB.Size(texts.gameObject, -1, -1, 1);
            UIB.VGroup(texts.gameObject, 2, 0, true, false).childAlignment = TextAnchor.MiddleLeft;
            UIB.Label(texts, opt.label + "   [" + riskName + "]", 25, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Label(texts, opt.description, 20, new Color(0.25f, 0.27f, 0.32f), TextAnchor.MiddleLeft);
            if (!string.IsNullOrEmpty(preview))
            {
                UIB.Label(texts, preview, 18, new Color(0.5f, 0.35f, 0.1f), TextAnchor.MiddleLeft, FontStyle.Italic);
            }

            if (blocked != null)
            {
                UIB.Label(texts, blocked, 18, UIB.Red, TextAnchor.MiddleLeft, FontStyle.Bold);
            }

            Button choose = UIB.Button(card.transform, "Choose", blocked == null ? UIB.Green : UIB.Grey, () => Choose(decisionDef, opt), 24);
            UIB.Size(choose.gameObject, 150, 64);
            choose.interactable = blocked == null;
        }

        private void Choose(DecisionDef decisionDef, OptionDef opt)
        {
            double took = GameState.NowD - shownAt;
            PendingEvent pendingEvent = DecisionEngine.Pending(decisionDef.id);
            int memoryId = pendingEvent != null ? pendingEvent.memoryId : 0;
            List<string> summary = DecisionEngine.Choose(decisionDef.id, opt.id);
            if (summary == null)
            {
                Fail("That option is not available.");
                return;
            }
            Telemetry.Log("decision_time", decisionDef.id + ":" + took.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
            GameAudio.Play(GameAudio.Sfx.Success);
            result = summary;
            DecisionRecord rec = GameState.Record(decisionDef.id);
            resultMemoryId = FindMemoryId(decisionDef.id, memoryId);
            Refresh();
        }

        private static int FindMemoryId(string decisionId, int hint)
        {
            if (hint != 0)
            {
                return hint;
            }

            for (int index = GameState.Data.memory.Count - 1; index >= 0; index--)
            {
                if (GameState.Data.memory[index].decisionId == decisionId)
                {
                    return GameState.Data.memory[index].id;
                }
            }

            return 0;
        }

        private void ShowResult(DecisionDef decisionDef)
        {
            MemoryEntry memoryEntry = GameState.Memory(resultMemoryId);
            RectTransform col = UIB.NewRect(Body, "Result");
            UIB.Stretch(col);
            UIB.VGroup(col.gameObject, 14, 6);

            Text head = UIB.Label(col, "RECORDED IN COLONY MEMORY", 22, new Color(0.9f, 0.55f, 0.15f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Size(head.gameObject, -1, 40);

            Image card = UIB.Box(col, UIB.Card, "Memory");
            UIB.Size(card.gameObject, -1, 260);
            UIB.VGroup(card.gameObject, 8, 16).childAlignment = TextAnchor.MiddleCenter;
            if (memoryEntry != null)
            {
                UIB.Label(card.transform, GameState.ColonyClock(memoryEntry.at), 20, UIB.Grey, TextAnchor.MiddleCenter);
                UIB.Label(card.transform, memoryEntry.title.ToUpperInvariant(), 28, UIB.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIB.Label(card.transform, "\"" + memoryEntry.text + "\"", 22, UIB.Ink, TextAnchor.MiddleCenter, FontStyle.Italic);
                if (!string.IsNullOrEmpty(memoryEntry.effectText))
                {
                    UIB.Label(card.transform, "Effect: " + memoryEntry.effectText, 20, new Color(0.5f, 0.35f, 0.1f), TextAnchor.MiddleCenter);
                }
            }

            Text hint = UIB.Label(col, "This choice may come back later. Colony Memory will tell you when it does, and why.", 22, UIB.Ink, TextAnchor.MiddleCenter);
            UIB.Size(hint.gameObject, -1, 80);

            RectTransform row = UIB.NewRect(col, "Buttons");
            UIB.Size(row.gameObject, -1, 76);
            UIB.HGroup(row.gameObject, 16, 0, true, true);
            int focus = resultMemoryId;
            Button open = UIB.Button(row, "Open Colony Memory", UIB.Blue, () =>
            {
                OnCloseDialog();
                GameDialogManager.Instance.ShowDialog<MemoryDialog>(focus);
            }, 24);
            Button cont = UIB.Button(row, "Continue", UIB.Green, () => OnCloseDialog(), 24);
            _ = open;
            _ = cont;
        }
    }
}
