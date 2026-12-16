using System.Collections.Generic;
using UnityEngine;

// Gom cac khoi don gian (tru, hop, tam phat sang) thanh 1 mesh -> 1 vat chi ton 1 lan ve
public sealed class ProceduralMeshBuilder
{
    private const int QUAD_CORNERS = 4;
    private const int BOX_AXES = 3;

    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Vector3> normals = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<Vector2> uvs = new List<Vector2>();
    private readonly List<Vector2> shapes = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();

    // Ong thon dan, khong co nap duoi (luon nam sat dat / trong vat khac)
    public void AddCylinder(Vector3 bottom, Vector3 top, float bottomRadius, float topRadius, int sides)
    {
        Vector3 axis = (top - bottom).normalized;
        Vector3 side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 other = Vector3.Cross(axis, side);
        int start = vertices.Count;
        for (int i = 0; i <= sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            Vector3 direction = side * Mathf.Cos(angle) + other * Mathf.Sin(angle);
            AddVertex(bottom + direction * bottomRadius, direction);
            AddVertex(top + direction * topRadius, direction);
        }

        for (int i = 0; i < sides; i++)
        {
            int corner = start + i * 2;
            AddTriangle(corner, corner + 1, corner + 2, normals[corner]);
            AddTriangle(corner + 1, corner + 3, corner + 2, normals[corner]);
        }

        int center = vertices.Count;
        AddVertex(top, axis);
        for (int i = 0; i <= sides; i++)
        {
            AddVertex(vertices[start + i * 2 + 1], axis);
        }

        for (int i = 0; i < sides; i++)
        {
            AddTriangle(center, center + 1 + i, center + 2 + i, axis);
        }
    }

    public void AddBox(Vector3 center, Vector3 size, Quaternion rotation)
    {
        for (int axis = 0; axis < BOX_AXES; axis++)
        {
            int axisU = (axis + 1) % BOX_AXES;
            int axisV = (axis + 2) % BOX_AXES;
            Vector3 u = Vector3.zero;
            u[axisU] = size[axisU] * 0.5f;
            Vector3 v = Vector3.zero;
            v[axisV] = size[axisV] * 0.5f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 normal = Vector3.zero;
                normal[axis] = sign;
                Vector3 faceCenter = normal * (size[axis] * 0.5f);
                Vector3 outward = rotation * normal;
                int start = vertices.Count;
                AddVertex(center + rotation * (faceCenter - u - v), outward);
                AddVertex(center + rotation * (faceCenter + u - v), outward);
                AddVertex(center + rotation * (faceCenter + u + v), outward);
                AddVertex(center + rotation * (faceCenter - u + v), outward);
                AddTriangle(start, start + 1, start + 2, outward);
                AddTriangle(start, start + 2, start + 3, outward);
            }
        }
    }

    // Vung sang nam yen (tren dat / tuong), xem NightGlow.shader. halfU, halfV: tu tam ra mep
    public void AddGlow(Vector3 center, Vector3 halfU, Vector3 halfV, float falloff, Color color)
    {
        AddGlowQuad(center, halfU, halfV, new Vector2(0f, falloff), color);
    }

    // Quang sang luon quay ve nguoi choi
    public void AddHalo(Vector3 center, float halfSize, float falloff, Color color)
    {
        AddGlowQuad(center, Vector3.zero, Vector3.zero, new Vector2(halfSize, falloff), color);
    }

    // Tam sang deu, khong mo o mep
    public void AddFlatGlow(Vector3 center, Vector3 halfU, Vector3 halfV, Color color)
    {
        int start = vertices.Count;
        AddGlowQuad(center, halfU, halfV, Vector2.up, color);
        for (int i = start; i < uvs.Count; i++)
        {
            uvs[i] = Vector2.zero;
        }
    }

    public void FillSolid(Mesh mesh)
    {
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    // boundsPadding: quang sang chi phinh ra trong shader, Unity khong biet -> khong dem thi bi an mat o ria man hinh
    public void FillGlow(Mesh mesh, float boundsPadding)
    {
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, shapes);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        Bounds bounds = mesh.bounds;
        bounds.Expand(boundsPadding * 2f);
        mesh.bounds = bounds;
    }

    private void AddGlowQuad(Vector3 center, Vector3 halfU, Vector3 halfV, Vector2 shape, Color color)
    {
        int start = vertices.Count;
        for (int i = 0; i < QUAD_CORNERS; i++)
        {
            float u = i == 0 || i == QUAD_CORNERS - 1 ? -1f : 1f;
            float v = i < 2 ? -1f : 1f;
            AddVertex(center + halfU * u + halfV * v, Vector3.up);
            uvs[start + i] = new Vector2(u, v);
            shapes[start + i] = shape;
            colors[start + i] = color;
        }

        triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
    }

    private void AddVertex(Vector3 position, Vector3 normal)
    {
        vertices.Add(position);
        normals.Add(normal);
        colors.Add(Color.white);
        uvs.Add(Vector2.zero);
        shapes.Add(Vector2.zero);
    }

    // Tu chon chieu quay de mat luon huong ra phia outward
    private void AddTriangle(int a, int b, int c, Vector3 outward)
    {
        Vector3 facing = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);
        bool isOutward = Vector3.Dot(facing, outward) >= 0f;
        triangles.Add(a);
        triangles.Add(isOutward ? b : c);
        triangles.Add(isOutward ? c : b);
    }
}
