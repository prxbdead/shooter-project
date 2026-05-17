using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

public class Mesh
{
    public const int VertexStride = 16;

    private int vao, vbo, ebo;
    private int indexCount;
    public int TextureHandle { get; private set; }
    private float[] vertices;
    private uint[] indices;

    public Mesh(float[] vertices, uint[] indices, int textureHandle)
    {
        TextureHandle = textureHandle;
        this.vertices = vertices;
        this.indices = indices;
        indexCount = indices.Length;

        vao = GL.GenVertexArray();
        vbo = GL.GenBuffer();
        ebo = GL.GenBuffer();

        GL.BindVertexArray(vao);

        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);

        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint), indices, BufferUsageHint.StaticDraw);

        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, VertexStride * sizeof(float), 0);

        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, VertexStride * sizeof(float), 3 * sizeof(float));

        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, VertexStride * sizeof(float), 6 * sizeof(float));

        GL.EnableVertexAttribArray(3);
        GL.VertexAttribPointer(3, 4, VertexAttribPointerType.Float, false, VertexStride * sizeof(float), 8 * sizeof(float));

        GL.EnableVertexAttribArray(4);
        GL.VertexAttribPointer(4, 4, VertexAttribPointerType.Float, false, VertexStride * sizeof(float), 12 * sizeof(float));

        GL.BindVertexArray(0);
    }

    public void Draw(Shader shader)
    {
        if (TextureHandle != 0)
        {
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, TextureHandle);
            shader.SetInt("texture_diffuse", 0);
            shader.SetInt("hasTexture", 1);
        }
        else
        {
            shader.SetInt("hasTexture", 0);
        }

        GL.BindVertexArray(vao);
        GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
        GL.BindVertexArray(0);
    }

    public float[] GetVertices() => vertices;
    public uint[] GetIndices() => indices;

    public bool CheckCollision(Vector3 position, float radius)
    {
        for (uint i = 0; i < indices.Length; i += 3)
        {
            Vector3 v0 = ExtractVertex(indices[i]);
            Vector3 v1 = ExtractVertex(indices[i + 1]);
            Vector3 v2 = ExtractVertex(indices[i + 2]);

            if (SphereTriangleCollision(position, radius, v0, v1, v2))
                return true;
        }
        return false;
    }

    private Vector3 ExtractVertex(uint index)
    {
        int vertexIndex = (int)index * VertexStride;
        return new Vector3(vertices[vertexIndex], vertices[vertexIndex + 1], vertices[vertexIndex + 2]);
    }

    private bool SphereTriangleCollision(Vector3 spherePos, float radius, Vector3 v0, Vector3 v1, Vector3 v2)
    {
        Vector3 closest = ClosestPointOnTriangle(spherePos, v0, v1, v2);
        return Vector3.Distance(spherePos, closest) < radius;
    }

    private Vector3 ClosestPointOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a;
        Vector3 ac = c - a;
        Vector3 ap = p - a;

        float d1 = Vector3.Dot(ab, ap);
        float d2 = Vector3.Dot(ac, ap);

        if (d1 <= 0 && d2 <= 0) return a;

        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp);
        float d4 = Vector3.Dot(ac, bp);

        if (d3 >= 0 && d4 <= d3) return b;

        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp);
        float d6 = Vector3.Dot(ac, cp);

        if (d6 >= 0 && d5 <= d6) return c;

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0)
        {
            float v = d1 / (d1 - d3);
            return a + ab * v;
        }

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0)
        {
            float v = d2 / (d2 - d6);
            return a + ac * v;
        }

        float va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0)
        {
            float v = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return b + (c - b) * v;
        }

        float denom = 1 / (va + vb + vc);
        float v0 = vb * denom;
        float v1 = vc * denom;
        return a + ab * v0 + ac * v1;
    }

    public bool CheckCapsuleCollision(Capsule capsule)
    {
        for (uint i = 0; i < indices.Length; i += 3)
        {
            Vector3 v0 = ExtractVertex(indices[i]);
            Vector3 v1 = ExtractVertex(indices[i + 1]);
            Vector3 v2 = ExtractVertex(indices[i + 2]);

            if (capsule.CheckCollision(v0, v1, v2))
                return true;
        }
        return false;
    }
}