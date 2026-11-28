using UnityEngine;

namespace IslandGame
{
    // A unit box (-0.5..0.5) with flat normals per face and no collider, for stage pieces scaled by their transform.
    public static class TutorialBoxMesh
    {
        static readonly Vector3[] FaceNormals =
        {
            Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back,
        };

        public static Mesh Create()
        {
            var vertices = new Vector3[24];
            var normals = new Vector3[24];
            var uvs = new Vector2[24];
            var triangles = new int[36];
            for (int face = 0; face < 6; face++)
            {
                AddFace(face, vertices, normals, uvs, triangles);
            }

            var mesh = new Mesh { name = "Tutorial stage box" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddFace(int face, Vector3[] vertices, Vector3[] normals, Vector2[] uvs, int[] triangles)
        {
            Vector3 normal = FaceNormals[face];
            Vector3 up = Mathf.Abs(normal.y) > .5f ? Vector3.forward : Vector3.up;
            Vector3 side = Vector3.Cross(up, normal);
            int v = face * 4;
            vertices[v] = (normal - side - up) * .5f;
            vertices[v + 1] = (normal + side - up) * .5f;
            vertices[v + 2] = (normal + side + up) * .5f;
            vertices[v + 3] = (normal - side + up) * .5f;
            uvs[v] = new Vector2(0, 0);
            uvs[v + 1] = new Vector2(1, 0);
            uvs[v + 2] = new Vector2(1, 1);
            uvs[v + 3] = new Vector2(0, 1);
            for (int i = 0; i < 4; i++)
            {
                normals[v + i] = normal;
            }

            int t = face * 6;
            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }
    }
}
