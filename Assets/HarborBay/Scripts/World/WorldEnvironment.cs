using UnityEngine;

namespace HarborBay
{
    public enum Weather { Clear, Cloudy, Rain, Storm }

    /// <summary>
    /// Day/night cycle (sun, sky colour, fog, neon intensity) and dynamic weather (clouds, rain, storms).
    /// Rain lowers tyre grip. A full day lasts 12 real minutes by default.
    /// </summary>
    public class WorldEnvironment : MonoBehaviour
    {
        public float TimeOfDay = 17.5f;        // hours, start at golden hour
        public float DayLengthMinutes = 12f;
        public Weather Current = Weather.Clear;

        public bool IsNight => TimeOfDay < 6f || TimeOfDay > 19.5f;
        public float GripMultiplier => Current == Weather.Rain ? 0.85f : Current == Weather.Storm ? 0.72f : 1f;

        Light sun;
        Camera cam;
        ParticleSystem rain;
        float weatherTimer, weatherBlend, lightningTimer, flash;

        static readonly Color NightSky = new Color(0.05f, 0.04f, 0.14f);
        static readonly Color DawnSky = new Color(1f, 0.55f, 0.45f);
        static readonly Color DaySky = new Color(0.5f, 0.78f, 0.95f);
        static readonly Color DuskSky = new Color(0.98f, 0.42f, 0.5f);
        static readonly Color StormSky = new Color(0.25f, 0.27f, 0.32f);

        public void Init(Camera camera)
        {
            cam = camera;
            sun = RenderSettings.sun;
            if (!sun)
            {
                foreach (var l in FindObjectsOfType<Light>()) if (l.type == LightType.Directional) { sun = l; break; }
            }
            if (!sun)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            weatherTimer = Random.Range(120f, 240f);
            BuildRain();
            ApplyPreset();
        }

        void BuildRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(cam.transform, false);
            go.transform.localPosition = new Vector3(0, 12f, 8f);
            rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = rain.main;
            main.startLifetime = 1.2f;
            main.startSpeed = 0f;
            main.startSize = 0.06f;
            main.startColor = new Color(0.75f, 0.85f, 1f, 0.6f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 2.2f;
            main.maxParticles = 1500;
            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 1f, 40f);
            var vel = rain.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.y = new ParticleSystem.MinMaxCurve(-18f);
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.lengthScale = 6f;
            r.sharedMaterial = MaterialLibrary.Neon(new Color(0.6f, 0.7f, 0.9f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void ApplyPreset()
        {
            if (!rain) return;
            var em = rain.emission;
            em.rateOverTime = Current == Weather.Storm ? GraphicsManager.RainParticles * 1.5f : GraphicsManager.RainParticles;
        }

        public void SetWeather(Weather w)
        {
            Current = w;
            ApplyPreset();
            bool wet = w == Weather.Rain || w == Weather.Storm;
            if (wet && !rain.isPlaying) rain.Play();
            if (!wet && rain.isPlaying) rain.Stop();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm && gm.Paused) return;
            float dt = Time.deltaTime;

            TimeOfDay = Mathf.Repeat(TimeOfDay + dt * 24f / (DayLengthMinutes * 60f), 24f);

            weatherTimer -= dt;
            if (weatherTimer <= 0f)
            {
                weatherTimer = Random.Range(150f, 330f);
                float r = Random.value;
                SetWeather(r < 0.55f ? Weather.Clear : r < 0.8f ? Weather.Cloudy : r < 0.95f ? Weather.Rain : Weather.Storm);
                if (Current != Weather.Clear) GameEvents.ShowToast(Current == Weather.Storm ? "A storm rolls in off the bay." : Current == Weather.Rain ? "It's starting to rain." : "Clouds are gathering.", 2f);
            }
            float targetBlend = Current == Weather.Clear ? 0f : Current == Weather.Cloudy ? 0.4f : Current == Weather.Rain ? 0.75f : 1f;
            weatherBlend = Mathf.MoveTowards(weatherBlend, targetBlend, dt * 0.1f);

            // Lightning
            if (Current == Weather.Storm)
            {
                lightningTimer -= dt;
                if (lightningTimer <= 0f)
                {
                    lightningTimer = Random.Range(6f, 16f);
                    flash = 1f;
                    AudioManager.Play2D(ProceduralAudio.Thunder, 0.8f);
                }
            }
            flash = Mathf.MoveTowards(flash, 0f, dt * 4f);

            // Sun: rises at 6, sets at 18
            float sunAngle = (TimeOfDay - 6f) / 12f * 180f;
            sun.transform.rotation = Quaternion.Euler(sunAngle, -35f, 0f);
            float dayAmount = Mathf.Clamp01(Mathf.Sin(sunAngle * Mathf.Deg2Rad) * 2.5f);

            Color sky = SkyColor(TimeOfDay);
            sky = Color.Lerp(sky, StormSky * Mathf.Lerp(0.3f, 1f, dayAmount), weatherBlend * 0.8f);
            sky = Color.Lerp(sky, Color.white, flash * 0.6f);

            Color sunCol = Color.Lerp(new Color(1f, 0.55f, 0.35f), new Color(1f, 0.96f, 0.88f), Mathf.Clamp01(dayAmount * 1.5f - 0.3f));
            sun.color = sunCol;
            sun.intensity = Mathf.Lerp(0f, 1.15f, dayAmount) * Mathf.Lerp(1f, 0.45f, weatherBlend);
            if (dayAmount <= 0.01f)
            {
                // moonlight
                sun.transform.rotation = Quaternion.Euler(50f, 140f, 0f);
                sun.color = new Color(0.55f, 0.6f, 1f);
                sun.intensity = 0.18f;
            }

            cam.backgroundColor = sky;
            RenderSettings.fogColor = sky;
            float far = GraphicsManager.FarClip;
            RenderSettings.fogStartDistance = Mathf.Lerp(far * 0.45f, 25f, weatherBlend * 0.8f);
            RenderSettings.fogEndDistance = Mathf.Lerp(far * 0.98f, far * 0.5f, weatherBlend);
            RenderSettings.ambientLight = Color.Lerp(new Color(0.22f, 0.18f, 0.35f), sky * 0.75f + new Color(0.1f, 0.1f, 0.1f), dayAmount)
                                          + Color.white * flash * 0.5f;

            MaterialLibrary.SetNeonIntensity(Mathf.Lerp(2.6f, 0.9f, dayAmount));
        }

        static Color SkyColor(float t)
        {
            if (t < 5f || t >= 20.5f) return NightSky;
            if (t < 6.5f) return Color.Lerp(NightSky, DawnSky, (t - 5f) / 1.5f);
            if (t < 8f) return Color.Lerp(DawnSky, DaySky, (t - 6.5f) / 1.5f);
            if (t < 17f) return DaySky;
            if (t < 19f) return Color.Lerp(DaySky, DuskSky, (t - 17f) / 2f);
            return Color.Lerp(DuskSky, NightSky, (t - 19f) / 1.5f);
        }
    }
}
