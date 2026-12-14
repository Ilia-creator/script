using System.Collections.Generic;
using UnityEngine;

namespace HarborBay
{
    /// <summary>
    /// In-game HUD (IMGUI, scaled to a 1080p virtual canvas): minimap with GPS route, health/armor,
    /// money, wanted stars, weapon and ability state, objective text, toasts, title cards, weapon wheel.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        public static HUD Instance { get; private set; }

        class Toast { public string Text; public float Until; }
        readonly List<Toast> toasts = new List<Toast>();
        string title, subtitle;
        float titleUntil, routeTimer;
        List<Vector3> route;
        GUIStyle small, medium, large, huge, center, right, wheelBtn;

        static readonly Color MapWater = new Color(0.08f, 0.33f, 0.42f, 0.92f);
        static readonly Color RouteColor = new Color(0.75f, 0.35f, 1f);

        void Awake()
        {
            Instance = this;
            GameEvents.Toast += AddToast;
        }

        void OnDestroy() { GameEvents.Toast -= AddToast; }

        void AddToast(string text, float seconds)
        {
            toasts.Add(new Toast { Text = text, Until = Time.unscaledTime + seconds });
            if (toasts.Count > 4) toasts.RemoveAt(0);
        }

        public void ShowTitle(string t, string sub)
        {
            title = t; subtitle = sub;
            titleUntil = Time.unscaledTime + 3.5f;
        }

        /// <summary>Where the GPS should lead: mission objective, then a custom waypoint, then the next mission.</summary>
        public static Vector3? GpsTarget()
        {
            var mm = MissionManager.Instance;
            if (mm.Active != null) return mm.ObjectiveTarget;
            var gm = GameManager.Instance;
            if (gm.CustomWaypoint.HasValue) return gm.CustomWaypoint;
            if (mm.TryGetNextStart(out var p, out _)) return p;
            return null;
        }

        void Update()
        {
            routeTimer -= Time.unscaledDeltaTime;
            if (routeTimer > 0f) return;
            routeTimer = 0.75f;
            var gm = GameManager.Instance;
            var target = GpsTarget();
            if (gm.CustomWaypoint.HasValue && Util.FlatDist(gm.FocusPosition, gm.CustomWaypoint.Value) < 12f)
            {
                gm.CustomWaypoint = null;
                GameEvents.ShowToast("You have reached your destination.", 1.5f);
            }
            if (target.HasValue)
            {
                route = gm.City.FindPath(gm.FocusPosition, target.Value);
                route.Insert(0, gm.FocusPosition);
            }
            else route = null;
        }

        void BuildStyles()
        {
            if (small != null) return;
            GUIStyle Make(int size, TextAnchor a, FontStyle fs = FontStyle.Bold) => new GUIStyle(GUI.skin.label)
            {
                fontSize = size, alignment = a, fontStyle = fs, wordWrap = true, richText = true,
                normal = { textColor = Color.white }
            };
            small = Make(22, TextAnchor.UpperLeft);
            medium = Make(30, TextAnchor.UpperLeft);
            large = Make(44, TextAnchor.UpperRight);
            huge = Make(84, TextAnchor.MiddleCenter);
            center = Make(30, TextAnchor.MiddleCenter);
            right = Make(28, TextAnchor.UpperRight);
            wheelBtn = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true };
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (!gm || gm.Paused || MobileInput.I.EditMode) return;
            GUI.depth = 1;
            GUI.matrix = Matrix4x4.Scale(new Vector3(MobileInput.GuiScale, MobileInput.GuiScale, 1f));
            BuildStyles();
            float vw = MobileInput.VW, vh = MobileInput.VH;
            var ws = WantedSystem.Instance;

            // Minimap + bars (top left)
            var mapRect = new Rect(24, 24, 300, 300);
            DrawMap(mapRect, new Vector2(gm.FocusPosition.x, gm.FocusPosition.z), 0.85f, route, false);
            var h = gm.Player.Health;
            Bar(new Rect(24, 332, 300, 16), h.Current / h.Max, new Color(1f, 0.3f, 0.45f));
            if (h.Armor > 0f) Bar(new Rect(24, 352, 300, 10), h.Armor / 100f, new Color(0.3f, 0.7f, 1f));

            // Money, stars, weapon (top right)
            GUI.Label(new Rect(vw - 524, 18, 400, 60), Util.Money(gm.Money), large);
            for (int i = 0; i < 5; i++)
            {
                bool lit = i < ws.Stars;
                bool flash = lit && !ws.Seen && Mathf.Repeat(Time.unscaledTime * 2f, 1f) > 0.5f;
                GUI.color = lit ? (flash ? new Color(1f, 1f, 1f, 0.5f) : new Color(1f, 0.82f, 0.25f)) : new Color(1f, 1f, 1f, 0.18f);
                GUI.DrawTexture(new Rect(vw - 160 - i * 50, 78, 44, 44), UITextures.Star);
            }
            GUI.color = Color.white;
            if (ws.Stars > 0 && !ws.Seen)
            {
                GUI.Label(new Rect(vw - 524, 126, 400, 34), "Evading…", right);
                Bar(new Rect(vw - 384, 162, 260, 8), ws.EvadeProgress, new Color(0.4f, 0.9f, 1f));
            }

            string info;
            if (gm.PlayerInVehicle)
            {
                var v = gm.Player.CurrentVehicle;
                info = $"{Mathf.Abs(v.ForwardSpeed) * 3.6f:0} km/h\n<size=22>{RadioSystem.Instance.StationName}</size>";
                if (v.Boosting) info += "\n<color=#4ef>NITRO</color>";
            }
            else
            {
                var w = gm.Player.Weapon;
                info = w.Current.Melee ? w.Current.Name : (w.Reloading ? $"{w.Current.Name}  reloading…" : $"{w.Current.Name}  {w.Ammo}/{w.Current.Clip}");
            }
            GUI.Label(new Rect(vw - 624, 176, 500, 120), info, right);
            string ability = gm.AbilityReady ? $"<color=#4ef>{gm.Player.Profile.AbilityName} ready</color>"
                : $"<color=#999>{gm.Player.Profile.AbilityName} {gm.AbilityCooldownLeft:0}s</color>";
            GUI.Label(new Rect(vw - 624, 290, 500, 40), $"<size=22>{gm.Player.Profile.Name} · {ability}</size>", right);

            // Crosshair
            if (!gm.PlayerInVehicle && !gm.Player.Weapon.Current.Melee)
            {
                var cpos = new Vector2(vw * 0.5f, vh * 0.45f);
                MobileInput.DrawCircle(cpos, gm.Player.IsAiming ? 7f : 5f, new Color(1f, 1f, 1f, 0.85f));
            }
            if (gm.SlowMoActive)
            {
                GUI.color = new Color(0.3f, 0.9f, 1f, 0.12f);
                GUI.DrawTexture(new Rect(0, 0, vw, vh), UITextures.White);
                GUI.color = Color.white;
            }

            // Objective
            string obj = MissionManager.Instance.Objective;
            if (!string.IsNullOrEmpty(obj))
            {
                var r = new Rect(vw * 0.5f - 450, vh - 150, 900, 56);
                GUI.color = new Color(0f, 0f, 0f, 0.45f);
                GUI.DrawTexture(r, UITextures.White);
                GUI.color = Color.white;
                GUI.Label(r, obj, center);
            }

            // Toasts
            toasts.RemoveAll(t => Time.unscaledTime > t.Until);
            for (int i = 0; i < toasts.Count; i++)
            {
                var r = new Rect(vw * 0.5f - 500, 30 + i * 56, 1000, 50);
                GUI.color = new Color(0.1f, 0.05f, 0.2f, 0.6f);
                GUI.DrawTexture(r, UITextures.White);
                GUI.color = Color.white;
                GUI.Label(r, toasts[i].Text, center);
            }

            // Title card
            if (Time.unscaledTime < titleUntil && !string.IsNullOrEmpty(title))
            {
                float a = Mathf.Clamp01((titleUntil - Time.unscaledTime) * 2f);
                GUI.color = new Color(1f, 0.55f, 0.75f, a);
                GUI.Label(new Rect(0, vh * 0.3f, vw, 120), title, huge);
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.Label(new Rect(0, vh * 0.3f + 110, vw, 50), subtitle, center);
                GUI.color = Color.white;
            }

            if (gm.WheelOpen) DrawWeaponWheel(gm, vw, vh);
        }

        void DrawWeaponWheel(GameManager gm, float vw, float vh)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(new Rect(0, 0, vw, vh), UITextures.White);
            GUI.color = Color.white;
            Vector2 c = new Vector2(vw * 0.5f, vh * 0.5f);
            var all = WeaponCatalog.All;
            for (int i = 0; i < all.Length; i++)
            {
                float ang = i / (float)all.Length * Mathf.PI * 2f - Mathf.PI / 2f;
                Vector2 p = c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 230f;
                var w = all[i];
                bool owned = gm.OwnedWeapons.Contains(w.Name);
                bool current = gm.Player.Weapon.Current == w;
                string label = owned ? (current ? $"> {w.Name} <" : w.Name) : $"{w.Name}\nShop {Util.Money(w.Price)}";
                GUI.enabled = owned;
                if (GUI.Button(new Rect(p.x - 110, p.y - 70, 220, 140), label, wheelBtn))
                {
                    gm.Player.Weapon.Equip(w.Name);
                    gm.SetWheel(false);
                }
                GUI.enabled = true;
            }
            if (GUI.Button(new Rect(c.x - 80, c.y - 40, 160, 80), "Close", wheelBtn)) gm.SetWheel(false);
        }

        static void Bar(Rect r, float t, Color c)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(r, UITextures.White);
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * Mathf.Clamp01(t), r.height), UITextures.White);
            GUI.color = Color.white;
        }

        // ---------- Map drawing (shared with the pause menu) ----------

        static GUIStyle mapLabel;

        public static Vector2 WorldToMap(Rect r, Vector2 c, float mpp, Vector3 w)
            => new Vector2(r.width / 2f + (w.x - c.x) / mpp, r.height / 2f - (w.z - c.y) / mpp);

        public static Vector3 MapToWorld(Rect r, Vector2 c, float mpp, Vector2 local)
            => new Vector3(c.x + (local.x - r.width / 2f) * mpp, 0f, c.y - (local.y - r.height / 2f) * mpp);

        public static void DrawMap(Rect r, Vector2 c, float mpp, List<Vector3> route, bool large)
        {
            var gm = GameManager.Instance;
            if (mapLabel == null)
                mapLabel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 24, normal = { textColor = new Color(1, 1, 1, 0.7f) } };

            GUI.BeginGroup(r);
            var local = new Rect(0, 0, r.width, r.height);
            GUI.color = MapWater;
            GUI.DrawTexture(local, UITextures.White);

            foreach (var s in gm.City.MapShapes)
            {
                Vector2 a = WorldToMap(r, c, mpp, new Vector3(s.R.xMin, 0, s.R.yMax));
                var sr = new Rect(a.x, a.y, s.R.width / mpp, s.R.height / mpp);
                GUI.color = s.C;
                GUI.DrawTexture(sr, UITextures.White);
                if (large && s.Label != null) { GUI.color = Color.white; GUI.Label(sr, s.Label, mapLabel); }
            }

            // GPS route
            if (route != null)
                for (int i = 0; i < route.Count - 1; i++)
                    Line(WorldToMap(r, c, mpp, route[i]), WorldToMap(r, c, mpp, route[i + 1]), large ? 7f : 6f, RouteColor);

            // Blips
            var mm = MissionManager.Instance;
            if (mm.Active == null && mm.TryGetNextStart(out var startPos, out var info))
                Blip(r, c, mpp, startPos, info.Character == 1 ? MaterialLibrary.Cyan : MaterialLibrary.HotPink, 13f, true);
            var target = GpsTarget();
            if (target.HasValue) Blip(r, c, mpp, target.Value, MaterialLibrary.Gold, 11f, true);
            if (large)
            {
                Blip(r, c, mpp, gm.City.HospitalPoint, new Color(1f, 0.3f, 0.35f), 8f, false);
                Blip(r, c, mpp, gm.City.PoliceStationPoint, new Color(0.3f, 0.5f, 1f), 8f, false);
                Blip(r, c, mpp, gm.City.SafehousePoint, MaterialLibrary.Lime, 8f, false);
            }
            foreach (var v in VehicleController.All)
                if (v.IsPolice && v.AIDriver != null)
                    Blip(r, c, mpp, v.transform.position, Mathf.Repeat(Time.unscaledTime * 3f, 1f) > 0.5f ? Color.red : Color.blue, 7f, false);
            var other = gm.Protagonists[1 - gm.ActiveIndex];
            Blip(r, c, mpp, other.transform.position, other.Index == 0 ? MaterialLibrary.HotPink : MaterialLibrary.Cyan, 8f, false);

            // Player: white dot with a heading marker (no GUI rotation, which misbehaves under a scaled GUI matrix)
            Vector2 pp = WorldToMap(r, c, mpp, gm.FocusPosition);
            Vector3 fwd = gm.Focus.forward;
            Vector2 head = pp + new Vector2(fwd.x, -fwd.z).normalized * 13f;
            MobileInput.DrawCircle(pp, 12f, Color.black);
            MobileInput.DrawCircle(pp, 10f, Color.white);
            MobileInput.DrawCircle(head, 6f, MaterialLibrary.HotPink);
            GUI.color = Color.white;
            GUI.EndGroup();
        }

        static void Blip(Rect r, Vector2 c, float mpp, Vector3 w, Color col, float size, bool clampToEdge)
        {
            Vector2 p = WorldToMap(r, c, mpp, w);
            if (clampToEdge)
            {
                p.x = Mathf.Clamp(p.x, size, r.width - size);
                p.y = Mathf.Clamp(p.y, size, r.height - size);
            }
            MobileInput.DrawCircle(p, size + 2f, Color.black);
            MobileInput.DrawCircle(p, size, col);
        }

        /// <summary>Axis-aligned segments draw as one rect; diagonal ones as a row of dots.</summary>
        static void Line(Vector2 a, Vector2 b, float width, Color col)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            GUI.color = col;
            if (Mathf.Abs(d.x) < 1f || Mathf.Abs(d.y) < 1f)
            {
                var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x) - width / 2f, Mathf.Min(a.y, b.y) - width / 2f,
                    Mathf.Max(a.x, b.x) + width / 2f, Mathf.Max(a.y, b.y) + width / 2f);
                GUI.DrawTexture(rect, UITextures.White);
            }
            else
            {
                int steps = Mathf.Min(60, Mathf.CeilToInt(len / (width * 0.8f)));
                for (int i = 0; i <= steps; i++)
                {
                    Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                    GUI.DrawTexture(new Rect(p.x - width / 2f, p.y - width / 2f, width, width), UITextures.Circle);
                }
            }
            GUI.color = Color.white;
        }
    }
}
