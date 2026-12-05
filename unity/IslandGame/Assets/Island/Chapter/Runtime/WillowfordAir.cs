using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace IslandGame
{
    // Anchors are positions on the village's own meshes. The effects have no colliders or game state.
    internal sealed class WillowfordAir
    {
        readonly Transform root;
        readonly Camera view;
        readonly List<Object> owned;
        readonly Material smoke, leaf, butterfly, bird, shaft, halo;
        readonly Mesh quad;

        public WillowfordAir(Transform root, Camera view, Shader shader, Texture brushes, List<Object> owned)
        {
            this.root = root;
            this.view = view;
            this.owned = owned;
            smoke = Brush(shader, brushes, 0, "화덕 연기", Color.white);
            leaf = Brush(shader, brushes, 1, "날리는 잎", Color.white);
            butterfly = Brush(shader, brushes, 2, "길섶 나비", Color.white);
            butterfly.SetFloat("_WingSpeed", 12);
            bird = Brush(shader, brushes, 3, "나루 제비", Color.white);
            bird.SetFloat("_WingSpeed", 5);
            shaft = Brush(shader, brushes, 4, "나뭇가지 사이 햇살", new Color(1, .89f, .65f, .16f), true);
            halo = Brush(shader, brushes, 5, "낮은 햇무리", new Color(1, .90f, .69f, .087f), true);
            quad = new Mesh { name = "버드나루 햇살 면" };
            quad.vertices = new[] { new Vector3(-.5f,0), new Vector3(.5f,0), new Vector3(-.5f,1), new Vector3(.5f,1) };
            quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            quad.colors32 = new[] { (Color32)Color.white, (Color32)Color.white, (Color32)Color.white, (Color32)Color.white };
            quad.triangles = new[] { 0,2,1, 2,3,1 };
            quad.RecalculateBounds();
            owned.Add(quad);
        }

        Material Brush(Shader shader, Texture atlas, int index, string label, Color tint, bool additive = false)
        {
            var m = new Material(shader) { name = label, mainTexture = atlas, color = tint };
            m.mainTextureScale = new Vector2(.25f, .5f);
            m.mainTextureOffset = new Vector2((index % 4) * .25f, (index / 4) * .5f);
            if (additive) m.SetFloat("_DstBlend", (float)BlendMode.One);
            owned.Add(m);
            return m;
        }

        public void Place(MeshFilter filter)
        {
            var t = filter.transform;
            var p = t.position;
            switch (filter.sharedMesh.name)
            {
                case "SRC_village:Chimney_Wisp":
                    Smoke(p, 1f);
                    break;
                case "SRC_willowford:Hearth_Cottage":
                    // Midpoint of the brick flue lip in glTFast mesh space.
                    Smoke(t.TransformPoint(new Vector3(2.25f, 5.92f, .84f)), .78f);
                    break;
                case "SRC_willowford:The_Crooked_Heron_Inn":
                    Smoke(t.TransformPoint(new Vector3(1.53f, 10.05f, -4.66f)), .82f);
                    break;
                case "SRC_village:Masons_Arch":
                    Ray(p + new Vector3(-3.45f,.18f,-1.55f), 4.2f, 1.75f);
                    Leaves(p + new Vector3(-5.7f,1.65f,2.05f));
                    Flight(p + new Vector3(.7f,2.65f,3.6f), true);
                    break;
                case "SRC_village:Well_Rosette":
                    Ray(p + new Vector3(-2.8f,.08f,-2.1f), 4.5f, 1.65f);
                    Leaves(p + new Vector3(1.4f,2.15f,2.5f));
                    Flight(p + new Vector3(-2f,.53f,-1.5f), false);
                    Flight(p + new Vector3(4.6f,3.1f,3.9f), true);
                    break;
                case "SRC_willowford:Weavers_Cottage":
                    Ray(p + new Vector3(-1,.08f,2.8f), 3.7f, 1.45f);
                    break;
                case "SRC_village:Lane_Daisies":
                    if (p.x < -4 && p.z > 0) Flight(p + Vector3.up * .46f, false);
                    break;
            }
        }

        GameObject At(string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            go.transform.position = pos;
            return go;
        }

        void Ray(Vector3 foot, float length, float width)
        {
            var upBeam = -(WillowfordDaylight.SunRotation * Vector3.forward);
            var right = Vector3.ProjectOnPlane(view.transform.right, upBeam).normalized;
            var normal = Vector3.Cross(right, upBeam);
            var shaftObject = QuadAt(shaft, foot, width, length, Quaternion.LookRotation(normal, upBeam));
            shaftObject.name = "목재 틈으로 비치는 햇빛";
            var glowSize = width * 1.5f;
            QuadAt(halo, foot + upBeam * (length * .77f) - view.transform.up * (glowSize * .5f), glowSize, glowSize, view.transform.rotation);
        }

        GameObject QuadAt(Material material, Vector3 pos, float width, float height, Quaternion rotation)
        {
            var go = At(material.name, pos);
            go.transform.rotation = rotation;
            go.transform.localScale = new Vector3(width, height, 1);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        ParticleSystem Emitter(Vector3 pos, Material brush, float rate, Vector2 lifetime, Vector2 size, float radius, int cap)
        {
            var go = At(brush.name, pos);
            var ps = go.AddComponent<ParticleSystem>();
            ps.useAutoRandomSeed = false;
            ps.randomSeed = (uint)(431 + Mathf.Abs(Mathf.RoundToInt(pos.x * 139 + pos.z * 31)));
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.maxParticles = cap;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = brush;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        static void Motion(ParticleSystem ps, Vector3 speed, float wander, float spin)
        {
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = speed.x;
            velocity.y = speed.y;
            velocity.z = speed.z;
            var noise = ps.noise;
            noise.enabled = true;
            noise.quality = ParticleSystemNoiseQuality.Low;
            noise.strength = wander;
            noise.frequency = .45f;
            noise.scrollSpeed = .26f;
            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = spin;
        }

        static void Fade(ParticleSystem ps, Color start, Color end, float opacity)
        {
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(start,0), new GradientColorKey(end,1) },
                new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(opacity,.16f),
                        new GradientAlphaKey(opacity*.82f,.57f), new GradientAlphaKey(0,1) });
            var color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = fade;
        }

        void Smoke(Vector3 lip, float scale)
        {
            var ps = Emitter(lip, smoke, 1.85f, new Vector2(2.9f, 4.3f), new Vector2(.61f, .91f)*scale, .085f, 9);
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-2.8f,2.8f);
            var growth = ps.sizeOverLifetime;
            growth.enabled = true;
            growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,.55f,1,1.95f));
            Motion(ps, new Vector3(.17f,.54f,-.26f)*scale, .14f, .29f);
            Fade(ps, new Color(.84f,.83f,.80f), new Color(1,.98f,.93f), .48f);
        }

        void Leaves(Vector3 origin)
        {
            var ps = Emitter(origin, leaf, .61f, new Vector2(3.4f,4.9f), new Vector2(.15f,.25f), .53f, 4);
            var main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(-3,3);
            Motion(ps, new Vector3(.19f,-.25f,-.44f), .26f, 1.06f);
            Fade(ps, Color.white, new Color(1,.89f,.67f), .92f);
        }

        void Flight(Vector3 origin, bool isBird)
        {
            var ps = isBird
                ? Emitter(origin, bird, .16f, new Vector2(5.8f,7.2f), new Vector2(.52f,.82f), .62f, 2)
                : Emitter(origin, butterfly, .31f, new Vector2(3.6f,5.3f), new Vector2(.19f,.30f), .39f, 2);
            Motion(ps, isBird ? new Vector3(.32f,.04f,-.88f) : new Vector3(.09f,.07f,-.16f), isBird ? .24f : .32f, isBird ? .06f : -.38f);
            Fade(ps, Color.white, Color.white, .95f);
        }
    }
}
