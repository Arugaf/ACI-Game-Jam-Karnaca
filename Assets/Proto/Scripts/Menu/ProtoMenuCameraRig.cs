using UnityEngine;
using UnityEngine.InputSystem;

namespace Proto
{
    /// <summary>
    /// Gentle orbital camera sway, subtle mouse parallax, and slow zero-G rotation
    /// for the 3D space diorama in the main menu.
    /// </summary>
    public class ProtoMenuCameraRig : MonoBehaviour
    {
        [Header("Camera Sway & Parallax")]
        [SerializeField] private float swayAmplitude = 0.08f;
        [SerializeField] private float swayFrequency = 0.25f;
        [SerializeField] private float parallaxAngle = 2.2f;
        [SerializeField] private float parallaxSmoothing = 4.5f;

        [Header("Drifting 3D Bodies")]
        [SerializeField] private Transform[] driftingBodies;
        [SerializeField] private Vector3[] driftAngularVelocities;

        private Vector3 baseLocalPos;
        private Quaternion baseLocalRot;
        private Vector2 smoothedMouseOffset;

        public void Configure(Transform[] bodies, Vector3[] angularVelocities)
        {
            driftingBodies = bodies;
            driftAngularVelocities = angularVelocities;
        }

        private void Awake()
        {
            baseLocalPos = transform.localPosition;
            baseLocalRot = transform.localRotation;
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            Vector3 sway = new Vector3(
                Mathf.Sin(t * swayFrequency) * swayAmplitude,
                Mathf.Cos(t * swayFrequency * 0.77f) * (swayAmplitude * 0.6f),
                0f);
            transform.localPosition = baseLocalPos + sway;

            Vector2 targetMouse = Vector2.zero;
            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 pos = Mouse.current.position.ReadValue();
                float nx = Mathf.Clamp((pos.x / Screen.width) * 2f - 1f, -1f, 1f);
                float ny = Mathf.Clamp((pos.y / Screen.height) * 2f - 1f, -1f, 1f);
                targetMouse = new Vector2(nx, ny);
            }

            smoothedMouseOffset = Vector2.Lerp(
                smoothedMouseOffset,
                targetMouse,
                1f - Mathf.Exp(-parallaxSmoothing * dt));

            Quaternion parallaxRot = Quaternion.Euler(
                -smoothedMouseOffset.y * parallaxAngle,
                smoothedMouseOffset.x * parallaxAngle,
                0f);
            transform.localRotation = baseLocalRot * parallaxRot;

            if (driftingBodies == null || driftAngularVelocities == null)
                return;

            int count = Mathf.Min(driftingBodies.Length, driftAngularVelocities.Length);
            for (int i = 0; i < count; i++)
            {
                Transform body = driftingBodies[i];
                if (body != null)
                {
                    body.Rotate(driftAngularVelocities[i] * dt, Space.Self);
                }
            }
        }
    }
}
