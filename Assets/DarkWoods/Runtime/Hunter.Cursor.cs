using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        bool lockRequested, focusLost, captured, waitForFireUp, waitForGuardUp;
        int captureFrame = -1;

        // A cinematic can request either mode. A pointer layer always wins, including
        // a menu over a Sonny reply (the reply itself allows looking around).
        bool WantsCapture => lockRequested && !focusLost && !bag && !wheel && !map && !tuning &&
            framingPanel == null && !(dev && dev.Popup) && !(playerMenu && playerMenu.MenuOpen) &&
            (!StoryLocked || waitingForReply);

        public void Lock(bool value)
        {
            lockRequested = value;
            RefreshCursor();
        }

        void OnApplicationFocus(bool focused)
        {
            focusLost = !focused;
            if (Current != this) return;
            if (!focused) captured = false;
            else RefreshCursor();
        }

        void RefreshCursor()
        {
            if (Current != this || focusLost) return;
            bool next = WantsCapture;
            if (next && !captured)
            {
                captureFrame = Time.frameCount;
                waitForFireUp = A("Fire").IsPressed();
                waitForGuardUp = A("Guard").IsPressed();
            }
            captured = next;

            // Escape, an OS focus change or a UI callback can undo a same-frame lock.
            // Reconcile only differences and never claim the pointer in another window.
            if (!Application.isFocused) return;
            var mode = captured ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != mode) Cursor.lockState = mode;
            if (Cursor.visible == captured) Cursor.visible = !captured;
        }

        void UpdateCursor()
        {
            // A panel can close under another freeze (e.g. a cutscene). Once the
            // last owner goes away, resume even if it never issued a second Lock.
            if (!lockRequested && !Frozen && !wheel && !(dev && dev.Popup)) lockRequested = true;
            RefreshCursor();
            if (!captured || (captureFrame != Time.frameCount && !waitForFireUp && !waitForGuardUp)) return;
            var fire = A("Fire");
            var guardAction = A("Guard");
            if (captureFrame == Time.frameCount)
            {
                waitForFireUp |= fire.IsPressed();
                waitForGuardUp |= guardAction.IsPressed();
                return;
            }
            // A fresh press can follow a release between two rendered frames.
            if (!fire.IsPressed() || fire.WasPressedThisFrame()) waitForFireUp = false;
            if (!guardAction.IsPressed() || guardAction.WasPressedThisFrame()) waitForGuardUp = false;
        }

        bool CanFireInput => captured && captureFrame != Time.frameCount && !waitForFireUp;
        bool CanGuardInput => captured && captureFrame != Time.frameCount && !waitForGuardUp;
    }
}
