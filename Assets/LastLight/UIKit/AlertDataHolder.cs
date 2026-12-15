using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight.UIKit
{
    /// <summary>Database describing every alert of the game (animations per alert). Ids start at 1.</summary>
    [CreateAssetMenu(fileName = "AlertDataHolder", menuName = "LastLight/UIKit/Alert Data Holder")]
    public class AlertDataHolder : ScriptableObject
    {
        //--------- Unity Methods ------
        private void OnValidate()
        {
            indexed = false;
        }

        private void OnEnable()
        {
            indexed = false;
        }
        //--------- Unity Methods ------
        [Serializable]
        public class AlertInfo
        {
            public string scriptName;
            public uint id;
            public uint entryAnimation;
            public uint exitAnimation;
        }

        [SerializeField] private List<AlertInfo> database = new List<AlertInfo>();

        private readonly Dictionary<string, AlertInfo> byName = new Dictionary<string, AlertInfo>();
        private readonly Dictionary<uint, AlertInfo> byId = new Dictionary<uint, AlertInfo>();
        private bool indexed;

        public IReadOnlyList<AlertInfo> Database { get { return database; } }

        public static AlertDataHolder CreateRuntime()
        {
            AlertDataHolder holder = CreateInstance<AlertDataHolder>();
            holder.hideFlags = HideFlags.DontSave;
            return holder;
        }

        private void EnsureIndex()
        {
            if (indexed)
            {
                return;
            }

            byName.Clear();
            byId.Clear();
            foreach (AlertInfo info in database)
            {
                if (info == null || string.IsNullOrEmpty(info.scriptName))
                {
                    continue;
                }

                if (!byName.ContainsKey(info.scriptName))
                {
                    byName[info.scriptName] = info;
                }
                else
                {
                    Debug.LogWarning("AlertDataHolder: duplicate alert name '" + info.scriptName + "'", this);
                }

                if (info.id != 0 && !byId.ContainsKey(info.id))
                {
                    byId[info.id] = info;
                }
                else
                {
                    Debug.LogWarning("AlertDataHolder: invalid or duplicate id " + info.id + " for '" + info.scriptName + "'", this);
                }
            }
            indexed = true;
        }

        public bool TryGetByName(string scriptName, out AlertInfo info)
        {
            EnsureIndex();
            return byName.TryGetValue(scriptName ?? string.Empty, out info);
        }

        public bool TryGetById(uint id, out AlertInfo info)
        {
            EnsureIndex();
            return byId.TryGetValue(id, out info);
        }

        public AlertInfo Register(string scriptName, UIAnimationType entry = UIAnimationType.Pop, UIAnimationType exit = UIAnimationType.Pop)
        {
            AlertInfo info;
            if (TryGetByName(scriptName, out info))
            {
                return info;
            }

            uint nextId = 1;
            foreach (AlertInfo alertInfo in database)
            {
                if (alertInfo != null && alertInfo.id >= nextId)
                {
                    nextId = alertInfo.id + 1;
                }
            }

            info = new AlertInfo { scriptName = scriptName, id = nextId, entryAnimation = (uint)entry, exitAnimation = (uint)exit };
            database.Add(info);
            indexed = false;
            return info;
        }

        public uint GetAlertIDFromName(string alertName)
        {
            AlertInfo info;
            return TryGetByName(alertName, out info) ? info.id : 0;
        }

        public uint GetEntryAnimationType(uint alertId)
        {
            AlertInfo info;
            return TryGetById(alertId, out info) ? info.entryAnimation : (uint)UIAnimationType.Pop;
        }

        public uint GetExitAnimationType(uint alertId)
        {
            AlertInfo info;
            return TryGetById(alertId, out info) ? info.exitAnimation : (uint)UIAnimationType.Pop;
        }
    }
}
