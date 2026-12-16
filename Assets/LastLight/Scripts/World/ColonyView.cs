using System.Collections.Generic;
using UnityEngine;

namespace LastLight
{
    /// <summary>World-space room: lit when powered, dark without energy, with its assigned specialists.</summary>
    public class RoomView : MonoBehaviour
    {
        public int Uid { get; private set; }
        private RoomState state;
        private RoomDef def;
        private SpriteRenderer wall, overlay, light;
        private TextMesh status;
        private int shownLevel;
        private GameServices services;
        private readonly Dictionary<string, CharacterView> people = new Dictionary<string, CharacterView>();
        private readonly List<string> stale = new List<string>();

        //--------- Unity Methods ------
        private void Update()
        {
            if (state == null || overlay == null)
            {
                return;
            }

            RoomStatus roomStatus = Simulation.StatusOf(state);
            bool powered = GameState.Get(Res.Energy) > 0.5f;

            overlay.enabled = !powered || roomStatus == RoomStatus.Building;
            overlay.color = roomStatus == RoomStatus.Building ? new Color(0.05f, 0.06f, 0.1f, 0.75f) : new Color(0.03f, 0.05f, 0.09f, 0.6f);
            light.enabled = powered && roomStatus != RoomStatus.Building;
            light.color = new Color(1f, 0.95f, 0.7f, roomStatus == RoomStatus.Working || roomStatus == RoomStatus.Idle ? 0.9f : 0.35f);

            switch (roomStatus)
            {
                case RoomStatus.Building:
                    status.text = "Building " + Mathf.CeilToInt((float)(state.readyAt - GameState.NowD)) + "s";
                    break;
                case RoomStatus.Unstaffed:
                    status.text = "Needs a specialist";
                    break;
                default:
                    status.text = "";
                    break;
            }

            SyncPeople(roomStatus);
        }

        //--------- Unity Methods ------
        public static RoomView Create(Transform parent, RoomState room, GameServices services)
        {
            GameObject go = new GameObject("Room_" + room.defId);
            go.transform.SetParent(parent, false);
            RoomView roomView = go.AddComponent<RoomView>();
            roomView.services = services;
            roomView.Uid = room.uid;
            roomView.state = room;
            roomView.def = SliceConfig.Room(room.defId);
            roomView.Rebuild();
            return roomView;
        }

        public void Sync(RoomState room)
        {
            state = room;
            transform.localPosition = new Vector3(room.col * ColonyView.CellW, -(room.floor + 1) * ColonyView.FloorH, 0f);
            if (room.level != shownLevel)
            {
                Rebuild();
            }
        }

        private void Rebuild()
        {
            foreach (CharacterView person in people.Values)
            {
                if (person != null)
                {
                    Destroy(person.gameObject);
                }
            }

            people.Clear();
            for (int index = transform.childCount - 1; index >= 0; index--)
            {
                Destroy(transform.GetChild(index).gameObject);
            }

            shownLevel = state.level;
            transform.localPosition = new Vector3(state.col * ColonyView.CellW, -(state.floor + 1) * ColonyView.FloorH, 0f);

            float width = ColonyView.CellW, height = ColonyView.FloorH;
            Color roomColor = SliceConfig.ParseColor(def.color);
            wall = Art.Box(transform, "Wall", new Vector2(width / 2f, height / 2f), new Vector2(width - 0.1f, height - 0.1f), roomColor, 1);
            Art.Box(transform, "Floor", new Vector2(width / 2f, 0.16f), new Vector2(width - 0.1f, 0.3f), Color.Lerp(roomColor, Color.black, 0.45f), 2);
            Art.Box(transform, "Trim", new Vector2(width / 2f, height - 0.14f), new Vector2(width - 0.1f, 0.1f), Color.Lerp(roomColor, Color.black, 0.3f), 2);
            BuildProps(width, height, roomColor);

            Art.Text(transform, def.name + (state.level > 1 ? "  Lv" + state.level : ""), new Vector2(0.18f, height - 0.36f), 0.28f, new Color(0.08f, 0.09f, 0.12f), 20, TextAnchor.MiddleLeft);

            light = Art.Box(transform, "Light", new Vector2(width / 2f, height - 0.75f), new Vector2(1.1f, 0.35f), new Color(1f, 0.95f, 0.7f, 0.9f), 4);
            overlay = Art.Box(transform, "Dark", new Vector2(width / 2f, height / 2f), new Vector2(width - 0.1f, height - 0.1f), new Color(0.03f, 0.05f, 0.09f, 0.6f), 18);
            status = Art.Text(transform, "", new Vector2(width / 2f, height / 2f + 0.1f), 0.34f, Color.white, 21);

            BoxCollider2D col = wall.gameObject.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            Tappable tap = wall.gameObject.AddComponent<Tappable>();
            tap.Priority = 1;
            tap.OnTap = () => services.Dialogs.ShowDialog<RoomDialog>(state.uid);
        }

        private void BuildProps(float width, float height, Color roomColor)
        {
            Color dark = Color.Lerp(roomColor, Color.black, 0.5f), light2 = Color.Lerp(roomColor, Color.white, 0.5f);
            switch (def.id)
            {
                case "generator":
                    Art.Box(transform, "Core", new Vector2(width / 2f, 1.15f), new Vector2(1.5f, 1.2f), dark, 3, true);
                    Art.Box(transform, "Coil", new Vector2(width / 2f, 1.15f), new Vector2(0.7f, 0.7f), light2, 3, true);
                    break;
                case "habitat":
                    for (int index = 0; index < 3; index++)
                    {
                        Art.Box(transform, "Bunk", new Vector2(0.7f + index * 0.95f, 0.75f), new Vector2(0.8f, 0.3f), dark, 3);
                    }

                    break;
                case "hydroponics":
                    for (int index = 0; index < 4; index++)
                    {
                        Art.Box(transform, "Tray", new Vector2(0.6f + index * 0.72f, 0.7f), new Vector2(0.55f, 0.2f), dark, 3);
                        Art.Box(transform, "Plant", new Vector2(0.6f + index * 0.72f, 0.95f), new Vector2(0.3f, 0.3f), light2, 3, true);
                    }
                    break;
                case "recycler":
                    Art.Box(transform, "Tank", new Vector2(width / 2f - 0.7f, 1.0f), new Vector2(0.9f, 1.4f), dark, 3, true);
                    Art.Box(transform, "Tank2", new Vector2(width / 2f + 0.7f, 1.0f), new Vector2(0.9f, 1.4f), light2, 3, true);
                    break;
                case "workshop":
                    Art.Box(transform, "Bench", new Vector2(width / 2f, 0.7f), new Vector2(2.0f, 0.22f), dark, 3);
                    Art.Box(transform, "Arm", new Vector2(width / 2f + 0.5f, 1.25f), new Vector2(0.18f, 0.9f), light2, 3);
                    break;
                case "command":
                    Art.Box(transform, "Console", new Vector2(width / 2f, 0.85f), new Vector2(2.2f, 0.5f), dark, 3);
                    Art.Box(transform, "Screen", new Vector2(width / 2f, 1.55f), new Vector2(1.7f, 0.7f), new Color(0.6f, 0.9f, 1f), 3);
                    break;
            }
        }

        private void SyncPeople(RoomStatus roomStatus)
        {
            stale.Clear();
            foreach (string id in people.Keys)
            {
                stale.Add(id);
            }

            if (roomStatus != RoomStatus.Building)
            {
                List<SpecialistState> workers = Simulation.Workers(state.uid);
                for (int workerIndex = 0; workerIndex < workers.Count; workerIndex++)
                {
                    SpecialistState worker = workers[workerIndex];
                    stale.Remove(worker.id);
                    CharacterView view;
                    if (!people.TryGetValue(worker.id, out view) || view == null)
                    {
                        SpecialistDef sd = SliceConfig.Specialist(worker.id);
                        view = CharacterView.Create(transform, ColonyView.LookOf(worker.id), false, sd.name, 10);
                        people[worker.id] = view;
                    }
                    view.transform.localPosition = new Vector3(1.0f + workerIndex * 1.2f, 0.3f, 0f);
                    bool tired = worker.stamina < Simulation.MinStaminaToWork;
                    bool rest = state.defId == "habitat";
                    view.CurrentMode = tired && !rest ? CharacterView.Mode.Sleep : (rest ? CharacterView.Mode.Idle : CharacterView.Mode.Work);
                    view.SetBubble(tired && !rest ? "zzz" : "");
                }
            }
            foreach (string id in stale)
            {
                if (people[id] != null)
                {
                    Destroy(people[id].gameObject);
                }

                people.Remove(id);
            }
        }
    }

    /// <summary>The underground colony: rock, rooms, empty plots and the ancient reactor chamber.</summary>
    public class ColonyView : MonoBehaviour
    {
        public const float CellW = 3.4f;
        public const float FloorH = 2.6f;

        private readonly Dictionary<int, RoomView> rooms = new Dictionary<int, RoomView>();
        private Transform staticRoot, plotsRoot;
        private SpriteRenderer reactorGlow, reactorCore, alarmTint;
        private TextMesh reactorLabel;
        private bool dirty = true;
        private GameServices services;

        public static Rect WorldBounds
        {
            get
            {
                SliceData sliceData = SliceConfig.Data;
                return new Rect(-2f, -sliceData.floors * FloorH - 1.5f, sliceData.columns * CellW + 4f, sliceData.floors * FloorH + 5f);
            }
        }

        public void Initialize(GameServices gameServices)
        {
            services = gameServices;
        }

        //--------- Unity Methods ------
        private void Awake()
        {
            staticRoot = new GameObject("Static").transform;
            staticRoot.SetParent(transform, false);
            plotsRoot = new GameObject("Plots").transform;
            plotsRoot.SetParent(transform, false);
            GameState.Changed += MarkDirty;
            BuildBackdrop();
        }

        private void LateUpdate()
        {
            if (dirty && GameState.Data != null)
            {
                Sync();
                dirty = false;
            }
            UpdateReactor();
        }

        private void OnDestroy()
        {
            GameState.Changed -= MarkDirty;
        }

        //--------- Unity Methods ------
        public static int LookOf(string specialistId)
        {
            SliceData sliceData = SliceConfig.Data;
            for (int specialistIndex = 0; specialistIndex < sliceData.specialists.Count; specialistIndex++)
            {
                if (sliceData.specialists[specialistIndex].id == specialistId)
                {
                    return specialistIndex * 3 + 1;
                }
            }

            return 0;
        }
        private void MarkDirty()
        {
            dirty = true;
        }

        public void ForceRebuild()
        {
            foreach (RoomView roomView in rooms.Values)
            {
                if (roomView != null)
                {
                    Destroy(roomView.gameObject);
                }
            }

            rooms.Clear();
            dirty = true;
        }

        private void BuildBackdrop()
        {
            SliceData sliceData = SliceConfig.Data;
            float width = sliceData.columns * CellW, height = sliceData.floors * FloorH;
            Art.Box(staticRoot, "Cavern", new Vector2(width / 2f, -height / 2f + 1f), new Vector2(width + 30f, height + 20f), new Color(0.09f, 0.1f, 0.15f), -20);
            Art.Box(staticRoot, "Rock", new Vector2(width / 2f, -height / 2f), new Vector2(width + 0.5f, height + 0.5f), new Color(0.16f, 0.17f, 0.22f), -10);
            for (int index = 0; index < 9; index++)
            {
                Art.Box(staticRoot, "Vein" + index, new Vector2(index * 2.1f - 1f, -height + 0.4f - (index % 3) * 0.5f), new Vector2(1.6f, 0.25f), new Color(0.2f, 0.3f, 0.4f, 0.5f), -9);
            }

            Art.Box(staticRoot, "Ceiling", new Vector2(width / 2f, 0.55f), new Vector2(width + 0.6f, 0.9f), new Color(0.1f, 0.11f, 0.15f), 5);
            Art.Text(staticRoot, "THE LAST LIGHT", new Vector2(width / 2f, 0.65f), 0.35f, new Color(0.55f, 0.8f, 1f, 0.9f), 6);

            // Ancient reactor chamber: floor 1, last column.
            float rx = 4 * CellW + CellW / 2f, ry = -FloorH * 1 - FloorH / 2f;
            Art.Box(staticRoot, "ChamberWall", new Vector2(rx, ry), new Vector2(CellW - 0.1f, FloorH - 0.1f), new Color(0.13f, 0.15f, 0.2f), 1);
            reactorGlow = Art.Box(staticRoot, "ReactorGlow", new Vector2(rx, ry), new Vector2(2.6f, 2.6f), new Color(1f, 0.7f, 0.2f, 0f), 2, true);
            reactorCore = Art.Box(staticRoot, "ReactorCore", new Vector2(rx, ry), new Vector2(1.1f, 1.1f), new Color(0.25f, 0.28f, 0.34f), 3, true);
            reactorLabel = Art.Text(staticRoot, "Sealed chamber", new Vector2(rx, ry - 1.05f), 0.26f, new Color(0.7f, 0.75f, 0.85f), 20);
            alarmTint = Art.Box(staticRoot, "Alarm", new Vector2(width / 2f, -height / 2f), new Vector2(width, height), new Color(1f, 0.1f, 0.05f, 0f), 30);
            BoxCollider2D col = reactorCore.gameObject.AddComponent<BoxCollider2D>();
            col.size = Vector2.one * 1.6f;
            reactorCore.gameObject.AddComponent<Tappable>().OnTap = OnReactorTapped;
        }

        private void OnReactorTapped()
        {
            string text;
            if (!GameState.HasFlag("reactor_visible"))
            {
                text = "A sealed chamber. Something is humming behind the door.";
            }
            else if (GameState.HasFlag("reactor_offline") || GameState.HasFlag("reactor_shutdown"))
            {
                text = "The reactor is shut down. The core is cold.";
            }
            else if (GameState.HasFlag("reactor_stabilized") || GameState.HasFlag("reactor_stable_power"))
            {
                text = "The reactor is online and stable.";
            }
            else if (GameState.HasFlag("reactor_activated"))
            {
                text = "The reactor is online. Its stability is uncertain.";
            }
            else
            {
                text = "The reactor is dormant while Arjun studies it.";
            }

            services.Alerts.Message("Ancient reactor", text);
        }

        private void UpdateReactor()
        {
            if (GameState.Data == null)
            {
                return;
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4f);
            bool visible = GameState.HasFlag("reactor_visible");
            bool online = visible && GameState.HasFlag("reactor_activated") && !GameState.HasFlag("reactor_offline") && !GameState.HasFlag("reactor_shutdown_after_surge");
            online |= GameState.HasFlag("reactor_stable_power") || GameState.HasFlag("reactor_reopened") || GameState.HasFlag("reactor_stabilized");
            online &= !GameState.HasFlag("reactor_offline");

            PendingEvent surge = DecisionEngine.Pending("reactor_surge");
            bool unstable = online && (surge != null || (GameState.Flag("reactor_activated") != null && GameState.Record("reactor_surge") == null && GameState.FlagAge("reactor_activated") > 420 && !GameState.HasFlag("reactor_stabilized")));

            reactorLabel.text = !visible ? "Sealed chamber" : (online ? (unstable ? "Reactor UNSTABLE" : "Reactor online") : "Reactor offline");
            Color core = !visible ? new Color(0.25f, 0.28f, 0.34f) : (online ? (unstable ? Color.Lerp(new Color(1f, 0.3f, 0.2f), new Color(1f, 0.85f, 0.5f), pulse) : new Color(1f, 0.85f, 0.4f)) : new Color(0.3f, 0.32f, 0.38f));
            reactorCore.color = core;
            reactorGlow.color = new Color(core.r, core.g * 0.9f, core.b * 0.5f, online ? (unstable ? 0.25f + 0.25f * pulse : 0.22f) : 0f);
            alarmTint.color = new Color(1f, 0.1f, 0.05f, surge != null ? 0.06f + 0.08f * pulse : 0f);
        }

        private void Sync()
        {
            SaveData saveData = GameState.Data;
            HashSet<int> alive = new HashSet<int>();
            foreach (RoomState room in saveData.rooms)
            {
                alive.Add(room.uid);
                RoomView view;
                if (!rooms.TryGetValue(room.uid, out view) || view == null)
                {
                    view = RoomView.Create(transform, room, services);
                    rooms[room.uid] = view;
                }
                view.Sync(room);
            }
            List<int> remove = new List<int>();
            foreach (int uid in rooms.Keys)
            {
                if (!alive.Contains(uid))
                {
                    remove.Add(uid);
                }
            }

            foreach (int uid in remove)
            {
                if (rooms[uid] != null)
                {
                    Destroy(rooms[uid].gameObject);
                }

                rooms.Remove(uid);
            }

            for (int index = plotsRoot.childCount - 1; index >= 0; index--)
            {
                Destroy(plotsRoot.GetChild(index).gameObject);
            }

            SliceData sliceData = SliceConfig.Data;
            for (int floorIndex = 0; floorIndex < sliceData.floors; floorIndex++)
            {
                for (int col = 0; col < sliceData.columns; col++)
                {
                    if (GameState.RoomAt(floorIndex, col) != null || Simulation.IsReserved(floorIndex, col))
                    {
                        continue;
                    }

                    int fl = floorIndex, cc = col;
                    Vector2 center = new Vector2(col * CellW + CellW / 2f, -floorIndex * FloorH - FloorH / 2f);
                    SpriteRenderer plot = Art.Box(plotsRoot, "Plot", center, new Vector2(CellW - 0.2f, FloorH - 0.2f), new Color(0.6f, 0.75f, 0.9f, 0.1f), 1);
                    Art.Text(plotsRoot, "+", center, 0.9f, new Color(0.7f, 0.85f, 1f, 0.6f), 4);
                    plot.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one;
                    plot.gameObject.AddComponent<Tappable>().OnTap = () => services.Dialogs.ShowDialog<BuildRoomDialog>(new Vector2Int(fl, cc));
                }
            }
        }
    }
}
