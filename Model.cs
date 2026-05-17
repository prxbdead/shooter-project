using System;
using System.Collections.Generic;
using System.IO;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Assimp;
using StbImageSharp;

public sealed class BoneBinding
{
    public int Id { get; set; }
    public Matrix4x4 OffsetMatrix { get; set; }
}

public class Model
{
    public List<Mesh> Meshes { get; private set; } = new List<Mesh>();
    private Dictionary<string, int> texturesLoaded = new Dictionary<string, int>();
    public Vector3 Center { get; private set; }
    public float Height { get; private set; }
    public List<Animation> Animations { get; private set; } = new List<Animation>();
    public Dictionary<string, int> AnimationIndex { get; private set; } = new Dictionary<string, int>();
    public int BoneCount { get; private set; } = 0;
    public Node? RootNode { get; private set; }
    public Matrix4x4 GlobalInverseTransform { get; private set; } = Matrix4x4.Identity;
    public Dictionary<string, BoneBinding> BoneBindings { get; private set; } = new Dictionary<string, BoneBinding>();

    private const int MaxBoneInfluences = 4;

    private sealed class VertexInfluence
    {
        public int BoneId;
        public float Weight;
    }

    public Model(string path)
    {
        using var context = new AssimpContext();
        var scene = context.ImportFile(path, PostProcessSteps.Triangulate | PostProcessSteps.GenerateNormals);
        string directory = Path.GetDirectoryName(path) ?? string.Empty;
        RootNode = scene.RootNode;
        if (RootNode != null)
        {
            GlobalInverseTransform = RootNode.Transform;
            GlobalInverseTransform.Inverse();
        }

        foreach (var mesh in scene.Meshes)
        {
            if (!mesh.HasBones)
                continue;

            foreach (var bone in mesh.Bones)
            {
                if (BoneBindings.ContainsKey(bone.Name))
                    continue;

                BoneBindings[bone.Name] = new BoneBinding
                {
                    Id = BoneBindings.Count,
                    OffsetMatrix = bone.OffsetMatrix
                };
            }
        }

        BoneCount = BoneBindings.Count;

        Vector3 minBounds = new Vector3(float.MaxValue);
        Vector3 maxBounds = new Vector3(float.MinValue);

        foreach (var mesh in scene.Meshes)
        {
            var vertexInfluences = new List<VertexInfluence>?[mesh.VertexCount];

            if (mesh.HasBones)
            {
                foreach (var bone in mesh.Bones)
                {
                    if (!BoneBindings.TryGetValue(bone.Name, out BoneBinding? binding))
                        continue;

                    foreach (var weight in bone.VertexWeights)
                    {
                        int vertexId = weight.VertexID;
                        if (vertexId < 0 || vertexId >= vertexInfluences.Length)
                            continue;

                        vertexInfluences[vertexId] ??= new List<VertexInfluence>();
                        vertexInfluences[vertexId]!.Add(new VertexInfluence
                        {
                            BoneId = binding.Id,
                            Weight = weight.Weight
                        });
                    }
                }
            }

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

                var influences = vertexInfluences[i];
                if (influences != null && influences.Count > 0)
                {
                    influences.Sort((a, b) => b.Weight.CompareTo(a.Weight));

                    float weightSum = 0f;
                    int influenceCount = Math.Min(influences.Count, MaxBoneInfluences);
                    for (int slot = 0; slot < influenceCount; slot++)
                    {
                        weightSum += influences[slot].Weight;
                    }

                    float normalizer = weightSum > 0f ? 1f / weightSum : 0f;

                    for (int slot = 0; slot < MaxBoneInfluences; slot++)
                    {
                        if (slot < influenceCount)
                        {
                            vertices.Add(influences[slot].BoneId);
                        }
                        else
                        {
                            vertices.Add(0);
                        }
                    }

                    for (int slot = 0; slot < MaxBoneInfluences; slot++)
                    {
                        if (slot < influenceCount)
                        {
                            vertices.Add(influences[slot].Weight * normalizer);
                        }
                        else
                        {
                            vertices.Add(0f);
                        }
                    }
                }
                else
                {
                    for (int slot = 0; slot < MaxBoneInfluences; slot++)
                        vertices.Add(0);

                    for (int slot = 0; slot < MaxBoneInfluences; slot++)
                        vertices.Add(0f);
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
                textureId = LoadFirstAvailableTexture(scene, directory, material);
            }

            Meshes.Add(new Mesh(vertices.ToArray(), indices.ToArray(), textureId));
        }

        Center = (minBounds + maxBounds) / 2.0f;
        Height = maxBounds.Y - minBounds.Y;

        if (scene.AnimationCount > 0)
        {
            for (int i = 0; i < scene.AnimationCount; i++)
            {
                var anim = scene.Animations[i];
                AnimationIndex[anim.Name] = Animations.Count;
                Animations.Add(anim);
            }
        }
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

    private int LoadFirstAvailableTexture(Scene scene, string directory, Material material)
    {
        // BaseColor covers PBR/FBX exports (Blender, Mixamo, Substance, etc.).
        // Diffuse covers legacy pipelines. Unknown catches untagged slots.
        TextureType[] preferredTypes = new[]
        {
            TextureType.BaseColor,
            TextureType.Diffuse,
            TextureType.Unknown,
            TextureType.Emissive,
            TextureType.Shininess,
        };

        foreach (var textureType in preferredTypes)
        {
            if (!material.GetMaterialTexture(textureType, 0, out TextureSlot slot))
                continue;

            int textureHandle = LoadTextureFromSlot(scene, directory, slot);
            if (textureHandle != 0)
                return textureHandle;
        }

        // Last resort: pick the first image file sitting next to the model.
        if (!string.IsNullOrEmpty(directory))
        {
            foreach (string pattern in new[] { "*.png", "*.jpg", "*.jpeg", "*.tga", "*.bmp" })
            {
                var found = Directory.GetFiles(directory, pattern, SearchOption.TopDirectoryOnly);
                if (found.Length > 0)
                {
                    if (!texturesLoaded.ContainsKey(found[0]))
                        texturesLoaded[found[0]] = LoadTexture(found[0]);
                    if (texturesLoaded[found[0]] != 0)
                        return texturesLoaded[found[0]];
                }
            }
        }

        return 0;
    }

    private int LoadTextureFromSlot(Scene scene, string directory, TextureSlot slot)
    {
        string texturePath = slot.FilePath.Replace('\\', Path.DirectorySeparatorChar)
                                         .Replace('/', Path.DirectorySeparatorChar);

        if (texturePath.StartsWith("*", StringComparison.Ordinal))
        {
            if (int.TryParse(texturePath.Substring(1), out int embeddedIndex) &&
                embeddedIndex >= 0 && embeddedIndex < scene.TextureCount)
            {
                return LoadEmbeddedTexture(scene.Textures[embeddedIndex]);
            }
            return 0;
        }

        string fullPath = Path.IsPathRooted(texturePath) ? texturePath : Path.Combine(directory, texturePath);

        // FBX files often bake the original artist's absolute path.
        // If that path doesn't exist, try the filename alone inside the model's directory.
        if (!File.Exists(fullPath) && !string.IsNullOrEmpty(directory))
        {
            string localPath = Path.Combine(directory, Path.GetFileName(texturePath));
            if (File.Exists(localPath))
                fullPath = localPath;
        }

        if (!texturesLoaded.ContainsKey(fullPath))
        {
            texturesLoaded[fullPath] = LoadTexture(fullPath);
        }

        return texturesLoaded[fullPath];
    }

    private int LoadEmbeddedTexture(EmbeddedTexture texture)
    {
        if (texture == null) return 0;

        if (texture.IsCompressed)
        {
            byte[] compressedData = texture.CompressedData;
            if (compressedData == null || compressedData.Length == 0) return 0;

            using var stream = new MemoryStream(compressedData);
            var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            return CreateTexture(image.Width, image.Height, image.Data);
        }

        if (texture.NonCompressedData == null || texture.NonCompressedData.Length == 0) return 0;

        var texels = texture.NonCompressedData;
        byte[] pixels = new byte[texels.Length * 4];
        for (int i = 0; i < texels.Length; i++)
        {
            int offset = i * 4;
            pixels[offset + 0] = texels[i].R;
            pixels[offset + 1] = texels[i].G;
            pixels[offset + 2] = texels[i].B;
            pixels[offset + 3] = texels[i].A;
        }

        return CreateTexture(texture.Width, texture.Height, pixels);
    }

    private int CreateTexture(int width, int height, byte[] pixelData)
    {
        int handle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, handle);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)OpenTK.Graphics.OpenGL4.TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)OpenTK.Graphics.OpenGL4.TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, width, height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixelData);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);

        return handle;
    }

    public void Draw(Shader shader, IReadOnlyList<OpenTK.Mathematics.Matrix4>? boneTransforms = null)
    {
        shader.SetInt("hasSkinning", boneTransforms != null && boneTransforms.Count > 0 ? 1 : 0);

        if (boneTransforms != null)
        {
            int boneLimit = Math.Min(boneTransforms.Count, 100);
            for (int i = 0; i < boneLimit; i++)
            {
                shader.SetMatrix4($"bones[{i}]", boneTransforms[i]);
            }
        }

        foreach (var mesh in Meshes) mesh.Draw(shader);
    }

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
        int i = (int)index * Mesh.VertexStride;
        return new Vector3(verts[i], verts[i + 1], verts[i + 2]);
    }

    public bool IsColliding(Vector3 position, float radius)
    {
        foreach (var mesh in Meshes)
        {
            if (mesh.CheckCollision(position, radius)) return true;
        }
        return false;
    }

    public bool IsCapsuleColliding(Capsule capsule)
    {
        foreach (var mesh in Meshes)
        {
            if (mesh.CheckCapsuleCollision(capsule)) return true;
        }
        return false;
    }

    public bool TryGetNodeTransform(string nodeName, out Matrix4 transform)
    {
        transform = Matrix4.Identity;
        if (RootNode == null) return false;
        return FindNodeTransform(RootNode, Matrix4.Identity, nodeName, ref transform);
    }

    private bool FindNodeTransform(Node node, Matrix4 parentTransform, string name, ref Matrix4 result)
    {
        Matrix4 local = Animator.ToOpenTk(node.Transform);
        Matrix4 global = local * parentTransform;

        if (node.Name == name)
        {
            result = global;
            return true;
        }

        foreach (var child in node.Children)
        {
            if (FindNodeTransform(child, global, name, ref result)) return true;
        }
        return false;
    }
}