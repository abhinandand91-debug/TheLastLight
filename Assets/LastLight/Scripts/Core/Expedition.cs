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
                ExpeditionState expeditionState = GameState.Data.expedition;
                return IsTravelling ? Mathf.Max(0f, (float)(expeditionState.startAt + expeditionState.duration - GameState.NowD)) : 0;
            }
        }

        public static string CanLaunch()
        {
            if (!GameState.HasFlag("expedition_unlocked"))
            {
                return "Expeditions unlock after the reactor decision.";
            }

            if (IsTravelling)
            {
                return "A team is already out.";
            }

            if (DecisionEngine.Pending("facility_visit") != null || DecisionEngine.Pending("facility_revisit") != null)
            {
                return "Resolve the current expedition decision first.";
            }

            if (GameState.Record("facility_revisit") != null)
            {
                return "The facility has nothing more to give.";
            }

            SpecialistState elena = GameState.Specialist("elena");
            if (Simulation.IsInjured(elena))
            {
                return "Elena is injured.";
            }

            if (elena.stamina < 30f)
            {
                return "Elena is too tired to lead a team.";
            }

            return null;
        }

        public static string Launch(List<string> team)
        {
            string error = CanLaunch();
            if (error != null)
            {
                return error;
            }

            if (!team.Contains("elena"))
            {
                team.Insert(0, "elena");
            }

            foreach (string id in team)
            {
                SpecialistState specialistState = GameState.Specialist(id);
                if (specialistState == null || Simulation.IsInjured(specialistState) || specialistState.stamina < 30f)
                {
                    return SliceConfig.Specialist(id).name + " is not fit for the trip.";
                }
            }
            ExpeditionState expeditionState = GameState.Data.expedition;
            expeditionState.status = "travelling";
            expeditionState.startAt = GameState.NowD;
            expeditionState.duration = TravelSeconds;
            expeditionState.team = new List<string>(team);
            expeditionState.trips++;
            foreach (string id in team)
            {
                SpecialistState specialistState = GameState.Specialist(id);
                specialistState.stamina = Mathf.Max(0f, specialistState.stamina - StaminaCost);
                specialistState.roomUid = 0;
            }
            Telemetry.Log("expedition_launch", string.Join(",", team.ToArray()));
            GameState.RaiseChanged();
            return null;
        }

        public static void Tick()
        {
            ExpeditionState expeditionState = GameState.Data.expedition;
            if (expeditionState.status != "travelling")
            {
                return;
            }

            if (GameState.NowD < expeditionState.startAt + expeditionState.duration)
            {
                return;
            }

            expeditionState.status = "none";
            GameState.SetFlag("expedition_arrived", 1);
            Telemetry.Log("expedition_arrived", "");
            DecisionEngine.Evaluate();
        }
    }
}
