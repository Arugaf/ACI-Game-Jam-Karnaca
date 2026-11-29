using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class EventAudioPlayer : MonoBehaviour {
    public enum PlaybackMode {
        OneShot,
        Loop
    }

    [System.Serializable]
    public class SoundVariation {
        public AudioClip clip;
        [Range(0f, 1f)] public float weight = 1f;
    }

    [Header("Playback")] [SerializeField] private PlaybackMode mode = PlaybackMode.OneShot;
    [SerializeField] private List<SoundVariation> sounds = new();

    [Header("One Shot")] [SerializeField, Min(0f)]
    private float cooldown = 0.1f;

    [SerializeField] private bool useUnscaledTime;

    [Header("Random Pitch")] [SerializeField]
    private bool randomPitch = true;

    [SerializeField, Min(0.01f)] private float pitchMin = 0.95f;
    [SerializeField, Min(0.01f)] private float pitchMax = 1.05f;

    [Header("Random Volume")] [SerializeField]
    private bool randomVolume = true;

    [SerializeField, Range(0f, 1f)] private float volumeMin = 0.9f;
    [SerializeField, Range(0f, 1f)] private float volumeMax = 1f;

    [Header("Loop Variation")] [SerializeField, Min(0.01f)]
    private float variationInterval = 1.5f;

    [SerializeField, Min(0f)] private float variationSmoothing = 1f;
    [SerializeField] private Vector2 loopPitchRange = new(0.95f, 1.05f);
    [SerializeField] private Vector2 loopVolumeRange = new(0.9f, 1f);

    private AudioSource audioSource;
    private float nextAllowedTime;
    private float nextVariationTime;

    private float targetPitch;
    private float targetVolume;

    private bool loopPlaying;

    private void Awake() {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
    }

    private void Update() {
        if (!loopPlaying)
            return;

        UpdateLoopVariation();
    }

    // Uses the normal EventAudioPlayer volume behavior.
    public void PlayOneShot() {
        PlayOneShot(1f);
    }

    // volumeMultiplier lets the calling event scale this playback's volume.
    // Random volume variation is applied on top of this multiplier.
    public void PlayOneShot(float volumeMultiplier) {
        if (mode != PlaybackMode.OneShot)
            return;

        float time = GetCurrentTime();

        if (time < nextAllowedTime)
            return;

        AudioClip clip = GetRandomClip();

        if (clip == null)
            return;

        nextAllowedTime = time + cooldown;

        audioSource.Stop();
        audioSource.loop = false;
        audioSource.clip = clip;
        audioSource.pitch = randomPitch
            ? Random.Range(pitchMin, pitchMax)
            : 1f;

        float baseVolume = randomVolume
            ? Random.Range(volumeMin, volumeMax)
            : 1f;

        audioSource.volume = baseVolume * Mathf.Clamp01(volumeMultiplier);

        audioSource.Play();
    }

    // Call when a continuous event begins.
    public void BeginLoop() {
        if (mode != PlaybackMode.Loop || loopPlaying)
            return;

        AudioClip clip = GetRandomClip();

        if (clip == null)
            return;

        loopPlaying = true;

        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.loop = true;

        targetPitch = Random.Range(
            loopPitchRange.x, loopPitchRange.y);

        targetVolume = Random.Range(
            loopVolumeRange.x, loopVolumeRange.y);

        audioSource.pitch = targetPitch;
        audioSource.volume = targetVolume;

        nextVariationTime = GetCurrentTime() + variationInterval;

        audioSource.Play();
    }

    // Call when a continuous event ends.
    public void EndLoop() {
        if (!loopPlaying)
            return;

        loopPlaying = false;
        audioSource.Stop();
    }

    public void Stop() {
        loopPlaying = false;
        audioSource.Stop();
    }

    private void UpdateLoopVariation() {
        float time = GetCurrentTime();

        if (time >= nextVariationTime) {
            targetPitch = Random.Range(
                loopPitchRange.x, loopPitchRange.y);

            targetVolume = Random.Range(
                loopVolumeRange.x, loopVolumeRange.y);

            nextVariationTime = time + variationInterval;
        }

        float smoothing = Mathf.Max(0.01f, variationSmoothing);
        float factor = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);

        audioSource.pitch = Mathf.Lerp(
            audioSource.pitch, targetPitch, factor);

        audioSource.volume = Mathf.Lerp(
            audioSource.volume, targetVolume, factor);
    }

    private AudioClip GetRandomClip() {
        float totalWeight = 0f;

        foreach (SoundVariation sound in sounds) {
            if (sound != null && sound.clip != null)
                totalWeight += Mathf.Max(0f, sound.weight);
        }

        if (totalWeight <= 0f)
            return null;

        float roll = Random.Range(0f, totalWeight);

        foreach (SoundVariation sound in sounds) {
            if (sound == null || sound.clip == null)
                continue;

            roll -= Mathf.Max(0f, sound.weight);

            if (roll <= 0f)
                return sound.clip;
        }

        return null;
    }

    private float GetCurrentTime() {
        return useUnscaledTime ? Time.unscaledTime : Time.time;
    }

    private void OnDisable() {
        Stop();
    }
}
