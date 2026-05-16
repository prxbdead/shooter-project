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
        
        // Create debug shader for hitbox visualization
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
        
        // Generate capsule debug mesh
        GenerateCapsuleMesh();

        mapModel = new Model("assets/de_dust_2/de_dust_2.obj");
        
        // Generate map collision debug mesh
        GenerateMapCollisionMesh();

        player = new Player(new Vector3(4f, 2f, 0f), "assets/t/t.obj", mapModel);

        camera.Distance = 8.0f;

        CursorState = CursorState.Grabbed;
    }

    private void GenerateCapsuleMesh()
    {
        // Create a simple capsule as a cylinder with radius 0.4 and height 1.8
        List<float> vertices = new List<float>();
        int segments = 16;
        float radius = 0.4f;
        float height = 1.8f;

        // Top circle
        for (int i = 0; i < segments; i++)
        {
            float angle = (float)(2 * Math.PI * i / segments);
            vertices.Add((float)Math.Cos(angle) * radius);
            vertices.Add(height);
            vertices.Add((float)Math.Sin(angle) * radius);
        }

        // Bottom circle
        for (int i = 0; i < segments; i++)
        {
            float angle = (float)(2 * Math.PI * i / segments);
            vertices.Add((float)Math.Cos(angle) * radius);
            vertices.Add(0);
            vertices.Add((float)Math.Sin(angle) * radius);
        }

        // Center top and bottom for caps
        vertices.Add(0);
        vertices.Add(height);
        vertices.Add(0);
        
        vertices.Add(0);
        vertices.Add(0);
        vertices.Add(0);

        debugCapsuleVertexCount = vertices.Count / 3;
        float[] vertexArray = vertices.ToArray();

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
        List<float> vertices = new List<float>();

        foreach (var (v0, v1, v2) in triangles)
        {
            vertices.Add(v0.X);
            vertices.Add(v0.Y);
            vertices.Add(v0.Z);
            
            vertices.Add(v1.X);
            vertices.Add(v1.Y);
            vertices.Add(v1.Z);
            
            vertices.Add(v2.X);
            vertices.Add(v2.Y);
            vertices.Add(v2.Z);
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
        debugShader.SetMatrix4("view", camera.GetViewMatrix(player.Position));
        
        Matrix4 capsuleModel = Matrix4.CreateTranslation(player.Position);
        debugShader.SetMatrix4("model", capsuleModel);
        // FIX: Set debugColor uniform (was never assigned — rendered as invisible black)
        debugShader.SetVector4("debugColor", new Vector4(0.0f, 1.0f, 0.0f, 0.6f)); // green wireframe

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Line);
        
        GL.BindVertexArray(debugCapsuleVAO);
        GL.DrawArrays(PrimitiveType.LineLoop, 0, debugCapsuleVertexCount);
        
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        GL.Disable(EnableCap.Blend);
    }

    private void DrawMapCollision()
    {
        debugShader.Use();
        debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        debugShader.SetMatrix4("view", camera.GetViewMatrix(player.Position));
        debugShader.SetMatrix4("model", Matrix4.Identity);
        // FIX: Set debugColor uniform (was never assigned — rendered as invisible black)
        debugShader.SetVector4("debugColor", new Vector4(1.0f, 0.0f, 0.0f, 0.25f)); // semi-transparent red

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        
        GL.BindVertexArray(debugMapVAO);
        GL.DrawArrays(PrimitiveType.Triangles, 0, debugMapVertexCount);
        
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        GL.Disable(EnableCap.Blend);
    }

    protected override void OnUpdateFrame(FrameEventArgs e)
    {
        base.OnUpdateFrame(e);
        if (!IsFocused) return;

        var input = KeyboardState;
        if (input.IsKeyDown(Keys.Escape)) Close();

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
        shader.SetMatrix4("view", camera.GetViewMatrix(player.Position));
        shader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));

        shader.SetMatrix4("model", Matrix4.Identity);
        mapModel.Draw(shader);

        player.Draw(shader);
        
        // Draw hitbox and collision geometry for testing
        DrawMapCollision();
        DrawCapsuleHitbox();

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