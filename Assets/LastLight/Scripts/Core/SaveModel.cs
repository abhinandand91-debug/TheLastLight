using System;
using System.Collections.Generic;

namespace LastLight
{
    [Serializable]
    public class RoomState
    {
        public int uid, floor, col, level = 1;
        public string defId;
        /// <summary>Real-clock seconds when construction finishes (0 = built).</summary>
        public double readyAt;
        public bool autoAssigned;
    }

    [Serializable]
    public class SpecialistState
    {
        public string id;
        public float stamina = 100f;
        public int roomUid;
        /// <summary>Real-clock seconds until an injury heals (0 = healthy).</summary>
        public double injuredUntil;
    }

    [Serializable]
    public class FlagState
    {
        public string name;
        public int value;
        public double setAt;
        /// <summary>Colony Memory entry that caused this flag (0 = none).</summary>
        public int memoryId;
    }

    [Serializable]
    public class ModState
    {
        /// <summary>prod:&lt;res|all&gt; and cons:&lt;res|all&gt; are multiplier deltas; flat:&lt;res&gt; is +/- per minute; stab adds stability points.</summary>
        public string key, label, endFlag;
        public float amount;
        /// <summary>Real-clock expiry, 0 = permanent.</summary>
        public double expiresAt;
        public int memoryId;
    }

    [Serializable]
    public class MemoryEntry
    {
        public int id;
        /// <summary>decision | callback</summary>
        public string kind;
        public string decisionId, optionId, title, text, effectText;
        public double at;
        public int causeId;
        /// <summary>active | resolved | permanent</summary>
        public string state = "active";
        public bool awayEligible;
    }

    [Serializable]
    public class PendingEvent
    {
        public string decisionId;
        public double eligibleAt;
        public int memoryId;
        public bool shown;
        public double shownAt;
    }

    [Serializable]
    public class DecisionRecord
    {
        public string decisionId, optionId, state;
        public double at;
    }

    [Serializable]
    public class ExpeditionState
    {
        /// <summary>none | travelling</summary>
        public string status = "none";
        public double startAt, duration;
        public List<string> team = new List<string>();
        public int trips;
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int runNumber = 1;
        public double runStartAt, lastSaveAt;
        public float energy, food, water, materials, rare;
        public int nextId = 1;
        public bool sfxOn = true, musicOn = true, introSeen, runComplete, summaryShown;
        public string firstRunReactorChoice = "", thisRunReactorChoice = "";

        public List<RoomState> rooms = new List<RoomState>();
        public List<SpecialistState> specialists = new List<SpecialistState>();
        public List<FlagState> flags = new List<FlagState>();
        public List<ModState> mods = new List<ModState>();
        public List<MemoryEntry> memory = new List<MemoryEntry>();
        public List<PendingEvent> pending = new List<PendingEvent>();
        public List<DecisionRecord> records = new List<DecisionRecord>();
        public ExpeditionState expedition = new ExpeditionState();
    }
}
