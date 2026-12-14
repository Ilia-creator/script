using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    public enum MissionKind { Delivery, Heist, Chase, Escape }

    /// <summary>Static description of a campaign mission.</summary>
    public class MissionInfo
    {
        public string Id, Title, Description;
        public int Character;                 // 0 Marisol, 1 Dex, -1 either
        public MissionKind Kind;
        public int Reward;
        public string District;
        public System.Func<Mission> Factory;  // null = not in this build yet
        public bool Playable => Factory != null;
    }

    /// <summary>Base class for a running mission.</summary>
    public abstract class Mission
    {
        public MissionInfo Info;
        public string Objective = "";
        public Vector3? Target;
        public abstract void Begin();
        public abstract void Tick();
        public virtual void Cleanup() { }
    }

    /// <summary>
    /// Runs the story campaign: mission start markers in the world, objectives, GPS targets,
    /// pass/fail, rewards and autosave.
    /// </summary>
    public class MissionManager : MonoBehaviour
    {
        public static MissionManager Instance { get; private set; }
        public readonly List<MissionInfo> Campaign = new List<MissionInfo>();
        public readonly HashSet<string> Completed = new HashSet<string>();
        public Mission Active { get; private set; }

        readonly Dictionary<string, MissionMarker> startMarkers = new Dictionary<string, MissionMarker>();
        readonly Dictionary<string, Vector3> startPositions = new Dictionary<string, Vector3>();
        float startCooldown;

        void Awake()
        {
            Instance = this;
            BuildCampaign();
        }

        void BuildCampaign()
        {
            void Add(string id, string title, int ch, MissionKind kind, int reward, string district, string desc, System.Func<Mission> f = null)
                => Campaign.Add(new MissionInfo { Id = id, Title = title, Character = ch, Kind = kind, Reward = reward, District = district, Description = desc, Factory = f });

            Add("m01", "Hot Cargo", 0, MissionKind.Delivery, 2500, "Neon Downtown",
                "Marisol's first job back: collect a mystery package in the Sunset GT and bring it to Dock 7. Someone tipped off the cops.",
                () => new HotCargoMission());
            Add("m02", "Low Tide", 1, MissionKind.Heist, 4000, "Port",
                "Dex cases the port's customs warehouse, where his old firm keeps its paperwork.");
            Add("m03", "Sunset Run", 0, MissionKind.Chase, 3500, "Beachfront",
                "Chase down a courier on the beach road before the deal closes.");
            Add("m04", "Static on the Line", 1, MissionKind.Heist, 5000, "Marsh",
                "Steal a police scanner van hidden out in the marsh.");
            Add("m05", "Mango Motel", -1, MissionKind.Escape, 4500, "Neon Downtown",
                "Both crew members are pinned down in a motel raid. Switch between them to break out.");
            Add("m06", "Wings Over the Bay", 1, MissionKind.Heist, 9000, "Airport",
                "Lift a cargo shipment from the airport freight terminal.");
            Add("m07", "Neon Tithe", 0, MissionKind.Delivery, 6000, "Neon Downtown",
                "Collect protection money from four downtown clubs, against the clock.");
            Add("m08", "Undertow", 1, MissionKind.Chase, 7000, "Marsh",
                "A boat chase through the marsh channels.");
            Add("m09", "Two Ways Out", -1, MissionKind.Heist, 25000, "Neon Downtown",
                "The big one: the vault under the Tidewave Savings tower. Marisol drives, Dex goes in.");
            Add("m10", "Last Light", -1, MissionKind.Escape, 50000, "Harbor Bay",
                "Everyone wants a piece. Get the crew and the money out of the city by helicopter.");

            startPositions["m01"] = GameManager.Instance.City.MissionStart;
        }

        public void RefreshMarkers()
        {
            foreach (var m in startMarkers.Values) if (m) Destroy(m.gameObject);
            startMarkers.Clear();
            foreach (var info in Campaign)
            {
                if (!info.Playable || Completed.Contains(info.Id) || !startPositions.ContainsKey(info.Id)) continue;
                var col = info.Character == 0 ? MaterialLibrary.HotPink : info.Character == 1 ? MaterialLibrary.Cyan : MaterialLibrary.Gold;
                startMarkers[info.Id] = MissionMarker.Create(startPositions[info.Id], col, 2.2f);
            }
        }

        /// <summary>Next mission start point (shown on the map when no mission is running).</summary>
        public bool TryGetNextStart(out Vector3 pos, out MissionInfo info)
        {
            foreach (var m in Campaign)
                if (m.Playable && !Completed.Contains(m.Id) && startPositions.TryGetValue(m.Id, out pos)) { info = m; return true; }
            pos = default; info = null;
            return false;
        }

        public string Objective => Active?.Objective;
        public Vector3? ObjectiveTarget => Active?.Target;

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm.Paused) return;
            startCooldown -= Time.deltaTime;

            if (Active != null)
            {
                Active.Tick();
                return;
            }

            // Walk into a start marker to begin
            if (gm.PlayerInVehicle || startCooldown > 0f) return;
            foreach (var kv in startMarkers)
            {
                if (!kv.Value || Util.FlatDist(gm.Player.transform.position, kv.Value.transform.position) > 2.5f) continue;
                var info = Campaign.Find(m => m.Id == kv.Key);
                if (info.Character >= 0 && gm.ActiveIndex != info.Character)
                {
                    GameEvents.ShowToast($"Switch to {CharacterProfile.All[info.Character].Name} to start this mission.", 2f);
                    startCooldown = 3f;
                    return;
                }
                if (WantedSystem.Instance.Stars > 0)
                {
                    GameEvents.ShowToast("Lose the cops before starting a mission.", 2f);
                    startCooldown = 3f;
                    return;
                }
                StartMission(info);
                return;
            }
        }

        public void StartMission(MissionInfo info)
        {
            if (Active != null || !info.Playable) return;
            Active = info.Factory();
            Active.Info = info;
            if (startMarkers.TryGetValue(info.Id, out var mk) && mk) mk.gameObject.SetActive(false);
            HUD.Instance.ShowTitle(info.Title, CharacterProfile.All[Mathf.Max(0, info.Character)].Name);
            Active.Begin();
        }

        public void Complete()
        {
            if (Active == null) return;
            var info = Active.Info;
            Active.Cleanup();
            Active = null;
            Completed.Add(info.Id);
            GameManager.Instance.AddMoney(info.Reward);
            AudioManager.Play2D(ProceduralAudio.Success, 0.8f);
            HUD.Instance.ShowTitle("MISSION PASSED", "+" + Util.Money(info.Reward));
            RefreshMarkers();
            SaveSystem.Save(0, GameManager.Instance);
            GameEvents.ShowToast("Progress autosaved.", 2f);
        }

        public void Fail(string reason)
        {
            if (Active == null) return;
            var info = Active.Info;
            Active.Cleanup();
            Active = null;
            AudioManager.Play2D(ProceduralAudio.Fail, 0.8f);
            HUD.Instance.ShowTitle("MISSION FAILED", reason);
            startCooldown = 5f;
            if (startMarkers.TryGetValue(info.Id, out var mk) && mk) mk.gameObject.SetActive(true);
        }

        /// <summary>Called when loading a save or respawning.</summary>
        public void AbortSilently()
        {
            if (Active == null) return;
            Active.Cleanup();
            Active = null;
            RefreshMarkers();
        }
    }

    /// <summary>Glowing ring + light beam marking a location.</summary>
    public class MissionMarker : MonoBehaviour
    {
        Transform ring;

        public static MissionMarker Create(Vector3 pos, Color color, float radius)
        {
            var go = new GameObject("Marker");
            go.transform.position = pos;
            var m = go.AddComponent<MissionMarker>();
            var mat = MaterialLibrary.Neon(color);
            m.ring = Util.Prim(PrimitiveType.Cylinder, "Ring", go.transform, new Vector3(0, 0.1f, 0), new Vector3(radius * 2f, 0.05f, radius * 2f), mat, false, false).transform;
            Util.Prim(PrimitiveType.Cylinder, "Beam", go.transform, new Vector3(0, 12f, 0), new Vector3(0.35f, 12f, 0.35f), mat, false, false);
            return m;
        }

        void Update()
        {
            float s = 1f + Mathf.Sin(Time.time * 4f) * 0.08f;
            ring.localScale = new Vector3(ring.localScale.x, 0.05f, ring.localScale.z);
            ring.localRotation = Quaternion.Euler(0, Time.time * 40f, 0);
            transform.localScale = new Vector3(s, 1f, s);
        }
    }
}
