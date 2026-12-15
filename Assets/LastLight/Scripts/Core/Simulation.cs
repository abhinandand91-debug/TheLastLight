using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    public enum RoomStatus { Building, Idle, Working, Unstaffed }

    /// <summary>Resource production, consumption, stamina, modifiers and colony stability.</summary>
    public static class Simulation
    {
        public const float MinStaminaToWork = 10f;
        public const int PopulationBase = 5;

        /// <summary>Latest net change per minute, for the HUD.</summary>
        public static readonly Dictionary<string, float> Rates = new Dictionary<string, float>
        { { Res.Energy, 0 }, { Res.Food, 0 }, { Res.Water, 0 }, { Res.Materials, 0 } };

        public static float Stability { get; private set; } = 100f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Stability = 100f;
        }

        // ------------------------------------------------------------------ queries

        /// <summary>The ancient reactor chamber (not buildable).</summary>
        public static bool IsReserved(int floor, int col)
        {
            return floor == 1 && col == 4;
        }

        public static bool IsBuilt(RoomState roomState)
        {
            return roomState.readyAt <= GameState.NowD;
        }

        public static int BuiltCount(string defId)
        {
            int count = 0;
            foreach (RoomState room in GameState.Data.rooms)
            {
                if (room.defId == defId && IsBuilt(room))
                {
                    count++;
                }
            }

            return count;
        }

        public static int Population { get { return PopulationBase + 3 * BuiltCount("habitat"); } }

        public static bool IsInjured(SpecialistState specialistState)
        {
            return specialistState.injuredUntil > GameState.NowD;
        }

        public static List<SpecialistState> Workers(int roomUid)
        {
            List<SpecialistState> list = new List<SpecialistState>();
            foreach (SpecialistState specialist in GameState.Data.specialists)
            {
                if (specialist.roomUid == roomUid)
                {
                    list.Add(specialist);
                }
            }

            return list;
        }

        /// <summary>Sum of active modifier amounts with this key.</summary>
        public static float ModSum(string key)
        {
            float sum = 0f;
            foreach (ModState mod in GameState.Data.mods)
            {
                if (mod.key == key)
                {
                    sum += mod.amount;
                }
            }

            return sum;
        }

        private static float Mult(string kind, string res)
        {
            return Mathf.Max(0f, 1f + ModSum(kind + ":" + res) + ModSum(kind + ":all"));
        }

        public static RoomStatus StatusOf(RoomState room)
        {
            if (!IsBuilt(room))
            {
                return RoomStatus.Building;
            }

            RoomDef def = SliceConfig.Room(room.defId);
            if (def.workers == 0)
            {
                return RoomStatus.Idle;
            }

            return ActiveWorkers(room) > 0 ? RoomStatus.Working : RoomStatus.Unstaffed;
        }

        public static int ActiveWorkers(RoomState room)
        {
            int count = 0;
            foreach (SpecialistState specialistState in Workers(room.uid))
            {
                if (!IsInjured(specialistState) && specialistState.stamina >= MinStaminaToWork)
                {
                    count++;
                }
            }

            return count;
        }

        public static float Efficiency(RoomState room)
        {
            RoomDef def = SliceConfig.Room(room.defId);
            if (!IsBuilt(room))
            {
                return 0f;
            }

            int active = ActiveWorkers(room);
            if (def.workers > 0 && active == 0)
            {
                return 0f;
            }

            float eff = def.workers > 0 ? 0.6f + 0.4f * Mathf.Min(1f, active / (float)def.workers) : 1f;
            foreach (SpecialistState specialistState in Workers(room.uid))
            {
                if (IsInjured(specialistState) || specialistState.stamina < MinStaminaToWork)
                {
                    continue;
                }

                SpecialistDef sd = SliceConfig.Specialist(specialistState.id);
                if (sd.skill == def.skill)
                {
                    eff += 0.25f;
                }

                if (specialistState.id == "maya" && def.skill == "engineering")
                {
                    eff += 0.10f;
                }
            }
            eff *= 1f + 0.25f * (room.level - 1);
            return eff;
        }

        // ------------------------------------------------------------------ stepping

        /// <param name="dt">Seconds to simulate.</param>
        /// <param name="gentle">Offline catch-up: resources never fall below zero and nothing penalises the player.</param>
        public static void Step(float dt, bool gentle = false)
        {
            SaveData saveData = GameState.Data;
            double now = GameState.NowD;
            CleanModifiers(now);

            float stabMult = Stability < 40f ? 0.85f : 1f;
            bool irisLeads = false;
            RoomState command = GameState.FirstRoomOf("command");
            if (command != null)
            {
                foreach (SpecialistState specialistState in Workers(command.uid))
                {
                    if (specialistState.id == "iris" && !IsInjured(specialistState))
                    {
                        irisLeads = true;
                    }
                }
            }

            if (irisLeads)
            {
                stabMult *= 1.05f;
            }

            float[] net = new float[4]; // energy, food, water, materials
            foreach (RoomState room in saveData.rooms)
            {
                if (!IsBuilt(room))
                {
                    continue;
                }

                RoomDef def = SliceConfig.Room(room.defId);
                float eff = Efficiency(room);

                bool starved = false;
                foreach (CostDef consume in def.consumes)
                {
                    float perMin = consume.amount * Mult("cons", consume.res);
                    if (GameState.Get(consume.res) <= 0.01f && !gentle)
                    {
                        starved = true;
                    }

                    Accumulate(net, consume.res, -perMin);
                }
                if (starved)
                {
                    eff *= 0.3f;
                }

                if (!string.IsNullOrEmpty(def.produces))
                {
                    Accumulate(net, def.produces, def.perMinute * eff * stabMult * Mult("prod", def.produces));
                }
            }

            // Colonists eat and drink.
            float pop = Population;
            Accumulate(net, Res.Food, -pop * 0.7f * Mult("cons", Res.Food));
            Accumulate(net, Res.Water, -pop * 0.7f * Mult("cons", Res.Water));

            // Flat modifiers (reactor output etc.).
            Accumulate(net, Res.Energy, ModSum("flat:" + Res.Energy));
            Accumulate(net, Res.Food, ModSum("flat:" + Res.Food));
            Accumulate(net, Res.Water, ModSum("flat:" + Res.Water));
            Accumulate(net, Res.Materials, ModSum("flat:" + Res.Materials));

            string[] keys = { Res.Energy, Res.Food, Res.Water, Res.Materials };
            for (int keyIndex = 0; keyIndex < keys.Length; keyIndex++)
            {
                Rates[keys[keyIndex]] = net[keyIndex];
                float next = GameState.Get(keys[keyIndex]) + net[keyIndex] * dt / 60f;
                if (gentle)
                {
                    next = Mathf.Max(next, Mathf.Min(GameState.Get(keys[keyIndex]), 5f));
                }

                GameState.Set(keys[keyIndex], next);
            }

            StepStamina(dt);
            UpdateStability();
        }

        private static void Accumulate(float[] net, string res, float amount)
        {
            switch (res)
            {
                case Res.Energy:
                    net[0] += amount;
                    break;
                case Res.Food:
                    net[1] += amount;
                    break;
                case Res.Water:
                    net[2] += amount;
                    break;
                case Res.Materials:
                    net[3] += amount;
                    break;
            }
        }

        private static void StepStamina(float dt)
        {
            SliceData sliceData = SliceConfig.Data;
            double now = GameState.NowD;
            foreach (SpecialistState specialist in GameState.Data.specialists)
            {
                if (specialist.injuredUntil > 0 && specialist.injuredUntil <= now)
                {
                    specialist.injuredUntil = 0;
                }

                if (IsInjured(specialist))
                {
                    specialist.stamina = 0f;
                    continue;
                }

                RoomState room = specialist.roomUid != 0 ? GameState.Room(specialist.roomUid) : null;
                bool onExpedition = GameState.Data.expedition.status == "travelling" && GameState.Data.expedition.team.Contains(specialist.id);
                float delta;
                if (onExpedition)
                {
                    delta = 0f;
                }
                else if (room == null || !IsBuilt(room))
                {
                    delta = sliceData.staminaRestIdle;
                }
                else if (room.defId == "habitat")
                {
                    delta = sliceData.staminaRestHabitat;
                }
                else if (SliceConfig.Room(room.defId).workers > 0)
                {
                    delta = -sliceData.staminaDrainPerSecond;
                }
                else
                {
                    delta = sliceData.staminaRestIdle;
                }

                if (delta > 0 && specialist.id == "jonas")
                {
                    delta *= 1.15f;
                }

                if (delta > 0 && HasHealerInHabitat())
                {
                    delta *= 1.15f;
                }

                specialist.stamina = Mathf.Clamp(specialist.stamina + delta * dt, 0f, 100f);
            }
        }

        private static bool HasHealerInHabitat()
        {
            SpecialistState jonas = GameState.Specialist("jonas");
            if (jonas == null || jonas.roomUid == 0)
            {
                return false;
            }

            RoomState roomState = GameState.Room(jonas.roomUid);
            return roomState != null && roomState.defId == "habitat" && IsBuilt(roomState) && !IsInjured(jonas);
        }

        private static void CleanModifiers(double now)
        {
            List<ModState> mods = GameState.Data.mods;
            for (int index = mods.Count - 1; index >= 0; index--)
            {
                ModState mod = mods[index];
                bool expired = mod.expiresAt > 0 && mod.expiresAt <= now;
                bool ended = !string.IsNullOrEmpty(mod.endFlag) && GameState.HasFlag(mod.endFlag);
                if (expired || ended)
                {
                    mods.RemoveAt(index);
                }
            }
        }

        public static void UpdateStability()
        {
            float energyFactor = Mathf.Min(1f, GameState.Get(Res.Energy) / 60f);
            float foodFactor = Mathf.Min(1f, GameState.Get(Res.Food) / 60f);
            float width = Mathf.Min(1f, GameState.Get(Res.Water) / 60f);
            float stamina = 0f;
            foreach (SpecialistState specialist in GameState.Data.specialists)
            {
                stamina += specialist.stamina / 100f;
            }

            stamina /= Mathf.Max(1, GameState.Data.specialists.Count);

            float score = 100f * (0.3f * energyFactor + 0.2f * foodFactor + 0.2f * width + 0.15f * stamina + 0.15f);
            foreach (MemoryEntry memoryEntry in GameState.Data.memory)
            {
                if (memoryEntry.kind == "callback" && memoryEntry.state == "active")
                {
                    score -= 8f;
                }
            }

            score += ModSum("stab");
            Stability = Mathf.Clamp(score, 0f, 100f);
        }

        /// <summary>Fast, forgiving simulation for time spent away from the game.</summary>
        public static void CatchUp(double seconds)
        {
            seconds = System.Math.Min(seconds, 8 * 3600);
            const float step = 15f;
            int steps = Mathf.Min(2000, Mathf.CeilToInt((float)seconds / step));
            float dt = (float)seconds / Mathf.Max(1, steps);
            for (int stepIndex = 0; stepIndex < steps; stepIndex++)
            {
                Step(dt, true);
            }
        }

        // ------------------------------------------------------------------ actions

        public static string Build(int floor, int col, string defId, out RoomState built)
        {
            built = null;
            RoomDef def = SliceConfig.Room(defId);
            if (def == null || !def.buildable)
            {
                return "That room cannot be built.";
            }

            if (col < 0 || col >= SliceConfig.Data.columns || floor < 0 || floor >= SliceConfig.Data.floors)
            {
                return "Invalid location.";
            }

            if (IsReserved(floor, col))
            {
                return "That chamber is sealed.";
            }

            if (GameState.RoomAt(floor, col) != null)
            {
                return "That spot is taken.";
            }

            if (!GameState.CanAfford(def.cost))
            {
                return "Not enough materials.";
            }

            GameState.Pay(def.cost);
            built = new RoomState { uid = GameState.NextId(), defId = defId, floor = floor, col = col, level = 1, readyAt = GameState.NowD + def.buildSeconds };
            GameState.Data.rooms.Add(built);
            Telemetry.Log("build", defId);
            GameState.RaiseChanged();
            return null;
        }

        public static int UpgradeCost(RoomState room)
        {
            return 60 * room.level;
        }

        public static string Upgrade(RoomState room)
        {
            RoomDef def = SliceConfig.Room(room.defId);
            if (!IsBuilt(room))
            {
                return "Room is still being built.";
            }

            if (room.level >= 3)
            {
                return "Room is at maximum level.";
            }

            if (def.id == "command")
            {
                return "The Command Center cannot be upgraded in this build.";
            }

            if (GameState.Get(Res.Materials) < UpgradeCost(room))
            {
                return "Not enough materials.";
            }

            GameState.Add(Res.Materials, -UpgradeCost(room));
            room.level++;
            room.readyAt = GameState.NowD + 8;
            Telemetry.Log("upgrade", def.id);
            GameState.RaiseChanged();
            return null;
        }

        public static string Assign(SpecialistState specialistState, RoomState room)
        {
            if (room == null)
            {
                specialistState.roomUid = 0;
                GameState.RaiseChanged();
                return null;
            }
            RoomDef def = SliceConfig.Room(room.defId);
            if (!IsBuilt(room))
            {
                return "The room is still being built.";
            }

            if (specialistState.roomUid == room.uid)
            {
                return null;
            }

            if (GameState.Data.expedition.status == "travelling" && GameState.Data.expedition.team.Contains(specialistState.id))
            {
                return specialistState.id + " is away on an expedition.";
            }

            if (Workers(room.uid).Count >= Mathf.Max(1, def.workers))
            {
                return "This room is full.";
            }

            specialistState.roomUid = room.uid;
            GameState.RaiseChanged();
            return null;
        }

        /// <summary>Assigns the best free specialist to a freshly built room (skill match first).</summary>
        public static void AutoAssign(RoomState room)
        {
            RoomDef def = SliceConfig.Room(room.defId);
            if (def.workers == 0)
            {
                return;
            }

            SpecialistState best = null;
            int bestScore = -1;
            foreach (SpecialistState specialist in GameState.Data.specialists)
            {
                if (specialist.roomUid != 0 || IsInjured(specialist))
                {
                    continue;
                }

                SpecialistDef sd = SliceConfig.Specialist(specialist.id);
                int score = sd.skill == def.skill ? 2 : (sd.skill == "exploration" || sd.skill == "leadership" ? 0 : 1);
                if (score > bestScore)
                {
                    best = specialist;
                    bestScore = score;
                }
            }
            if (best != null && bestScore > 0)
            {
                Assign(best, room);
            }
        }
    }
}
