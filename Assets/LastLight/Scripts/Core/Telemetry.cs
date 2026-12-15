using System;
using System.IO;
using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Local-only playtest log (JSON lines). Records what testers do so the validation metrics can be measured
    /// from behaviour: decisions, Colony Memory usage, callbacks and second runs. Nothing is sent anywhere.
    /// </summary>
    public static class Telemetry
    {
        public static string PathOverride;

        private static string Path_
        {
            get { return PathOverride ?? System.IO.Path.Combine(Application.persistentDataPath, "lastlight_telemetry.jsonl"); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            PathOverride = null;
        }

        public static void Log(string evt, string detail = "")
        {
            try
            {
                double run = GameState.Data != null ? GameState.RunSeconds : 0;
                string line = "{\"t\":\"" + DateTime.UtcNow.ToString("o") + "\",\"run\":" + (GameState.Data != null ? GameState.Data.runNumber : 0) +
                              ",\"sec\":" + run.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                              ",\"event\":\"" + evt + "\",\"detail\":\"" + (detail ?? "").Replace("\"", "'") + "\"}";
                File.AppendAllText(Path_, line + "\n");
            }
            catch (Exception)
            { /* telemetry must never break the game */ }
        }
    }
}
