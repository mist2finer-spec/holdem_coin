using System;
using System.Collections.Generic;
using UnityEngine;

namespace IslandGame
{
    // End caps for a tutorial stage: black walls at the ends of the walk line so the side camera never shows the outside
    // of the building (sky, lawn, surroundings). The stage reads as a dead end inside the building.
    // Units are metres in the caps object's local space (+X progress, walk line Z=0, floor Y=0).
    [CreateAssetMenu(menuName = "Island/Tutorial end caps layout")]
    public sealed class TutorialEndCapsLayout : ScriptableObject
    {
        [Serializable]
        public sealed class Cap
        {
            public string name = "Start";
            [Tooltip("X of the face that points at the stage.")]
            public float faceX;
            [Tooltip("-1: the cap extends toward -X from the face (stage start). +1: toward +X (stage end).")]
            public int side = -1;
        }

        [Tooltip("Thickness behind the face.")]
        public float thickness = .3f;
        [Tooltip("Z range: from just in front of the camera to past the back wall.")]
        public float minZ = -11;
        public float maxZ = 30;
        public float minY = -5;
        public float maxY = 25;
        [Tooltip("Unlit black; the caps stay outside the game material conversion so the colour does not lift.")]
        public Material material;

        public List<Cap> caps = new List<Cap>();
    }
}
