using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    /// <summary>Resources, stability, clock, objective banner, decision alert and the main menu.</summary>
    public class HudView : MonoBehaviour
    {

        //--------- Unity Methods ------
        private void Update()
        {
            refreshTimer += Time.unscaledDeltaTime;
            bool pending = GameState.Data != null && DecisionEngine.NextPending() != null;
            if (decisionButton != null)
            {
                decisionButton.gameObject.SetActive(pending);
                if (pending)
                {
                    decisionButton.color = Color.Lerp(UIB.Red, new Color(1f, 0.5f, 0.35f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f));
                }
            }
            if (!dirty && refreshTimer < 0.25f)
            {
                return;
            }

            refreshTimer = 0f;
            dirty = false;
            Refresh();
        }
        private void OnDestroy()
        {
            GameState.Changed -= MarkDirty;
        }
        //--------- Unity Methods ------
        private class Chip
        {
            public Text Value, Rate;
            public Image Fill;
        }

        private readonly System.Collections.Generic.Dictionary<string, Chip> chips = new System.Collections.Generic.Dictionary<string, Chip>();
        private Text objective, stability, clock, memoryBadge;
        private Image memoryBadgeBg, decisionButton;
        private Text decisionLabel;
        private float refreshTimer;
        private GameServices services;

        public static HudView Create(Canvas canvas, GameServices services)
        {
            RectTransform root = UIB.NewRect(canvas.transform, "Hud");
            UIB.Stretch(root);
            HudView hud = root.gameObject.AddComponent<HudView>();
            hud.services = services;
            hud.Build(root);
            return hud;
        }

        private void Build(RectTransform root)
        {
            Image top = UIB.Box(root, new Color(0.07f, 0.09f, 0.14f, 0.92f), "TopBar");
            UIB.Anchor(top.rectTransform, 0, 1, 1, 1, 0, -92, 0, 0);

            RectTransform row = UIB.NewRect(top.transform, "Row");
            UIB.Stretch(row, 12, 8, 12, 8);
            UIB.HGroup(row.gameObject, 10, 0, false, true).childAlignment = TextAnchor.MiddleLeft;

            MakeChip(row, Res.Energy, "Energy", new Color(1f, 0.82f, 0.3f));
            MakeChip(row, Res.Food, "Food", new Color(0.45f, 0.85f, 0.5f));
            MakeChip(row, Res.Water, "Water", new Color(0.4f, 0.75f, 1f));
            MakeChip(row, Res.Materials, "Materials", new Color(0.8f, 0.6f, 0.4f));

            Image stab = UIB.Box(row, new Color(1, 1, 1, 0.08f), "Stability");
            UIB.Size(stab.gameObject, 190, -1);
            stability = UIB.Label(stab.transform, "", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Stretch(stability.rectTransform);
            stability.horizontalOverflow = HorizontalWrapMode.Wrap;
            Button stabButton = stab.gameObject.AddComponent<Button>();
            stabButton.onClick.AddListener(() => services.Dialogs.ShowDialog<StatusDialog>());

            Image clockBox = UIB.Box(row, new Color(1, 1, 1, 0.08f), "Clock");
            UIB.Size(clockBox.gameObject, -1, -1, 1);
            clock = UIB.Label(clockBox.transform, "", 22, new Color(0.7f, 0.85f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Stretch(clock.rectTransform);

            Button settings = UIB.Button(row, "=", UIB.Blue, () => services.Dialogs.ShowDialog<SettingsDialog>(), 34);
            UIB.Size(settings.gameObject, 72, -1);

            // Objective banner
            Image banner = UIB.Box(root, new Color(0.96f, 0.93f, 0.85f, 0.94f), "Objective");
            UIB.Fixed(banner.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -104), new Vector2(620, 92));
            objective = UIB.Label(banner.transform, "", 21, UIB.Ink, TextAnchor.MiddleLeft);
            UIB.Stretch(objective.rectTransform, 14, 4, 14, 4);

            // Decision waiting button
            decisionButton = UIB.Box(root, UIB.Red, "DecisionButton");
            UIB.Fixed(decisionButton.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -108), new Vector2(420, 70));
            Button db = decisionButton.gameObject.AddComponent<Button>();
            db.targetGraphic = decisionButton;
            db.onClick.AddListener(() =>
            {
                PendingEvent pendingEvent = DecisionEngine.NextPending();
                if (pendingEvent != null)
                {
                    pendingEvent.shown = true;
                    services.Dialogs.ShowDialog<DecisionDialog>(pendingEvent.decisionId);
                }
            });
            decisionLabel = UIB.Label(decisionButton.transform, "DECISION WAITING", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Stretch(decisionLabel.rectTransform);

            // Bottom bar
            Image bottom = UIB.Box(root, new Color(0.07f, 0.09f, 0.14f, 0.92f), "BottomBar");
            UIB.Anchor(bottom.rectTransform, 0, 0, 1, 0, 0, 0, 0, -96);
            RectTransform buttons = UIB.NewRect(bottom.transform, "Buttons");
            UIB.Stretch(buttons, 10, 8, 10, 8);
            UIB.HGroup(buttons.gameObject, 12, 0, true, true).childAlignment = TextAnchor.MiddleCenter;

            Button memory = Menu(buttons, "Colony Memory", new Color(0.9f, 0.55f, 0.15f), () => services.Dialogs.ShowDialog<MemoryDialog>());
            memoryBadgeBg = UIB.Box(memory.transform, UIB.Red, "Badge");
            UIB.Fixed(memoryBadgeBg.rectTransform, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-10, -6), new Vector2(40, 40));
            memoryBadge = UIB.Label(memoryBadgeBg.transform, "", 22, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UIB.Stretch(memoryBadge.rectTransform);
            memoryBadgeBg.raycastTarget = false;

            Menu(buttons, "Specialists", UIB.Blue, () => services.Dialogs.ShowDialog<SpecialistsDialog>());
            Menu(buttons, "Expeditions", UIB.Blue, () => services.Dialogs.ShowDialog<ExpeditionDialog>());
            Menu(buttons, "Status", UIB.Blue, () => services.Dialogs.ShowDialog<StatusDialog>());

            GameState.Changed += MarkDirty;
        }

        private void MakeChip(Transform parent, string res, string caption, Color color)
        {
            Image box = UIB.Box(parent, new Color(1, 1, 1, 0.08f), caption);
            UIB.Size(box.gameObject, 200, -1);
            Text cap = UIB.Label(box.transform, caption, 17, color, TextAnchor.UpperLeft, FontStyle.Bold);
            UIB.Anchor(cap.rectTransform, 0, 0.5f, 1, 1, 10, 0, 6, 2);
            Text value = UIB.Label(box.transform, "0", 26, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Anchor(value.rectTransform, 0, 0, 0.6f, 0.62f, 10, 8, 0, 0);
            Text rate = UIB.Label(box.transform, "", 19, Color.white, TextAnchor.MiddleRight, FontStyle.Bold);
            UIB.Anchor(rate.rectTransform, 0.4f, 0, 1, 0.62f, 0, 8, 8, 0);
            Image back = UIB.Box(box.transform, new Color(0, 0, 0, 0.4f), "Bar");
            UIB.Anchor(back.rectTransform, 0, 0, 1, 0, 8, 3, 8, -7);
            Image fill = UIB.Box(back.transform, color, "Fill");
            fill.sprite = Art.Square;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            UIB.Stretch(fill.rectTransform);
            chips[res] = new Chip { Value = value, Rate = rate, Fill = fill };
        }

        private static Button Menu(Transform parent, string label, Color color, UnityEngine.Events.UnityAction action)
        {
            Button button = UIB.Button(parent, label, color, () =>
            {
                GameAudio.Play(GameAudio.Sfx.Click);
                action();
            }, 25);
            UIB.Size(button.gameObject, 200, -1, 1);
            return button;
        }

        private bool dirty = true;
        private void MarkDirty()
        {
            dirty = true;
        }

        private void Refresh()
        {
            if (GameState.Data == null)
            {
                return;
            }

            foreach (System.Collections.Generic.KeyValuePair<string, Chip> kv in chips)
            {
                float resourceValue = GameState.Get(kv.Key);
                kv.Value.Value.text = Mathf.RoundToInt(resourceValue).ToString();
                float rate = Simulation.Rates[kv.Key];
                kv.Value.Rate.text = (rate >= 0 ? "+" : "") + rate.ToString("0.0");
                kv.Value.Rate.color = rate >= 0 ? new Color(0.6f, 1f, 0.65f) : new Color(1f, 0.55f, 0.5f);
                kv.Value.Fill.fillAmount = resourceValue / GameState.Cap(kv.Key);
            }
            float st = Simulation.Stability;
            stability.text = "Stability " + Mathf.RoundToInt(st) + "%";
            stability.color = st >= 60 ? new Color(0.6f, 1f, 0.65f) : (st >= 35 ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.5f, 0.45f));
            clock.text = GameState.ColonyClock(GameState.NowD);

            int active = DecisionEngine.UnresolvedCount();
            memoryBadgeBg.gameObject.SetActive(active > 0);
            memoryBadge.text = active.ToString();
            objective.text = ObjectiveText();
        }

        private static string ObjectiveText()
        {
            if (DecisionEngine.NextPending() != null)
            {
                return "<b>A decision is waiting.</b>\nYour choice will be recorded in Colony Memory.";
            }

            if (Simulation.BuiltCount("generator") + CountBuilding("generator") == 0)
            {
                return "<b>Build a Generator.</b>\nTap an empty plot in the colony.";
            }

            if (Simulation.BuiltCount("habitat") + CountBuilding("habitat") == 0)
            {
                return "<b>Build a Habitat</b> to house more colonists.";
            }

            if (Simulation.BuiltCount("hydroponics") + CountBuilding("hydroponics") == 0 || Simulation.BuiltCount("recycler") + CountBuilding("recycler") == 0)
            {
                return "<b>Build Hydroponics and a Water Recycler</b> for food and water.";
            }

            foreach (RoomState room in GameState.Data.rooms)
            {
                if (Simulation.StatusOf(room) == RoomStatus.Unstaffed)
                {
                    return "<b>" + SliceConfig.Room(room.defId).name + " needs a specialist.</b> Tap the room to assign one.";
                }
            }

            if (Simulation.BuiltCount("workshop") + CountBuilding("workshop") == 0)
            {
                return "<b>Build a Workshop</b> to produce Materials.";
            }

            if (GameState.HasFlag("expedition_unlocked") && GameState.Record("facility_visit") == null && !Expedition.IsTravelling)
            {
                return "<b>Send an expedition</b> to the abandoned facility (Expeditions button).";
            }

            if (Expedition.IsTravelling)
            {
                return "The expedition is on its way. " + UIB.Duration((long)Mathf.Ceil((float)Expedition.SecondsLeft)) + " left.";
            }

            return "Keep the colony stable. Decisions appear as events unfold; open <b>Colony Memory</b> to see why.";
        }

        private static int CountBuilding(string defId)
        {
            int count = 0;
            foreach (RoomState room in GameState.Data.rooms)
            {
                if (room.defId == defId && !Simulation.IsBuilt(room))
                {
                    count++;
                }
            }

            return count;
        }
    }
}
