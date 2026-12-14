using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// Vertical-slice mission (Marisol): get in the Sunset GT, pick up the cargo at the Coral Cinema,
    /// survive the police ambush (2 stars), lose the cops, deliver to Dock 7 at the port.
    /// </summary>
    public class HotCargoMission : Mission
    {
        enum Step { GetInCar, DriveToPickup, LoseCops, Deliver }

        Step step;
        VehicleController car;
        MissionMarker marker;

        public override void Begin()
        {
            var city = GameManager.Instance.City;
            car = GameManager.Instance.MissionCar;
            if (!car || car.Health.IsDead)
            {
                car = VehicleController.CreateCar("Sunset GT", MaterialLibrary.Sunset, city.MissionCarSpot, city.MissionCarYaw);
                GameManager.Instance.MissionCar = car;
            }
            car.IsMissionVehicle = true;
            car.MaxSpeed = 38f;
            car.Accel = 16f;
            step = GameManager.Instance.Player.CurrentVehicle == car ? Step.DriveToPickup : Step.GetInCar;
            GameEvents.ShowToast("\"Package is at the Coral Cinema. Don't be late, Mari.\"", 3.5f);
        }

        void SetMarker(Vector3 p, Color c)
        {
            if (marker && Vector3.Distance(marker.transform.position, p) < 0.1f) return;
            ClearMarker();
            marker = MissionMarker.Create(p, c, 4f);
        }

        void ClearMarker()
        {
            if (marker) Object.Destroy(marker.gameObject);
            marker = null;
        }

        public override void Tick()
        {
            var gm = GameManager.Instance;
            var city = gm.City;
            if (!car || car.Health.IsDead || car.Drowned) { MissionManager.Instance.Fail("The Sunset GT was wrecked."); return; }
            bool inCar = gm.Player.CurrentVehicle == car;

            if (!inCar && step != Step.GetInCar)
            {
                Objective = "Get back in the Sunset GT.";
                Target = car.transform.position;
                ClearMarker();
                if (Vector3.Distance(gm.FocusPosition, car.transform.position) > 250f)
                    MissionManager.Instance.Fail("You abandoned the Sunset GT.");
                return;
            }

            switch (step)
            {
                case Step.GetInCar:
                    Objective = "Get in the Sunset GT.";
                    Target = car.transform.position;
                    if (inCar)
                    {
                        step = Step.DriveToPickup;
                        GameEvents.ShowToast("Nice ride. Now drive to the Coral Cinema.", 2.5f);
                    }
                    break;

                case Step.DriveToPickup:
                    Objective = "Pick up the cargo at the Coral Cinema.";
                    Target = city.DropPoint;
                    SetMarker(city.DropPoint, MaterialLibrary.Gold);
                    if (Util.FlatDist(car.transform.position, city.DropPoint) < 6f && Mathf.Abs(car.ForwardSpeed) < 8f)
                    {
                        ClearMarker();
                        step = Step.LoseCops;
                        WantedSystem.Instance.SetStars(2);
                        GameEvents.ShowToast("It's a setup! The cops were waiting. Lose them!", 3f);
                    }
                    break;

                case Step.LoseCops:
                    Objective = "Lose the cops.";
                    Target = null;
                    if (WantedSystem.Instance.Stars == 0)
                    {
                        step = Step.Deliver;
                        GameEvents.ShowToast("Clean. Take the cargo to Dock 7.", 2.5f);
                    }
                    break;

                case Step.Deliver:
                    if (WantedSystem.Instance.Stars > 0)
                    {
                        Objective = "Lose the cops before the drop!";
                        Target = null;
                        ClearMarker();
                        break;
                    }
                    Objective = "Deliver the cargo to Dock 7 at the port.";
                    Target = city.DockPoint;
                    SetMarker(city.DockPoint, MaterialLibrary.Gold);
                    if (Util.FlatDist(car.transform.position, city.DockPoint) < 7f && Mathf.Abs(car.ForwardSpeed) < 6f)
                        MissionManager.Instance.Complete();
                    break;
            }
        }

        public override void Cleanup()
        {
            ClearMarker();
            if (car) car.IsMissionVehicle = false;
        }
    }

    /// <summary>Sun Tokens: 12 hidden pickups around the district, $100 each.</summary>
    public class Collectibles : MonoBehaviour
    {
        public static Collectibles Instance { get; private set; }
        public readonly System.Collections.Generic.HashSet<int> Collected = new System.Collections.Generic.HashSet<int>();
        public int Total => tokens.Length;
        GameObject[] tokens;

        public void Build(CityGenerator city)
        {
            Instance = this;
            tokens = new GameObject[city.TokenSpots.Count];
            for (int i = 0; i < tokens.Length; i++)
            {
                var t = Util.Prim(PrimitiveType.Cylinder, "SunToken", transform, city.TokenSpots[i], new Vector3(0.8f, 0.06f, 0.8f), MaterialLibrary.Neon(MaterialLibrary.Sunset), false, false);
                t.transform.rotation = Quaternion.Euler(90, 0, 0);
                tokens[i] = t;
            }
        }

        public void ApplyCollected()
        {
            for (int i = 0; i < tokens.Length; i++) tokens[i].SetActive(!Collected.Contains(i));
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm.Paused) return;
            Vector3 p = gm.FocusPosition + Vector3.up;
            for (int i = 0; i < tokens.Length; i++)
            {
                var t = tokens[i];
                if (!t.activeSelf) continue;
                t.transform.Rotate(0, 0, 120f * Time.deltaTime, Space.Self);
                if (Vector3.Distance(p, t.transform.position) < 2.2f)
                {
                    t.SetActive(false);
                    Collected.Add(i);
                    gm.AddMoney(100);
                    AudioManager.Play2D(ProceduralAudio.Pickup, 0.8f);
                    GameEvents.ShowToast($"Sun Token {Collected.Count}/{tokens.Length}  +$100", 2f);
                }
            }
        }
    }
}
