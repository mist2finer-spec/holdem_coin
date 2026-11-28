using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HaeeonSchool.Editor
{
    // Builds a longer room shell from a kit shell mesh without new art: the source is cut into x slabs ("pieces") that are
    // laid end to end (a piece can repeat, e.g. one plain wall bay), triangles that cross a cut are clipped with their
    // normals and UVs interpolated. Optionally one set of triangles (the floor markings, chosen by a height/depth box) is
    // left out of the pieces and moved instead with a piecewise-linear x remap, so marks that must keep their shape
    // (key, centre circle) stay rigid while the plain lines between them stretch.
    // Units: Unity mesh space of the generated kit meshes (x progress, y height, z depth).
    internal static class SchoolShellComposer
    {
        const float Eps = 1e-5f;

        [Serializable] public class Piece { public float from, to; public int repeat = 1; }

        [Serializable] public class Remap
        {
            public float minHeight, maxHeight, minDepth, maxDepth;
            public float[] from, to;
        }

        [Serializable] public class Spec
        {
            public string asset, name;
            public Piece[] pieces;
            public Remap remap;
        }

        struct Vertex
        {
            public Vector3 position, normal;
            public Vector2 uv;

            public static Vertex Lerp(Vertex a, Vertex b, float t) => new Vertex
            {
                position = Vector3.LerpUnclamped(a.position, b.position, t),
                normal = Vector3.LerpUnclamped(a.normal, b.normal, t),
                uv = Vector2.LerpUnclamped(a.uv, b.uv, t),
            };
        }

        public static bool IsSet(Spec spec) => spec != null && !string.IsNullOrEmpty(spec.asset) && spec.pieces != null
            && spec.pieces.Length > 0;

        public static float Length(Spec spec)
        {
            float length = 0;
            foreach (var piece in spec.pieces)
                length += (piece.to - piece.from) * Math.Max(1, piece.repeat);
            return length;
        }

        // Writes the composed shell into target (cleared first, so an existing mesh asset keeps its GUID).
        public static void Compose(Mesh source, Spec spec, Mesh target)
        {
            var positions = source.vertices;
            var normals = source.normals;
            var uvs = source.uv;
            var indices = source.triangles;
            bool remap = spec.remap != null && spec.remap.from != null && spec.remap.to != null
                && spec.remap.from.Length >= 2 && spec.remap.from.Length == spec.remap.to.Length;
            var output = new Builder();
            var triangle = new Vertex[3];
            for (int i = 0; i < indices.Length; i += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    int v = indices[i + k];
                    triangle[k] = new Vertex { position = positions[v], normal = normals[v], uv = uvs[v] };
                }

                if (remap && InBox(triangle, spec.remap))
                {
                    for (int k = 0; k < 3; k++)
                        triangle[k].position.x = Interpolate(triangle[k].position.x, spec.remap.from, spec.remap.to);
                    output.AddPolygon(new List<Vertex>(triangle), 0);
                    continue;
                }

                AddToPieces(triangle, spec.pieces, output);
            }

            output.WriteTo(target);
            target.name = spec.name;
        }

        static void AddToPieces(Vertex[] triangle, Piece[] pieces, Builder output)
        {
            float minX = Mathf.Min(triangle[0].position.x, Mathf.Min(triangle[1].position.x, triangle[2].position.x));
            float maxX = Mathf.Max(triangle[0].position.x, Mathf.Max(triangle[1].position.x, triangle[2].position.x));
            float at = 0;
            for (int p = 0; p < pieces.Length; p++)
            {
                int copies = Math.Max(1, pieces[p].repeat);
                float a = pieces[p].from, b = pieces[p].to;
                for (int c = 0; c < copies; c++, at += b - a)
                {
                    bool last = p == pieces.Length - 1 && c == copies - 1;
                    List<Vertex> polygon;
                    if (maxX - minX < Eps)
                    {
                        // A face lying in a cut plane belongs to the piece that starts there (or the last piece's end).
                        bool inside = (minX >= a - Eps && minX < b - Eps) || (last && Mathf.Abs(minX - b) < Eps);
                        polygon = inside ? new List<Vertex>(triangle) : null;
                    }
                    else if (maxX <= a + Eps || minX >= b - Eps)
                    {
                        polygon = null;
                    }
                    else
                    {
                        polygon = Clip(Clip(new List<Vertex>(triangle), a, 1), b, -1);
                    }

                    if (polygon != null && polygon.Count >= 3)
                        output.AddPolygon(polygon, at - a);
                }
            }
        }

        // Keeps the side where sign * (x - limit) >= 0.
        static List<Vertex> Clip(List<Vertex> polygon, float limit, int sign)
        {
            var result = new List<Vertex>(polygon.Count + 2);
            for (int i = 0; i < polygon.Count; i++)
            {
                var current = polygon[i];
                var next = polygon[(i + 1) % polygon.Count];
                float dc = sign * (current.position.x - limit);
                float dn = sign * (next.position.x - limit);
                if (dc >= 0) result.Add(current);
                if ((dc >= 0) != (dn >= 0))
                {
                    var cut = Vertex.Lerp(current, next, dc / (dc - dn));
                    cut.position.x = limit;
                    result.Add(cut);
                }
            }

            return result;
        }

        static bool InBox(Vertex[] triangle, Remap box)
        {
            foreach (var v in triangle)
            {
                var p = v.position;
                if (p.y < box.minHeight || p.y > box.maxHeight || p.z < box.minDepth || p.z > box.maxDepth)
                    return false;
            }

            return true;
        }

        static float Interpolate(float x, float[] from, float[] to)
        {
            if (x <= from[0]) return to[0] + (x - from[0]);
            for (int i = 1; i < from.Length; i++)
            {
                if (x <= from[i])
                    return Mathf.Lerp(to[i - 1], to[i], (x - from[i - 1]) / (from[i] - from[i - 1]));
            }

            return to[to.Length - 1] + (x - from[from.Length - 1]);
        }

        sealed class Builder
        {
            readonly List<Vector3> positions = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int> indices = new List<int>();
            readonly Dictionary<(Vector3, Vector3, Vector2), int> lookup = new Dictionary<(Vector3, Vector3, Vector2), int>();

            public void AddPolygon(List<Vertex> polygon, float shiftX)
            {
                int first = Index(polygon[0], shiftX);
                for (int i = 1; i < polygon.Count - 1; i++)
                {
                    indices.Add(first);
                    indices.Add(Index(polygon[i], shiftX));
                    indices.Add(Index(polygon[i + 1], shiftX));
                }
            }

            int Index(Vertex v, float shiftX)
            {
                var position = v.position + new Vector3(shiftX, 0, 0);
                var key = (position, v.normal, v.uv);
                if (lookup.TryGetValue(key, out int index)) return index;
                index = positions.Count;
                positions.Add(position);
                normals.Add(v.normal);
                uvs.Add(v.uv);
                lookup.Add(key, index);
                return index;
            }

            public void WriteTo(Mesh mesh)
            {
                mesh.Clear();
                mesh.indexFormat = positions.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateBounds();
            }
        }
    }
}
