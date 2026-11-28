using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandGame
{
    // Ceiling data for an indoor tutorial stage seen from the side camera. The kit rooms are open on top, so the top of the
    // portrait frame shows sky; each span closes one stretch of rooms with three boxes: a ceiling slab, an upper back wall
    // behind the kit wall, and a front header (the cut edge of the floor above) that covers the frame's top edge.
    // Units are metres in the stage's local space (+X progress, walk line Z=0, floor Y=0).
    [CreateAssetMenu(menuName = "Island/Tutorial ceiling layout")]
    public sealed class TutorialCeilingLayout : ScriptableObject
    {
        [Serializable]
        public sealed class Span
        {
            public string name = "Hall";
            public float startX;
            public float endX = 10;
            [Tooltip("Height of the ceiling underside.")]
            public float height = 4;
            [Tooltip("Top of the front header. At or below the ceiling height means no header.")]
            public float headerTop = 6;
            [Tooltip("Bottom of the upper back wall that fills the gap above the kit wall.")]
            public float backWallBottom = 3;
            [Tooltip("Z where the ceiling slab ends toward the camera, so its underside reaches the frame's top edge. "
                + "0 keeps the slab at the room front.")]
            public float slabFrontZ;
        }

        [Header("Depth (Z) of the rooms")]
        [Tooltip("Z of the room front edge (kit shells start at -2.25).")]
        public float frontZ = -2.25f;
        [Tooltip("Z just behind the kit back wall (kit shells end at 5.01).")]
        public float backZ = 5.05f;
        public float slabThickness = .15f;
        public float headerDepth = .3f;
        public float backWallDepth = .2f;
        [Tooltip("Height of the trim band along the bottom of the front header (0 for none).")]
        public float trimHeight = .12f;

        [Header("Materials (URP Lit; BattleDioramaLook converts them like the kit materials)")]
        public Material ceilingMaterial;
        public Material headerMaterial;
        [Tooltip("Upper back wall; a colour unlike the sky so the closed gap reads as wall.")]
        public Material backWallMaterial;
        public Material trimMaterial;
        [Tooltip("Ambient light the ceiling slab receives (its own light probe): the game lights point down, so a down-facing "
            + "ceiling would only see the dark ground ambient. Stands in for the light bounced off the floor. Black for none.")]
        public Color undersideAmbient = Color.black;

        [Header("Ceiling grid (thin strips under the slab; gives the flat underside its perspective)")]
        [Tooltip("Spacing of the strips that run toward the camera (along Z). 0 for none.")]
        public float gridSpacingX = 1.65f;
        [Tooltip("Spacing of the strips that run along the hall (along X), counted from the room front. 0 for none.")]
        public float gridSpacingZ = 1.8f;
        public float gridWidth = .05f;
        public float gridDrop = .02f;
        public Material gridMaterial;

        public List<Span> spans = new List<Span>();
    }
}
