using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Proto
{
    public abstract class MiniGameBase : MonoBehaviour
    {
        [SerializeField] protected CipherDatabase cipherDatabase;
        [SerializeField] protected MiniGameConfig miniGameConfig;
        [SerializeField] protected TMP_FontAsset uiFont;

        protected DictionaryBoardController dictionaryBoard;

        public event Action Solved;
        public event Action<string> StatusChanged;

        public abstract int PartIndex { get; }
        public abstract string DisplayTitle { get; }
        public virtual bool IsWorldSpaceModelPuzzle => false;

        public void ConfigureBase(CipherDatabase db, MiniGameConfig config, TMP_FontAsset font)
        {
            cipherDatabase = db;
            miniGameConfig = config;
            uiFont = font;
        }

        public void SetDictionaryBoard(DictionaryBoardController board)
        {
            dictionaryBoard = board;
        }

        public virtual void OnEnterMiniGame(ProtoPartMetadata part) { }
        public virtual void OnExitMiniGame() { }
        public abstract void ResetPuzzle();
        public abstract void ApplyLayer(RealityType reality);
        public virtual void RefreshCipherHints() { }
        public abstract string GetDebugExplanation();
        public virtual void SetDebugExplainVisible(bool visible) { }

        protected bool IsCipherDecoded(string cipherId)
        {
            return dictionaryBoard != null && dictionaryBoard.IsCipherCorrectlyDecoded(cipherId);
        }

        protected static string FormatSingleCipherWithQuestionMark(
            string cipherText,
            bool isDecoded,
            string qColorHex = "#FFCC4D")
        {
            if (isDecoded)
                return cipherText;

            return $"<color={qColorHex}><size=65%>?</size></color>\n{cipherText}";
        }

        protected static string FormatInlineCipherWithQuestionMark(
            string cipherText,
            bool isDecoded,
            string qColorHex = "#FFCC4D")
        {
            if (isDecoded)
                return cipherText;

            return $"{cipherText}<sup><color={qColorHex}>?</color></sup>";
        }

        protected void NotifySolved()
        {
            Solved?.Invoke();
        }

        protected void NotifyStatus(string message)
        {
            StatusChanged?.Invoke(message);
        }

        protected static AssemblyGroup ResolveActiveGroup(
            Transform partRoot,
            ref AssemblyPart cachedPart,
            ref AssemblySystem system)
        {
            if (partRoot == null)
                return null;

            if (cachedPart == null)
                cachedPart = partRoot.GetComponent<AssemblyPart>();

            if (system == null)
                system = FindAnyObjectByType<AssemblySystem>();

            if (system != null && cachedPart != null)
            {
                AssemblyGroup resolved = system.GetGroup(cachedPart);
                if (resolved != null)
                    return resolved;
            }

            return partRoot.GetComponentInParent<AssemblyGroup>();
        }

        protected static void SetCollidersEnabled(Collider[] cols, bool enabled)
        {
            if (cols == null)
                return;

            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null)
                    cols[i].enabled = enabled;
            }
        }

        protected static void EnterWorldModelFocus(
            Transform partRoot,
            Transform focusFace,
            ref AssemblyPart cachedPart,
            ref AssemblySystem system,
            Camera cam,
            float focusDistance,
            out AssemblyGroup activeGroup,
            out Rigidbody fallbackBody)
        {
            activeGroup = ResolveActiveGroup(partRoot, ref cachedPart, ref system);
            fallbackBody = null;
            Rigidbody targetBody = null;

            if (activeGroup != null)
            {
                activeGroup.Cache();
                targetBody = activeGroup.Body;
                if (activeGroup.ZeroGravity != null)
                {
                    activeGroup.ZeroGravity.SetGrabbed(true);
                }
                else if (targetBody != null)
                {
                    targetBody.linearVelocity = Vector3.zero;
                    targetBody.angularVelocity = Vector3.zero;
                    targetBody.isKinematic = true;
                }
            }
            else if (partRoot != null)
            {
                fallbackBody = partRoot.GetComponentInParent<Rigidbody>();
                targetBody = fallbackBody;
                if (fallbackBody != null)
                {
                    fallbackBody.linearVelocity = Vector3.zero;
                    fallbackBody.angularVelocity = Vector3.zero;
                    fallbackBody.isKinematic = true;
                }
            }

            if (partRoot != null && cam != null)
            {
                Transform camT = cam.transform;
                Transform moveRoot = activeGroup != null ? activeGroup.transform : partRoot;
                Transform face = focusFace != null ? focusFace : partRoot;

                Vector3 targetFacePos = camT.position + camT.forward * focusDistance;
                Quaternion targetFaceRot = Quaternion.LookRotation(targetFacePos - camT.position, camT.up);

                Quaternion deltaRotation = targetFaceRot * Quaternion.Inverse(face.rotation);
                Quaternion newRootRotation = deltaRotation * moveRoot.rotation;
                Vector3 newRootPosition = targetFacePos + deltaRotation * (moveRoot.position - face.position);

                moveRoot.SetPositionAndRotation(newRootPosition, newRootRotation);
                if (targetBody != null)
                {
                    targetBody.position = newRootPosition;
                    targetBody.rotation = newRootRotation;
                }
                Physics.SyncTransforms();
            }
        }

        protected static void ExitWorldModelFocus(
            ref AssemblyGroup activeGroup,
            ref Rigidbody fallbackBody)
        {
            if (activeGroup != null)
            {
                Rigidbody body = activeGroup.Body;
                if (body != null)
                {
                    body.position = activeGroup.transform.position;
                    body.rotation = activeGroup.transform.rotation;
                }

                if (activeGroup.ZeroGravity != null)
                {
                    activeGroup.ZeroGravity.SetGrabbed(false);
                }
                else if (body != null)
                {
                    body.isKinematic = false;
                    body.ResetInertiaTensor();
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.WakeUp();
                }
            }
            else if (fallbackBody != null)
            {
                fallbackBody.isKinematic = false;
                fallbackBody.linearVelocity = Vector3.zero;
                fallbackBody.angularVelocity = Vector3.zero;
                fallbackBody.WakeUp();
            }

            activeGroup = null;
            fallbackBody = null;
        }

        protected static bool RaycastClosestInMap(
            Camera cam,
            Vector2 screenPos,
            float maxDistance,
            RaycastHit[] hitBuffer,
            Dictionary<Collider, int> map,
            out int matchedIndex)
        {
            matchedIndex = -1;
            if (cam == null || hitBuffer == null || map == null)
                return false;

            Ray ray = cam.ScreenPointToRay(screenPos);
            int hitCount = Physics.RaycastNonAlloc(ray, hitBuffer, maxDistance);
            float bestDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = hitBuffer[i].collider;
                if (col == null)
                    continue;

                if (map.TryGetValue(col, out int idx) && hitBuffer[i].distance < bestDist)
                {
                    bestDist = hitBuffer[i].distance;
                    matchedIndex = idx;
                }
            }

            return matchedIndex >= 0;
        }

        protected static void SetRendererColor(Renderer rend, MaterialPropertyBlock block, Color color)
        {
            if (rend == null || block == null)
                return;

            // Clear any submesh-0 highlight block left by ObjectHighlight so the indicator color shows cleanly.
            rend.SetPropertyBlock(null, 0);
            rend.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            rend.SetPropertyBlock(block);
            block.Clear();
        }
    }
}
