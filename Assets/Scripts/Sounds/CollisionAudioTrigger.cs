using UnityEngine;

[RequireComponent(typeof(EventAudioPlayer))]
public sealed class CollisionAudioTrigger : MonoBehaviour {
    [Header("References")] [SerializeField]
    private AssemblySystem assemblySystem;

    [Header("Collision Strength")] [SerializeField, Min(0f)]
    private float minImpactImpulse = 0.1f;

    [SerializeField, Min(0.01f)] private float maxImpactImpulse = 5f;

    [SerializeField] private AnimationCurve impactVolumeCurve =
        AnimationCurve.Linear(0f, 0.15f, 1f, 1f);

    private EventAudioPlayer audioPlayer;
    private AssemblyPart ownPart;

    private void Awake() {
        audioPlayer = GetComponent<EventAudioPlayer>();
        ownPart = GetComponentInParent<AssemblyPart>();

        if (assemblySystem == null)
            assemblySystem = FindAnyObjectByType<AssemblySystem>();

        Debug.Log(
            $"[CollisionAudio] Initialized on '{name}'. " +
            $"Part='{(ownPart != null ? ownPart.name : "NULL")}', " +
            $"AudioPlayer='{(audioPlayer != null ? "OK" : "NULL")}', " +
            $"AssemblySystem='{(assemblySystem != null ? "OK" : "NULL")}'",
            this);
    }

    private void OnCollisionEnter(Collision collision) {
        float impactImpulse = collision.impulse.magnitude;

        Debug.Log(
            $"[CollisionAudio] Collision detected: '{name}' <-> " +
            $"'{collision.gameObject.name}', " +
            $"Impulse={impactImpulse:F3}, " +
            $"RelativeVelocity={collision.relativeVelocity.magnitude:F2}",
            this);

        if (audioPlayer == null || assemblySystem == null || ownPart == null)
            return;

        if (impactImpulse < minImpactImpulse) {
            Debug.Log(
                $"[CollisionAudio] Rejected: impact too weak " +
                $"({impactImpulse:F3} < {minImpactImpulse:F3}).",
                this);
            return;
        }

        AssemblyPart otherPart =
            collision.gameObject.GetComponentInParent<AssemblyPart>();

        if (otherPart == null) {
            Debug.Log("[CollisionAudio] Rejected: other object is not a satellite part.", this);
            return;
        }

        AssemblyGroup ownGroup = assemblySystem.GetGroup(ownPart);
        AssemblyGroup otherGroup = assemblySystem.GetGroup(otherPart);

        if (ownGroup == null || otherGroup == null) {
            Debug.Log("[CollisionAudio] Rejected: assembly group not found.", this);
            return;
        }

        if (ownGroup == otherGroup) {
            Debug.Log("[CollisionAudio] Rejected: same assembly group.", this);
            return;
        }

        float safeMaxImpulse = Mathf.Max(
            maxImpactImpulse, minImpactImpulse + 0.01f);

        float normalizedImpact = Mathf.InverseLerp(
            minImpactImpulse, safeMaxImpulse, impactImpulse);

        float volumeMultiplier = Mathf.Clamp01(
            impactVolumeCurve.Evaluate(normalizedImpact));

        Debug.Log(
            $"[CollisionAudio] Accepted. " +
            $"NormalizedImpact={normalizedImpact:F2}, " +
            $"VolumeMultiplier={volumeMultiplier:F2}.",
            this);

        audioPlayer.PlayOneShot(volumeMultiplier);
    }
}
