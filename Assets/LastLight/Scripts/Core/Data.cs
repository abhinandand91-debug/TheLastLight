using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    /// <summary>Resource ids used in configs and saves.</summary>
    public static class Res
    {
        public const string Food = "food", Water = "water", Energy = "energy", Materials = "materials", Rare = "rare";
        public static readonly string[] Visible = { Energy, Food, Water };
    }

    [Serializable]
    public class CostDef
    {
        public string res;
        public int amount;
    }

    [Serializable]
    public class RoomDef
    {
        public string id, name, color, skill, produces, description;
        public float perMinute;
        public int buildSeconds, workers, housing;
        public List<CostDef> cost = new List<CostDef>();
        public List<CostDef> consumes = new List<CostDef>();   // per minute
        public bool buildable = true;
    }

    [Serializable]
    public class SpecialistDef
    {
        public string id, name, role, skill, trait, traitText, color;
    }

    // ------------------------------------------------------------------ decisions

    [Serializable]
    public class RequirementDef
    {
        public string flag;
        public float minAge;
    }

    /// <summary>
    /// All set fields must hold. If resourceBelow is set, the resource condition can be replaced by
    /// orAfterRunSeconds (a guaranteed fallback so the scenario always progresses).
    /// </summary>
    [Serializable]
    public class TriggerDef
    {
        public List<RequirementDef> requires = new List<RequirementDef>();
        public List<string> forbids = new List<string>();
        public float minRunSeconds;
        public string resourceBelow;
        public float belowRatio;
        public float orAfterRunSeconds;
        public List<string> consumeFlags = new List<string>();
    }

    [Serializable]
    public class EffectDef
    {
        /// <summary>res | flag | stamina | mod | removeMod | injure</summary>
        public string type;
        public string key;
        public float amount;
        public float seconds;
        public string label, endFlag;
        /// <summary>Optional shared random roll: all effects with the same roll id use one roll; "when" is hit or miss.</summary>
        public string roll, when;
        public float rollChance;
    }

    [Serializable]
    public class OptionDef
    {
        public string id, label, description, risk, memoryTitle, memoryText;
        public List<CostDef> cost = new List<CostDef>();
        public List<EffectDef> effects = new List<EffectDef>();
        public string requiresFlag, forbidsFlag;
    }

    [Serializable]
    public class DecisionDef
    {
        public string id, title, body, chain, kind;
        public TriggerDef trigger = new TriggerDef();
        /// <summary>The flag whose memory entry is shown as the cause of this event (callbacks only).</summary>
        public string causeFlag;
        public List<OptionDef> options = new List<OptionDef>();
    }

    [Serializable]
    public class StoryLine { public string speaker, text; }

    [Serializable]
    public class SliceData
    {
        public List<RoomDef> rooms;
        public List<SpecialistDef> specialists;
        public List<DecisionDef> decisions;
        public List<StoryLine> intro;
        public int startEnergy, startFood, startWater, startMaterials, resourceCap;
        public int columns, floors;
        public float staminaDrainPerSecond, staminaRestHabitat, staminaRestIdle;
    }

    public static class SliceConfig
    {
        private static SliceData data;
        private static readonly Dictionary<string, RoomDef> rooms = new Dictionary<string, RoomDef>();
        private static readonly Dictionary<string, SpecialistDef> specialists = new Dictionary<string, SpecialistDef>();
        private static readonly Dictionary<string, DecisionDef> decisions = new Dictionary<string, DecisionDef>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            data = null;
        }

        public static SliceData Data
        {
            get
            {
                Load();
                return data;
            }
        }

        public static void Load()
        {
            if (data != null)
            {
                return;
            }

            TextAsset asset = Resources.Load<TextAsset>("Data/slice");
            if (asset == null)
            {
                throw new InvalidOperationException("Resources/Data/slice.json is missing.");
            }

            data = JsonUtility.FromJson<SliceData>(asset.text);
            rooms.Clear();
            specialists.Clear();
            decisions.Clear();
            foreach (RoomDef room in data.rooms)
            {
                rooms[room.id] = room;
            }

            foreach (SpecialistDef specialist in data.specialists)
            {
                specialists[specialist.id] = specialist;
            }

            foreach (DecisionDef decision in data.decisions)
            {
                decisions[decision.id] = decision;
            }
        }

        public static RoomDef Room(string id)
        {
            Load();
            RoomDef roomDef;
            return rooms.TryGetValue(id ?? "", out roomDef) ? roomDef : null;
        }
        public static SpecialistDef Specialist(string id)
        {
            Load();
            SpecialistDef specialistDef;
            return specialists.TryGetValue(id ?? "", out specialistDef) ? specialistDef : null;
        }
        public static DecisionDef Decision(string id)
        {
            Load();
            DecisionDef decisionDef;
            return decisions.TryGetValue(id ?? "", out decisionDef) ? decisionDef : null;
        }

        public static Color ParseColor(string hex)
        {
            Color color;
            return ColorUtility.TryParseHtmlString(hex, out color) ? color : Color.magenta;
        }

        public static string ResourceName(string res)
        {
            switch (res)
            {
                case Res.Energy:
                    return "Energy";
                case Res.Food:
                    return "Food";
                case Res.Water:
                    return "Water";
                case Res.Materials:
                    return "Materials";
                case Res.Rare:
                    return "Rare parts";
                default:
                    return res;
            }
        }
    }
}
