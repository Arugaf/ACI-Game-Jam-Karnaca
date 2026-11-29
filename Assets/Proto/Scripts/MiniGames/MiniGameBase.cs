using System;
using TMPro;
using UnityEngine;

namespace Proto
{
    public abstract class MiniGameBase : MonoBehaviour
    {
        [SerializeField] protected CipherDatabase cipherDatabase;
        [SerializeField] protected MiniGameConfig miniGameConfig;
        [SerializeField] protected TMP_FontAsset uiFont;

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

        public virtual void OnEnterMiniGame(ProtoPartMetadata part) { }
        public virtual void OnExitMiniGame() { }
        public abstract void ResetPuzzle();
        public abstract void ApplyLayer(RealityType reality);
        public abstract string GetDebugExplanation();
        public virtual void SetDebugExplainVisible(bool visible) { }

        protected void NotifySolved()
        {
            Solved?.Invoke();
        }

        protected void NotifyStatus(string message)
        {
            StatusChanged?.Invoke(message);
        }
    }
}
