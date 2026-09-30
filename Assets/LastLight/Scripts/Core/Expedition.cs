using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    /// <summary>Send a team to the abandoned facility. Travel is a short timer; the interesting part is the decision on arrival.</summary>
    public static class Expedition
    {
        public const float TravelSeconds = 120f;
        public const float StaminaCost = 25f;

        public static bool IsTravelling { get { return GameState.Data.expedition.status == "travelling"; } }

        public static double SecondsLeft
        {
            get
            {
                ExpeditionState e = GameState.Data.expedition;
                return IsTravelling ? Mathf.Max(0f, (float)(e.startAt + e.duration - GameState.NowD)) : 0;
            }
        }

        public static string CanLaunch()
        {
            if (!GameState.HasFlag("expedition_unlocked")) return "Expeditions unlock after the reactor decision.";
            if (IsTravelling) return "A team is already out.";
            if (DecisionEngine.Pending("facility_visit") != null || DecisionEngine.Pending("facility_revisit") != null) return "Resolve the current expedition decision first.";
            if (GameState.Record("facility_revisit") != null) return "The facility has nothing more to give.";
            SpecialistState elena = GameState.Specialist("elena");
            if (Simulation.IsInjured(elena)) return "Elena is injured.";
            if (elena.stamina < 30f) return "Elena is too tired to lead a team.";
            return null;
        }

        public static string Launch(List<string> team)
        {
            string error = CanLaunch();
            if (error != null) return error;
            if (!team.Contains("elena")) team.Insert(0, "elena");
            foreach (string id in team)
            {
                SpecialistState s = GameState.Specialist(id);
                if (s == null || Simulation.IsInjured(s) || s.stamina < 30f) return SliceConfig.Specialist(id).name + " is not fit for the trip.";
            }
            ExpeditionState e = GameState.Data.expedition;
            e.status = "travelling";
            e.startAt = GameState.NowD;
            e.duration = TravelSeconds;
            e.team = new List<string>(team);
            e.trips++;
            foreach (string id in team)
            {
                SpecialistState s = GameState.Specialist(id);
                s.stamina = Mathf.Max(0f, s.stamina - StaminaCost);
                s.roomUid = 0;
            }
            Telemetry.Log("expedition_launch", string.Join(",", team.ToArray()));
            GameState.RaiseChanged();
            return null;
        }

        public static void Tick()
        {
            ExpeditionState e = GameState.Data.expedition;
            if (e.status != "travelling") return;
            if (GameState.NowD < e.startAt + e.duration) return;
            e.status = "none";
            GameState.SetFlag("expedition_arrived", 1);
            Telemetry.Log("expedition_arrived", "");
            DecisionEngine.Evaluate();
        }
    }
}
