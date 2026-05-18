using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Game : GameWindow
{
    public const float MaxMapHeight = 4.5f;

private Camera camera = null!;
    private Shader shader = null!;
    private Shader debugShader = null!;
    private Shader hudShader = null!;
    private Shader shadowShader = null!; 
    private Model mapModel = null!;
    private List<Player> allPlayers = new List<Player>();
    private Player controlledPlayer = null!;
    private List<Chicken> chickens = new List<Chicken>();
    private Ball gameBall = null!;

    private Skybox skybox = null!;
    private List<(Vector3, Vector3, Vector3)> collisionTriangles = null!;
    private int debugCapsuleVAO, debugCapsuleVBO;
    private int debugCapsuleVertexCount;
    private int debugMapVAO, debugMapVBO;
    private int debugMapVertexCount;
    private int hudVAO, hudVBO;

    private int shadowFBO;
    private int shadowMapTexture;
    private const int ShadowWidth = 2048;
    private const int ShadowHeight = 2048;
    private Matrix4 lightSpaceMatrix;
    private Vector3 lightDir = new Vector3(-1.0f, 1.0f, 1.0f).Normalized();

    private const float HudStartX = 24.0f;
    private const float HudStartY = 50.0f; 

    private bool showDebugHitboxes = false;
    private bool f1WasDown = false;

    private bool isMenuOpen = false;
    private bool escapeWasDown = false;
    private bool isFirstPerson = false;
    private bool d1WasDown = false;
    private bool d2WasDown = false;
    private bool d3WasDown = false;
    private double fpsTimer = 0.0;
    private int frameCount = 0;
    private int currentFps = 0;

    private List<Particle> activeParticles = new List<Particle>();
    private List<BulletHole> activeBulletHoles = new List<BulletHole>();
    private List<BulletTracer> activeTracers = new List<BulletTracer>();
    private float damageFlashIntensity = 0.0f;

    private FontRenderer fontRenderer = null!;

    private readonly string vertexShaderSource = @"
        #version 330 core
        layout (location = 0) in vec3 aPos;
        layout (location = 1) in vec3 aNormal;
        layout (location = 2) in vec2 aTexCoords;
        layout (location = 3) in vec4 aBoneIds;
        layout (location = 4) in vec4 aBoneWeights;
        
        uniform mat4 model;
        uniform mat4 view;
        uniform mat4 projection;
        uniform mat4 lightSpaceMatrix;
        uniform mat4 bones[100];
        uniform int hasSkinning;
        
        uniform int useBoneAlpha;
        uniform float boneAlpha[100];
        
        out vec3 Normal;
        out vec2 TexCoords;
        out vec4 FragPosLightSpace;
        out float FragAlpha;

        void main() {
            vec4 skinnedPosition = vec4(aPos, 1.0);
            vec3 skinnedNormal = aNormal;

            if (hasSkinning == 1) {
                mat4 skinMatrix =
                    aBoneWeights.x * bones[int(aBoneIds.x)] +
                    aBoneWeights.y * bones[int(aBoneIds.y)] +
                    aBoneWeights.z * bones[int(aBoneIds.z)] +
                    aBoneWeights.w * bones[int(aBoneIds.w)];

                skinnedPosition = skinMatrix * vec4(aPos, 1.0);
                skinnedNormal = mat3(skinMatrix) * aNormal;
            }

            if (hasSkinning == 1 && useBoneAlpha == 1) {
                FragAlpha = aBoneWeights.x * boneAlpha[int(aBoneIds.x)] +
                            aBoneWeights.y * boneAlpha[int(aBoneIds.y)] +
                            aBoneWeights.z * boneAlpha[int(aBoneIds.z)] +
                            aBoneWeights.w * boneAlpha[int(aBoneIds.w)];
            } else {
                FragAlpha = 1.0;
            }

            gl_Position = projection * view * model * skinnedPosition;
            Normal = mat3(transpose(inverse(model))) * skinnedNormal;
            TexCoords = aTexCoords;
            FragPosLightSpace = lightSpaceMatrix * model * skinnedPosition;
        }";

    private readonly string fragmentShaderSource = @"
        #version 330 core
        out vec4 FragColor;
        
        in vec3 Normal;
        in vec2 TexCoords;
        in vec4 FragPosLightSpace;
        in float FragAlpha;

        uniform sampler2D texture_diffuse;
        uniform sampler2D shadowMap;
        uniform int hasTexture;

        void main() {
            if (FragAlpha < 0.1) discard;

            vec4 texColor = vec4(0.7, 0.7, 0.7, 1.0);
            if (hasTexture == 1) {
                texColor = texture(texture_diffuse, TexCoords);
                if(texColor.a < 0.5) discard;
            }

            vec3 projCoords = FragPosLightSpace.xyz / FragPosLightSpace.w;
            projCoords = projCoords * 0.5 + 0.5;
            float shadow = 0.0;
            
            if(projCoords.z <= 1.0) {
                float currentDepth = projCoords.z;
                float bias = 0.0015;
                vec2 texelSize = 1.0 / textureSize(shadowMap, 0);
                
                for(int x = -1; x <= 1; ++x) {
                    for(int y = -1; y <= 1; ++y) {
                        float pcfDepth = texture(shadowMap, projCoords.xy + vec2(x, y) * texelSize).r; 
                        shadow += currentDepth - bias > pcfDepth ? 1.0 : 0.0;        
                    }    
                }
                shadow /= 9.0;
            }

            vec3 lightDirVec = normalize(vec3(-1.0, 1.0, -1.0));
            float diff = max(dot(normalize(Normal), lightDirVec), 0.0);
            
            float intensity = max(diff, 0.4);
            intensity = mix(intensity, 0.4, shadow);
            
            FragColor = vec4(texColor.rgb * intensity, texColor.a * FragAlpha);
        }";

    private readonly string shadowVertexShaderSource = @"
        #version 330 core
        layout (location = 0) in vec3 aPos;
        layout (location = 3) in vec4 aBoneIds;
        layout (location = 4) in vec4 aBoneWeights;
        
        uniform mat4 model;
        uniform mat4 lightSpaceMatrix;
        uniform mat4 bones[100];
        uniform int hasSkinning;

        void main() {
            vec4 skinnedPosition = vec4(aPos, 1.0);
            if (hasSkinning == 1) {
                mat4 skinMatrix =
                    aBoneWeights.x * bones[int(aBoneIds.x)] +
                    aBoneWeights.y * bones[int(aBoneIds.y)] +
                    aBoneWeights.z * bones[int(aBoneIds.z)] +
                    aBoneWeights.w * bones[int(aBoneIds.w)];
                skinnedPosition = skinMatrix * vec4(aPos, 1.0);
            }
            gl_Position = lightSpaceMatrix * model * skinnedPosition;
        }";

    private readonly string shadowFragmentShaderSource = @"
        #version 330 core
        void main() {}";

    private readonly string hudVertexShaderSource = @"
        #version 330 core
        layout (location = 0) in vec2 aPos;
        layout (location = 1) in vec2 aTexCoords;

        uniform vec2 screenSize;
        out vec2 TexCoords;

        void main() {
            vec2 ndc = vec2(
                (aPos.x / screenSize.x) * 2.0 - 1.0,
                1.0 - (aPos.y / screenSize.y) * 2.0
            );
            gl_Position = vec4(ndc, 0.0, 1.0);
            TexCoords = aTexCoords;
        }";

    private readonly string hudFragmentShaderSource = @"
        #version 330 core
        out vec4 FragColor;

        in vec2 TexCoords;
        uniform vec4 hudColor;
        uniform sampler2D fontTexture;
        uniform int useTexture;

        void main() {
            if (useTexture == 1) {
                vec4 texColor = texture(fontTexture, TexCoords);
                if (texColor.a < 0.1) discard;
                FragColor = vec4(hudColor.rgb, hudColor.a * texColor.a);
            } else {
                FragColor = hudColor;
            }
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
        GL.CullFace(TriangleFace.Back);

        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        camera = new Camera();
        shader = new Shader(vertexShaderSource, fragmentShaderSource);
        shadowShader = new Shader(shadowVertexShaderSource, shadowFragmentShaderSource);

        string debugVertexShader = @"
            #version 330 core
            layout (location = 0) in vec3 aPos;
            uniform mat4 model;
            uniform mat4 view;
            uniform mat4 projection;
            void main() { gl_Position = projection * view * model * vec4(aPos, 1.0); }";

        string debugFragmentShader = @"
            #version 330 core
            out vec4 FragColor;
            uniform vec4 debugColor;
            void main() { FragColor = debugColor; }";

        debugShader = new Shader(debugVertexShader, debugFragmentShader);
        hudShader = new Shader(hudVertexShaderSource, hudFragmentShaderSource);

        fontRenderer = new FontRenderer(@"assets\fonts\trebuc.ttf", 22f);

        hudVAO = GL.GenVertexArray();
        hudVBO = GL.GenBuffer();
        GL.BindVertexArray(hudVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, hudVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, 0, IntPtr.Zero, BufferUsageHint.StreamDraw);
        
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
        GL.EnableVertexAttribArray(1);
        GL.BindVertexArray(0);

        GenerateCapsuleMesh();

        mapModel = new Model("assets/de_dust_2/de_dust_2.obj");
        collisionTriangles = mapModel.GetCollisionTriangles();
        GenerateMapCollisionMesh();
        
        skybox = new Skybox("assets/skyboxes/desert.png");

        shadowFBO = GL.GenFramebuffer();
        shadowMapTexture = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, shadowMapTexture);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.DepthComponent, ShadowWidth, ShadowHeight, 0, PixelFormat.DepthComponent, PixelType.Float, IntPtr.Zero);
        
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, shadowFBO);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, shadowMapTexture, 0);
        GL.DrawBuffer(DrawBufferMode.None);
        GL.ReadBuffer(ReadBufferMode.None);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        Vector3[] ctSpawns = {
            new Vector3(1.5f, -2.2f, -41.0f),
            new Vector3(3.0f, -2.2f, -42.0f),
            new Vector3(4.5f, -2.2f, -41.5f),
            new Vector3(6.0f, -2.2f, -42.5f),
            new Vector3(7.5f, -2.2f, -41.2f)
        };

        Vector3[] tSpawns = {
            new Vector3(-10.0f, 2.2f, 12.0f),
            new Vector3(-11.5f, 2.3f, 13.5f),
            new Vector3(-13.0f, 2.4f, 15.0f),
            new Vector3(-14.5f, 2.5f, 16.5f),
            new Vector3(-11.0f, 2.3f, 15.5f)
        };

        for (int i = 0; i < 5; i++)
        {
            var p = new Player(tSpawns[i], "assets/characters/t/model.fbx", mapModel);
            p.Team = 0; 
            p.EquipWeapon("assets/weapons/ak47.glb", "mixamorig:RightHand", "v_weapon_ak47_trigger_1", new Vector3(-42.1f, 308.9f, -14.7f), new Vector3(-68.2f, 307.5f, -25.7f), 1.10f, new Vector3(0.031f, 0.134f, -0.020f));
            p.Yaw = 90.0f;
            allPlayers.Add(p);
        }

        for (int i = 0; i < 5; i++)
        {
            var p = new Player(ctSpawns[i], "assets/characters/ct/model.fbx", mapModel);
            p.Team = 1; 
            p.EquipWeapon("assets/weapons/m4a4.glb", "mixamorig:RightHand", "v_weapon_m4a1_trigger_1", new Vector3(-42.1f, 308.9f, -14.7f), new Vector3(-68.2f, 307.5f, -25.7f), 1.10f, new Vector3(0.031f, 0.134f, -0.020f));
            p.Yaw = -90.0f;
            allPlayers.Add(p);
        }

        controlledPlayer = allPlayers[0];
        camera.Yaw = -controlledPlayer.Yaw;

        chickens.Add(new Chicken("assets/models/chicken.glb", controlledPlayer.Position + new Vector3(1.2f, 0.1f, -0.5f), mapModel));
        chickens.Add(new Chicken("assets/models/chicken.glb", controlledPlayer.Position + new Vector3(-1.2f, 0.1f, 0.5f), mapModel));

        string ballModelPath = "assets/models/ball.glb";
        gameBall = new Ball(ballModelPath, new Vector3(-28.0f, 2.3f, 9.0f));

        camera.Distance = 8.0f;
        CursorState = CursorState.Grabbed;
    }

    private void GenerateCapsuleMesh()
    {
        var verts = new List<float>();
        const int hSegs = 16;
        const int vSegs = 8;
        float R = Player.PlayerRadius;
        float opBot = R;
        float opTop = Player.StandingHeight - R;

        void Line(float x1, float y1, float z1, float x2, float y2, float z2)
        {
            verts.Add(x1); verts.Add(y1); verts.Add(z1);
            verts.Add(x2); verts.Add(y2); verts.Add(z2);
        }

        for (int i = 0; i < hSegs; i++)
        {
            float a1 = MathF.PI * 2 * i / hSegs;
            float a2 = MathF.PI * 2 * (i + 1) / hSegs;
            Line(MathF.Cos(a1) * R, opBot, MathF.Sin(a1) * R, MathF.Cos(a2) * R, opBot, MathF.Sin(a2) * R);
            Line(MathF.Cos(a1) * R, opTop, MathF.Sin(a1) * R, MathF.Cos(a2) * R, opTop, MathF.Sin(a2) * R);
        }

        for (int i = 0; i < 4; i++)
        {
            float a = MathF.PI / 2 * i;
            Line(MathF.Cos(a) * R, opBot, MathF.Sin(a) * R, MathF.Cos(a) * R, opTop, MathF.Sin(a) * R);
        }

        for (int i = 0; i < vSegs; i++)
        {
            float t1 = MathF.PI / 2 * i / vSegs;
            float t2 = MathF.PI / 2 * (i + 1) / vSegs;
            Line(MathF.Cos(t1) * R, opTop + MathF.Sin(t1) * R, 0, MathF.Cos(t2) * R, opTop + MathF.Sin(t2) * R, 0);
            Line(MathF.Cos(t1) * R, opBot - MathF.Sin(t1) * R, 0, MathF.Cos(t2) * R, opBot - MathF.Sin(t2) * R, 0);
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
        var vertices = new List<float>();
        foreach (var (v0, v1, v2) in collisionTriangles)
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

    private void DrawCapsuleHitbox(Player p, Vector4 color)
    {
        if (p.IsDead) return;

        float debugScaleY = p.Hitbox.Height / Player.StandingHeight;
        Matrix4 debugModel = Matrix4.CreateScale(1.0f, debugScaleY, 1.0f) * Matrix4.CreateTranslation(p.Position);

        debugShader.Use();
        debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        debugShader.SetMatrix4("view", camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles, isFirstPerson));
        debugShader.SetMatrix4("model", debugModel);
        debugShader.SetVector4("debugColor", color);

        GL.Disable(EnableCap.CullFace);
        GL.BindVertexArray(debugCapsuleVAO);
        GL.DrawArrays(PrimitiveType.Lines, 0, debugCapsuleVertexCount);
        GL.BindVertexArray(0);
        GL.Enable(EnableCap.CullFace);
    }

    private void DrawMapCollision()
    {
        debugShader.Use();
        debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        debugShader.SetMatrix4("view", camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles, isFirstPerson));
        debugShader.SetMatrix4("model", Matrix4.Identity);
        debugShader.SetVector4("debugColor", new Vector4(1.0f, 0.4f, 0.0f, 1.0f)); 

        GL.Disable(EnableCap.CullFace);
        GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
        GL.BindVertexArray(debugMapVAO);
        GL.DrawArrays(PrimitiveType.Triangles, 0, debugMapVertexCount);
        GL.BindVertexArray(0);
        GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
        GL.Enable(EnableCap.CullFace);
    }

    private void DrawRectangle(float x, float y, float width, float height, Vector4 color)
    {
        hudShader.Use();
        hudShader.SetVector4("hudColor", color);
        hudShader.SetVector2("screenSize", new Vector2(Size.X, Size.Y));
        hudShader.SetInt("useTexture", 0);

        float[] vertices = new float[]
        {
            x,         y,          0f, 0f,
            x + width, y,          0f, 0f,
            x + width, y + height, 0f, 0f,

            x,         y,          0f, 0f,
            x + width, y + height, 0f, 0f,
            x,         y + height, 0f, 0f
        };

        GL.BindVertexArray(hudVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, hudVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
        GL.BindVertexArray(0);
    }

    private void DrawCoordinatesOverlay()
    {
        string text = $"X:{controlledPlayer.Position.X:0.0} Y:{controlledPlayer.Position.Y:0.0} Z:{controlledPlayer.Position.Z:0.0}";
        fontRenderer.RenderText(hudShader, text, HudStartX, HudStartY + 32f, new Vector4(1.0f, 1.0f, 1.0f, 1.0f), new Vector2(Size.X, Size.Y));
    }

    private void DrawCrosshair()
    {
        if (!isFirstPerson || isMenuOpen) return;

        float cx = Size.X / 2f;
        float cy = Size.Y / 2f;
        float gap = 4f;
        float length = 8f;

        float[] crosshairVerts = new float[]
        {
            cx - gap,          cy, 0f, 0f,  cx - gap - length, cy, 0f, 0f,
            cx + gap,          cy, 0f, 0f,  cx + gap + length, cy, 0f, 0f,
            cx, cy - gap,          0f, 0f,  cx, cy - gap - length, 0f, 0f,
            cx, cy + gap,          0f, 0f,  cx, cy + gap + length, 0f, 0f
        };

        hudShader.Use();
        hudShader.SetVector4("hudColor", new Vector4(0.0f, 1.0f, 0.0f, 1.0f));
        hudShader.SetVector2("screenSize", new Vector2(Size.X, Size.Y));
        hudShader.SetInt("useTexture", 0);

        GL.BindVertexArray(hudVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, hudVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, crosshairVerts.Length * sizeof(float), crosshairVerts, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Lines, 0, 8);
        GL.BindVertexArray(0);
    }

    private void DrawHealthOverlay()
    {
        string text = $"HP:{controlledPlayer.Health:0}  VIEW:{(isFirstPerson ? "FPS" : "TPS")}  FPS:{currentFps}";
        Vector4 color = controlledPlayer.Health > 30 ? new Vector4(0.0f, 1.0f, 0.0f, 1.0f) : new Vector4(1.0f, 0.0f, 0.0f, 1.0f);
        fontRenderer.RenderText(hudShader, text, HudStartX, HudStartY, color, new Vector2(Size.X, Size.Y));
    }

    private void DrawDamageFlash()
    {
        if (damageFlashIntensity <= 0.0f) return;

        float[] quadVerts = new float[] {
            0,             0,              0f, 0f,  (float)Size.X, 0,              0f, 0f,  (float)Size.X, (float)Size.Y, 0f, 0f,
            0,             0,              0f, 0f,  (float)Size.X, (float)Size.Y, 0f, 0f,  0,             (float)Size.Y, 0f, 0f
        };

        hudShader.Use();
        hudShader.SetVector4("hudColor", new Vector4(1.0f, 0.0f, 0.0f, damageFlashIntensity * 0.4f));
        hudShader.SetVector2("screenSize", new Vector2(Size.X, Size.Y));
        hudShader.SetInt("useTexture", 0);

        GL.BindVertexArray(hudVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, hudVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, quadVerts.Length * sizeof(float), quadVerts, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, 6);
        GL.BindVertexArray(0);
    }

    private void DrawMenuOverlay()
    {
        float boxX = Size.X / 4f - 40f;
        float boxY = Size.Y / 3f - 40f;
        float boxW = Size.X / 2f + 80f;
        float boxH = 240f;
        DrawRectangle(boxX, boxY, boxW, boxH, new Vector4(0.05f, 0.05f, 0.05f, 0.85f));

        string line1 = "ESC SETTINGS MENU";
        string line2 = $"1 - TOGGLE VIEW MODE [CURRENT: {(isFirstPerson ? "FPS" : "TPS")}]";
        string line3 = "2 - RESUME GAME";
        string line4 = "3 - QUIT GAME";

        fontRenderer.RenderText(hudShader, line1, Size.X / 4f, Size.Y / 3f, new Vector4(1.0f, 1.0f, 0.0f, 1.0f), new Vector2(Size.X, Size.Y));
        fontRenderer.RenderText(hudShader, line2, Size.X / 4f, Size.Y / 3f + 45f, new Vector4(1.0f, 1.0f, 1.0f, 1.0f), new Vector2(Size.X, Size.Y));
        fontRenderer.RenderText(hudShader, line3, Size.X / 4f, Size.Y / 3f + 90f, new Vector4(1.0f, 1.0f, 1.0f, 1.0f), new Vector2(Size.X, Size.Y));
        fontRenderer.RenderText(hudShader, line4, Size.X / 4f, Size.Y / 3f + 135f, new Vector4(1.0f, 1.0f, 1.0f, 1.0f), new Vector2(Size.X, Size.Y));
    }

    private void RenderVisualEffects(Matrix4 view, Matrix4 projection)
    {
        debugShader.Use();
        debugShader.SetMatrix4("view", view);
        debugShader.SetMatrix4("projection", projection);
        debugShader.SetMatrix4("model", Matrix4.Identity);

        GL.Disable(EnableCap.CullFace);
        
        var bulletHoleVerts = new List<float>();
        foreach (var hole in activeBulletHoles)
        {
            Vector3 right = Vector3.Normalize(Vector3.Cross(hole.Normal, Vector3.UnitY));
            if (right.LengthSquared < 0.01f) right = Vector3.UnitX;
            Vector3 up = Vector3.Normalize(Vector3.Cross(right, hole.Normal));
            float s = 0.03f;

            Vector3 v0 = hole.Position + (-right - up) * s;
            Vector3 v1 = hole.Position + (right - up) * s;
            Vector3 v2 = hole.Position + (right + up) * s;
            Vector3 v3 = hole.Position + (-right + up) * s;

            bulletHoleVerts.AddRange(new float[] { v0.X, v0.Y, v0.Z, v1.X, v1.Y, v1.Z, v2.X, v2.Y, v2.Z });
            bulletHoleVerts.AddRange(new float[] { v0.X, v0.Y, v0.Z, v2.X, v2.Y, v2.Z, v3.X, v3.Y, v3.Z });
        }
        if (bulletHoleVerts.Count > 0)
        {
            debugShader.SetVector4("debugColor", new Vector4(0.1f, 0.1f, 0.1f, 1.0f));
            GL.BindVertexArray(debugMapVAO);
            GL.BindBuffer(BufferTarget.ArrayBuffer, debugMapVBO);
            GL.BufferData(BufferTarget.ArrayBuffer, bulletHoleVerts.Count * sizeof(float), bulletHoleVerts.ToArray(), BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Triangles, 0, bulletHoleVerts.Count / 3);
        }

        var particleVerts = new List<float>();
        foreach (var p in activeParticles)
        {
            float s = 0.02f;
            particleVerts.AddRange(new float[] { p.Position.X - s, p.Position.Y - s, p.Position.Z, p.Position.X + s, p.Position.Y - s, p.Position.Z, p.Position.X, p.Position.Y + s, p.Position.Z });
        }
        if (particleVerts.Count > 0)
        {
            debugShader.SetVector4("debugColor", new Vector4(1.0f, 0.5f, 0.0f, 1.0f));
            GL.BufferData(BufferTarget.ArrayBuffer, particleVerts.Count * sizeof(float), particleVerts.ToArray(), BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Triangles, 0, particleVerts.Count / 3);
        }

        var tracerVerts = new List<float>();
        foreach (var t in activeTracers)
        {
            tracerVerts.Add(t.Start.X); tracerVerts.Add(t.Start.Y); tracerVerts.Add(t.Start.Z);
            tracerVerts.Add(t.End.X); tracerVerts.Add(t.End.Y); tracerVerts.Add(t.End.Z);
        }
        if (tracerVerts.Count > 0)
        {
            debugShader.SetVector4("debugColor", new Vector4(1.0f, 0.9f, 0.5f, 0.8f));
            GL.BufferData(BufferTarget.ArrayBuffer, tracerVerts.Count * sizeof(float), tracerVerts.ToArray(), BufferUsageHint.StreamDraw);
            GL.DrawArrays(PrimitiveType.Lines, 0, tracerVerts.Count / 3);
        }

        GL.BindVertexArray(0);
        GL.Enable(EnableCap.CullFace);
    }

    private bool RayIntersectsTriangleOnly(Vector3 rayOrigin, Vector3 rayDirection, Vector3 v0, Vector3 v1, Vector3 v2, out float t, out Vector3 normal)
    {
        t = 0;
        normal = Vector3.UnitY;
        const float EPSILON = 0.0000001f;
        Vector3 edge1 = v1 - v0;
        Vector3 edge2 = v2 - v0;
        Vector3 h = Vector3.Cross(rayDirection, edge2);
        float a = Vector3.Dot(edge1, h);

        if (a > -EPSILON && a < EPSILON) return false;

        float f = 1.0f / a;
        Vector3 s = rayOrigin - v0;
        float u = f * Vector3.Dot(s, h);

        if (u < 0.0f || u > 1.0f) return false;

        Vector3 q = Vector3.Cross(s, edge1);
        float v = f * Vector3.Dot(rayDirection, q);

        if (v < 0.0f || u + v > 1.0f) return false;

        t = f * Vector3.Dot(edge2, q);
        if (t > EPSILON)
        {
            normal = Vector3.Normalize(Vector3.Cross(edge1, edge2));
            return true;
        }
        return false;
    }

    protected override void OnUpdateFrame(FrameEventArgs e)
    {
        base.OnUpdateFrame(e);

        fpsTimer += e.Time;
        frameCount++;
        if (fpsTimer >= 1.0)
        {
            currentFps = frameCount;
            frameCount = 0;
            fpsTimer -= 1.0;
        }

        if (!IsFocused) return;

        float deltaTime = Math.Min((float)e.Time, 0.033f);
        var input = KeyboardState;

        if (damageFlashIntensity > 0.0f) damageFlashIntensity -= deltaTime * 3.0f;

        for (int i = activeParticles.Count - 1; i >= 0; i--)
        {
            activeParticles[i].Lifetime -= deltaTime;
            activeParticles[i].Position += activeParticles[i].Velocity * deltaTime;
            if (activeParticles[i].Lifetime <= 0) activeParticles.RemoveAt(i);
        }

        for (int i = activeTracers.Count - 1; i >= 0; i--)
        {
            activeTracers[i].Lifetime -= deltaTime;
            if (activeTracers[i].Lifetime <= 0) activeTracers.RemoveAt(i);
        }

        bool escapeIsDown = input.IsKeyDown(Keys.Escape);
        if (escapeIsDown && !escapeWasDown)
        {
            isMenuOpen = !isMenuOpen;
            CursorState = isMenuOpen ? CursorState.Normal : CursorState.Grabbed;
        }
        escapeWasDown = escapeIsDown;

        if (isMenuOpen)
        {
            bool d1IsDown = input.IsKeyDown(Keys.D1);
            if (d1IsDown && !d1WasDown) isFirstPerson = !isFirstPerson;
            d1WasDown = d1IsDown;

            bool d2IsDown = input.IsKeyDown(Keys.D2);
            if (d2IsDown && !d2WasDown)
            {
                isMenuOpen = false;
                CursorState = CursorState.Grabbed;
            }
            d2WasDown = d2IsDown;

            bool d3IsDown = input.IsKeyDown(Keys.D3);
            if (d3IsDown && !d3WasDown) Close();
            d3WasDown = d3IsDown;

            return;
        }

        bool f1IsDown = input.IsKeyDown(Keys.F1);
        if (f1IsDown && !f1WasDown) showDebugHitboxes = !showDebugHitboxes;
        f1WasDown = f1IsDown;

        var mouse = MouseState;
        camera.ProcessMouseMovement(mouse.Delta.X, mouse.Delta.Y);

        Vector3 forward = new Vector3((float)Math.Cos(MathHelper.DegreesToRadians(camera.Yaw)), 0, (float)Math.Sin(MathHelper.DegreesToRadians(camera.Yaw))).Normalized();
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));

        Vector3 humanWishDir = Vector3.Zero;
        if (input.IsKeyDown(Keys.W)) humanWishDir += forward;
        if (input.IsKeyDown(Keys.S)) humanWishDir -= forward;
        if (input.IsKeyDown(Keys.A)) humanWishDir -= right;
        if (input.IsKeyDown(Keys.D)) humanWishDir += right;
        if (humanWishDir != Vector3.Zero) humanWishDir.Normalize();

        float humanDesiredYaw = MathHelper.RadiansToDegrees((float)Math.Atan2(-forward.Z, forward.X));

        PlayerInput humanInput = new PlayerInput
        {
            WishDir = humanWishDir,
            JumpPressed = input.IsKeyDown(Keys.Space),
            CrouchPressed = input.IsKeyDown(Keys.LeftControl),
            WalkPressed = input.IsKeyDown(Keys.LeftShift),
            DesiredYaw = humanDesiredYaw,
            LookDir = forward
        };

        if (controlledPlayer.CanShoot() && mouse.IsButtonDown(MouseButton.Left))
        {
            Vector3 rayOrigin = controlledPlayer.CameraTarget;
            Vector3 rayDir = camera.GetFrontDirection();

            Player? closestTarget = null;
            float minDistance = float.MaxValue;

            foreach (var p in allPlayers)
            {
                if (p == controlledPlayer || p.IsDead) continue;

                if (p.IntersectsRay(rayOrigin, rayDir, out float dist))
                {
                    if (dist < minDistance)
                    {
                        minDistance = dist;
                        closestTarget = p;
                    }
                }
            }

            Vector3 hitPoint = rayOrigin + rayDir * 100.0f;
            Vector3 hitNormal = -rayDir;

            if (closestTarget != null && closestTarget.Team != controlledPlayer.Team)
            {
                closestTarget.TakeDamage(controlledPlayer.CurrentWeapon!.Damage);
                hitPoint = rayOrigin + rayDir * minDistance;
                for (int pIndex = 0; pIndex < 10; pIndex++)
                {
                    activeParticles.Add(new Particle(hitPoint, hitNormal * 2.0f + new Vector3((float)Random.Shared.NextDouble() - 0.5f, (float)Random.Shared.NextDouble() - 0.5f, (float)Random.Shared.NextDouble() - 0.5f)));
                }
            }
            else
            {
                float closestMapT = float.MaxValue;
                Vector3 mapHitNormal = Vector3.UnitY;
                foreach (var (v0, v1, v2) in collisionTriangles)
                {
                    if (RayIntersectsTriangleOnly(rayOrigin, rayDir, v0, v1, v2, out float t, out Vector3 normal))
                    {
                        if (t < closestMapT)
                        {
                            closestMapT = t;
                            mapHitNormal = normal;
                        }
                    }
                }

                if (closestMapT < float.MaxValue)
                {
                    hitPoint = rayOrigin + rayDir * closestMapT;
                    hitNormal = mapHitNormal;
                    activeBulletHoles.Add(new BulletHole(hitPoint + hitNormal * 0.005f, hitNormal));
                    for (int pIndex = 0; pIndex < 5; pIndex++)
                    {
                        activeParticles.Add(new Particle(hitPoint, hitNormal * 1.5f + new Vector3((float)Random.Shared.NextDouble() - 0.5f, (float)Random.Shared.NextDouble() - 0.5f, (float)Random.Shared.NextDouble() - 0.5f)));
                    }
                }
            }

            activeTracers.Add(new BulletTracer(rayOrigin + right * 0.15f - Vector3.UnitY * 0.1f, hitPoint));
            controlledPlayer.ResetShootCooldown();
        }

        for (int i = 0; i < allPlayers.Count; i++)
        {
            if (allPlayers[i] == controlledPlayer)
            {
                float initialHealth = controlledPlayer.Health;
                allPlayers[i].Update(humanInput, deltaTime, collisionTriangles);
                if (controlledPlayer.Health < initialHealth) damageFlashIntensity = 1.0f;
            }
            else
            {
                Vector3 botLookDir = new Vector3((float)Math.Cos(MathHelper.DegreesToRadians(allPlayers[i].Yaw)), 0, -(float)Math.Sin(MathHelper.DegreesToRadians(allPlayers[i].Yaw))).Normalized();
                PlayerInput botInput = new PlayerInput
                {
                    WishDir = Vector3.Zero,
                    JumpPressed = false,
                    CrouchPressed = false,
                    WalkPressed = false,
                    DesiredYaw = allPlayers[i].Yaw,
                    LookDir = botLookDir
                };
                allPlayers[i].Update(botInput, deltaTime, collisionTriangles);
            }
        }

        for (int i = 0; i < chickens.Count; i++)
        {
            chickens[i].Update(allPlayers, collisionTriangles, deltaTime);
        }

        gameBall.Update(allPlayers, collisionTriangles, deltaTime);

        for (int i = 0; i < allPlayers.Count; i++)
        {
            for (int j = i + 1; j < allPlayers.Count; j++)
            {
                if (allPlayers[i].IsDead || allPlayers[j].IsDead) continue;

                Vector3 diff = allPlayers[i].Position - allPlayers[j].Position;
                diff.Y = 0;
                float dist = diff.Length;
                float minDist = Player.PlayerRadius * 2;
                if (dist < minDist)
                {
                    Vector3 push = (dist > 0.001f) ? diff.Normalized() * (minDist - dist) : new Vector3(0.1f, 0f, 0f);
                    if (allPlayers[i] == controlledPlayer)
                    {
                        allPlayers[i].Position += push;
                        allPlayers[i].Hitbox.UpdatePosition(allPlayers[i].Position);
                    }
                    else if (allPlayers[j] == controlledPlayer)
                    {
                        allPlayers[j].Position -= push;
                        allPlayers[j].Hitbox.UpdatePosition(allPlayers[j].Position);
                    }
                    else
                    {
                        allPlayers[i].Position += push * 0.5f;
                        allPlayers[j].Position -= push * 0.5f;
                        allPlayers[i].Hitbox.UpdatePosition(allPlayers[i].Position);
                        allPlayers[j].Hitbox.UpdatePosition(allPlayers[j].Position);
                    }
                }
            }
        }
    }

    protected override void OnRenderFrame(FrameEventArgs e)
    {
        base.OnRenderFrame(e);

        Matrix4 view = camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles, isFirstPerson);
        Matrix4 projection = camera.GetProjectionMatrix(Size.X / (float)Size.Y);

        Matrix4 lightView = Matrix4.LookAt(controlledPlayer.Position + lightDir * 20.0f, controlledPlayer.Position, Vector3.UnitY);
        Matrix4 lightProjection = Matrix4.CreateOrthographicOffCenter(-25.0f, 25.0f, -25.0f, 25.0f, 1.0f, 50.0f);
        lightSpaceMatrix = lightView * lightProjection;

        GL.Viewport(0, 0, ShadowWidth, ShadowHeight);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, shadowFBO);
        GL.Clear(ClearBufferMask.DepthBufferBit);
        
        shadowShader.Use();
        shader.SetInt("useBoneAlpha", 0);
        shadowShader.SetMatrix4("lightSpaceMatrix", lightSpaceMatrix);

        for (int i = 0; i < allPlayers.Count; i++)
        {
            if (isFirstPerson && allPlayers[i] == controlledPlayer) continue;
            allPlayers[i].Draw(shadowShader);
        }
        for (int i = 0; i < chickens.Count; i++)
        {
            chickens[i].Draw(shadowShader);
        }
        gameBall.Draw(shadowShader);
        
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

        GL.Viewport(0, 0, Size.X, Size.Y);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        skybox.Draw(view, projection);

        shader.Use();
        shader.SetMatrix4("view", view);
        shader.SetMatrix4("projection", projection);
        shader.SetMatrix4("lightSpaceMatrix", lightSpaceMatrix);
        
        GL.ActiveTexture(TextureUnit.Texture1);
        GL.BindTexture(TextureTarget.Texture2D, shadowMapTexture);
        shader.SetInt("shadowMap", 1);

        shader.SetMatrix4("model", Matrix4.Identity);
        mapModel.Draw(shader);

        for (int i = 0; i < allPlayers.Count; i++)
        {
            if (isFirstPerson && allPlayers[i] == controlledPlayer) continue;
            allPlayers[i].Draw(shader);
        }

        if (isFirstPerson)
        {
            controlledPlayer.DrawFPSViewModel(shader, camera.Pitch);
        }

        for (int i = 0; i < chickens.Count; i++)
        {
            chickens[i].Draw(shader);
        }

        gameBall.Draw(shader);

        RenderVisualEffects(view, projection);

        if (showDebugHitboxes)
        {
            DrawMapCollision();
            for (int i = 0; i < allPlayers.Count; i++)
            {
                DrawCapsuleHitbox(allPlayers[i], i < 5 ? new Vector4(0.0f, 1.0f, 0.0f, 1.0f) : new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
            }
        }

        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        if (isMenuOpen)
        {
            DrawMenuOverlay();
        }
        else
        {
            DrawCrosshair();
            DrawCoordinatesOverlay();
            DrawHealthOverlay();
            DrawDamageFlash();
        }
        GL.Enable(EnableCap.CullFace);
        GL.Enable(EnableCap.DepthTest);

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