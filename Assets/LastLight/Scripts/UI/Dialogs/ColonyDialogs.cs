using System.Collections.Generic;
using LastLight.UIKit;
using UnityEngine;
using UnityEngine.UI;

namespace LastLight
{
    internal static class Fmt
    {
        public static string Costs(List<CostDef> costs)
        {
            List<string> parts = new List<string>();
            foreach (CostDef cost in costs)
            {
                parts.Add(cost.amount + " " + SliceConfig.ResourceName(cost.res));
            }

            return string.Join(", ", parts.ToArray());
        }

        public static string Rate(float perMinute)
        {
            return (perMinute >= 0 ? "+" : "") + perMinute.ToString("0.0") + "/min";
        }
        public static Color LookColor(string specialistId)
        {
            return SliceConfig.ParseColor(SliceConfig.Specialist(specialistId).color);
        }
    }

    public class BuildRoomDialog : GameDialog
    {
        protected override string Title { get { return "Build a Room"; } }

        protected override void Refresh()
        {
            ClearBody();
            Vector2Int spot = Data is Vector2Int ? (Vector2Int)Data : Vector2Int.zero;
            ScrollRect scroll;
            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Stretch((RectTransform)scroll.transform);

            foreach (RoomDef def in SliceConfig.Data.rooms)
            {
                if (!def.buildable)
                {
                    continue;
                }

                RoomDef room = def;
                bool afford = GameState.CanAfford(room.cost);
                string sub = room.description + "\nCost: " + Fmt.Costs(room.cost) + "  |  Build time " + UIB.Duration(room.buildSeconds);
                Button button;
                Row(content, SliceConfig.ParseColor(room.color), room.name, sub, out button, "Build", afford ? UIB.Green : UIB.Grey, () => Build(spot, room), 118);
                button.interactable = afford;
            }
        }

        private void Build(Vector2Int spot, RoomDef room)
        {
            RoomState built;
            string error = Simulation.Build(spot.x, spot.y, room.id, out built);
            if (error != null)
            {
                Fail(error);
                return;
            }
            GameAudio.Play(GameAudio.Sfx.Build);
            Toast.Show(room.name + " is being built.");
            OnCloseDialog();
        }
    }

    /// <summary>Data = room uid.</summary>
    public class RoomDialog : GameDialog
    {
        protected override Vector2 PanelSize { get { return new Vector2(980, 780); } }

        protected override void Refresh()
        {
            ClearBody();
            int uid = Data is int ? (int)Data : 0;
            RoomState room = GameState.Room(uid);
            if (room == null)
            {
                if (!IsClosing)
                {
                    OnCloseDialog();
                }

                return;
            }
            RoomDef def = SliceConfig.Room(room.defId);
            TitleLabel.text = def.name + (room.level > 1 ? "  (Level " + room.level + ")" : "");

            ScrollRect scroll;
            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Stretch((RectTransform)scroll.transform);

            Text desc = UIB.Label(content, def.description, 23, UIB.Ink, TextAnchor.MiddleLeft);
            UIB.Size(desc.gameObject, -1, 60);

            RoomStatus status = Simulation.StatusOf(room);
            if (status == RoomStatus.Building)
            {
                Text label = UIB.Label(content, "", 26, UIB.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIB.Size(label.gameObject, -1, 70);
                System.Action update = () => label.text = "Working on it... " + Mathf.CeilToInt((float)(room.readyAt - GameState.NowD)) + "s";
                update();
                AddTicker(update);
                return;
            }

            // Output summary
            List<string> lines = new List<string>();
            float eff = Simulation.Efficiency(room);
            if (!string.IsNullOrEmpty(def.produces))
            {
                lines.Add("Produces " + SliceConfig.ResourceName(def.produces) + ": " + Fmt.Rate(def.perMinute * eff));
            }

            foreach (CostDef consume in def.consumes)
            {
                lines.Add("Uses " + SliceConfig.ResourceName(consume.res) + ": " + consume.amount + "/min");
            }

            if (def.housing > 0)
            {
                lines.Add("Houses " + def.housing + " colonists");
            }

            if (def.workers > 0)
            {
                lines.Add("Efficiency: " + Mathf.RoundToInt(eff * 100) + "%");
            }

            Text summary = UIB.Label(content, string.Join("\n", lines.ToArray()), 22, UIB.Ink, TextAnchor.MiddleLeft);
            UIB.Size(summary.gameObject, -1, 30 + lines.Count * 30);

            // Specialists
            List<SpecialistState> workers = Simulation.Workers(room.uid);
            Text header = UIB.Label(content, "Specialists (" + workers.Count + "/" + Mathf.Max(1, def.workers) + ")", 26, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Size(header.gameObject, -1, 44);
            foreach (SpecialistState specialist in workers)
            {
                SpecialistState worker = specialist;
                SpecialistDef sd = SliceConfig.Specialist(specialist.id);
                Button button;
                RectTransform row = Row(content, Fmt.LookColor(specialist.id), sd.name, "", out button, "Remove", UIB.Red, () => Simulation.Assign(worker, null), 88);
                Text sub = RowSubtitle(row);
                System.Action update = () => sub.text = sd.role + "  |  Stamina " + Mathf.RoundToInt(worker.stamina) + "%" + (sd.skill == def.skill ? "  |  Skill match +25%" : "");
                update();
                AddTicker(update);
            }
            if (workers.Count < Mathf.Max(1, def.workers) && def.workers > 0)
            {
                Button add = UIB.Button(content, "+ Assign a specialist", UIB.Blue, () => GameDialogManager.Instance.ShowDialog<SpecialistPickerDialog>(room.uid), 24);
                UIB.Size(add.gameObject, -1, 64);
            }

            if (def.id == "command")
            {
                Button exp = UIB.Button(content, "Expeditions", UIB.Green, () => GameDialogManager.Instance.ShowDialog<ExpeditionDialog>(), 26);
                UIB.Size(exp.gameObject, -1, 70);
                Button mem = UIB.Button(content, "Colony Memory", UIB.Blue, () => GameDialogManager.Instance.ShowDialog<MemoryDialog>(), 26);
                UIB.Size(mem.gameObject, -1, 70);
            }
            else
            {
                string up = Simulation.UpgradeCost(room).ToString();
                Button upgrade = UIB.Button(content, room.level >= 3 ? "Maximum level" : "Upgrade (" + up + " Materials): +25% output", room.level >= 3 ? UIB.Grey : UIB.Green, () =>
                {
                    string error = Simulation.Upgrade(room);
                    Fail(error);
                    if (error == null)
                    {
                        GameAudio.Play(GameAudio.Sfx.Build);
                        Toast.Show(def.name + " upgraded.");
                    }
                }, 24);
                UIB.Size(upgrade.gameObject, -1, 64);
            }
        }
    }

    /// <summary>Data = room uid.</summary>
    public class SpecialistPickerDialog : GameDialog
    {
        protected override string Title { get { return "Assign a Specialist"; } }

        protected override void Refresh()
        {
            ClearBody();
            int uid = Data is int ? (int)Data : 0;
            RoomState room = GameState.Room(uid);
            RoomDef def = room != null ? SliceConfig.Room(room.defId) : null;
            ScrollRect scroll;
            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Stretch((RectTransform)scroll.transform);

            int shown = 0;
            foreach (SpecialistState specialist in GameState.Data.specialists)
            {
                if (room != null && specialist.roomUid == room.uid)
                {
                    continue;
                }

                SpecialistState spec = specialist;
                SpecialistDef sd = SliceConfig.Specialist(specialist.id);
                bool injured = Simulation.IsInjured(specialist);
                RoomState current = specialist.roomUid != 0 ? GameState.Room(specialist.roomUid) : null;
                string where = injured ? "Injured" : (current == null ? "Unassigned" : "In " + SliceConfig.Room(current.defId).name);
                string match = def != null && sd.skill == def.skill ? "  |  Skill match +25%" : "";
                Button button;
                Row(content, Fmt.LookColor(specialist.id), sd.name, sd.role + " (" + sd.traitText + ")\nStamina " + Mathf.RoundToInt(specialist.stamina) + "%  |  " + where + match,
                    out button, "Assign", injured ? UIB.Grey : UIB.Green, () =>
                    {
                        string error = Simulation.Assign(spec, room);
                        if (error != null)
                        {
                            Fail(error);
                            return;
                        }
                        OnCloseDialog();
                    }, 104);
                button.interactable = !injured;
                shown++;
            }
            if (shown == 0)
            {
                Text none = UIB.Label(content, "Everyone is already here.", 26, UIB.Grey);
                UIB.Size(none.gameObject, -1, 120);
            }
        }
    }

    public class SpecialistsDialog : GameDialog
    {
        protected override string Title { get { return "Specialists"; } }

        protected override void Refresh()
        {
            ClearBody();
            ScrollRect scroll;
            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Stretch((RectTransform)scroll.transform);
            foreach (SpecialistState specialist in GameState.Data.specialists)
            {
                SpecialistState spec = specialist;
                SpecialistDef sd = SliceConfig.Specialist(specialist.id);
                Button button;
                RectTransform row = Row(content, Fmt.LookColor(specialist.id), sd.name + "  -  " + sd.role, "", out button, "Unassign", UIB.Grey, () => Simulation.Assign(spec, null), 108);
                Text sub = RowSubtitle(row);
                System.Action update = () =>
                {
                    RoomState roomState = spec.roomUid != 0 ? GameState.Room(spec.roomUid) : null;
                    string where = Simulation.IsInjured(spec) ? "Injured, recovers in " + UIB.Duration((long)(spec.injuredUntil - GameState.NowD)) :
                        (GameState.Data.expedition.status == "travelling" && GameState.Data.expedition.team.Contains(spec.id) ? "On expedition" :
                        (roomState == null ? "Unassigned" : SliceConfig.Room(roomState.defId).name));
                    sub.text = "Trait: " + sd.trait + " (" + sd.traitText + ")\nStamina " + Mathf.RoundToInt(spec.stamina) + "%  |  " + where;
                };
                update();
                AddTicker(update);
            }
        }
    }

    public class ExpeditionDialog : GameDialog
    {
        private readonly HashSet<string> team = new HashSet<string> { "elena" };

        protected override string Title { get { return "Expeditions"; } }
        protected override Vector2 PanelSize { get { return new Vector2(940, 760); } }

        protected override void Refresh()
        {
            ClearBody();
            RectTransform col = UIB.NewRect(Body, "Column");
            UIB.Stretch(col);
            UIB.VGroup(col.gameObject, 12, 6);

            Text info = UIB.Label(col, "An abandoned research facility lies half a kilometre from the colony. What the team finds, and what they choose to take, will echo through the colony's future.", 22, UIB.Ink, TextAnchor.UpperLeft);
            UIB.Size(info.gameObject, -1, 100);

            if (Expedition.IsTravelling)
            {
                Text label = UIB.Label(col, "", 28, UIB.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UIB.Size(label.gameObject, -1, 90);
                System.Action update = () => label.text = "The team is travelling... " + UIB.Duration((long)Mathf.Ceil((float)Expedition.SecondsLeft)) + " left";
                update();
                AddTicker(update);
                return;
            }

            string block = Expedition.CanLaunch();
            Text teamHeader = UIB.Label(col, "Team (Elena leads)", 25, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Size(teamHeader.gameObject, -1, 40);

            foreach (SpecialistState specialist in GameState.Data.specialists)
            {
                SpecialistState spec = specialist;
                SpecialistDef sd = SliceConfig.Specialist(specialist.id);
                bool lead = specialist.id == "elena";
                bool fit = !Simulation.IsInjured(specialist) && specialist.stamina >= 30f;
                bool on = team.Contains(specialist.id);
                Button button;
                Row(col, Fmt.LookColor(specialist.id), sd.name, sd.role + "  |  Stamina " + Mathf.RoundToInt(specialist.stamina) + "%" + (fit ? "" : "  |  not fit"), out button,
                    lead ? "Leader" : (on ? "In team" : "Add"), on ? UIB.Green : UIB.Blue, () =>
                    {
                        if (lead)
                        {
                            return;
                        }

                        if (team.Contains(spec.id))
                        {
                            team.Remove(spec.id);
                        }
                        else
                        {
                            team.Add(spec.id);
                        }

                        Refresh();
                    }, 76);
                button.interactable = fit && !lead;
            }

            Button go = UIB.Button(col, block == null ? "Launch expedition (-25 stamina each, 2 min)" : block, block == null ? UIB.Green : UIB.Grey, () =>
            {
                string error = Expedition.Launch(new List<string>(team));
                if (error != null)
                {
                    Fail(error);
                    return;
                }
                GameAudio.Play(GameAudio.Sfx.Success);
                Toast.Show("The expedition has left the colony.");
                OnCloseDialog();
            }, 24);
            UIB.Size(go.gameObject, -1, 76);
            go.interactable = block == null;
        }
    }

    public class StatusDialog : GameDialog
    {
        protected override string Title { get { return "Colony Status"; } }

        protected override void Refresh()
        {
            ClearBody();
            ScrollRect scroll;
            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Stretch((RectTransform)scroll.transform);

            Text head = UIB.Label(content, "", 26, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Size(head.gameObject, -1, 50);
            System.Action update = () => head.text = "Stability " + Mathf.RoundToInt(Simulation.Stability) + "%   |   Population " + Simulation.Population + "   |   " + GameState.ColonyClock(GameState.NowD);
            update();
            AddTicker(update);

            foreach (string res in new[] { Res.Energy, Res.Food, Res.Water, Res.Materials })
            {
                string resourceKey = res;
                Text line = UIB.Label(content, "", 23, UIB.Ink, TextAnchor.MiddleLeft);
                UIB.Size(line.gameObject, -1, 38);
                System.Action refreshLine = () => line.text = SliceConfig.ResourceName(resourceKey) + ":  " + Mathf.RoundToInt(GameState.Get(resourceKey)) + " / " + GameState.Cap(resourceKey) + "   (" + Fmt.Rate(Simulation.Rates[resourceKey]) + ")";
                refreshLine();
                AddTicker(refreshLine);
            }
            Text rare = UIB.Label(content, "Rare parts: " + Mathf.RoundToInt(GameState.Data.rare), 23, UIB.Ink, TextAnchor.MiddleLeft);
            UIB.Size(rare.gameObject, -1, 38);

            Text modsHeader = UIB.Label(content, "Active effects", 26, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Size(modsHeader.gameObject, -1, 46);
            int shown = 0;
            foreach (ModState modState in GameState.Data.mods)
            {
                if (string.IsNullOrEmpty(modState.label))
                {
                    continue;
                }

                ModState mod = modState;
                Text line = UIB.Label(content, "", 21, UIB.Ink, TextAnchor.MiddleLeft);
                UIB.Size(line.gameObject, -1, 56);
                System.Action refreshLine = () => line.text = mod.label + ":  " + Describe(mod) + (mod.expiresAt > 0 ? "   (" + UIB.Duration((long)(mod.expiresAt - GameState.NowD)) + " left)" : "   (permanent)");
                refreshLine();
                AddTicker(refreshLine);
                shown++;
            }
            if (shown == 0)
            {
                Text none = UIB.Label(content, "None", 21, UIB.Grey, TextAnchor.MiddleLeft);
                UIB.Size(none.gameObject, -1, 36);
            }
        }

        private static string Describe(ModState modState)
        {
            if (modState.key.StartsWith("flat:"))
            {
                return (modState.amount >= 0 ? "+" : "") + modState.amount + " " + SliceConfig.ResourceName(modState.key.Substring(5)) + "/min";
            }

            if (modState.key == "stab")
            {
                return "Stability +" + modState.amount;
            }

            string kind = modState.key.StartsWith("prod:") ? "output" : "usage";
            string what = modState.key.Substring(5);
            string target = what == "all" ? "all" : SliceConfig.ResourceName(what);
            return (modState.amount >= 0 ? "+" : "") + Mathf.RoundToInt(modState.amount * 100) + "% " + target + " " + kind;
        }
    }

    public class SettingsDialog : GameDialog
    {
        protected override string Title { get { return "Settings"; } }
        protected override Vector2 PanelSize { get { return new Vector2(800, 780); } }

        protected override void Refresh()
        {
            ClearBody();
            RectTransform column = UIB.NewRect(Body, "Column");
            UIB.Stretch(column);
            UIB.VGroup(column.gameObject, 12, 6);

            Button sfx = UIB.Button(column, "Sound effects: " + (GameState.Data.sfxOn ? "ON" : "OFF"), GameState.Data.sfxOn ? UIB.Green : UIB.Grey,
                () =>
                {
                    GameState.Data.sfxOn = !GameState.Data.sfxOn;
                    GameState.RaiseChanged();
                }, 25);
            UIB.Size(sfx.gameObject, -1, 66);
            Button music = UIB.Button(column, "Music: " + (GameState.Data.musicOn ? "ON" : "OFF"), GameState.Data.musicOn ? UIB.Green : UIB.Grey,
                () =>
                {
                    GameState.Data.musicOn = !GameState.Data.musicOn;
                    GameAudio.ApplySettings();
                    GameState.RaiseChanged();
                }, 25);
            UIB.Size(music.gameObject, -1, 66);
            Button save = UIB.Button(column, "Save now", UIB.Blue, () =>
            {
                GameState.Save();
                Toast.Show("Saved.");
            }, 25);
            UIB.Size(save.gameObject, -1, 66);

            Text dbg = UIB.Label(column, "Playtest tools", 22, UIB.Grey, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Size(dbg.gameObject, -1, 36);
            Button ff = UIB.Button(column, "Fast-forward 5 minutes", UIB.Gold, () =>
            {
                GameRoot.Instance.Skip(300);
                Toast.Show("Skipped 5 minutes.");
            }, 24);
            UIB.Size(ff.gameObject, -1, 62);
            Button away = UIB.Button(column, "Simulate leaving for 2 hours", UIB.Gold, () =>
            {
                OnCloseDialog();
                GameRoot.Instance.SimulateAway(7200);
            }, 24);
            UIB.Size(away.gameObject, -1, 62);
            Button restart = UIB.Button(column, "Restart the run", UIB.Red, () =>
                Alerts.Confirm("Restart the run?", "Your colony and its memories will be replaced by a new run.", () =>
                {
                    OnCloseDialog();
                    GameRoot.Instance.RestartRun();
                }, "Restart", "Cancel"), 24);
            UIB.Size(restart.gameObject, -1, 62);
        }
    }

    /// <summary>End of the scenario: what you decided and what came back. Offers a different-decision restart.</summary>
    public class RunSummaryDialog : GameDialog
    {
        protected override string Title { get { return "Your Colony's Story"; } }
        protected override Vector2 PanelSize { get { return new Vector2(1060, 800); } }
        protected override bool CloseOnDimTap { get { return false; } }

        protected override void Refresh()
        {
            ClearBody();
            ScrollRect scroll;
            RectTransform content = UIB.ScrollView(Body, out scroll);
            UIB.Anchor((RectTransform)scroll.transform, 0, 0, 1, 1, 0, 100, 0, 0);

            Text intro = UIB.Label(content, "The colony remembers. Here is what you did, and what came back.", 25, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            UIB.Size(intro.gameObject, -1, 60);

            List<MemoryEntry> entries = new List<MemoryEntry>(GameState.Data.memory);
            entries.Sort((left, right) => left.at.CompareTo(right.at));
            foreach (MemoryEntry memoryEntry in entries)
            {
                MemoryEntry entry = memoryEntry;
                MemoryEntry cause = memoryEntry.causeId != 0 ? GameState.Memory(memoryEntry.causeId) : null;
                Image card = UIB.Box(content, UIB.Card, "Entry");
                UIB.Size(card.gameObject, -1, cause != null ? 130 : 108);
                UIB.VGroup(card.gameObject, 2, 10).childAlignment = TextAnchor.MiddleLeft;
                UIB.Label(card.transform, GameState.ColonyClock(memoryEntry.at) + "  |  " + (memoryEntry.kind == "callback" ? "Consequence" : "Decision"), 17, UIB.Grey, TextAnchor.MiddleLeft, FontStyle.Bold);
                UIB.Label(card.transform, memoryEntry.title, 24, UIB.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (!string.IsNullOrEmpty(memoryEntry.effectText))
                {
                    UIB.Label(card.transform, memoryEntry.effectText, 18, new Color(0.5f, 0.35f, 0.1f), TextAnchor.MiddleLeft);
                }

                if (cause != null)
                {
                    UIB.Label(card.transform, "Because of: " + cause.title, 18, UIB.Blue, TextAnchor.MiddleLeft, FontStyle.Bold);
                }

                _ = entry;
            }

            RectTransform row = UIB.NewRect(Body, "Buttons");
            UIB.Anchor(row, 0, 0, 1, 0, 0, 10, 0, -84);
            UIB.HGroup(row.gameObject, 16, 0, true, true);
            UIB.Button(row, "Try a different decision", UIB.Gold, () =>
            {
                OnCloseDialog();
                GameRoot.Instance.RestartRun(true);
            }, 25);
            UIB.Button(row, "Keep playing", UIB.Green, () => OnCloseDialog(), 25);
        }
    }
}
