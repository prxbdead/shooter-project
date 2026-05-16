using System;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Game : GameWindow
{
    private Camera camera;
    private Shader shader;
    private Model mapModel;
    private Player player;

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

        mapModel = new Model("assets/de_dust_2/de_dust_2.obj");

        // A kiszámított Center helyett indítsunk egy fix koordinátáról, 
        // vagy ha üres a kijelző, teszteljük az origót (0, 0, 0)
        player = new Player(new Vector3(4f, 2f, 0f), "assets/t/t.obj", mapModel);

        // Kezdeti kamera távolság (ha túl messze van, görgess előre!)
        camera.Distance = 8.0f;

        CursorState = CursorState.Grabbed;
    }

    protected override void OnUpdateFrame(FrameEventArgs e)
    {
        base.OnUpdateFrame(e);
        if (!IsFocused) return;

        var input = KeyboardState;
        if (input.IsKeyDown(Keys.Escape)) Close();

        var mouse = MouseState;
        camera.ProcessMouseMovement(mouse.Delta.X, mouse.Delta.Y);
        player.ProcessInput(input, camera.Yaw, (float)e.Time);

        // Dinamikus kamera távolság állítás a billentyűzetről teszteléshez:
        // O gombbal közeledik, P gombbal távolodik a kamera
        if (input.IsKeyDown(Keys.O)) camera.Distance = Math.Max(1.0f, camera.Distance - 50.0f * (float)e.Time);
        if (input.IsKeyDown(Keys.P)) camera.Distance += 50.0f * (float)e.Time;

        // Ha a játékos koordinátái elcsúsztak, a nyilakkal manuálisan is mozgathatod 
        // a játékos pozícióját a globális térben, hátha a pálya egy távoli szegletében van
        float debugMoveSpeed = 500.0f * (float)e.Time;
        if (input.IsKeyDown(Keys.Up)) player.Position += Vector3.UnitY * debugMoveSpeed;
        if (input.IsKeyDown(Keys.Down)) player.Position -= Vector3.UnitY * debugMoveSpeed;
    }

    protected override void OnRenderFrame(FrameEventArgs e)
    {
        base.OnRenderFrame(e);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        shader.Use();
        shader.SetMatrix4("view", camera.GetViewMatrix(player.Position));
        shader.SetMatrix4("projection", camera.GetProjectionMatrix(Size.X / (float)Size.Y));

        // Térkép kirajzolása
        shader.SetMatrix4("model", Matrix4.Identity);
        mapModel.Draw(shader);

        // Játékos kirajzolása
        player.Draw(shader);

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