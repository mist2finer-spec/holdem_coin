using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame {
    // The kernel owns life, facing targets, hit frames and attack reach. These instances sample the supplied motion studies.
    public sealed class ChapterCreature {
        public const int SandSpitter = 1101, Drowned = 1102, Hillock = 1199;
        public static bool Supports(int species) => species == SandSpitter || species == Drowned || species == Hillock;

        sealed class Rig {
            public GameObject prefab;
            public readonly Dictionary<int,AnimationClip> clips = new Dictionary<int,AnimationClip>();
            public bool measured;
            public AnimationClip authoredWalk;
            public float scale, ground, yaw, stride;
            public ChapterLookSettings look;
        }
        static readonly Dictionary<int,Rig> rigs = new Dictionary<int,Rig>();
        public readonly int Species;
        public readonly GameObject Model;
        public readonly RuntimeAnimationPlayer Animation;
        readonly Rig rig;
        readonly Transform neck, head;
        Vector3 restGaze;
        Quaternion animatedNeck, animatedHead;
        bool hasGaze, placed;
        Vector3 lastPosition;
        float gazeYaw, gazePitch, cycle;
        int lastSlot = -1;
        float TurnRate => Species == Hillock ? 90f : Species == Drowned ? 120f : 500f;
        public AnimationClip CurrentClip { get; private set; }
        public float SampleTime { get; private set; }

        static Rig Load(int species) {
            if (rigs.TryGetValue(species,out var cached) && cached.prefab) return cached;
            var name = species == Hillock ? "Hillock" : species == Drowned ? "Drowned" : "SandSpitter";
            var path = "Chapter1Preview/" + name;
            // Mesh + rig with the tone B materials (Assets/Island). Motion clips stay in the local-only GLB / InPlace folder.
            var painted = Resources.Load<GameObject>("Chapter1Look/MonsterLook/" + name);
            var data = new Rig { prefab = painted ? painted : Resources.Load<GameObject>(path), look = ChapterLookSettings.Load() };
            foreach (var clip in Resources.LoadAll<AnimationClip>(path)) {
                var separator = clip.name.IndexOf('_');
                if (separator > 0 && int.TryParse(clip.name.Substring(0,separator),out var slot)) data.clips[slot] = clip;
            }
            if (!data.prefab || !data.clips.ContainsKey(2)) throw new InvalidOperationException("Chapter motion asset missing: "+path);
            int walkSlot = species == Hillock ? 3 : 1;
            data.authoredWalk = data.clips[walkSlot];
            var planted = Resources.Load<AnimationClip>("Chapter1Preview/InPlace/" + name + "/" + data.authoredWalk.name);
            if (planted) data.clips[walkSlot] = planted;
            rigs[species] = data;
            return data;
        }

        public ChapterCreature(int species, Transform transform, int variation) {
            Species = species;
            rig = Load(species);
            Model = UnityEngine.Object.Instantiate(rig.prefab,transform,false);
            Model.name = rig.prefab.name;
            foreach (var t in Model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ChapterBoundaryProps.SceneryLayer;
            foreach (var legacy in Model.GetComponentsInChildren<Animation>(true)) legacy.enabled = false;
            var idle = rig.clips[species == Hillock ? 1 : 2];
            idle.SampleAnimation(Model, 0);
            if (!rig.measured) Measure();
            Model.transform.localScale = Vector3.one * rig.scale;
            Model.transform.localPosition = Vector3.up * rig.ground;
            Model.transform.localRotation = Quaternion.Euler(0,rig.yaw,0);
            Model.AddComponent<ChapterMonsterLook>().Initialize(rig.look, Model.name);
            Animation = new RuntimeAnimationPlayer(Model, species == Hillock ? .24f : species == Drowned ? .20f : .15f);
            Animation.Sample(idle, 0);
            if (species == Drowned) {
                var nodes = Model.GetComponentsInChildren<Transform>(true);
                neck = Array.Find(nodes, t => t.name == "Neck");
                head = Array.Find(nodes, t => t.name == "Head");
                if (head) restGaze = head.InverseTransformDirection(transform.forward);
            }
        }

        void Measure() {
            // Imported skin bounds can be much larger than the idle body. Measure its posed vertices once per species.
            var skin = Model.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            skin.BakeMesh(baked);
            float low = float.PositiveInfinity, high = float.NegativeInfinity;
            var transform = Model.transform;
            var matrix = transform.worldToLocalMatrix * skin.localToWorldMatrix;
            foreach (var vertex in baked.vertices) {
                float y = matrix.MultiplyPoint3x4(vertex).y;
                low = Mathf.Min(low,y); high = Mathf.Max(high,y);
            }
            UnityEngine.Object.Destroy(baked);
            float targetHeight = Species == Hillock ? 2.50f : Species == Drowned ? 1.32f : .69f;
            rig.scale = targetHeight / Mathf.Max(.01f,high - low);
            rig.ground = -low * rig.scale;
            // The authored walk translates this bone once per cycle. Measure it in the model's own axes.
            var body = transform.Find(Species == SandSpitter ? "rig/Carapace" : "rig/Pelvis");
            rig.authoredWalk.SampleAnimation(Model, 0);
            var beginning = transform.InverseTransformPoint(body.position);
            rig.authoredWalk.SampleAnimation(Model, rig.authoredWalk.length);
            var travel = Vector3.ProjectOnPlane(transform.InverseTransformPoint(body.position) - beginning, Vector3.up);
            rig.stride = Mathf.Max(.01f, travel.magnitude * rig.scale);
            rig.yaw = -Mathf.Atan2(travel.x, travel.z) * Mathf.Rad2Deg;
            rig.clips[Species == Hillock ? 1 : 2].SampleAnimation(Model, 0);
            rig.measured = true;
        }

        public void Draw(Transform root, Transform target, JToken mob, float now, float dt) {
            bool alive = (float?)mob["hp"] > 0;
            string state = alive ? (string)mob["state"] ?? "idle" : "death";
            string attack = (string)mob["attack"];
            bool striking = state == "windup" || state == "attack";
            bool committed = Species == Hillock && striking && (attack == "sweep" || attack == "slam");
            var position = root.position;
            var step = Vector3.ProjectOnPlane(position - lastPosition, Vector3.up);
            float distance = placed ? step.magnitude : 0;
            lastPosition = position;
            if (alive && (!committed || !placed)) {
                var facing = target ? target.position - position : root.forward;
                if (Species == Hillock && mob["heading"] != null) {
                    float angle = (float)mob["heading"];
                    facing = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                } else if (striking && mob["aimX"] != null) {
                    facing = new Vector3((float)mob["aimX"], 0, (float)mob["aimY"]);
                }
                facing.y = 0;
                if (facing.sqrMagnitude > .0001f) {
                    var goal = Quaternion.LookRotation(facing);
                    root.rotation = placed ? Quaternion.RotateTowards(root.rotation, goal, TurnRate * dt) : goal;
                }
            }
            placed = true;
            // Unapply the previous additive rotation even on frames when the skeleton sampler holds a pose.
            if (hasGaze) { neck.localRotation = animatedNeck; head.localRotation = animatedHead; hasGaze = false; }
            int slot;
            float t;
            if (!alive) {
                slot = Species == Hillock ? 11 : 2;
                t = Mathf.Max(0, now - ((float?)mob["until"] ?? now));
            } else if (striking) {
                int count = Mathf.Max(0, ((int?)mob["attackCount"] ?? 1) - 1);
                slot = (int?)mob["attackClip"] ?? (Species == Hillock ? (attack == "sweep" ? 10 : attack == "slam" ? 6 : 4 + count % 2) :
                    Species == Drowned ? (attack == "drownedSlam" ? 4 : 3) : 3 + count % 3);
                t = AttackTime(mob, now, rig.clips[slot].length);
            } else if (Species == Hillock && state == "draw") {
                slot = 7;
                t = now - ((float?)mob["drawStart"] ?? now);
            } else {
                bool walk = state == "walk";
                bool armed = mob["drawStart"] != null || (int?)mob["attackCount"] > 0;
                slot = walk ? (Species == Hillock ? 3 : 1) : Species == Hillock ? (armed ? 8 : 1) : 2;
                float duration = rig.clips[slot].length;
                cycle = lastSlot == slot ? Mathf.Repeat(cycle + (walk ? distance * duration / rig.stride : dt), duration) : 0;
                t = cycle;
            }
            lastSlot = slot;
            CurrentClip = rig.clips[slot];
            SampleTime = Mathf.Clamp(t, 0, CurrentClip.length);
            Animation.Sample(CurrentClip, SampleTime, dt);
            if (alive && head && neck && target) LookAt(root, target.position + Vector3.up * .90f, dt);
        }

        static float AttackTime(JToken mob, float now, float length) {
            float start = (float?)mob["attackStart"] ?? now;
            float age = Mathf.Max(0, now - start);
            if (mob["clipHit"] == null || mob["hitAt"] == null) return age;
            float contact = (float)mob["clipHit"];
            float delay = Mathf.Max(0, (float)mob["hitAt"] - start - contact);
            // Stretch the windup. The last quarter-second of the strike and its follow-through play at the authored speed.
            float lead = Mathf.Max(0, contact - .25f);
            return age < lead + delay && lead + delay > .0001f ? age * lead / (lead + delay) : Mathf.Min(length, age - delay);
        }

        void LookAt(Transform root, Vector3 target, float dt) {
            var to = target - head.position;
            if (to.sqrMagnitude < .0001f) return;
            var forward = root.InverseTransformDirection(head.TransformDirection(restGaze));
            var desired = root.InverseTransformDirection(to.normalized);
            float yaw = Mathf.DeltaAngle(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg,
                Mathf.Atan2(desired.x, desired.z) * Mathf.Rad2Deg);
            float pitch = (Mathf.Asin(Mathf.Clamp(desired.y, -1, 1)) - Mathf.Asin(Mathf.Clamp(forward.y, -1, 1))) * Mathf.Rad2Deg;
            gazeYaw = Mathf.MoveTowards(gazeYaw, Mathf.Clamp(yaw, -52, 52), 240f * dt);
            gazePitch = Mathf.MoveTowards(gazePitch, Mathf.Clamp(pitch, -17, 17), 130f * dt);
            animatedNeck = neck.localRotation; animatedHead = head.localRotation; hasGaze = true;
            var right = Vector3.Cross(root.up, Vector3.ProjectOnPlane(to, root.up).normalized);
            var correction = Quaternion.AngleAxis(-gazePitch, right) * Quaternion.AngleAxis(gazeYaw, root.up);
            neck.rotation = Quaternion.Slerp(Quaternion.identity, correction, .4f) * neck.rotation;
            head.rotation = Quaternion.Slerp(Quaternion.identity, correction, .6f) * head.rotation;
        }
    }
}
