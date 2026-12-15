using System.Collections.Generic;
using LastLight.UIKit;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>
    /// Colony Memory: timeline of important decisions and their consequences. Every consequence card names the decision
    /// that caused it and links back to it. Data = memory id to focus (int) or null.
    /// </summary>
    public class MemoryDialog : GameDialog
    {
        private static readonly HashSet<int> Investigated = new HashSet<int>();
        private int focusId;
        private ScrollRect scroll;
        private readonly Dictionary<int, RectTransform> cards = new Dictionary<int, RectTransform>();
        private bool scrollPending;

        protected override string Title { get { return "Colony Memory"; } }
        protected override Vector2 PanelSize { get { return new Vector2(1100, 820); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Investigated.Clear();
        }

        public override void UpdateDetails(object data)
        {
            focusId = data is int ? (int)data : 0;
            scrollPending = true;
            base.UpdateDetails(data);
            LogOpened();
        }

        private void LogOpened()
        {
            Telemetry.Log("memory_opened", focusId != 0 ? "focus=" + focusId : "");
            foreach (MemoryEntry memoryEntry in GameState.Data.memory)
            {
                if (memoryEntry.kind != "callback" || Investigated.Contains(memoryEntry.id))
                {
                    continue;
                }

                if (GameState.NowD - memoryEntry.at < 600)
                {
                    Investigated.Add(memoryEntry.id);
                    Telemetry.Log("callback_investigated", memoryEntry.decisionId);
                }
            }
        }

        private static Color ChainColor(MemoryEntry memoryEntry)
        {
            DecisionDef decisionDef = SliceConfig.Decision(memoryEntry.decisionId);
            string chain = decisionDef != null ? decisionDef.chain : "";
            switch (chain)
            {
                case "reactor":
                    return new Color(0.95f, 0.6f, 0.15f);
                case "water":
                    return new Color(0.25f, 0.6f, 0.85f);
                case "expedition":
                    return new Color(0.6f, 0.4f, 0.85f);
                default:
                    return new Color(0.5f, 0.6f, 0.5f);
            }
        }

        protected override void Refresh()
        {
            ClearBody();
            cards.Clear();

            List<MemoryEntry> entries = new List<MemoryEntry>(GameState.Data.memory);
            entries.Sort((left, right) => left.at.CompareTo(right.at));

            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Stretch((RectTransform)scroll.transform);

            if (entries.Count == 0)
            {
                Text none = UIB.Label(content, "Nothing yet. Important decisions will be recorded here.", 26, UIB.Grey);
                UIB.Size(none.gameObject, -1, 200);
                return;
            }

            foreach (MemoryEntry entry in entries)
            {
                Card(content, entry);
            }

            if (scrollPending)
            {
                scrollPending = false;
                StartCoroutine(ScrollAfterLayout(entries));
            }
        }

        private System.Collections.IEnumerator ScrollAfterLayout(List<MemoryEntry> entries)
        {
            yield return null;
            yield return null;
            if (scroll == null)
            {
                yield break;
            }

            int index = entries.Count - 1;
            if (focusId != 0)
            {
                index = Mathf.Max(0, entries.FindIndex(entry => entry.id == focusId));
            }

            scroll.verticalNormalizedPosition = entries.Count <= 1 ? 1f : Mathf.Clamp01(1f - index / (float)(entries.Count - 1));
        }

        private void Card(RectTransform content, MemoryEntry memoryEntry)
        {
            Color chain = ChainColor(memoryEntry);
            bool focused = memoryEntry.id == focusId;
            Image card = UIB.Box(content, focused ? new Color(1f, 0.96f, 0.8f) : UIB.Card, "Card");
            cards[memoryEntry.id] = card.rectTransform;
            UIB.HGroup(card.gameObject, 12, 10);

            Image bar = UIB.Box(card.transform, chain, "ChainBar");
            UIB.Size(bar.gameObject, 10, -1);

            RectTransform col = UIB.NewRect(card.transform, "Col");
            UIB.Size(col.gameObject, -1, -1, 1);
            UIB.VGroup(col.gameObject, 3, 0, true, false).childAlignment = TextAnchor.UpperLeft;

            string stateName = memoryEntry.state == "active" ? "ACTIVE" : (memoryEntry.state == "permanent" ? "PERMANENT" : "RESOLVED");
            Color stateColor = memoryEntry.state == "active" ? UIB.Red : (memoryEntry.state == "permanent" ? UIB.Blue : UIB.Green);
            string time = GameState.ColonyClock(memoryEntry.at) + (memoryEntry.awayEligible ? "   (happened while you were away)" : "");
            UIB.Label(col, time + "   |   " + (memoryEntry.kind == "callback" ? "CONSEQUENCE" : "DECISION") + "   |   " + stateName, 17, stateColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Label(col, memoryEntry.title.ToUpperInvariant(), 25, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Label(col, "\"" + memoryEntry.text + "\"", 20, new Color(0.22f, 0.24f, 0.3f), TextAnchor.MiddleLeft, FontStyle.Italic);
            if (!string.IsNullOrEmpty(memoryEntry.effectText))
            {
                UIB.Label(col, "Effect: " + memoryEntry.effectText, 18, new Color(0.5f, 0.35f, 0.1f), TextAnchor.MiddleLeft);
            }

            MemoryEntry cause = memoryEntry.causeId != 0 ? GameState.Memory(memoryEntry.causeId) : null;
            if (cause != null)
            {
                UIB.Label(col, "This was enabled by your earlier choice: " + cause.title + " (" + GameState.ColonyClock(cause.at) + ")", 18, chain, TextAnchor.MiddleLeft, FontStyle.Bold);
            }

            bool needsResponse = memoryEntry.kind == "callback" && memoryEntry.state == "active" && DecisionEngine.Pending(memoryEntry.decisionId) != null;
            if (cause != null || needsResponse)
            {
                RectTransform actions = UIB.NewRect(col, "Actions");
                UIB.Size(actions.gameObject, -1, 54);
                UIB.HGroup(actions.gameObject, 10, 0, false, true);
                if (cause != null)
                {
                    int causeId = cause.id;
                    Button show = UIB.Button(actions, "Show the cause", UIB.Blue, () =>
                    {
                        focusId = causeId;
                        scrollPending = true;
                        Refresh();
                    }, 19);
                    UIB.Size(show.gameObject, 220, 48);
                }
                if (needsResponse)
                {
                    string decisionId = memoryEntry.decisionId;
                    Button respond = UIB.Button(actions, "Respond", UIB.Red, () =>
                    {
                        GameDialogManager.Instance.ShowDialog<DecisionDialog>(decisionId);
                    }, 19);
                    UIB.Size(respond.gameObject, 180, 48);
                }
            }
        }
    }
}
