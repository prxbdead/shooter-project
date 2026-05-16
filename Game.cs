using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Game : GameWindow
{
    private Camera camera;
    private Shader shader;
    private Shader debugShader;
    private Model mapModel;
    private Player player;
    private int debugCapsuleVAO, debugCapsuleVBO;
    private int debugCapsuleVertexCount;
    private int debugMapVAO, debugMapVBO;
    private int debugMapVertexCount;

    private bool showDebugHitboxes = false;
    private bool f1WasDown = false;

    private readonly string vertexShaderSource = @"
        #version 330 core
        layout (location = 0) in vec3 aPos;
        layout (location = 1) in vec3 aNormal;
        layout (location = 2) in vec2 aTexCoords;
        
        uniform mat4 model;
        uniform mat4 view;
        uniform mat4 projection;
        
        out vec3 Normal;
        out vec2 TexCoords;

        void main() {
            gl_Position = projection * view * model * vec4(aPos, 1.0);
            Normal = mat3(transpose(inverse(model))) * aNormal;
            TexCoords = aTexCoords;
        }";

    private readonly string fragmentShaderSource = @"
        #version 330 core
        out vec4 FragColor;
        
        in vec3 Normal;
        in vec2 TexCoords;

        uniform sampler2D texture_diffuse;
        uniform int hasTexture;

        void main() {
            vec4 texColor = vec4(0.7, 0.7, 0.7, 1.0);
            if (hasTexture == 1) {
                texColor = texture(texture_diffuse, TexCoords);
                if(texColor.a < 0.5) discard;
            }

            vec3 lightDir = normalize(vec3(0.5, 1.0, 0.3));
            float diff = max(dot(normalize(Normal), lightDir), 0.4);
            
            FragColor = vec4(texColor.rgb * diff, texColor.a);
        }";

    public Game(GameWindowSettings gameWindowSettings, NativeWindowSettings nativeWindowSettings)
        : base(gameWindowSettings, nativeWindowSettings) { }

    protected override void OnLoad()
    {
        base.OnLoad();
        GL.ClearColor(0.4f, 0.6f, 0.9f, 1.0f);

        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Less);

        GL.Enable(EnableCap.CullFace);
        GL.CullFace(CullFaceMode.Back);

        camera = new Camera();
        shader = new Shader(vertexShaderSource, fragmentShaderSource);

        string debugVertexShader = @"
            #version 330 core
            layout (location = 0) in vec3 aPos;
            
            uniform mat4 model;
            uniform mat4 view;
            uniform mat4 projection;
            
            void main() {
                gl_Position = projection * view * model * vec4(aPos, 1.0);
            }";

        string debugFragmentShader = @"
            #version 330 core
            out vec4 FragColor;
            uniform vec4 debugColor;
            
            void main() {
                FragColor = debugColor;
            }";

        debugShader = new Shader(debugVertexShader, debugFragmentShader);

        GenerateCapsuleMesh();

        mapModel = new Model("assets/de_dust_2/de_dust_2.obj");
        GenerateMapCollisionMesh();

        player = new Player(new Vector3(4f, 2f, 0f), "assets/t/t.obj", mapModel);

        camera.Distance = 8.0f;
        CursorState = CursorState.Grabbed;
    }

    private void GenerateCapsuleMesh()
    {
        // FIX: rewritten as a proper capsule wireframe using GL_LINES.
        // The old mesh was two LineLoop circles with no hemisphere arcs, making it
        // look like a flat-topped cylinder. This version adds:
        //   • a horizontal ring at the base and top of the cylinder section
        //   • 4 vertical struts connecting them
        //   • 4 quarter-circle arcs for the top hemisphere (in XY and ZY planes)
        //   • 4 quarter-circle arcs for the bottom hemisphere

        var verts = new List<float>();

        const int hSegs  = 16; // segments per horizontal ring
        const int vSegs  = 8;  // segments per hemisphere arc
        const float R    = 0.4f;
        float capBot     = R;          // y-centre of bottom hemisphere
        float capTop     = 1.8f - R;  // y-centre of top hemisphere

        // Emit one GL_LINES segment (two vertices)
        void Line(float x1, float y1, float z1, float x2, float y2, float z2)
        {
            verts.Add(x1); verts.Add(y1); verts.Add(z1);
            verts.Add(x2); verts.Add(y2); verts.Add(z2);
        }

        // Horizontal ring at capBot (bottom of cylinder)
        for (int i = 0; i < hSegs; i++)
        {
            float a1 = MathF.PI * 2 * i       / hSegs;
            float a2 = MathF.PI * 2 * (i + 1) / hSegs;
            Line(MathF.Cos(a1)*R, capBot, MathF.Sin(a1)*R,
                 MathF.Cos(a2)*R, capBot, MathF.Sin(a2)*R);
        }

        // Horizontal ring at capTop (top of cylinder)
        for (int i = 0; i < hSegs; i++)
        {
            float a1 = MathF.PI * 2 * i       / hSegs;
            float a2 = MathF.PI * 2 * (i + 1) / hSegs;
            Line(MathF.Cos(a1)*R, capTop, MathF.Sin(a1)*R,
                 MathF.Cos(a2)*R, capTop, MathF.Sin(a2)*R);
        }

        // 4 vertical struts at cardinal positions
        for (int i = 0; i < 4; i++)
        {
            float a = MathF.PI / 2 * i;
            Line(MathF.Cos(a)*R, capBot, MathF.Sin(a)*R,
                 MathF.Cos(a)*R, capTop, MathF.Sin(a)*R);
        }

        // Top hemisphere — 4 quarter-circle arcs (2 planes × 2 sides each)
        for (int i = 0; i < vSegs; i++)
        {
            float t1 = MathF.PI / 2 * i       / vSegs; // 0 → π/2
            float t2 = MathF.PI / 2 * (i + 1) / vSegs;

            // XY plane (z = 0), +X side
            Line( MathF.Cos(t1)*R, capTop + MathF.Sin(t1)*R, 0,
                  MathF.Cos(t2)*R, capTop + MathF.Sin(t2)*R, 0);
            // XY plane, −X side
            Line(-MathF.Cos(t1)*R, capTop + MathF.Sin(t1)*R, 0,
                 -MathF.Cos(t2)*R, capTop + MathF.Sin(t2)*R, 0);
            // ZY plane (x = 0), +Z side
            Line(0, capTop + MathF.Sin(t1)*R,  MathF.Cos(t1)*R,
                 0, capTop + MathF.Sin(t2)*R,  MathF.Cos(t2)*R);
            // ZY plane, −Z side
            Line(0, capTop + MathF.Sin(t1)*R, -MathF.Cos(t1)*R,
                 0, capTop + MathF.Sin(t2)*R, -MathF.Cos(t2)*R);
        }

        // Bottom hemisphere — same but arcs curve downward
        for (int i = 0; i < vSegs; i++)
        {
            float t1 = MathF.PI / 2 * i       / vSegs;
            float t2 = MathF.PI / 2 * (i + 1) / vSegs;

            Line( MathF.Cos(t1)*R, capBot - MathF.Sin(t1)*R, 0,
                  MathF.Cos(t2)*R, capBot - MathF.Sin(t2)*R, 0);
            Line(-MathF.Cos(t1)*R, capBot - MathF.Sin(t1)*R, 0,
                 -MathF.Cos(t2)*R, capBot - MathF.Sin(t2)*R, 0);
            Line(0, capBot - MathF.Sin(t1)*R,  MathF.Cos(t1)*R,
                 0, capBot - MathF.Sin(t2)*R,  MathF.Cos(t2)*R);
            Line(0, capBot - MathF.Sin(t1)*R, -MathF.Cos(t1)*R,
                 0, capBot - MathF.Sin(t2)*R, -MathF.Cos(t2)*R);
        }

        debugCapsuleVertexCount = verts.Count / 3;
        float[] vertexArray = verts.ToArray();

        debugCapsuleVAO = GL.GenVertexArray();
        debugCapsuleVBO = GL.GenBuffer();

        GL.BindVertexArray(debugCapsuleVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, debugCapsuleVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, vertexArray.Length * sizeof(float), vertexArray, BufferUsageHint.StaticDraw);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.BindVertexArray(0);
    }

    private void GenerateMapCollisionMesh()
    {
        var triangles = mapModel.GetCollisionTriangles();
        var vertices  = new List<float>();

        foreach (var (v0, v1, v2) in triangles)
        {
            vertices.Add(v0.X); vertices.Add(v0.Y); vertices.Add(v0.Z);
            vertices.Add(v1.X); vertices.Add(v1.Y); vertices.Add(v1.Z);
            vertices.Add(v2.X); vertices.Add(v2.Y); vertices.Add(v2.Z);
        }

        debugMapVertexCount = vertices.Count / 3;
        float[] vertexArray = vertices.ToArray();

        debugMapVAO = GL.GenVertexArray();
        debugMapVBO = GL.GenBuffer();

        GL.BindVertexArray(debugMapVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, debugMapVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, vertexArray.Length * sizeof(float), vertexArray, BufferUsageHint.StaticDraw);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 3 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.BindVertexArray(0);
    }

    private void DrawCapsuleHitbox()
    {
        debugShader.Use();
        debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        debugShader.SetMatrix4("view",       camera.GetViewMatrix(player.Position));
        debugShader.SetMatrix4("model",      Matrix4.CreateTranslation(player.Position));
        debugShader.SetVector4("debugColor", new Vector4(0.0f, 1.0f, 0.0f, 1.0f)); // green

        GL.Disable(EnableCap.CullFace);
        GL.BindVertexArray(debugCapsuleVAO);
        // FIX: use GL_LINES — each pair of vertices is one segment, which works
        // correctly with the hemisphere arcs. LineLoop was closing each arc into
        // a polygon instead of drawing open curves.
        GL.DrawArrays(PrimitiveType.Lines, 0, debugCapsuleVertexCount);
        GL.BindVertexArray(0);
        GL.Enable(EnableCap.CullFace);
    }

    private void DrawMapCollision()
    {
        debugShader.Use();
        debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        debugShader.SetMatrix4("view",       camera.GetViewMatrix(player.Position));
        debugShader.SetMatrix4("model",      Matrix4.Identity);
        debugShader.SetVector4("debugColor", new Vector4(1.0f, 0.4f, 0.0f, 1.0f)); // orange

        GL.Disable(EnableCap.CullFace);
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Line);
        GL.BindVertexArray(debugMapVAO);
        GL.DrawArrays(PrimitiveType.Triangles, 0, debugMapVertexCount);
        GL.BindVertexArray(0);
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        GL.Enable(EnableCap.CullFace);
    }

    protected override void OnUpdateFrame(FrameEventArgs e)
    {
        base.OnUpdateFrame(e);
        if (!IsFocused) return;

        var input = KeyboardState;
        if (input.IsKeyDown(Keys.Escape)) Close();

        bool f1IsDown = input.IsKeyDown(Keys.F1);
        if (f1IsDown && !f1WasDown) showDebugHitboxes = !showDebugHitboxes;
        f1WasDown = f1IsDown;

        var mouse = MouseState;
        camera.ProcessMouseMovement(mouse.Delta.X, mouse.Delta.Y);
        player.Update(input, camera.Yaw, (float)e.Time);

        if (input.IsKeyDown(Keys.O)) camera.Distance = Math.Max(1.0f, camera.Distance - 50.0f * (float)e.Time);
        if (input.IsKeyDown(Keys.P)) camera.Distance += 50.0f * (float)e.Time;
    }

    protected override void OnRenderFrame(FrameEventArgs e)
    {
        base.OnRenderFrame(e);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        shader.Use();
        shader.SetMatrix4("view",       camera.GetViewMatrix(player.Position));
        shader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        shader.SetMatrix4("model",      Matrix4.Identity);
        mapModel.Draw(shader);

        player.Draw(shader);

        if (showDebugHitboxes)
        {
            DrawMapCollision();
            DrawCapsuleHitbox();
        }

        SwapBuffers();
    }

    protected override void OnResize(ResizeEventArgs e)
    {
        base.OnResize(e);
        GL.Viewport(0, 0, Size.X, Size.Y);
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        camera.Distance = Math.Max(2.0f, camera.Distance - e.OffsetY * 5.0f);
    }
}