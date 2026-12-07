using System.Collections.Generic;
using UnityEngine;

namespace IslandGame
{
    public enum WillowfordColorMode { FirstDaylight, Painted, Deep }

    // Keep the first daylight materials so switching or leaving town restores the exact same instances.
    internal sealed class WillowfordPaint
    {
        enum Surface { Atlas, Ground, Masonry, Water, Foliage, Resident }
        sealed class SurfaceSet
        {
            public MeshRenderer renderer;
            public BattleOccluder cover;
            public Material[] first, painted, deep;
        }

        readonly List<SurfaceSet> surfaces = new List<SurfaceSet>();
        readonly Dictionary<(Material, Surface, bool), Material> materials = new Dictionary<(Material, Surface, bool), Material>();
        readonly Dictionary<Material, Material> deepMaterials = new Dictionary<Material, Material>();
        readonly List<Object> owned;
        readonly Shader shader;
        WillowfordColorMode active = WillowfordColorMode.FirstDaylight;

        // propHeight: Atlas renderers smaller than this (m) on every side are small props (muted by the stage rule, ChapterLookSettings).
        public WillowfordPaint(MeshRenderer[] placed, Shader shader, List<Object> owned, float propHeight)
        {
            this.owned = owned;
            this.shader = shader;
            foreach (var renderer in placed)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (!filter || !filter.sharedMesh) continue;
                var mesh = filter.sharedMesh.name;
                if (mesh == "SRC_village:Chimney_Wisp") continue;
                var family = Classify(mesh);
                var size = renderer.bounds.size;
                bool prop = family == Surface.Atlas && Mathf.Max(size.x, Mathf.Max(size.y, size.z)) < propHeight;
                var first = renderer.sharedMaterials;
                var painted = (Material[])first.Clone();
                for (int i = 0; i < first.Length; i++)
                {
                    var source = first[i];
                    if (!source || source.renderQueue >= (int)UnityEngine.Rendering.RenderQueue.Transparent) continue;
                    if (!materials.TryGetValue((source, family, prop), out var mat))
                    {
                        mat = new Material(shader) { name = source.name + " · 채색", mainTexture = source.mainTexture };
                        mat.mainTextureScale = source.mainTextureScale;
                        mat.mainTextureOffset = source.mainTextureOffset;
                        mat.SetFloat("_Surface", (float)family);
                        mat.SetFloat("_Prop", prop ? 1 : 0);
                        mat.SetFloat("_InkMask", family == Surface.Atlas || family == Surface.Resident ? 1 : 0);
                        if (source.HasProperty("_Cull")) mat.SetFloat("_Cull", source.GetFloat("_Cull"));
                        if (family == Surface.Masonry && source.mainTexture) SetStone(mat, source.mainTexture.name);
                        materials.Add((source, family, prop), mat);
                        owned.Add(mat);
                    }
                    painted[i] = mat;
                }
                surfaces.Add(new SurfaceSet { renderer = renderer, cover = renderer.GetComponent<BattleOccluder>(), first = first, painted = painted });
            }
        }

        static Surface Classify(string mesh)
        {
            if (mesh == "지면 · 버드나루") return Surface.Ground;
            if (mesh == "물길 · 버드내") return Surface.Water;
            if (WillowfordDaylight.IsResident(mesh)) return Surface.Resident;
            if (mesh.EndsWith("Masons_Arch") || mesh.EndsWith("Flagstones_3m") ||
                mesh.EndsWith("Quay_Kerb") || mesh.EndsWith("River_Shingle") || mesh.EndsWith("Stone_Footing_3m"))
                return Surface.Masonry;
            if (mesh.EndsWith("Willow") || mesh.EndsWith("Oak") || mesh.EndsWith("Silktree") ||
                mesh.EndsWith("Birch") || mesh.EndsWith("Grass") || mesh.EndsWith("Fern") ||
                mesh.EndsWith("Patch") || mesh.EndsWith("Rush_Bed")) return Surface.Foliage;
            return Surface.Atlas;
        }

        // The bridge already has individually painted courses. Keep the blue-grey, sage,
        // chalk and limestone distinct even on the flat upper face, where all normals match.
        static void SetStone(Material mat, string swatch)
        {
            Color light, shade;
            switch (swatch)
            {
                case "limestone":
                    light = new Color(.86f,.75f,.60f); shade = new Color(.66f,.61f,.79f); break;
                case "grey stone":
                    light = new Color(.61f,.65f,.71f); shade = new Color(.61f,.68f,.81f); break;
                case "chalk":
                    light = new Color(.93f,.85f,.71f); shade = new Color(.69f,.60f,.76f); break;
                case "sage stone":
                    light = new Color(.63f,.71f,.62f); shade = new Color(.61f,.69f,.82f); break;
                default: return;
            }
            mat.SetVector("_StoneLight", new Vector4(light.r, light.g, light.b, 1));
            mat.SetVector("_StoneShade", new Vector4(shade.r, shade.g, shade.b, 1));
        }

        Material[] DeepMaterials(Material[] painted)
        {
            var deep = (Material[])painted.Clone();
            for (int i = 0; i < deep.Length; i++)
            {
                var baseMaterial = painted[i];
                if (!baseMaterial || baseMaterial.shader != shader) continue;
                if (!deepMaterials.TryGetValue(baseMaterial, out var clone))
                {
                    clone = new Material(baseMaterial) { name = baseMaterial.name + " · 짙은 그늘" };
                    clone.SetFloat("_Deep", 1);
                    WillowfordDeepPalette.Apply(clone);
                    deepMaterials.Add(baseMaterial, clone);
                    owned.Add(clone);
                }
                deep[i] = clone;
            }
            return deep;
        }

        public void Apply(WillowfordColorMode next)
        {
            if (active == next) return;
            foreach (var set in surfaces)
            {
                if (!set.renderer) continue;
                set.cover?.ClearFade();
                if (next == WillowfordColorMode.Deep && set.deep == null) set.deep = DeepMaterials(set.painted);
                set.renderer.sharedMaterials = next == WillowfordColorMode.FirstDaylight ? set.first :
                    next == WillowfordColorMode.Deep ? set.deep : set.painted;
            }
            active = next;
        }
    }
}
