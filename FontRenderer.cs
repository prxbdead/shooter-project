using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

public class FontRenderer : IDisposable
{
    private int textureId;
    private Dictionary<char, CharacterInfo> characterMap = new Dictionary<char, CharacterInfo>();
    private int vao, vbo;
    private int atlasSize = 256;

    public struct CharacterInfo
    {
        public Vector2 TexMin;
        public Vector2 TexMax;
        public Vector2 Size;
        public float HorizontalAdvance;
    }

    private static readonly uint[] FontBits = new uint[]
    {
        0x00000000, 0x00000000, 0x00000000, 0x00000000, // Space
        0x10101010, 0x10100010, 0x00000000, 0x00000000, // !
        0x24242400, 0x00000000, 0x00000000, 0x00000000, // "
        0x24247e24, 0x7e242400, 0x00000000, 0x00000000, // #
        0x103c5038, 0x143c1000, 0x00000000, 0x00000000, // $
        0x62660c18, 0x30644600, 0x00000000, 0x00000000, // %
        0x38444438, 0x4c443a00, 0x00000000, 0x00000000, // &
        0x10101800, 0x00000000, 0x00000000, 0x00000000, // '
        0x0c102020, 0x20100c00, 0x00000000, 0x00000000, // (
        0x30080404, 0x04083000, 0x00000000, 0x00000000, // )
        0x0014083e, 0x08140000, 0x00000000, 0x00000000, // *
        0x0008083e, 0x08080000, 0x00000000, 0x00000000, // +
        0x00000000, 0x00101018, 0x08000000, 0x00000000, // ,
        0x0000003e, 0x00000000, 0x00000000, 0x00000000, // -
        0x00000000, 0x00181800, 0x00000000, 0x00000000, // .
        0x02040810, 0x20408000, 0x00000000, 0x00000000, // /
        0x3c424652, 0x62423c00, 0x00000000, 0x00000000, // 0
        0x10301010, 0x10103800, 0x00000000, 0x00000000, // 1
        0x3c42021c, 0x20407e00, 0x00000000, 0x00000000, // 2
        0x3c42021c, 0x02423c00, 0x00000000, 0x00000000, // 3
        0x08182848, 0x7e080800, 0x00000000, 0x00000000, // 4
        0x7e407c02, 0x02423c00, 0x00000000, 0x00000000, // 5
        0x3c407c42, 0x42423c00, 0x00000000, 0x00000000, // 6
        0x7e020408, 0x10202000, 0x00000000, 0x00000000, // 7
        0x3c42423c, 0x42423c00, 0x00000000, 0x00000000, // 8
        0x3c42423e, 0x02023c00, 0x00000000, 0x00000000, // 9
        0x00181800, 0x18180000, 0x00000000, 0x00000000, // :
        0x00181800, 0x18181820, 0x00000000, 0x00000000, // ;
        0x060c1830, 0x180c0600, 0x00000000, 0x00000000, // <
        0x003e003e, 0x00000000, 0x00000000, 0x00000000, // =
        0x30180c06, 0x0c183000, 0x00000000, 0x00000000, // >
        0x3c42020c, 0x10001000, 0x00000000, 0x00000000, // ?
        0x3c425a56, 0x52403c00, 0x00000000, 0x00000000, // @
        0x18244242, 0x7e424200, 0x00000000, 0x00000000, // A
        0x7c42427c, 0x42427c00, 0x00000000, 0x00000000, // B
        0x3c424040, 0x40423c00, 0x00000000, 0x00000000, // C
        0x78444242, 0x42447800, 0x00000000, 0x00000000, // D
        0x7e40407c, 0x40407e00, 0x00000000, 0x00000000, // E
        0x7e40407c, 0x40404000, 0x00000000, 0x00000000, // F
        0x3c42404e, 0x42423c00, 0x00000000, 0x00000000, // G
        0x4242427e, 0x42424200, 0x00000000, 0x00000000, // H
        0x3c080808, 0x08083c00, 0x00000000, 0x00000000, // I
        0x1c040404, 0x04443800, 0x00000000, 0x00000000, // J
        0x42444870, 0x48444200, 0x00000000, 0x00000000, // K
        0x40404040, 0x40407e00, 0x00000000, 0x00000000, // L
        0x42665a42, 0x42424200, 0x00000000, 0x00000000, // M
        0x4262524a, 0x46424200, 0x00000000, 0x00000000, // N
        0x3c424242, 0x42423c00, 0x00000000, 0x00000000, // O
        0x7c42427c, 0x40404000, 0x00000000, 0x00000000, // P
        0x3c424242, 0x4a443a00, 0x00000000, 0x00000000, // Q
        0x7c42427c, 0x48444200, 0x00000000, 0x00000000, // R
        0x3c42403c, 0x02423c00, 0x00000000, 0x00000000, // S
        0x7e080808, 0x08080800, 0x00000000, 0x00000000, // T
        0x42424242, 0x42423c00, 0x00000000, 0x00000000, // U
        0x42424242, 0x24241800, 0x00000000, 0x00000000, // V
        0x4242424a, 0x5a664200, 0x00000000, 0x00000000, // W
        0x42241818, 0x24244200, 0x00000000, 0x00000000, // X
        0x42422418, 0x08080800, 0x00000000, 0x00000000, // Y
        0x7e020408, 0x10207e00, 0x00000000, 0x00000000, // Z
        0x3c202020, 0x20203c00, 0x00000000, 0x00000000, // [
        0x40201008, 0x04020100, 0x00000000, 0x00000000, // \
        0x3c020202, 0x02023c00, 0x00000000, 0x00000000, // ]
        0x08142200, 0x00000000, 0x00000000, 0x00000000, // ^
        0x00000000, 0x00007e00, 0x00000000, 0x00000000, // _
        0x10080000, 0x00000000, 0x00000000, 0x00000000, // `
        0x00003c02, 0x3e423e00, 0x00000000, 0x00000000, // a
        0x40407c42, 0x42427c00, 0x00000000, 0x00000000, // b
        0x00003c40, 0x40423c00, 0x00000000, 0x00000000, // c
        0x02023e42, 0x42423e00, 0x00000000, 0x00000000, // d
        0x00003c42, 0x7e403c00, 0x00000000, 0x00000000, // e
        0x1c207820, 0x20202000, 0x00000000, 0x00000000, // f
        0x00003e42, 0x423e023c, 0x00000000, 0x00000000, // g
        0x40407c42, 0x42424200, 0x00000000, 0x00000000, // h
        0x08001808, 0x08081c00, 0x00000000, 0x00000000, // i
        0x04000c04, 0x04044438, 0x00000000, 0x00000000, // j
        0x40404448, 0x70484400, 0x00000000, 0x00000000, // k
        0x18080808, 0x08081c00, 0x00000000, 0x00000000, // l
        0x00006c54, 0x44444400, 0x00000000, 0x00000000, // m
        0x00007c42, 0x42424200, 0x00000000, 0x00000000, // n
        0x00003c42, 0x42423c00, 0x00000000, 0x00000000, // o
        0x00007c42, 0x427c4040, 0x00000000, 0x00000000, // p
        0x00003e42, 0x423e0202, 0x00000000, 0x00000000, // q
        0x00005c22, 0x20202000, 0x00000000, 0x00000000, // r
        0x00003e40, 0x3c023c00, 0x00000000, 0x00000000, // s
        0x20207820, 0x20221c00, 0x00000000, 0x00000000, // t
        0x00004242, 0x42463a00, 0x00000000, 0x00000000, // u
        0x00004242, 0x24241800, 0x00000000, 0x00000000, // v
        0x00004242, 0x4a5a2400, 0x00000000, 0x00000000, // w
        0x00004224, 0x18244200, 0x00000000, 0x00000000, // x
        0x00004242, 0x423e023c, 0x00000000, 0x00000000, // y
        0x00007e08, 0x10207e00, 0x00000000, 0x00000000, // z
        0x0c101020, 0x10100c00, 0x00000000, 0x00000000, // {
        0x08080808, 0x08080800, 0x00000000, 0x00000000, // |
        0x30080804, 0x08083000, 0x00000000, 0x00000000, // }
        0x0000002b, 0x14000000, 0x00000000, 0x00000000  // ~
    };

    public FontRenderer(string dummyPath, float dummySize)
    {
        byte[] rgbaData = new byte[atlasSize * atlasSize * 4];
        int charWidth = 8;
        int charHeight = 16;
        int charsPerRow = atlasSize / charWidth;

        for (int i = 0; i < 95; i++)
        {
            char c = (char)(32 + i);
            int row = i / charsPerRow;
            int col = i % charsPerRow;
            int startX = col * charWidth;
            int startY = row * charHeight;

            for (int y = 0; y < charHeight; y++)
            {
                uint lineBits = FontBits[i * 4 + (y / 4)];
                int shift = (3 - (y % 4)) * 8;
                byte bits = (byte)((lineBits >> shift) & 0xFF);

                for (int x = 0; x < charWidth; x++)
                {
                    bool bit = ((bits >> (7 - x)) & 1) == 1;
                    int pixelX = startX + x;
                    int pixelY = startY + y;
                    int index = (pixelY * atlasSize + pixelX) * 4;

                    rgbaData[index + 0] = 255;
                    rgbaData[index + 1] = 255;
                    rgbaData[index + 2] = 255;
                    rgbaData[index + 3] = bit ? (byte)255 : (byte)0;
                }
            }

            characterMap[c] = new CharacterInfo
            {
                TexMin = new Vector2((float)startX / atlasSize, (float)startY / atlasSize),
                TexMax = new Vector2((float)(startX + charWidth) / atlasSize, (float)(startY + charHeight) / atlasSize),
                Size = new Vector2(charWidth * 2f, charHeight * 2f),
                HorizontalAdvance = charWidth * 1.8f
            };
        }

        textureId = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, textureId);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, atlasSize, atlasSize, 0, PixelFormat.Rgba, PixelType.UnsignedByte, rgbaData);

        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        vao = GL.GenVertexArray();
        vbo = GL.GenBuffer();
        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, sizeof(float) * 4 * 6, IntPtr.Zero, BufferUsageHint.DynamicDraw);
        
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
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

        float cursorX = x;

        foreach (char c in text)
        {
            if (!characterMap.TryGetValue(c, out CharacterInfo info)) continue;

            float x0 = cursorX;
            float y0 = y;
            float x1 = x0 + info.Size.X;
            float y1 = y0 + info.Size.Y;

            float[] vertices = new float[]
            {
                x0, y0, info.TexMin.X, info.TexMin.Y,
                x1, y0, info.TexMax.X, info.TexMin.Y,
                x1, y1, info.TexMax.X, info.TexMax.Y,

                x0, y0, info.TexMin.X, info.TexMin.Y,
                x1, y1, info.TexMax.X, info.TexMax.Y,
                x0, y1, info.TexMin.X, info.TexMax.Y
            };

            GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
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