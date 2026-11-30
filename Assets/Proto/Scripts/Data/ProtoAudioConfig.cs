using UnityEngine;

namespace Proto
{
    [CreateAssetMenu(fileName = "ProtoAudioConfig", menuName = "Proto/Audio Config")]
    public class ProtoAudioConfig : ScriptableObject
    {
        [Header("Music Tracks")]
        [SerializeField] private AudioClip russianTrack;
        [SerializeField] private AudioClip chineseTrack;

        [Header("Playback Settings")]
        [Range(0f, 1f)]
        [SerializeField] private float musicVolume = 0.45f;
        [Min(0.05f)]
        [SerializeField] private float crossfadeDuration = 0.6f;

        [Header("Scenes")]
        [SerializeField] private string gameplaySceneName = "Proto_Greybox";

        public AudioClip RussianTrack => russianTrack;
        public AudioClip ChineseTrack => chineseTrack;
        public float MusicVolume => musicVolume;
        public float CrossfadeDuration => crossfadeDuration;
        public string GameplaySceneName => gameplaySceneName;

#if UNITY_EDITOR
        public void Configure(AudioClip ruClip, AudioClip cnClip, float volume = 0.45f, float fadeSeconds = 0.6f, string sceneName = "Proto_Greybox")
        {
            russianTrack = ruClip;
            chineseTrack = cnClip;
            musicVolume = Mathf.Clamp01(volume);
            crossfadeDuration = Mathf.Max(0.05f, fadeSeconds);
            gameplaySceneName = sceneName;
        }
#endif
    }
}
