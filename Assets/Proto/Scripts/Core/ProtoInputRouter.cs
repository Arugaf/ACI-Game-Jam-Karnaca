using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Proto
{
    public enum ProtoControlMode
    {
        Explore,
        MiniGame,
        Dictionary
    }

    public class ProtoInputRouter : MonoBehaviour
    {
        [SerializeField] private AssemblyInteractionController interactionController;
        [SerializeField] private FreeLookCamera freeLookCamera;
        [SerializeField] private CursorController cursorController;

        public ProtoControlMode CurrentMode { get; private set; } = ProtoControlMode.Explore;
        public event Action<ProtoControlMode> OnModeChanged;

        public void Configure(
            AssemblyInteractionController interaction,
            FreeLookCamera freeLook,
            CursorController cursor)
        {
            interactionController = interaction;
            freeLookCamera = freeLook;
            cursorController = cursor;
        }

        public void SetMode(ProtoControlMode mode)
        {
            if (CurrentMode == mode)
                return;

            CurrentMode = mode;

            bool exploreActive = mode == ProtoControlMode.Explore;
            if (interactionController != null)
                interactionController.enabled = exploreActive;
            if (freeLookCamera != null)
                freeLookCamera.enabled = exploreActive;
            if (cursorController != null)
                cursorController.enabled = exploreActive;

            OnModeChanged?.Invoke(CurrentMode);
        }

        public bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
