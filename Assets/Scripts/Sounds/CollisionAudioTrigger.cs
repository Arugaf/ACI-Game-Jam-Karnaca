using UnityEngine;

[RequireComponent(typeof(EventAudioPlayer))]
public sealed class CollisionAudioTrigger : MonoBehaviour {
    [Header("References")] [SerializeField]
    private AssemblySystem assemblySystem;

    [Header("Collision")] [SerializeField, Min(0f)]
    private float minImpactSpeed = 0.5f;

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
        Debug.Log(
            $"[CollisionAudio] Collision detected: '{name}' <-> " +
            $"'{collision.gameObject.name}', " +
            $"RelativeVelocity={collision.relativeVelocity.magnitude:F2}",
            this);

        if (audioPlayer == null || assemblySystem == null || ownPart == null)
            return;

        if (collision.relativeVelocity.magnitude < minImpactSpeed) {
            Debug.Log("[CollisionAudio] Rejected: impact too weak.");
            return;
        }

        AssemblyPart otherPart =
            collision.gameObject.GetComponentInParent<AssemblyPart>();

        if (otherPart == null) {
            Debug.Log("[CollisionAudio] Rejected: other object is not a satellite part.");
            return;
        }

        AssemblyGroup ownGroup = assemblySystem.GetGroup(ownPart);
        AssemblyGroup otherGroup = assemblySystem.GetGroup(otherPart);

        if (ownGroup == null || otherGroup == null) {
            Debug.Log("[CollisionAudio] Rejected: assembly group not found.");
            return;
        }

        if (ownGroup == otherGroup) {
            Debug.Log("[CollisionAudio] Rejected: same assembly group.");
            return;
        }

        Debug.Log("[CollisionAudio] Accepted! Playing sound.");

        audioPlayer.PlayOneShot();
    }
}
