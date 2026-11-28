using UnityEngine;

namespace IslandGame
{
    // Camera cue channel (OOP audit 2026-11-24, section C; tutorial camera spike).
    // A pushed shot replaces the view-mode preset until PopCue. While a cue is on, the side-only follow rules
    // (look-ahead and ground framing) are off, so the shot values are used as they are.
    // blendSeconds <= 0 cuts (rotation and position jump in the next Tick); otherwise the existing transition blends
    // from the current camera to the shot over blendSeconds.
    // Without a cue (never pushed: cueSerial -1) the controller behaves exactly as before.
    // Zone combat spike (2026-11-25): a cue blend starts from the old pivot *relative to the hero* (cueFromOffset), so a
    // hero who keeps running during a smooth change is not left behind by a blend toward a fixed world point.
    public sealed partial class BattleCameraController
    {
        bool hasCue;
        Preset cue;
        float cueBlend = -1;
        int cueSerial = -1;
        Vector3 cueFromOffset;

        public bool HasCue => hasCue;
        public Preset CueShot => cue;

        // A view-mode change (SetViewMode) starts a new serial and uses transitionDuration again.
        float BlendSeconds => cueSerial == TransitionSerial ? cueBlend : transitionDuration;

        // Start point of the pivot blend: hero-relative for a cue blend, the fixed old position for a view-mode change.
        Vector3 TransitionFrom => cueSerial == TransitionSerial ? new Vector3(pose.x, ground, pose.z) + cueFromOffset : transitionFromPosition;

        public void PushCue(Preset shot, float blendSeconds)
        {
            cue = shot;
            hasCue = true;
            BeginCueBlend(blendSeconds);
        }

        public void PopCue(float blendSeconds)
        {
            if (!hasCue)
            {
                return;
            }

            hasCue = false;
            BeginCueBlend(blendSeconds);
        }

        // Changes the pushed shot's values without starting a new blend (a slow per-frame drift such as the path yaw).
        public void RetargetCue(Preset shot)
        {
            if (hasCue)
            {
                cue = shot;
            }
        }

        void BeginCueBlend(float blendSeconds)
        {
            TransitionSerial++;
            from = current;
            from.distance = CurrentDistance;
            fromRotation = transform.rotation;
            transitionFromPosition = transform.position;
            cueFromOffset = transform.position - new Vector3(pose.x, ground, pose.z);
            blendAge = 0;
            cueBlend = Mathf.Max(0, blendSeconds);
            cueSerial = TransitionSerial;
            if (cueBlend <= 0)
            {
                CutFollowState();
            }
        }

        // A cut starts the follow fresh at the new shot: no smoothing carried over from the old one.
        void CutFollowState()
        {
            initialized = false;
            CurrentLookAhead = 0;
            lookVelocity = 0;
            xVelocity = yVelocity = zVelocity = zoomVelocity = 0;
        }
    }
}
