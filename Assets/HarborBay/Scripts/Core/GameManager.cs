using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Creates the whole vertical slice at runtime (no scene setup needed) and owns cross-cutting state:
    /// the active protagonist, money and unlocks, abilities, pausing, death/arrest and autosave.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        // World and systems
        public CityGenerator City { get; private set; }
        public ThirdPersonCamera Cam { get; private set; }
        public WorldEnvironment Environment { get; private set; }

        // Protagonists
        public readonly PlayerController[] Protagonists = new PlayerController[2];
        public int ActiveIndex { get; private set; }
        public PlayerController Player => Protagonists[ActiveIndex];

        // Progression
        public int Money = 750;
        public readonly List<string> OwnedWeapons = new List<string> { "Fists", "Pistol" };
        public int EngineUpgrade;
        public readonly int[] Outfits = new int[2];
        public readonly HashSet<string> OwnedOutfits = new HashSet<string> { "0-0", "1-0" };
        public bool HasSafehouse;
        public VehicleController MissionCar;
        public Vector3? CustomWaypoint;

        // State
        public bool Paused { get; private set; }
        public bool WheelOpen { get; private set; }
        public bool Respawning { get; private set; }
        public float AbilityCooldownUntil;
        public bool AbilityReady => Time.unscaledTime >= AbilityCooldownUntil;
        public float AbilityCooldownLeft => Mathf.Max(0f, AbilityCooldownUntil - Time.unscaledTime);
        public bool SlowMoActive => Time.unscaledTime < slowMoUntil;

        const float AbilityCooldown = 25f;
        float baseTimeScale = 1f, slowMoUntil, autosaveTimer = 120f;
        bool editingLayout;

        public bool PlayerInVehicle => Player && Player.CurrentVehicle;
        public Transform Focus => PlayerInVehicle ? Player.CurrentVehicle.transform : Player.transform;
        public Vector3 FocusPosition => Focus.position;
        public Vector3 FocusAimPoint => PlayerInVehicle ? Focus.position + Vector3.up * 1.1f : Player.Health.AimPoint;

        void Awake()
        {
            Instance = this;
            GameSettings.Load();
            AudioManager.Create();
            WeaponFx.Create();

            City = new GameObject("City").AddComponent<CityGenerator>();
            City.Generate(1337);

            Cam = ThirdPersonCamera.Create();
            Environment = new GameObject("Environment").AddComponent<WorldEnvironment>();
            Environment.Init(Cam.Cam);

            new GameObject("Input").AddComponent<MobileInput>();

            Protagonists[0] = PlayerController.Create(CharacterProfile.Marisol, 0, City.PlayerSpawn);
            Protagonists[1] = PlayerController.Create(CharacterProfile.Dex, 1, City.PlayerSpawnB);
            Protagonists[1].transform.rotation = Quaternion.Euler(0, 180f, 0);
            ActiveIndex = 0;
            Protagonists[0].SetControlled(true);
            Protagonists[1].SetControlled(false);
            Cam.SetTarget(Player.transform, true);

            // Parked cars anyone can take, and Marisol's mission car
            for (int i = 0; i < City.ParkedCarSpots.Count; i++)
            {
                bool police = City.ParkedCarPolice[i];
                var col = police ? new Color(0.08f, 0.1f, 0.18f) : MaterialLibrary.CarColors[i % MaterialLibrary.CarColors.Length];
                VehicleController.CreateCar(police ? "Police Cruiser" : "Parked Car", col, City.ParkedCarSpots[i], City.ParkedCarYaws[i], police);
            }
            MissionCar = VehicleController.CreateCar("Sunset GT", MaterialLibrary.Sunset, City.MissionCarSpot, City.MissionCarYaw);

            gameObject.AddComponent<WantedSystem>();
            new GameObject("Traffic").AddComponent<TrafficManager>();
            new GameObject("Pedestrians").AddComponent<PedestrianManager>();
            gameObject.AddComponent<MissionManager>();
            gameObject.AddComponent<ChunkStreamer>().City = City;
            gameObject.AddComponent<RadioSystem>();
            new GameObject("Collectibles").AddComponent<Collectibles>().Build(City);
            gameObject.AddComponent<HUD>();
            gameObject.AddComponent<PauseMenu>();

            GraphicsManager.Apply();

            if (SaveSystem.Exists(0)) SaveSystem.Load(0, this);
            else GameEvents.ShowToast("Welcome to Harbor Bay. Head to the pink marker to start your first job.", 5f);
            MissionManager.Instance.RefreshMarkers();
            Collectibles.Instance.ApplyCollected();
        }

        void Update()
        {
            var inp = MobileInput.I;
            // Button layout editor freezes the game until "Done"
            if (inp.EditMode) { editingLayout = true; Time.timeScale = 0f; return; }
            if (editingLayout) { editingLayout = false; ApplyTimeScale(); }
            if (inp.Down(Btn.Pause)) SetPaused(!Paused);
            if (Paused) return;
            inp.InVehicle = PlayerInVehicle;

            if (inp.Down(Btn.Switch)) TrySwitch();
            if (inp.Down(Btn.Ability)) UseAbility();
            if (inp.Down(Btn.Weapon)) SetWheel(!WheelOpen);

            if (SlowMoActive == false && baseTimeScale < 1f && !Respawning) SetBaseTimeScale(1f);

            // Slow health regeneration up to half health
            var h = Player.Health;
            if (!h.IsDead && h.Current < h.Max * 0.5f) h.Heal(2f * Time.deltaTime);

            autosaveTimer -= Time.unscaledDeltaTime;
            if (autosaveTimer <= 0f)
            {
                autosaveTimer = 120f;
                if (WantedSystem.Instance.Stars == 0 && MissionManager.Instance.Active == null && !Respawning && !PlayerInVehicle)
                    SaveSystem.Save(0, this);
            }
        }

        // ---------- Time, pause, wheel ----------

        void ApplyTimeScale()
        {
            float s = Paused ? 0f : baseTimeScale * (WheelOpen ? 0.25f : 1f);
            Time.timeScale = s;
            Time.fixedDeltaTime = 0.02f * Mathf.Max(0.1f, s);
        }

        void SetBaseTimeScale(float s) { baseTimeScale = s; ApplyTimeScale(); }

        public void SetPaused(bool p)
        {
            Paused = p;
            if (p) WheelOpen = false;
            MobileInput.I.Hidden = p;
            ApplyTimeScale();
            AudioListener.pause = p;
        }

        public void SetWheel(bool open)
        {
            WheelOpen = open && !PlayerInVehicle;
            ApplyTimeScale();
        }

        // ---------- Characters ----------

        void TrySwitch()
        {
            if (PlayerInVehicle) { GameEvents.ShowToast("Get out of the vehicle to switch.", 1.5f); return; }
            if (WantedSystem.Instance.Stars > 0) { GameEvents.ShowToast("Lose the cops before switching.", 1.5f); return; }
            if (MissionManager.Instance.Active != null) { GameEvents.ShowToast("You can't switch during a mission.", 1.5f); return; }
            SwitchTo(1 - ActiveIndex);
        }

        public void SwitchTo(int index)
        {
            Player.SetControlled(false);
            ActiveIndex = index;
            Player.SetControlled(true);
            Cam.SetTarget(Player.transform, true);
            GameEvents.ShowToast("Now playing as " + Player.Profile.Name, 2f);
        }

        void UseAbility()
        {
            if (!AbilityReady) { GameEvents.ShowToast($"{Player.Profile.AbilityName} recharging ({AbilityCooldownLeft:0}s)", 1.2f); return; }
            var p = Player;
            switch (p.Profile.Ability)
            {
                case AbilityType.NitroRush:
                    if (p.CurrentVehicle) p.CurrentVehicle.BoostUntil = Time.time + 5f;
                    else p.SprintBoostUntil = Time.time + 4f;
                    break;
                case AbilityType.SteadyAim:
                    slowMoUntil = Time.unscaledTime + 5f;
                    SetBaseTimeScale(0.35f);
                    break;
            }
            AbilityCooldownUntil = Time.unscaledTime + AbilityCooldown;
            GameEvents.ShowToast(p.Profile.AbilityName + "!", 1.2f);
        }

        public void OnPlayerVehicleChanged()
        {
            Cam.SetTarget(Focus, true);
            MobileInput.I.InVehicle = PlayerInVehicle;
            if (PlayerInVehicle) SetWheel(false);
        }

        public bool IsPlayerSource(GameObject src)
        {
            if (!src) return false;
            foreach (var p in Protagonists) if (p && src == p.gameObject) return true;
            var v = src.GetComponent<VehicleController>();
            return v && v.PlayerDriver;
        }

        // ---------- Economy ----------

        public void AddMoney(int amount) { Money = Mathf.Max(0, Money + amount); }

        public bool Spend(int amount)
        {
            if (Money < amount) { GameEvents.ShowToast("Not enough money.", 1.5f); AudioManager.Play2D(ProceduralAudio.Fail, 0.4f); return false; }
            Money -= amount;
            AudioManager.Play2D(ProceduralAudio.Pickup, 0.6f);
            return true;
        }

        // ---------- Death and arrest ----------

        public void OnPlayerDown(PlayerController p)
        {
            if (p != Player || Respawning) return;
            int fee = Mathf.Min(1500, Mathf.RoundToInt(Money * 0.1f));
            Vector3 spot = HasSafehouse ? City.SafehousePoint : City.HospitalPoint;
            StartCoroutine(RespawnRoutine("KNOCKED OUT", $"Hospital bill: {Util.Money(fee)}", spot, fee, "You were knocked out."));
        }

        public void OnArrested()
        {
            if (Respawning) return;
            int fee = Mathf.Min(1000, Mathf.RoundToInt(Money * 0.1f));
            StartCoroutine(RespawnRoutine("ARRESTED", $"Bail: {Util.Money(fee)}", City.PoliceStationPoint, fee, "You were arrested."));
        }

        IEnumerator RespawnRoutine(string title, string sub, Vector3 spot, int fee, string failReason)
        {
            Respawning = true;
            HUD.Instance.ShowTitle(title, sub);
            MissionManager.Instance.Fail(failReason);
            SetBaseTimeScale(0.3f);
            yield return new WaitForSecondsRealtime(3f);
            SetBaseTimeScale(1f);
            slowMoUntil = 0f;
            WantedSystem.Instance.Clear();
            Player.ForceLeaveVehicle();
            Player.Health.ResetHealth();
            Player.ExitCover();
            Player.Teleport(spot, 180f);
            Cam.SetTarget(Player.transform, true);
            AddMoney(-fee);
            Respawning = false;
        }

        void OnApplicationPause(bool paused)
        {
            // Mobile: autosave and pause when the app goes to the background
            if (!paused || !Instance) return;
            if (WantedSystem.Instance && WantedSystem.Instance.Stars == 0 && MissionManager.Instance.Active == null && !PlayerInVehicle)
                SaveSystem.Save(0, this);
            if (!Paused) SetPaused(true);
        }
    }

    /// <summary>Starts the game in any scene: press Play in an empty scene and the slice builds itself.</summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (GameManager.Instance) return;
            Time.timeScale = 1f;
            new GameObject("HarborBay").AddComponent<GameManager>();
        }
    }
}
