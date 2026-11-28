using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame
{
    // Zone combat camera spike (2026-11-25, throwaway): in a mountain zone the shot follows the wave data
    // (ZoneWaveShotPlan) and the HUD pad is camera-relative along the real path direction at the hero.
    // Added at run time only (ZoneCombatSpikeBootstrap in the editor, ZoneCombatSpikeRuntimeHost with the build define);
    // no scene holds it. Without it the rig and input are unchanged.
    // Editor keys: F1 side, F2 front diagonal, F3 back diagonal, F4 event (high quarter), F5 back to the wave data,
    // F6 cut / smooth, F7 path yaw on / off. (The mirrored quarter is held by SetManual: camera tuner key M.)
    // Side: the rig's own side (pop the cue) unless the shot set's side override is on (camera tuner); then it is a cue too.
    [DisallowMultipleComponent]
    public sealed class ZoneCombatCameraSpike : MonoBehaviour, IHudMoveFilter
    {
        const int Auto = -1;

        IslandApp app;
        ZoneCombatShotSet set;
        ZoneWaveShotPlan plan;
        CameraRelativeMoveInput input;
        readonly ZoneWaveSnapshot waves = new ZoneWaveSnapshot();
        readonly PathTangentSampler path = new PathTangentSampler();
        readonly ZoneCombatStateView view = new ZoneCombatStateView();
        BattleCameraController rig;
        JObject lastMap;
        int lastRoom = -1;
        int manual = Auto;
        bool registered;
        bool smooth;
        bool alignYaw;
        bool cueOn;
        float pathYaw;
        float pathYawVelocity;

        public bool Applied { get; private set; }
        public ZoneShotKind ActiveShot { get; private set; } = ZoneShotKind.Side;
        public ZoneWaveShotPlan Plan => plan;
        public ZoneWaveSnapshot Waves => waves;
        public Vector2 Tangent { get; private set; } = Vector2.right;
        public float PathYaw => pathYaw;
        public bool Smooth => smooth;
        public bool AlignYaw => alignYaw;
        public int Manual => manual;
        public CameraRelativeMoveInput MoveInput => input;
        public ZoneCombatShotSet Set => set;

        public bool IsBoundTo(IslandApp client)
        {
            return client && app == client;
        }

        // (Re)binds to a game client. A scene change destroys the old IslandApp (TutorialSchool -> Island): the old
        // registration and shot are dropped and the wave state starts fresh; the tester's manual/smooth/yaw choice is kept.
        public void Initialize(IslandApp client, ZoneCombatShotSet shots)
        {
            bool first = plan == null;
            Release();
            app = client;
            set = shots;
            plan = new ZoneWaveShotPlan(shots.returnDelay);
            input = new CameraRelativeMoveInput(shots.deadzoneDegrees);
            if (first)
            {
                smooth = shots.smooth;
                alignYaw = shots.alignYawToPath;
            }
        }

        // -1 = follow the wave data; otherwise a ZoneShotKind held by hand (captures, editor keys).
        public void SetManual(int shot)
        {
            manual = shot >= 0 && shot <= (int)ZoneShotKind.QuarterMirrored ? shot : Auto;
        }

        public void SetSmooth(bool on)
        {
            smooth = on;
        }

        public void SetAlignYaw(bool on)
        {
            alignYaw = on;
        }

        public void BeginEvent()
        {
            plan?.BeginEvent();
        }

        public void EndEvent()
        {
            plan?.EndEvent();
        }

        // Update runs before NativeBattle's LateUpdate ticks the rig, so a shot change is seen in the same frame.
        void Update()
        {
            if (!app || !set)
            {
                Release();
                return;
            }

            ReadEditorKeys();
            var session = app.HudSession;
            var battle = app.HudBattle;
            rig = battle ? battle.CameraRig : null;
            var state = session != null ? session.State : null;
            var map = session != null ? session.Map : null;
            bool zone = ZoneCombatStateView.IsCombatZone(session != null && session.Active, state, set.onlyRoom);
            if (!rig || !zone)
            {
                Release();
                return;
            }

            Register();
            Track(state, map);
            ZoneCombatStateView.ReadWaves(state, waves);
            plan.Step(Time.unscaledDeltaTime, waves, set);
            var wanted = manual == Auto ? plan.Shot : (ZoneShotKind)manual;
            if (!Applied || wanted != ActiveShot || set.UsesCue(wanted) != cueOn)
            {
                Apply(wanted, Applied && smooth ? set.smoothSeconds : 0);
            }
            else if (cueOn)
            {
                rig.RetargetCue(ShotPreset(wanted));
            }
        }

        // Zone change: new path, fresh wave state. Path yaw follows the segment under the hero, smoothed at corners.
        void Track(JObject state, JObject map)
        {
            int room = ZoneCombatStateView.Room(state);
            if (!ReferenceEquals(map, lastMap) || room != lastRoom)
            {
                lastMap = map;
                lastRoom = room;
                view.LoadPath(map, path);
                plan.Reset();
                pathYaw = PathTangentSampler.YawOf(path.TangentAt(ZoneCombatStateView.HeroX(state)));
                pathYawVelocity = 0;
            }

            Tangent = path.TangentAt(ZoneCombatStateView.HeroX(state));
            float targetYaw = PathTangentSampler.YawOf(Tangent);
            pathYaw = Mathf.SmoothDampAngle(pathYaw, targetYaw, ref pathYawVelocity, set.pathYawSmoothing, Mathf.Infinity, Time.unscaledDeltaTime);
        }

        void Apply(ZoneShotKind shot, float blendSeconds)
        {
            ActiveShot = shot;
            Applied = true;
            cueOn = set.UsesCue(shot);
            if (!cueOn)
            {
                rig.PopCue(blendSeconds);
            }
            else
            {
                rig.PushCue(ShotPreset(shot), blendSeconds);
            }
        }

        BattleCameraController.Preset ShotPreset(ZoneShotKind shot)
        {
            var p = set.PresetFor(shot);
            if (alignYaw && !ZoneCombatShotSet.IsQuarter(shot))
            {
                p.yaw += pathYaw;
            }

            return p;
        }

        // The shot whose screen the player reads: its target values (side = the rig's own side preset unless overridden).
        BattleCameraController.Preset ReadShot()
        {
            if (!rig || !cueOn)
            {
                return rig ? rig.side : new BattleCameraController.Preset(10, 0, 20, 12, Vector3.zero);
            }

            return ShotPreset(ActiveShot);
        }

        public Vector2 FilterMove(Vector2 pad)
        {
            if (input == null || !Applied)
            {
                return pad;
            }

            return new Vector2(input.Resolve(pad, ReadShot(), Tangent), 0);
        }

        public int FilterEvade(int screenDirection, float currentMove)
        {
            if (input == null || !Applied)
            {
                return screenDirection;
            }

            return input.Evade(screenDirection, currentMove, ReadShot(), Tangent);
        }

        void Register()
        {
            if (!registered)
            {
                app.SetMoveFilter(this);
                registered = true;
            }
        }

        void Release()
        {
            if (registered && app)
            {
                app.SetMoveFilter(null);
            }

            registered = false;
            if (Applied && rig)
            {
                rig.PopCue(0);
            }

            Applied = false;
            cueOn = false;
            ActiveShot = ZoneShotKind.Side;
            plan?.Reset();
            lastMap = null;
            lastRoom = -1;
        }

        void ReadEditorKeys()
        {
#if UNITY_EDITOR
            for (int i = 0; i < 4; i++)
            {
                if (UnityEngine.Input.GetKeyDown(KeyCode.F1 + i))
                {
                    SetManual(i);
                }
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.F5))
            {
                SetManual(Auto);
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.F6))
            {
                SetSmooth(!smooth);
            }

            if (UnityEngine.Input.GetKeyDown(KeyCode.F7))
            {
                SetAlignYaw(!alignYaw);
            }
#endif
        }

        void OnDestroy()
        {
            Release();
        }
    }
}
