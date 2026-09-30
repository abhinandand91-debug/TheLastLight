using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// The Colony Memory pipeline: Decision record -> persistent flag -> delayed event eligibility -> callback ->
    /// memory link -> player response. All content lives in slice.json.
    /// </summary>
    public static class DecisionEngine
    {
        /// <summary>Raised when a decision becomes pending (decision id).</summary>
        public static event Action<string> BecamePending;
        /// <summary>Raised after the player chose an option (decision id, option id).</summary>
        public static event Action<string, string> Chosen;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { BecamePending = null; Chosen = null; }

        // ------------------------------------------------------------------ eligibility

        public static bool IsKnown(string decisionId) { return GameState.Record(decisionId) != null || Pending(decisionId) != null; }

        public static PendingEvent Pending(string decisionId)
        {
            foreach (PendingEvent p in GameState.Data.pending) if (p.decisionId == decisionId) return p;
            return null;
        }

        /// <summary>Earliest real-clock time this trigger became true, or -1 if it is not true now.</summary>
        public static double EligibleSince(TriggerDef t)
        {
            double now = GameState.NowD;
            double since = GameState.Data.runStartAt;

            foreach (RequirementDef r in t.requires)
            {
                FlagState f = GameState.Flag(r.flag);
                if (f == null || f.value <= 0) return -1;
                double at = f.setAt + r.minAge;
                if (at > now) return -1;
                since = Math.Max(since, at);
            }
            foreach (string flag in t.forbids) if (GameState.HasFlag(flag)) return -1;

            double run = now - GameState.Data.runStartAt;
            if (run < t.minRunSeconds) return -1;
            since = Math.Max(since, GameState.Data.runStartAt + t.minRunSeconds);

            if (!string.IsNullOrEmpty(t.resourceBelow))
            {
                bool below = GameState.Ratio(t.resourceBelow) < t.belowRatio;
                bool fallback = t.orAfterRunSeconds > 0 && run >= t.orAfterRunSeconds;
                if (!below && !fallback) return -1;
                if (!below) since = Math.Max(since, GameState.Data.runStartAt + t.orAfterRunSeconds);
                else since = now;
            }
            return Math.Min(since, now);
        }

        /// <summary>Checks every decision and queues the ones whose trigger became true. Returns how many were queued.</summary>
        public static int Evaluate(bool awayMode = false)
        {
            int queued = 0;
            foreach (DecisionDef d in SliceConfig.Data.decisions)
            {
                if (IsKnown(d.id)) continue;
                double since = EligibleSince(d.trigger);
                if (since < 0) continue;

                PendingEvent p = new PendingEvent { decisionId = d.id, eligibleAt = since };
                if (d.kind == "callback")
                {
                    FlagState cause = GameState.Flag(d.causeFlag);
                    MemoryEntry m = new MemoryEntry
                    {
                        id = GameState.NextId(), kind = "callback", decisionId = d.id,
                        title = d.title, text = d.body, at = since,
                        causeId = cause != null ? cause.memoryId : 0, state = "active",
                        awayEligible = awayMode
                    };
                    GameState.Data.memory.Add(m);
                    p.memoryId = m.id;
                    GameState.RaiseMemoryChanged(m.id);
                }
                foreach (string flag in d.trigger.consumeFlags) GameState.SetFlag(flag, 0);
                GameState.Data.pending.Add(p);
                queued++;
                Telemetry.Log(d.kind == "callback" ? "callback_eligible" : "decision_eligible", d.id);
                if (BecamePending != null) BecamePending(d.id);
            }
            return queued;
        }

        public static PendingEvent NextPending()
        {
            PendingEvent best = null;
            foreach (PendingEvent p in GameState.Data.pending) if (best == null || p.eligibleAt < best.eligibleAt) best = p;
            return best;
        }

        // ------------------------------------------------------------------ options

        public static bool IsVisible(OptionDef o)
        {
            if (!string.IsNullOrEmpty(o.requiresFlag) && !GameState.HasFlag(o.requiresFlag)) return false;
            if (!string.IsNullOrEmpty(o.forbidsFlag) && GameState.HasFlag(o.forbidsFlag)) return false;
            return true;
        }

        public static List<OptionDef> VisibleOptions(DecisionDef d)
        {
            List<OptionDef> list = new List<OptionDef>();
            foreach (OptionDef o in d.options) if (IsVisible(o)) list.Add(o);
            return list;
        }

        /// <summary>Human readable summary of the guaranteed effects, for the option cards.</summary>
        public static string Preview(OptionDef o)
        {
            List<string> parts = new List<string>();
            foreach (CostDef c in o.cost) parts.Add("Cost " + c.amount + " " + SliceConfig.ResourceName(c.res));
            return string.Join("  |  ", parts.ToArray());
        }

        public static string CostFailure(OptionDef o)
        {
            foreach (CostDef c in o.cost)
                if (GameState.Get(c.res) + 0.001f < c.amount) return "Needs " + c.amount + " " + SliceConfig.ResourceName(c.res);
            return null;
        }

        // ------------------------------------------------------------------ choosing

        /// <summary>Applies an option. Returns a short list of what happened (for the result line). Null if it could not be chosen.</summary>
        public static List<string> Choose(string decisionId, string optionId)
        {
            DecisionDef d = SliceConfig.Decision(decisionId);
            PendingEvent pending = Pending(decisionId);
            if (d == null || pending == null) return null;
            OptionDef o = null;
            foreach (OptionDef candidate in d.options) if (candidate.id == optionId) o = candidate;
            if (o == null || !IsVisible(o)) return null;
            if (CostFailure(o) != null) return null;

            GameState.Pay(o.cost);

            // Memory entry: callbacks already have one, hero decisions create theirs now.
            MemoryEntry memory = pending.memoryId != 0 ? GameState.Memory(pending.memoryId) : null;
            if (memory == null)
            {
                memory = new MemoryEntry { id = GameState.NextId(), kind = "decision", decisionId = d.id, at = GameState.NowD };
                GameState.Data.memory.Add(memory);
            }
            memory.optionId = o.id;
            memory.title = string.IsNullOrEmpty(o.memoryTitle) ? d.title : o.memoryTitle;
            memory.text = string.IsNullOrEmpty(o.memoryText) ? memory.text : o.memoryText;
            if (memory.kind == "decision") memory.at = GameState.NowD;

            List<string> summary = ApplyEffects(d, o, memory);
            memory.effectText = string.Join(", ", summary.ToArray());

            bool permanent = false;
            foreach (EffectDef e in o.effects) if (e.type == "mod" && e.seconds <= 0 && string.IsNullOrEmpty(e.roll)) permanent = true;
            memory.state = permanent ? "permanent" : "resolved";

            GameState.SetFlag("done:" + d.id, 1, memory.id);
            GameState.Data.pending.Remove(pending);
            GameState.Data.records.Add(new DecisionRecord { decisionId = d.id, optionId = o.id, state = "resolved", at = GameState.NowD });

            if (d.id == "reactor_found")
            {
                GameState.Data.thisRunReactorChoice = o.id;
                if (GameState.Data.runNumber == 1) GameState.Data.firstRunReactorChoice = o.id;
            }

            Telemetry.Log("option_chosen", d.id + ":" + o.id);
            if (d.id == "reactor_found" && GameState.Data.runNumber > 1 && !string.IsNullOrEmpty(GameState.Data.firstRunReactorChoice))
                Telemetry.Log("replay_choice", "changed_from_first_run=" + (o.id != GameState.Data.firstRunReactorChoice ? "true" : "false"));

            UpdateRunComplete();
            Simulation.UpdateStability();
            GameState.RaiseMemoryChanged(memory.id);
            if (Chosen != null) Chosen(d.id, o.id);
            return summary;
        }

        private static List<string> ApplyEffects(DecisionDef d, OptionDef o, MemoryEntry memory)
        {
            List<string> summary = new List<string>();
            foreach (CostDef c in o.cost) summary.Add("-" + c.amount + " " + SliceConfig.ResourceName(c.res));

            System.Random rng = new System.Random((d.id + o.id + GameState.Data.runNumber + (int)GameState.Data.runStartAt).GetHashCode());
            Dictionary<string, bool> rolls = new Dictionary<string, bool>();
            bool elenaOnTrip = d.chain == "expedition" && GameState.Data.expedition.team.Contains("elena");

            foreach (EffectDef e in o.effects)
            {
                if (!string.IsNullOrEmpty(e.roll))
                {
                    bool hit;
                    if (!rolls.TryGetValue(e.roll, out hit)) { hit = rng.NextDouble() < e.rollChance; rolls[e.roll] = hit; }
                    if ((e.when == "hit") != hit) continue;
                }

                switch (e.type)
                {
                    case "res":
                    {
                        float amount = e.amount;
                        if (elenaOnTrip && amount > 0 && e.key != Res.Rare) amount *= 1.15f;
                        GameState.Add(e.key, amount);
                        summary.Add((amount >= 0 ? "+" : "") + Mathf.RoundToInt(amount) + " " + SliceConfig.ResourceName(e.key));
                        break;
                    }
                    case "flag":
                        GameState.SetFlag(e.key, Mathf.RoundToInt(e.amount), memory.id);
                        break;
                    case "stamina":
                    {
                        SpecialistState s = GameState.Specialist(e.key);
                        if (s != null)
                        {
                            s.stamina = Mathf.Clamp(s.stamina + e.amount, 0f, 100f);
                            summary.Add(SliceConfig.Specialist(e.key).name + " stamina " + (e.amount >= 0 ? "+" : "") + Mathf.RoundToInt(e.amount));
                        }
                        break;
                    }
                    case "injure":
                    {
                        SpecialistState s = GameState.Specialist(e.key);
                        if (s != null)
                        {
                            bool jonasInHabitat = false;
                            SpecialistState jonas = GameState.Specialist("jonas");
                            if (jonas != null && jonas.roomUid != 0) { RoomState r = GameState.Room(jonas.roomUid); jonasInHabitat = r != null && r.defId == "habitat"; }
                            s.injuredUntil = GameState.NowD + (jonasInHabitat ? 150 : 240);
                            s.stamina = 0f; s.roomUid = 0;
                            summary.Add(SliceConfig.Specialist(e.key).name + " was injured");
                        }
                        break;
                    }
                    case "mod":
                        GameState.Data.mods.Add(new ModState
                        {
                            key = e.key, amount = e.amount, label = e.label, endFlag = e.endFlag, memoryId = memory.id,
                            expiresAt = e.seconds > 0 ? GameState.NowD + e.seconds : 0
                        });
                        if (!string.IsNullOrEmpty(e.label)) summary.Add(e.label);
                        break;
                    case "removeMod":
                        GameState.Data.mods.RemoveAll(m => m.label == e.key);
                        break;
                }
            }
            return summary;
        }

        // ------------------------------------------------------------------ run completion

        private static bool AnyDone(params string[] ids)
        {
            foreach (string id in ids) if (GameState.Record(id) != null) return true;
            return false;
        }

        private static void UpdateRunComplete()
        {
            if (GameState.Data.runComplete) return;
            bool reactor = AnyDone("reactor_surge", "reactor_breakthrough", "reactor_safe");
            bool water = AnyDone("water_crisis", "food_shortfall");
            if (reactor && water)
            {
                GameState.Data.runComplete = true;
                Telemetry.Log("run_complete", "");
            }
        }

        // ------------------------------------------------------------------ memory helpers

        public static bool RecognisedCause(MemoryEntry callback)
        {
            return callback.causeId != 0 && GameState.Memory(callback.causeId) != null;
        }

        public static int UnresolvedCount()
        {
            int n = 0;
            foreach (MemoryEntry m in GameState.Data.memory) if (m.state == "active") n++;
            return n;
        }

        public static string BodyFor(DecisionDef d, PendingEvent p)
        {
            StringBuilder sb = new StringBuilder(d.body);
            MemoryEntry m = p != null && p.memoryId != 0 ? GameState.Memory(p.memoryId) : null;
            if (m != null && m.causeId != 0)
            {
                MemoryEntry cause = GameState.Memory(m.causeId);
                if (cause != null) sb.Append("\n\nCause: ").Append(cause.title).Append(" (").Append(GameState.ColonyClock(cause.at)).Append(")");
            }
            return sb.ToString();
        }
    }
}
