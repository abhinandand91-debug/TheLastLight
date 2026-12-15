using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastLight.UIKit
{
    public enum DialogCanvasType
    {
        ScreenSpaceCamera,
        ScreenSpaceOverlay,
        WorldSpace
    }

    /// <summary>
    /// Database describing every dialog of the game (priority, animations, canvas, destroy policy).
    /// Can be authored as an asset or created in memory at runtime (see <see cref="CreateRuntime"/>).
    /// Ids start at 1; 0 means "unknown".
    /// </summary>
    [CreateAssetMenu(fileName = "DialogDataHolder", menuName = "LastLight/UIKit/Dialog Data Holder")]
    public class DialogDataHolder : ScriptableObject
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
        public class DialogInfo
        {
            public string scriptName;
            public uint id;
            [Tooltip("0 = shown immediately on top of the stack. >0 = queued; lower numbers are shown first.")]
            public uint priority;
            public bool destroyOnClose = true;
            public uint entryAnimation;
            public uint exitAnimation;
            public DialogCanvasType canvasType = DialogCanvasType.ScreenSpaceOverlay;
        }

        [SerializeField] private List<DialogInfo> database = new List<DialogInfo>();

        private readonly Dictionary<string, DialogInfo> byName = new Dictionary<string, DialogInfo>();
        private readonly Dictionary<uint, DialogInfo> byId = new Dictionary<uint, DialogInfo>();
        private bool indexed;

        public IReadOnlyList<DialogInfo> Database { get { return database; } }

        public static DialogDataHolder CreateRuntime()
        {
            DialogDataHolder holder = CreateInstance<DialogDataHolder>();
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
            foreach (DialogInfo info in database)
            {
                if (info == null || string.IsNullOrEmpty(info.scriptName))
                {
                    continue;
                }

                if (byName.ContainsKey(info.scriptName))
                {
                    Debug.LogWarning("DialogDataHolder: duplicate dialog name '" + info.scriptName + "'", this);
                }
                else
                {
                    byName[info.scriptName] = info;
                }

                if (info.id == 0 || byId.ContainsKey(info.id))
                {
                    Debug.LogWarning("DialogDataHolder: invalid or duplicate id " + info.id + " for '" + info.scriptName + "'", this);
                }
                else
                {
                    byId[info.id] = info;
                }
            }
            indexed = true;
        }

        public bool TryGetByName(string scriptName, out DialogInfo info)
        {
            EnsureIndex();
            return byName.TryGetValue(scriptName ?? string.Empty, out info);
        }

        public bool TryGetById(uint id, out DialogInfo info)
        {
            EnsureIndex();
            return byId.TryGetValue(id, out info);
        }

        /// <summary>Adds (or returns the existing) entry for a dialog script name.</summary>
        public DialogInfo Register(string scriptName, uint priority = 0, bool destroyOnClose = true,
            UIAnimationType entry = UIAnimationType.Pop, UIAnimationType exit = UIAnimationType.Pop,
            DialogCanvasType canvasType = DialogCanvasType.ScreenSpaceOverlay)
        {
            DialogInfo info;
            if (TryGetByName(scriptName, out info))
            {
                return info;
            }

            uint nextId = 1;
            foreach (DialogInfo dialogInfo in database)
            {
                if (dialogInfo != null && dialogInfo.id >= nextId)
                {
                    nextId = dialogInfo.id + 1;
                }
            }

            info = new DialogInfo
            {
                scriptName = scriptName,
                id = nextId,
                priority = priority,
                destroyOnClose = destroyOnClose,
                entryAnimation = (uint)entry,
                exitAnimation = (uint)exit,
                canvasType = canvasType
            };
            database.Add(info);
            indexed = false;
            return info;
        }

        // ---- id based getters (kept from the original API, now safe for unknown ids) ----

        public uint GetDialogIDFromName(string dialogName)
        {
            DialogInfo info;
            return TryGetByName(dialogName, out info) ? info.id : 0;
        }

        public uint GetEntryAnimationType(uint dialogId)
        {
            DialogInfo info;
            return TryGetById(dialogId, out info) ? info.entryAnimation : (uint)UIAnimationType.Pop;
        }

        public uint GetExitAnimationType(uint dialogId)
        {
            DialogInfo info;
            return TryGetById(dialogId, out info) ? info.exitAnimation : (uint)UIAnimationType.Pop;
        }

        public uint GetDialogPriority(uint dialogId)
        {
            DialogInfo info;
            return TryGetById(dialogId, out info) ? info.priority : 0u;
        }

        public DialogCanvasType GetCanvasType(uint dialogId)
        {
            DialogInfo info;
            return TryGetById(dialogId, out info) ? info.canvasType : DialogCanvasType.ScreenSpaceOverlay;
        }

        public bool CanDestroyDialog(uint dialogId)
        {
            DialogInfo info;
            return TryGetById(dialogId, out info) ? info.destroyOnClose : true;
        }
    }
}
