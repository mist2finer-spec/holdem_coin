using UnityEngine;

namespace IslandGame
{
    // Camera spike (2026-11-24, throwaway): switches camera shots in the tutorial spike scene and makes the HUD pad
    // camera-relative there. Only the spike scene has this component; other scenes keep the rig and the input as before.
    // - Section triggers (hero x) pick the shot; editor keys F1-F4 pick S0-S3 by hand, F5 goes back to the triggers,
    //   F6 toggles cut / smooth.
    // - A rig shot pops the cue (the game side rig); other shots push their preset (BattleCameraController.PushCue).
    // - hideCeiling hides the tutorial ceiling object while that shot is on (the cheap option, measured in the report).
    [DisallowMultipleComponent]
    public sealed class TutorialCameraSpikeDirector : MonoBehaviour, IHudMoveFilter
    {
        [SerializeField] TutorialStageEntry entry;
        [SerializeField] TutorialCameraShotSet shotSet;
        [SerializeField] GameObject ceiling;

        CameraRelativeMoveInput input;
        TutorialCameraShotTrack track;
        BattleCameraController rig;
        Transform hero;
        IslandApp registered;
        int activeShot = -1;
        bool smooth;

        public int ActiveShot => activeShot;
        public int ManualShot => track != null ? track.Manual : -1;
        public bool Smooth => smooth;
        public CameraRelativeMoveInput MoveInput => input;

        public void Configure(TutorialStageEntry stageEntry, TutorialCameraShotSet shots, GameObject ceilingObject)
        {
            entry = stageEntry;
            shotSet = shots;
            ceiling = ceilingObject;
        }

        // -1 = back to the section triggers.
        public void SelectShot(int shot)
        {
            EnsureState();
            track.SetManual(shot);
        }

        public void SetSmooth(bool on)
        {
            smooth = on;
        }

        void Awake()
        {
            EnsureState();
        }

        void EnsureState()
        {
            if (input != null || !shotSet)
            {
                return;
            }

            smooth = shotSet.smooth;
            input = new CameraRelativeMoveInput(shotSet.deadzoneDegrees);
            track = new TutorialCameraShotTrack(shotSet.triggers, shotSet.shots.Length);
        }

        // Update runs before NativeBattle's LateUpdate ticks the rig, so a shot change is seen in the same frame.
        void Update()
        {
            EnsureState();
            if (input == null || !entry || !entry.App)
            {
                return;
            }

            ReadEditorKeys();
            if (!Bind())
            {
                return;
            }

            int wanted = track.ShotAt(hero.position.x);
            if (wanted != activeShot)
            {
                Apply(wanted, activeShot < 0 || !smooth ? 0 : shotSet.smoothSeconds);
            }
        }

        bool Bind()
        {
            var app = entry.App;
            if (registered != app)
            {
                app.SetMoveFilter(this);
                registered = app;
            }

            var battle = app.HudBattle;
            rig = battle ? battle.CameraRig : null;
            var view = battle ? battle.GetComponent<Battle3DView>() : null;
            hero = view ? view.HeroTarget : null;
            return rig && hero;
        }

        void Apply(int shot, float blendSeconds)
        {
            activeShot = shot;
            var data = shotSet.shots[shot];
            if (data.useRig)
            {
                rig.PopCue(blendSeconds);
            }
            else
            {
                rig.PushCue(data.preset, blendSeconds);
            }

            if (ceiling)
            {
                ceiling.SetActive(!data.hideCeiling);
            }
        }

        // The shot whose screen the player reads: its target values (a rig shot = the rig's side preset).
        BattleCameraController.Preset CurrentShot()
        {
            if (activeShot < 0 || !rig)
            {
                return new BattleCameraController.Preset(10, 0, 20, 12, Vector3.zero);
            }

            var data = shotSet.shots[activeShot];
            return data.useRig ? rig.side : data.preset;
        }

        public Vector2 FilterMove(Vector2 pad)
        {
            if (input == null)
            {
                return pad;
            }

            return new Vector2(input.Resolve(pad, CurrentShot(), shotSet.pathTangent), 0);
        }

        public int FilterEvade(int screenDirection, float currentMove)
        {
            if (input == null)
            {
                return screenDirection;
            }

            return input.Evade(screenDirection, currentMove, CurrentShot(), shotSet.pathTangent);
        }

        void ReadEditorKeys()
        {
#if UNITY_EDITOR
            for (int i = 0; i < 4; i++)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.F1 + i))
                {
                    track.SetManual(i);
                }
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.F5))
            {
                track.SetManual(-1);
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.F6))
            {
                SetSmooth(!smooth);
            }
#endif
        }

        void OnDestroy()
        {
            if (registered)
            {
                registered.SetMoveFilter(null);
            }

            if (rig)
            {
                rig.PopCue(0);
            }

            if (ceiling)
            {
                ceiling.SetActive(true);
            }
        }
    }
}
