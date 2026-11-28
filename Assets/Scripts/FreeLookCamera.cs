using UnityEngine;
using UnityEngine.InputSystem;

public class FreeLookCamera : MonoBehaviour {
    [SerializeField] private float sensitivity = 0.15f;

    private float yaw;
    private float pitch;

    private void Start() {
        Vector3 angles = transform.eulerAngles;

        yaw = angles.y;
        pitch = angles.x;
    }

    private void Update() {
        Mouse mouse = Mouse.current;

        if (mouse == null || !mouse.middleButton.isPressed)
            return;

        Vector2 delta = mouse.delta.ReadValue();

        yaw += delta.x * sensitivity;
        pitch -= delta.y * sensitivity;

        transform.rotation =
            Quaternion.AngleAxis(yaw, Vector3.up) *
            Quaternion.AngleAxis(pitch, Vector3.right);
    }
}