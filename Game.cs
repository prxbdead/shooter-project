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

    private Camera camera;
    private Shader shader;
    private Shader debugShader;
    private Shader hudShader;
    private Shader shadowShader; 
    private Model mapModel;
    
    private List<Player> allPlayers = new List<Player>();
    private Player controlledPlayer;
    private List<Chicken> chickens = new List<Chicken>();
    private Ball gameBall;

    private Skybox skybox;
    private List<(Vector3, Vector3, Vector3)> collisionTriangles;
    private int debugCapsuleVAO, debugCapsuleVBO;
    private int debugCapsuleVertexCount;
    private int debugMapVAO, debugMapVBO;
    private int debugMapVertexCount;
    private int hudVAO, hudVBO;
    private int hudVertexCount;

    private int shadowFBO;
    private int shadowMapTexture;
    private const int ShadowWidth = 2048;
    private const int ShadowHeight = 2048;
    private Matrix4 lightSpaceMatrix;
    private Vector3 lightDir = new Vector3(-1.0f, 1.0f, 1.0f).Normalized();

    private const float HudCellSize = 4.0f;
    private const float HudCellGap = 1.0f;
    private const float HudStartX = 16.0f;
    private const float HudStartY = 16.0f;

    private bool showDebugHitboxes = false;
    private bool f1WasDown = false;

    private static readonly Dictionary<char, string[]> HudFont = new()
    {
        [' '] = new[] { "     ", "     ", "     ", "     ", "     ", "     ", "     " },
        ['0'] = new[] { " ### ", "#   #", "#  ##", "# # #", "##  #", "#   #", " ### " },
        ['1'] = new[] { "  #  ", " ##  ", "  #  ", "  #  ", "  #  ", "  #  ", " ### " },
        ['2'] = new[] { " ### ", "#   #", "    #", "  ## ", " #   ", "#    ", "#####" },
        ['3'] = new[] { " ### ", "#   #", "    #", " ### ", "    #", "#   #", " ### " },
        ['4'] = new[] { "   # ", "  ## ", " # # ", "#  # ", "#####", "   # ", "   # " },
        ['5'] = new[] { "#####", "#    ", "#### ", "    #", "    #", "#   #", " ### " },
        ['6'] = new[] { " ### ", "#    ", "#### ", "#   #", "#   #", "#   #", " ### " },
        ['7'] = new[] { "#####", "    #", "   # ", "  #  ", " #   ", " #   ", " #   " },
        ['8'] = new[] { " ### ", "#   #", "#   #", " ### ", "#   #", "#   #", " ### " },
        ['9'] = new[] { " ### ", "#   #", "#   #", " ####", "    #", "    #", " ### " },
        ['X'] = new[] { "#   #", " # # ", "  #  ", "  #  ", "  #  ", " # # ", "#   #" },
        ['Y'] = new[] { "#   #", " # # ", "  #  ", "  #  ", "  #  ", "  #  ", "  #  " },
        ['Z'] = new[] { "#####", "    #", "   # ", "  #  ", " #   ", "#    ", "#####" },
        [':'] = new[] { "     ", "  #  ", "     ", "     ", "     ", "  #  ", "     " },
        ['.'] = new[] { "     ", "     ", "     ", "     ", "     ", "  ## ", "  ## " },
        ['-'] = new[] { "     ", "     ", "     ", " ### ", "     ", "     ", "     " }
    };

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
        
        out vec3 Normal;
        out vec2 TexCoords;
        out vec4 FragPosLightSpace;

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

        uniform sampler2D texture_diffuse;
        uniform sampler2D shadowMap;
        uniform int hasTexture;

        void main() {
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
            
            FragColor = vec4(texColor.rgb * intensity, texColor.a);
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

        uniform vec2 screenSize;
        uniform float pointSize;

        void main() {
            vec2 ndc = vec2(
                (aPos.x / screenSize.x) * 2.0 - 1.0,
                1.0 - (aPos.y / screenSize.y) * 2.0
            );

            gl_Position = vec4(ndc, 0.0, 1.0);
            gl_PointSize = pointSize;
        }";

    private readonly string hudFragmentShaderSource = @"
        #version 330 core
        out vec4 FragColor;

        uniform vec4 hudColor;

        void main() {
            FragColor = hudColor;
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

        hudVAO = GL.GenVertexArray();
        hudVBO = GL.GenBuffer();
        GL.BindVertexArray(hudVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, hudVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, 0, IntPtr.Zero, BufferUsageHint.StreamDraw);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 2 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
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
            p.EquipWeapon("assets/weapons/ak47.glb", "mixamorig:RightHand", "v_weapon_ak47_trigger_1", new Vector3(-42.1f, 308.9f, -14.7f), new Vector3(-68.2f, 307.5f, -25.7f), 1.10f, new Vector3(0.031f, 0.134f, -0.020f));
            p.Yaw = 90.0f;
            allPlayers.Add(p);
        }

        for (int i = 0; i < 5; i++)
        {
            var p = new Player(ctSpawns[i], "assets/characters/ct/model.fbx", mapModel);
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
        float capBot = R;
        float capTop = Player.StandingHeight - R;

        void Line(float x1, float y1, float z1, float x2, float y2, float z2)
        {
            verts.Add(x1); verts.Add(y1); verts.Add(z1);
            verts.Add(x2); verts.Add(y2); verts.Add(z2);
        }

        for (int i = 0; i < hSegs; i++)
        {
            float a1 = MathF.PI * 2 * i / hSegs;
            float a2 = MathF.PI * 2 * (i + 1) / hSegs;
            Line(MathF.Cos(a1) * R, capBot, MathF.Sin(a1) * R, MathF.Cos(a2) * R, capBot, MathF.Sin(a2) * R);
            Line(MathF.Cos(a1) * R, capTop, MathF.Sin(a1) * R, MathF.Cos(a2) * R, capTop, MathF.Sin(a2) * R);
        }

        for (int i = 0; i < 4; i++)
        {
            float a = MathF.PI / 2 * i;
            Line(MathF.Cos(a) * R, capBot, MathF.Sin(a) * R, MathF.Cos(a) * R, capTop, MathF.Sin(a) * R);
        }

        for (int i = 0; i < vSegs; i++)
        {
            float t1 = MathF.PI / 2 * i / vSegs;
            float t2 = MathF.PI / 2 * (i + 1) / vSegs;
            Line(MathF.Cos(t1) * R, capTop + MathF.Sin(t1) * R, 0, MathF.Cos(t2) * R, capTop + MathF.Sin(t2) * R, 0);
            Line(MathF.Cos(t1) * R, capBot - MathF.Sin(t1) * R, 0, MathF.Cos(t2) * R, capBot - MathF.Sin(t2) * R, 0);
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
        float debugScaleY = p.Hitbox.Height / Player.StandingHeight;
        Matrix4 debugModel = Matrix4.CreateScale(1.0f, debugScaleY, 1.0f) * Matrix4.CreateTranslation(p.Position);

        debugShader.Use();
        debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        debugShader.SetMatrix4("view", camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles));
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
        debugShader.SetMatrix4("view", camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles));
        debugShader.SetMatrix4("model", Matrix4.Identity);
        debugShader.SetVector4("debugColor", new Vector4(1.0f, 0.4f, 0.0f, 1.0f)); 

        GL.Disable(EnableCap.CullFace);
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Line);
        GL.BindVertexArray(debugMapVAO);
        GL.DrawArrays(PrimitiveType.Triangles, 0, debugMapVertexCount);
        GL.BindVertexArray(0);
        GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        GL.Enable(EnableCap.CullFace);
    }

    private void DrawCoordinatesOverlay()
    {
        string text = $"X:{controlledPlayer.Position.X:0.0} Y:{controlledPlayer.Position.Y:0.0} Z:{controlledPlayer.Position.Z:0.0}";
        float[] hudVertices = BuildHudVertices(text, HudStartX, HudStartY + 40);

        hudShader.Use();
        hudShader.SetVector4("hudColor", new Vector4(1.0f, 1.0f, 1.0f, 1.0f));
        hudShader.SetVector2("screenSize", new Vector2(Size.X, Size.Y));
        hudShader.SetFloat("pointSize", HudCellSize);

        GL.Disable(EnableCap.DepthTest);
        GL.BindVertexArray(hudVAO);
        GL.BindBuffer(BufferTarget.ArrayBuffer, hudVBO);
        GL.BufferData(BufferTarget.ArrayBuffer, hudVertices.Length * sizeof(float), hudVertices, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Points, 0, hudVertexCount);
        GL.BindVertexArray(0);
        GL.Enable(EnableCap.DepthTest);
    }

    private float[] BuildHudVertices(string text, float startX, float startY)
    {
        var vertices = new List<float>();
        float cursorX = startX;

        foreach (char rawChar in text)
        {
            char character = char.IsLower(rawChar) ? char.ToUpperInvariant(rawChar) : rawChar;
            if (!HudFont.TryGetValue(character, out string[]? glyph))
            {
                cursorX += 6.0f * (HudCellSize + HudCellGap);
                continue;
            }

            for (int row = 0; row < glyph.Length; row++)
            {
                string line = glyph[row];
                for (int col = 0; col < line.Length; col++)
                {
                    if (line[col] != '#') continue;
                    vertices.Add(cursorX + col * (HudCellSize + HudCellGap));
                    vertices.Add(startY + row * (HudCellSize + HudCellGap));
                }
            }
            cursorX += glyph[0].Length * (HudCellSize + HudCellGap) + HudCellSize;
        }

        hudVertexCount = vertices.Count / 2;
        return vertices.ToArray();
    }

    protected override void OnUpdateFrame(FrameEventArgs e)
    {
        base.OnUpdateFrame(e);
        if (!IsFocused) return;

        float deltaTime = Math.Min((float)e.Time, 0.033f);

        var input = KeyboardState;
        if (input.IsKeyDown(Keys.Escape)) Close();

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

        for (int i = 0; i < allPlayers.Count; i++)
        {
            if (allPlayers[i] == controlledPlayer)
            {
                allPlayers[i].Update(humanInput, deltaTime, collisionTriangles);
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

        Matrix4 lightView = Matrix4.LookAt(controlledPlayer.Position + lightDir * 20.0f, controlledPlayer.Position, Vector3.UnitY);
        Matrix4 lightProjection = Matrix4.CreateOrthographicOffCenter(-25.0f, 25.0f, -25.0f, 25.0f, 1.0f, 50.0f);
        lightSpaceMatrix = lightView * lightProjection;

        GL.Viewport(0, 0, ShadowWidth, ShadowHeight);
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, shadowFBO);
        GL.Clear(ClearBufferMask.DepthBufferBit);
        
        shadowShader.Use();
        shadowShader.SetMatrix4("lightSpaceMatrix", lightSpaceMatrix);

        for (int i = 0; i < allPlayers.Count; i++)
        {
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

        skybox.Draw(camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles), camera.GetProjectionMatrix(Size.X / (float)Size.Y));

        shader.Use();
        shader.SetMatrix4("view", camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles));
        shader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
        shader.SetMatrix4("lightSpaceMatrix", lightSpaceMatrix);
        
        GL.ActiveTexture(TextureUnit.Texture1);
        GL.BindTexture(TextureTarget.Texture2D, shadowMapTexture);
        shader.SetInt("shadowMap", 1);

        shader.SetMatrix4("model", Matrix4.Identity);
        mapModel.Draw(shader);

        for (int i = 0; i < allPlayers.Count; i++)
        {
            allPlayers[i].Draw(shader);
        }
        for (int i = 0; i < chickens.Count; i++)
        {
            chickens[i].Draw(shader);
        }

        gameBall.Draw(shader);

        if (showDebugHitboxes)
        {
            DrawMapCollision();
            for (int i = 0; i < allPlayers.Count; i++)
            {
                DrawCapsuleHitbox(allPlayers[i], i < 5 ? new Vector4(0.0f, 1.0f, 0.0f, 1.0f) : new Vector4(1.0f, 0.0f, 0.0f, 1.0f));
            }
            for (int i = 0; i < chickens.Count; i++)
            {
                float debugScaleY = chickens[i].Hitbox.Height / Player.StandingHeight;
                Matrix4 debugModel = Matrix4.CreateScale(Chicken.ChickenRadius / Player.PlayerRadius, debugScaleY, Chicken.ChickenRadius / Player.PlayerRadius) * Matrix4.CreateTranslation(chickens[i].Position);
                
                debugShader.Use();
                debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
                debugShader.SetMatrix4("view", camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles));
                debugShader.SetMatrix4("model", debugModel);
                debugShader.SetVector4("debugColor", new Vector4(1.0f, 0.6f, 0.0f, 1.0f));

                GL.Disable(EnableCap.CullFace);
                GL.BindVertexArray(debugCapsuleVAO);
                GL.DrawArrays(PrimitiveType.Lines, 0, debugCapsuleVertexCount);
                GL.BindVertexArray(0);
                GL.Enable(EnableCap.CullFace);
            }

            debugShader.Use();
            debugShader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));
            debugShader.SetMatrix4("view", camera.GetViewMatrix(controlledPlayer.CameraTarget, collisionTriangles));
            debugShader.SetVector4("debugColor", new Vector4(1.0f, 1.0f, 1.0f, 1.0f));

            GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Line);
            GL.Disable(EnableCap.CullFace);
            gameBall.Draw(debugShader);
            GL.Enable(EnableCap.CullFace);
            GL.PolygonMode(MaterialFace.FrontAndBack, PolygonMode.Fill);
        }

        DrawCoordinatesOverlay();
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