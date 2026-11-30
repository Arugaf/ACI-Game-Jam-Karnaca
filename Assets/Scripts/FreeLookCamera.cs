using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class FreeLookCamera : MonoBehaviour {
    [SerializeField] private float sensitivity = 0.15f;
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;

    private float yaw;
    private float pitch;

    private void Start() {
        Vector3 angles = transform.eulerAngles;

        yaw = angles.y;
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;
    }

    private void Update() {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        Mouse mouse = Mouse.current;

        if (mouse == null || !mouse.middleButton.isPressed)
            return;

        Vector2 delta = mouse.delta.ReadValue();

        yaw += delta.x * sensitivity;
        // pitch = Mathf.Clamp(pitch - delta.y * sensitivity, minPitch, maxPitch);
        pitch -= delta.y * sensitivity;

        transform.rotation =
            Quaternion.AngleAxis(yaw, Vector3.up) *
            Quaternion.AngleAxis(pitch, Vector3.right);
    }
}
