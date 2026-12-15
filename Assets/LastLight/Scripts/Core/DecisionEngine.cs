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
        private static void Reset()
        {
            BecamePending = null;
            Chosen = null;
        }

        // ------------------------------------------------------------------ eligibility

        public static bool IsKnown(string decisionId)
        {
            return GameState.Record(decisionId) != null || Pending(decisionId) != null;
        }

        public static PendingEvent Pending(string decisionId)
        {
            foreach (PendingEvent pendingEvent in GameState.Data.pending)
            {
                if (pendingEvent.decisionId == decisionId)
                {
                    return pendingEvent;
                }
            }

            return null;
        }

        /// <summary>Earliest real-clock time this trigger became true, or -1 if it is not true now.</summary>
        public static double EligibleSince(TriggerDef triggerDef)
        {
            double now = GameState.NowD;
            double since = GameState.Data.runStartAt;

            foreach (RequirementDef require in triggerDef.requires)
            {
                FlagState flagState = GameState.Flag(require.flag);
                if (flagState == null || flagState.value <= 0)
                {
                    return -1;
                }

                double at = flagState.setAt + require.minAge;
                if (at > now)
                {
                    return -1;
                }

                since = Math.Max(since, at);
            }
            foreach (string flag in triggerDef.forbids)
            {
                if (GameState.HasFlag(flag))
                {
                    return -1;
                }
            }

            double run = now - GameState.Data.runStartAt;
            if (run < triggerDef.minRunSeconds)
            {
                return -1;
            }

            since = Math.Max(since, GameState.Data.runStartAt + triggerDef.minRunSeconds);

            if (!string.IsNullOrEmpty(triggerDef.resourceBelow))
            {
                bool below = GameState.Ratio(triggerDef.resourceBelow) < triggerDef.belowRatio;
                bool fallback = triggerDef.orAfterRunSeconds > 0 && run >= triggerDef.orAfterRunSeconds;
                if (!below && !fallback)
                {
                    return -1;
                }

                if (!below)
                {
                    since = Math.Max(since, GameState.Data.runStartAt + triggerDef.orAfterRunSeconds);
                }
                else
                {
                    since = now;
                }
            }
            return Math.Min(since, now);
        }

        /// <summary>Checks every decision and queues the ones whose trigger became true. Returns how many were queued.</summary>
        public static int Evaluate(bool awayMode = false)
        {
            int queued = 0;
            foreach (DecisionDef decision in SliceConfig.Data.decisions)
            {
                if (IsKnown(decision.id))
                {
                    continue;
                }

                double since = EligibleSince(decision.trigger);
                if (since < 0)
                {
                    continue;
                }

                PendingEvent pendingEvent = new PendingEvent { decisionId = decision.id, eligibleAt = since };
                if (decision.kind == "callback")
                {
                    FlagState cause = GameState.Flag(decision.causeFlag);
                    MemoryEntry memoryEntry = new MemoryEntry
                    {
                        id = GameState.NextId(), kind = "callback", decisionId = decision.id,
                        title = decision.title, text = decision.body, at = since,
                        causeId = cause != null ? cause.memoryId : 0, state = "active",
                        awayEligible = awayMode
                    };
                    GameState.Data.memory.Add(memoryEntry);
                    pendingEvent.memoryId = memoryEntry.id;
                    GameState.RaiseMemoryChanged(memoryEntry.id);
                }
                foreach (string flag in decision.trigger.consumeFlags)
                {
                    GameState.SetFlag(flag, 0);
                }

                GameState.Data.pending.Add(pendingEvent);
                queued++;
                Telemetry.Log(decision.kind == "callback" ? "callback_eligible" : "decision_eligible", decision.id);
                if (BecamePending != null)
                {
                    BecamePending(decision.id);
                }
            }
            return queued;
        }

        public static PendingEvent NextPending()
        {
            PendingEvent best = null;
            foreach (PendingEvent pendingEvent in GameState.Data.pending)
            {
                if (best == null || pendingEvent.eligibleAt < best.eligibleAt)
                {
                    best = pendingEvent;
                }
            }

            return best;
        }

        // ------------------------------------------------------------------ options

        public static bool IsVisible(OptionDef optionDef)
        {
            if (!string.IsNullOrEmpty(optionDef.requiresFlag) && !GameState.HasFlag(optionDef.requiresFlag))
            {
                return false;
            }

            if (!string.IsNullOrEmpty(optionDef.forbidsFlag) && GameState.HasFlag(optionDef.forbidsFlag))
            {
                return false;
            }

            return true;
        }

        public static List<OptionDef> VisibleOptions(DecisionDef decisionDef)
        {
            List<OptionDef> list = new List<OptionDef>();
            foreach (OptionDef option in decisionDef.options)
            {
                if (IsVisible(option))
                {
                    list.Add(option);
                }
            }

            return list;
        }

        /// <summary>Human readable summary of the guaranteed effects, for the option cards.</summary>
        public static string Preview(OptionDef optionDef)
        {
            List<string> parts = new List<string>();
            foreach (CostDef costDef in optionDef.cost)
            {
                parts.Add("Cost " + costDef.amount + " " + SliceConfig.ResourceName(costDef.res));
            }

            return string.Join("  |  ", parts.ToArray());
        }

        public static string CostFailure(OptionDef optionDef)
        {
            foreach (CostDef costDef in optionDef.cost)
            {
                if (GameState.Get(costDef.res) + 0.001f < costDef.amount)
                {
                    return "Needs " + costDef.amount + " " + SliceConfig.ResourceName(costDef.res);
                }
            }

            return null;
        }

        // ------------------------------------------------------------------ choosing

        /// <summary>Applies an option. Returns a short list of what happened (for the result line). Null if it could not be chosen.</summary>
        public static List<string> Choose(string decisionId, string optionId)
        {
            DecisionDef decisionDef = SliceConfig.Decision(decisionId);
            PendingEvent pending = Pending(decisionId);
            if (decisionDef == null || pending == null)
            {
                return null;
            }

            OptionDef optionDef = null;
            foreach (OptionDef candidate in decisionDef.options)
            {
                if (candidate.id == optionId)
                {
                    optionDef = candidate;
                }
            }

            if (optionDef == null || !IsVisible(optionDef))
            {
                return null;
            }

            if (CostFailure(optionDef) != null)
            {
                return null;
            }

            GameState.Pay(optionDef.cost);

            // Memory entry: callbacks already have one, hero decisions create theirs now.
            MemoryEntry memory = pending.memoryId != 0 ? GameState.Memory(pending.memoryId) : null;
            if (memory == null)
            {
                memory = new MemoryEntry { id = GameState.NextId(), kind = "decision", decisionId = decisionDef.id, at = GameState.NowD };
                GameState.Data.memory.Add(memory);
            }
            memory.optionId = optionDef.id;
            memory.title = string.IsNullOrEmpty(optionDef.memoryTitle) ? decisionDef.title : optionDef.memoryTitle;
            memory.text = string.IsNullOrEmpty(optionDef.memoryText) ? memory.text : optionDef.memoryText;
            if (memory.kind == "decision")
            {
                memory.at = GameState.NowD;
            }

            List<string> summary = ApplyEffects(decisionDef, optionDef, memory);
            memory.effectText = string.Join(", ", summary.ToArray());

            bool permanent = false;
            foreach (EffectDef effect in optionDef.effects)
            {
                if (effect.type == "mod" && effect.seconds <= 0 && string.IsNullOrEmpty(effect.roll))
                {
                    permanent = true;
                }
            }

            memory.state = permanent ? "permanent" : "resolved";

            GameState.SetFlag("done:" + decisionDef.id, 1, memory.id);
            GameState.Data.pending.Remove(pending);
            GameState.Data.records.Add(new DecisionRecord { decisionId = decisionDef.id, optionId = optionDef.id, state = "resolved", at = GameState.NowD });

            if (decisionDef.id == "reactor_found")
            {
                GameState.Data.thisRunReactorChoice = optionDef.id;
                if (GameState.Data.runNumber == 1)
                {
                    GameState.Data.firstRunReactorChoice = optionDef.id;
                }
            }

            Telemetry.Log("option_chosen", decisionDef.id + ":" + optionDef.id);
            if (decisionDef.id == "reactor_found" && GameState.Data.runNumber > 1 && !string.IsNullOrEmpty(GameState.Data.firstRunReactorChoice))
            {
                Telemetry.Log("replay_choice", "changed_from_first_run=" + (optionDef.id != GameState.Data.firstRunReactorChoice ? "true" : "false"));
            }

            UpdateRunComplete();
            Simulation.UpdateStability();
            GameState.RaiseMemoryChanged(memory.id);
            if (Chosen != null)
            {
                Chosen(decisionDef.id, optionDef.id);
            }

            return summary;
        }

        private static List<string> ApplyEffects(DecisionDef decisionDef, OptionDef optionDef, MemoryEntry memory)
        {
            List<string> summary = new List<string>();
            foreach (CostDef costDef in optionDef.cost)
            {
                summary.Add("-" + costDef.amount + " " + SliceConfig.ResourceName(costDef.res));
            }

            System.Random rng = new System.Random((decisionDef.id + optionDef.id + GameState.Data.runNumber + (int)GameState.Data.runStartAt).GetHashCode());
            Dictionary<string, bool> rolls = new Dictionary<string, bool>();
            bool elenaOnTrip = decisionDef.chain == "expedition" && GameState.Data.expedition.team.Contains("elena");

            foreach (EffectDef effect in optionDef.effects)
            {
                if (!string.IsNullOrEmpty(effect.roll))
                {
                    bool hit;
                    if (!rolls.TryGetValue(effect.roll, out hit))
                    {
                        hit = rng.NextDouble() < effect.rollChance;
                        rolls[effect.roll] = hit;
                    }
                    if ((effect.when == "hit") != hit)
                    {
                        continue;
                    }
                }

                switch (effect.type)
                {
                    case "res":
                    {
                        float amount = effect.amount;
                        if (elenaOnTrip && amount > 0 && effect.key != Res.Rare)
                        {
                            amount *= 1.15f;
                        }

                        GameState.Add(effect.key, amount);
                        summary.Add((amount >= 0 ? "+" : "") + Mathf.RoundToInt(amount) + " " + SliceConfig.ResourceName(effect.key));
                        break;
                    }
                    case "flag":
                        GameState.SetFlag(effect.key, Mathf.RoundToInt(effect.amount), memory.id);
                        break;
                    case "stamina":
                    {
                        SpecialistState specialistState = GameState.Specialist(effect.key);
                        if (specialistState != null)
                        {
                            specialistState.stamina = Mathf.Clamp(specialistState.stamina + effect.amount, 0f, 100f);
                            summary.Add(SliceConfig.Specialist(effect.key).name + " stamina " + (effect.amount >= 0 ? "+" : "") + Mathf.RoundToInt(effect.amount));
                        }
                        break;
                    }
                    case "injure":
                    {
                        SpecialistState specialistState = GameState.Specialist(effect.key);
                        if (specialistState != null)
                        {
                            bool jonasInHabitat = false;
                            SpecialistState jonas = GameState.Specialist("jonas");
                            if (jonas != null && jonas.roomUid != 0)
                            {
                                RoomState roomState = GameState.Room(jonas.roomUid);
                                jonasInHabitat = roomState != null && roomState.defId == "habitat";
                            }
                            specialistState.injuredUntil = GameState.NowD + (jonasInHabitat ? 150 : 240);
                            specialistState.stamina = 0f;
                            specialistState.roomUid = 0;
                            summary.Add(SliceConfig.Specialist(effect.key).name + " was injured");
                        }
                        break;
                    }
                    case "mod":
                        GameState.Data.mods.Add(new ModState
                        {
                            key = effect.key, amount = effect.amount, label = effect.label, endFlag = effect.endFlag, memoryId = memory.id,
                            expiresAt = effect.seconds > 0 ? GameState.NowD + effect.seconds : 0
                        });
                        if (!string.IsNullOrEmpty(effect.label))
                        {
                            summary.Add(effect.label);
                        }

                        break;
                    case "removeMod":
                        GameState.Data.mods.RemoveAll(mod => mod.label == effect.key);
                        break;
                }
            }
            return summary;
        }

        // ------------------------------------------------------------------ run completion

        private static bool AnyDone(params string[] ids)
        {
            foreach (string id in ids)
            {
                if (GameState.Record(id) != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static void UpdateRunComplete()
        {
            if (GameState.Data.runComplete)
            {
                return;
            }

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
            int count = 0;
            foreach (MemoryEntry memoryEntry in GameState.Data.memory)
            {
                if (memoryEntry.state == "active")
                {
                    count++;
                }
            }

            return count;
        }

        public static string BodyFor(DecisionDef decisionDef, PendingEvent pendingEvent)
        {
            StringBuilder sb = new StringBuilder(decisionDef.body);
            MemoryEntry memoryEntry = pendingEvent != null && pendingEvent.memoryId != 0 ? GameState.Memory(pendingEvent.memoryId) : null;
            if (memoryEntry != null && memoryEntry.causeId != 0)
            {
                MemoryEntry cause = GameState.Memory(memoryEntry.causeId);
                if (cause != null)
                {
                    sb.Append("\n\nCause: ").Append(cause.title).Append(" (").Append(GameState.ColonyClock(cause.at)).Append(")");
                }
            }
            return sb.ToString();
        }
    }
}
