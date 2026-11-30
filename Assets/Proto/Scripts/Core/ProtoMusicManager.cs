using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Proto
{
    /// <summary>
    /// Persistent background music manager that survives scene loads and crossfades
    /// between the Russian ([Р]) and Chinese ([К]) space blues tracks.
    /// Must reside on a root GameObject so DontDestroyOnLoad works.
    /// </summary>
    public class ProtoMusicManager : MonoBehaviour
    {
        private const string MusicEnabledPrefKey = "Proto_MusicEnabled";

        public static ProtoMusicManager Instance { get; private set; }

        [SerializeField] private ProtoAudioConfig config;

        private AudioSource ruSource;
        private AudioSource cnSource;
        private RealityManager boundRealityManager;
        private float currentBlend;
        private float targetBlend;

        public bool IsMusicEnabled { get; private set; } = true;
        public event Action<bool> MusicEnabledChanged;

        public void Configure(ProtoAudioConfig audioConfig)
        {
            config = audioConfig;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            IsMusicEnabled = PlayerPrefs.GetInt(MusicEnabledPrefKey, 1) == 1;
            InitializeAudioSources();
            BindSceneRealityManager();
            ApplyPlaybackState();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            UnbindRealityManager();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (ruSource == null || cnSource == null || config == null)
                return;

            float fadeDuration = Mathf.Max(0.05f, config.CrossfadeDuration);
            currentBlend = Mathf.MoveTowards(currentBlend, targetBlend, Time.unscaledDeltaTime / fadeDuration);
            ApplyVolumes();
        }

        public void ToggleMusic()
        {
            SetMusicEnabled(!IsMusicEnabled);
        }

        public void SetMusicEnabled(bool enabled)
        {
            if (IsMusicEnabled == enabled)
                return;

            IsMusicEnabled = enabled;
            PlayerPrefs.SetInt(MusicEnabledPrefKey, IsMusicEnabled ? 1 : 0);
            PlayerPrefs.Save();

            ApplyPlaybackState();
            MusicEnabledChanged?.Invoke(IsMusicEnabled);
        }

        private void InitializeAudioSources()
        {
            AudioSource[] existing = GetComponents<AudioSource>();
            ruSource = existing.Length > 0 ? existing[0] : gameObject.AddComponent<AudioSource>();
            cnSource = existing.Length > 1 ? existing[1] : gameObject.AddComponent<AudioSource>();

            ConfigureSource(ruSource, config != null ? config.RussianTrack : null);
            ConfigureSource(cnSource, config != null ? config.ChineseTrack : null);

            if (config != null)
            {
                if (ruSource.clip != null && !ruSource.isPlaying)
                    ruSource.Play();

                if (cnSource.clip != null && !cnSource.isPlaying)
                    cnSource.Play();
            }
        }

        private static void ConfigureSource(AudioSource source, AudioClip clip)
        {
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            BindSceneRealityManager();
            ApplyPlaybackState();
        }

        private void BindSceneRealityManager()
        {
            UnbindRealityManager();
            boundRealityManager = FindAnyObjectByType<RealityManager>();
            if (boundRealityManager != null)
            {
                boundRealityManager.RealityChanged += HandleRealityChanged;
                targetBlend = boundRealityManager.CurrentReality == RealityType.B ? 1f : 0f;
            }
            else
            {
                targetBlend = 0f;
            }
        }

        private void UnbindRealityManager()
        {
            if (boundRealityManager != null)
            {
                boundRealityManager.RealityChanged -= HandleRealityChanged;
                boundRealityManager = null;
            }
        }

        private void HandleRealityChanged(RealityType reality)
        {
            targetBlend = reality == RealityType.B ? 1f : 0f;
        }

        private void ApplyPlaybackState()
        {
            if (ruSource == null || cnSource == null)
                return;

            bool muted = !IsMusicEnabled;
            ruSource.mute = muted;
            cnSource.mute = muted;

            if (!muted)
            {
                if (ruSource.clip != null && !ruSource.isPlaying)
                    ruSource.Play();
                if (cnSource.clip != null && !cnSource.isPlaying)
                    cnSource.Play();
            }

            ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float baseVol = config != null ? config.MusicVolume : 0.45f;
            bool hasCn = cnSource.clip != null;

            if (hasCn)
            {
                ruSource.volume = baseVol * (1f - currentBlend);
                cnSource.volume = baseVol * currentBlend;
            }
            else
            {
                ruSource.volume = baseVol;
                cnSource.volume = 0f;
            }
        }
    }
}
