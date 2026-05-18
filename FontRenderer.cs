using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

public class FontRenderer : IDisposable
{
    private int textureId;
    private Dictionary<char, CharacterInfo> characterMap = new Dictionary<char, CharacterInfo>();
    private int vao, vbo;

    public struct CharacterInfo
    {
        public Vector2 TexMin;
        public Vector2 TexMax;
        public Vector2 Size;
        public float HorizontalAdvance;
    }

    public FontRenderer(string fontPath, float fontSize)
    {
        using (System.Drawing.Text.PrivateFontCollection fontCollection = new System.Drawing.Text.PrivateFontCollection())
        {
            fontCollection.AddFontFile(fontPath);
            System.Drawing.FontFamily family = fontCollection.Families[0];
            using (System.Drawing.Font font = new System.Drawing.Font(family, fontSize, System.Drawing.FontStyle.Regular))
            {
                int atlasSize = 512;
                System.Drawing.Bitmap atlas = new System.Drawing.Bitmap(atlasSize, atlasSize, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(atlas))
                {
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.Clear(System.Drawing.Color.Transparent);

                    float currentX = 2f;
                    float currentY = 2f;
                    float rowHeight = 0f;

                    for (char c = ' '; c <= '~'; c++)
                    {
                        string charStr = c.ToString();
                        System.Drawing.SizeF size = g.MeasureString(charStr, font, System.Drawing.PointF.Empty, System.Drawing.StringFormat.GenericTypographic);
                        
                        if (size.Width == 0) size.Width = fontSize * 0.4f;
                        if (size.Height == 0) size.Height = fontSize;

                        if (currentX + size.Width >= atlasSize)
                        {
                            currentX = 2f;
                            currentY += rowHeight + 4f;
                            rowHeight = 0f;
                        }

                        g.DrawString(charStr, font, System.Drawing.Brushes.White, currentX, currentY, System.Drawing.StringFormat.GenericTypographic);

                        CharacterInfo info = new CharacterInfo
                        {
                            TexMin = new Vector2(currentX / atlasSize, currentY / atlasSize),
                            TexMax = new Vector2((currentX + size.Width) / atlasSize, (currentY + size.Height) / atlasSize),
                            Size = new Vector2(size.Width, size.Height),
                            HorizontalAdvance = size.Width
                        };

                        characterMap[c] = info;

                        currentX += size.Width + 4f;
                        if (size.Height > rowHeight) rowHeight = size.Height;
                    }
                }

                textureId = GL.GenTexture();
                GL.BindTexture(TextureTarget.Texture2D, textureId);
                
                System.Drawing.Imaging.BitmapData data = atlas.LockBits(
                    new System.Drawing.Rectangle(0, 0, atlas.Width, atlas.Height), 
                    System.Drawing.Imaging.ImageLockMode.ReadOnly, 
                    System.Drawing.Imaging.PixelFormat.Format32bppArgb
                );
                
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, atlas.Width, atlas.Height, 0, OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, data.Scan0);
                atlas.UnlockBits(data);

                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
                
                atlas.Dispose();
            }
        }

        vao = GL.GenVertexArray();
        vbo = GL.GenBuffer();
        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, sizeof(float) * 4 * 6, IntPtr.Zero, BufferUsageHint.DynamicDraw);
        
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, sizeof(float) * 4, 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, sizeof(float) * 4, sizeof(float) * 2);
        GL.EnableVertexAttribArray(1);
        GL.BindVertexArray(0);
    }

    public void RenderText(Shader shader, string text, float x, float y, Vector4 color, Vector2 screenSize)
    {
        shader.Use();
        shader.SetVector4("hudColor", color);
        shader.SetVector2("screenSize", screenSize);
        shader.SetInt("useTexture", 1);

        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, textureId);
        shader.SetInt("fontTexture", 0);

        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);

        float cursorX = x;

        foreach (char c in text)
        {
            if (!characterMap.TryGetValue(c, out CharacterInfo info)) continue;

            float x0 = cursorX;
            float y0 = y;
            float x1 = cursorX + info.Size.X;
            float y1 = y + info.Size.Y;

            float[] vertices = new float[]
            {
                x0, y0, info.TexMin.X, info.TexMin.Y,
                x1, y0, info.TexMax.X, info.TexMin.Y,
                x1, y1, info.TexMax.X, info.TexMax.Y,

                x0, y0, info.TexMin.X, info.TexMin.Y,
                x1, y1, info.TexMax.X, info.TexMax.Y,
                x0, y1, info.TexMin.X, info.TexMax.Y
            };

            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, sizeof(float) * vertices.Length, vertices);
            GL.DrawArrays(PrimitiveType.Triangles, 0, 6);

            cursorX += info.HorizontalAdvance;
        }

        GL.BindVertexArray(0);
        shader.SetInt("useTexture", 0);
    }

    public void Dispose()
    {
        GL.DeleteTexture(textureId);
        GL.DeleteVertexArray(vao);
        GL.DeleteBuffer(vbo);
    }
}