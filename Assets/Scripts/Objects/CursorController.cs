using UnityEngine;
using UnityEngine.InputSystem;

public class CursorController : MonoBehaviour {
    private Mouse mouse;

    private Vector2 savedPosition;
    private bool isAnchored;
    private bool leftInteractionActive;

    public Vector2 PointerPosition {
        get {
            if (isAnchored)
                return savedPosition;

            return mouse != null
                ? mouse.position.ReadValue()
                : Vector2.zero;
        }
    }

    public bool IsInteracting { get; private set; }

    public void SetLeftInteraction(bool active) {
        leftInteractionActive = active;
    }

    private void LateUpdate() {
        mouse = Mouse.current;

        if (mouse == null)
            return;

        bool rightPressed = mouse.rightButton.isPressed;
        bool middlePressed = mouse.middleButton.isPressed;

        bool shouldAnchor =
            !leftInteractionActive &&
            (rightPressed || middlePressed);

        if (shouldAnchor && !isAnchored) {
            savedPosition = mouse.position.ReadValue();

            Cursor.lockState = CursorLockMode.Locked;
            isAnchored = true;
        }
        else if (!shouldAnchor && isAnchored) {
            Cursor.lockState = CursorLockMode.None;

            mouse.WarpCursorPosition(savedPosition);

            isAnchored = false;
        }

        IsInteracting =
            leftInteractionActive ||
            rightPressed ||
            middlePressed;

        Cursor.visible = !IsInteracting;
    }

    private void OnDisable() {
        bool wasAnchored = isAnchored;
        leftInteractionActive = false;
        isAnchored = false;

        if (wasAnchored && mouse != null)
            mouse.WarpCursorPosition(savedPosition);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void OnApplicationFocus(bool hasFocus) {
        if (!hasFocus) {
            leftInteractionActive = false;
            isAnchored = false;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
