using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace LastLight
{
    /// <summary>Owns the save data: clock, resources, flags, memory and persistence. Fully local.</summary>
    public static class GameState
    {
        public static SaveData Data { get; private set; }

        public static event Action Changed;
        /// <summary>A memory entry was added or changed (id).</summary>
        public static event Action<int> MemoryChanged;

        /// <summary>Added to the clock. Lets tests, playtests and the debug menu skip time.</summary>
        public static double TimeOffset;
        public static string SavePathOverride;

        private static string SavePath
        {
            get { return SavePathOverride ?? Path.Combine(Application.persistentDataPath, "lastlight_save.json"); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Data = null;
            Changed = null;
            MemoryChanged = null;
            TimeOffset = 0;
            SavePathOverride = null;
        }

        // ------------------------------------------------------------------ clock

        public static double NowD
        {
            get { return (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds + TimeOffset; }
        }

        public static double RunSeconds { get { return Data == null ? 0 : NowD - Data.runStartAt; } }

        /// <summary>Colony time: one real second is one colony minute; the colony wakes at 06:00 on day 1.</summary>
        public static string ColonyClock(double realSeconds)
        {
            double minutes = Math.Max(0, realSeconds - Data.runStartAt) + 360;
            int day = 1 + (int)(minutes / 1440);
            int inDay = (int)(minutes % 1440);
            return "Day " + day + " " + (inDay / 60).ToString("00") + ":" + (inDay % 60).ToString("00");
        }

        // ------------------------------------------------------------------ lifecycle

        public static bool HasSave { get { return File.Exists(SavePath); } }

        public static void LoadOrCreate()
        {
            SaveData loaded = null;
            try
            {
                if (File.Exists(SavePath))
                {
                    loaded = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Save unreadable, starting a new run: " + exception.Message);
            }

            if (loaded != null && loaded.version == 1 && loaded.specialists != null && loaded.specialists.Count > 0)
            {
                Data = loaded;
            }
            else
            {
                NewRun(true);
            }

            RaiseChanged();
        }

        /// <summary>Starts a new run. Keeps the run counter and the first run's reactor choice for the replay measurement.</summary>
        public static void NewRun(bool firstEver)
        {
            SliceConfig.Load();
            SliceData sliceData = SliceConfig.Data;
            int runNumber = firstEver || Data == null ? 1 : Data.runNumber + 1;
            string firstChoice = firstEver || Data == null ? "" : (Data.runNumber == 1 ? Data.thisRunReactorChoice : Data.firstRunReactorChoice);
            bool sfx = Data == null || Data.sfxOn, music = Data == null || Data.musicOn;

            Data = new SaveData
            {
                runNumber = runNumber,
                runStartAt = NowD,
                lastSaveAt = NowD,
                energy = sliceData.startEnergy, food = sliceData.startFood, water = sliceData.startWater, materials = sliceData.startMaterials,
                firstRunReactorChoice = firstChoice,
                sfxOn = sfx, musicOn = music
            };
            foreach (SpecialistDef specialist in sliceData.specialists)
            {
                Data.specialists.Add(new SpecialistState { id = specialist.id, stamina = 100f });
            }

            Data.rooms.Add(new RoomState { uid = NextId(), defId = "command", floor = 0, col = 0, level = 1 });
            Telemetry.Log("run_start", "run=" + runNumber);
        }

        public static void Save()
        {
            if (Data == null)
            {
                return;
            }

            try
            {
                Data.lastSaveAt = NowD;
                string tmp = SavePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data));
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                }

                File.Move(tmp, SavePath);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not save: " + exception.Message);
            }
        }

        public static void DeleteSave()
        {
            try
            {
                if (File.Exists(SavePath))
                {
                    File.Delete(SavePath);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning(exception.Message);
            }
        }

        public static void RaiseChanged()
        {
            if (Changed != null)
            {
                Changed();
            }
        }
        public static void RaiseMemoryChanged(int id)
        {
            if (MemoryChanged != null)
            {
                MemoryChanged(id);
            }

            RaiseChanged();
        }
        public static int NextId()
        {
            return Data.nextId++;
        }

        // ------------------------------------------------------------------ resources

        public static float Get(string res)
        {
            switch (res)
            {
                case Res.Energy:
                    return Data.energy;
                case Res.Food:
                    return Data.food;
                case Res.Water:
                    return Data.water;
                case Res.Materials:
                    return Data.materials;
                case Res.Rare:
                    return Data.rare;
            }
            return 0f;
        }

        public static void Set(string res, float value)
        {
            value = Mathf.Clamp(value, 0f, Cap(res));
            switch (res)
            {
                case Res.Energy:
                    Data.energy = value;
                    break;
                case Res.Food:
                    Data.food = value;
                    break;
                case Res.Water:
                    Data.water = value;
                    break;
                case Res.Materials:
                    Data.materials = value;
                    break;
                case Res.Rare:
                    Data.rare = value;
                    break;
            }
        }

        public static float Cap(string res)
        {
            if (res == Res.Rare)
            {
                return 99f;
            }

            return res == Res.Materials ? 500f : SliceConfig.Data.resourceCap;
        }

        public static void Add(string res, float delta)
        {
            Set(res, Get(res) + delta);
        }

        public static float Ratio(string res)
        {
            return Get(res) / Cap(res);
        }

        public static bool CanAfford(List<CostDef> costs)
        {
            foreach (CostDef cost in costs)
            {
                if (Get(cost.res) + 0.001f < cost.amount)
                {
                    return false;
                }
            }

            return true;
        }

        public static bool Pay(List<CostDef> costs)
        {
            if (!CanAfford(costs))
            {
                return false;
            }

            foreach (CostDef cost in costs)
            {
                Add(cost.res, -cost.amount);
            }

            RaiseChanged();
            return true;
        }

        // ------------------------------------------------------------------ flags

        public static FlagState Flag(string name)
        {
            foreach (FlagState flag in Data.flags)
            {
                if (flag.name == name)
                {
                    return flag;
                }
            }

            return null;
        }

        public static int FlagValue(string name)
        {
            FlagState flagState = Flag(name);
            return flagState == null ? 0 : flagState.value;
        }
        public static bool HasFlag(string name)
        {
            return FlagValue(name) > 0;
        }

        /// <summary>Seconds since the flag was set, or -1 if it is not set.</summary>
        public static double FlagAge(string name)
        {
            FlagState flagState = Flag(name);
            return flagState == null || flagState.value <= 0 ? -1 : NowD - flagState.setAt;
        }

        public static void SetFlag(string name, int value, int memoryId = 0)
        {
            FlagState flagState = Flag(name);
            if (flagState == null)
            {
                flagState = new FlagState { name = name };
                Data.flags.Add(flagState);
            }
            bool wasSet = flagState.value > 0;
            flagState.value = value;
            if (value > 0 && (!wasSet || flagState.setAt <= 0))
            {
                flagState.setAt = NowD;
                flagState.memoryId = memoryId;
            }
            RaiseChanged();
        }

        // ------------------------------------------------------------------ lookups

        public static SpecialistState Specialist(string id)
        {
            foreach (SpecialistState specialist in Data.specialists)
            {
                if (specialist.id == id)
                {
                    return specialist;
                }
            }

            return null;
        }

        public static RoomState Room(int uid)
        {
            foreach (RoomState room in Data.rooms)
            {
                if (room.uid == uid)
                {
                    return room;
                }
            }

            return null;
        }

        public static RoomState RoomAt(int floor, int col)
        {
            foreach (RoomState room in Data.rooms)
            {
                if (room.floor == floor && room.col == col)
                {
                    return room;
                }
            }

            return null;
        }

        public static RoomState FirstRoomOf(string defId)
        {
            foreach (RoomState room in Data.rooms)
            {
                if (room.defId == defId)
                {
                    return room;
                }
            }

            return null;
        }

        public static MemoryEntry Memory(int id)
        {
            foreach (MemoryEntry memoryEntry in Data.memory)
            {
                if (memoryEntry.id == id)
                {
                    return memoryEntry;
                }
            }

            return null;
        }

        public static DecisionRecord Record(string decisionId)
        {
            foreach (DecisionRecord decisionRecord in Data.records)
            {
                if (decisionRecord.decisionId == decisionId)
                {
                    return decisionRecord;
                }
            }

            return null;
        }
    }
}
