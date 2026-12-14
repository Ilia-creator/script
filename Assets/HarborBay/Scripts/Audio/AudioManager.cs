using UnityEngine;

namespace HarborBay
{
    /// <summary>Pooled one-shot 3D/2D sound playback.</summary>
    public class AudioManager : MonoBehaviour
    {
        static AudioManager instance;
        AudioSource[] pool;
        AudioSource ui;
        int next;

        public static void Create()
        {
            ProceduralAudio.Init();
            var go = new GameObject("AudioManager");
            instance = go.AddComponent<AudioManager>();
            instance.pool = new AudioSource[16];
            for (int i = 0; i < instance.pool.Length; i++)
            {
                var s = new GameObject("Sfx").AddComponent<AudioSource>();
                s.transform.SetParent(go.transform, false);
                s.spatialBlend = 1f;
                s.minDistance = 4f;
                s.maxDistance = 150f;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.playOnAwake = false;
                instance.pool[i] = s;
            }
            instance.ui = go.AddComponent<AudioSource>();
            instance.ui.spatialBlend = 0f;
            instance.ui.playOnAwake = false;
        }

        public static void Play3D(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (!instance || !clip) return;
            var s = instance.pool[instance.next];
            instance.next = (instance.next + 1) % instance.pool.Length;
            s.transform.position = pos;
            s.pitch = pitch * Random.Range(0.94f, 1.06f);
            s.volume = volume * GameSettings.SfxVolume;
            s.clip = clip;
            s.Play();
        }

        public static void Play2D(AudioClip clip, float volume = 1f)
        {
            if (!instance || !clip) return;
            instance.ui.PlayOneShot(clip, volume * GameSettings.SfxVolume);
        }
    }

    /// <summary>In-car radio with original procedurally generated stations. Plays while the player drives.</summary>
    public class RadioSystem : MonoBehaviour
    {
        public static RadioSystem Instance { get; private set; }
        public int StationIndex { get; private set; }
        public bool Off => StationIndex >= ProceduralAudio.Stations.Length;
        public string StationName => Off ? "Radio Off" : ProceduralAudio.Stations[StationIndex].Name;

        AudioSource source;
        bool playing;

        void Awake()
        {
            Instance = this;
            source = gameObject.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.loop = true;
            source.playOnAwake = false;
            StationIndex = PlayerPrefs.GetInt("hb_radio", 0);
        }

        public void NextStation()
        {
            StationIndex = (StationIndex + 1) % (ProceduralAudio.Stations.Length + 1);
            PlayerPrefs.SetInt("hb_radio", StationIndex);
            if (playing) StartStation();
            GameEvents.ShowToast(Off ? "Radio Off" : StationName + "  ·  " + ProceduralAudio.Stations[StationIndex].Genre, 1.6f);
        }

        void StartStation()
        {
            if (Off) { source.Stop(); return; }
            source.clip = ProceduralAudio.MakeStationClip(ProceduralAudio.Stations[StationIndex]);
            // Jump into the loop at a "live" position so it feels like a broadcast already in progress
            source.time = (Time.time * 0.37f) % source.clip.length;
            source.Play();
        }

        void Update()
        {
            var gm = GameManager.Instance;
            bool shouldPlay = gm && gm.PlayerInVehicle && !gm.Paused;
            if (shouldPlay != playing)
            {
                playing = shouldPlay;
                if (playing) StartStation();
                else source.Pause();
            }
            source.volume = GameSettings.MusicVolume * 0.7f;
        }
    }
}
