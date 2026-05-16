using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Assimp;
using StbImageSharp;

public class Model
{
    public List<Mesh> Meshes { get; private set; } = new List<Mesh>();
    private Dictionary<string, int> texturesLoaded = new Dictionary<string, int>();
    public Vector3 Center { get; private set; }

    public Model(string path)
    {
        using var context = new AssimpContext();
        var scene = context.ImportFile(path, PostProcessSteps.Triangulate | PostProcessSteps.GenerateNormals);
        string directory = Path.GetDirectoryName(path);

        Vector3 minBounds = new Vector3(float.MaxValue);
        Vector3 maxBounds = new Vector3(float.MinValue);

        foreach (var mesh in scene.Meshes)
        {
            List<float> vertices = new List<float>();
            List<uint> indices = new List<uint>();

            for (int i = 0; i < mesh.VertexCount; i++)
            {
                float x = mesh.Vertices[i].X;
                float y = mesh.Vertices[i].Y;
                float z = mesh.Vertices[i].Z;

                vertices.Add(x);
                vertices.Add(y);
                vertices.Add(z);

                minBounds.X = Math.Min(minBounds.X, x);
                minBounds.Y = Math.Min(minBounds.Y, y);
                minBounds.Z = Math.Min(minBounds.Z, z);

                maxBounds.X = Math.Max(maxBounds.X, x);
                maxBounds.Y = Math.Max(maxBounds.Y, y);
                maxBounds.Z = Math.Max(maxBounds.Z, z);

                if (mesh.HasNormals)
                {
                    vertices.Add(mesh.Normals[i].X);
                    vertices.Add(mesh.Normals[i].Y);
                    vertices.Add(mesh.Normals[i].Z);
                }
                else
                {
                    vertices.AddRange(new float[] { 0, 1, 0 });
                }

                if (mesh.HasTextureCoords(0))
                {
                    vertices.Add(mesh.TextureCoordinateChannels[0][i].X);
                    vertices.Add(mesh.TextureCoordinateChannels[0][i].Y);
                }
                else
                {
                    vertices.AddRange(new float[] { 0, 0 });
                }
            }

            for (int i = 0; i < mesh.FaceCount; i++)
            {
                var face = mesh.Faces[i];
                for (int j = 0; j < face.IndexCount; j++)
                {
                    indices.Add((uint)face.Indices[j]);
                }
            }

            int textureId = 0;
            if (scene.HasMaterials && mesh.MaterialIndex >= 0)
            {
                var material = scene.Materials[mesh.MaterialIndex];
                if (material.GetMaterialTexture(TextureType.Diffuse, 0, out TextureSlot slot))
                {
                    string texPath = Path.Combine(directory, slot.FilePath);
                    if (!texturesLoaded.ContainsKey(texPath))
                    {
                        texturesLoaded[texPath] = LoadTexture(texPath);
                    }
                    textureId = texturesLoaded[texPath];
                }
            }

            Meshes.Add(new Mesh(vertices.ToArray(), indices.ToArray(), textureId));
        }

        Center = (minBounds + maxBounds) / 2.0f;
    }

    private int LoadTexture(string path)
    {
        if (!File.Exists(path)) return 0;

        int handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, handle);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)OpenTK.Graphics.OpenGL4.TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)OpenTK.Graphics.OpenGL4.TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

        StbImage.stbi_set_flip_vertically_on_load(1);
        using (var stream = File.OpenRead(path))
        {
            var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, image.Width, image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
            GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        }

        return handle;
    }

    public void Draw(Shader shader)
    {
        foreach (var mesh in Meshes) mesh.Draw(shader);
    }

    // FIX: Added missing method called by Game.cs GenerateMapCollisionMesh()
    public List<(Vector3, Vector3, Vector3)> GetCollisionTriangles()
    {
        var triangles = new List<(Vector3, Vector3, Vector3)>();
        foreach (var mesh in Meshes)
        {
            float[] verts = mesh.GetVertices();
            uint[] idxs = mesh.GetIndices();
            for (int i = 0; i + 2 < idxs.Length; i += 3)
            {
                triangles.Add((
                    ExtractVertex(verts, idxs[i]),
                    ExtractVertex(verts, idxs[i + 1]),
                    ExtractVertex(verts, idxs[i + 2])
                ));
            }
        }
        return triangles;
    }

    private Vector3 ExtractVertex(float[] verts, uint index)
    {
        int i = (int)index * 8; // stride = 8 floats (pos3 + normal3 + uv2)
        return new Vector3(verts[i], verts[i + 1], verts[i + 2]);
    }

    public bool IsColliding(Vector3 position, float radius)
    {
        foreach (var mesh in Meshes)
        {
            if (mesh.CheckCollision(position, radius))
                return true;
        }
        return false;
    }

    public bool IsCapsuleColliding(Capsule capsule)
    {
        foreach (var mesh in Meshes)
        {
            if (mesh.CheckCapsuleCollision(capsule))
                return true;
        }
        return false;
    }
}