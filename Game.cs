using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;

public class Game : GameWindow
{
    // file paths
    string vertShaderPath = "Resource/Shaders/shader.vert";
    string fragShaderPath = "Resource/Shaders/shader.frag";
    string skyboxVertShaderPath = "Resource/Shaders/skybox.vert";
    string skyboxFragShaderPath = "Resource/Shaders/skybox.frag";
    string terrainVertShaderPath = "Resource/Shaders/terrain.vert";
    string terrainFragShaderPath = "Resource/Shaders/shader.frag";                  // terrain shares the standard fragment shader (lighting + texture)
    string uiVertShaderPath = "Resource/Shaders/ui.vert";
    string uiFragShaderPath = "Resource/Shaders/ui.frag";
    string[] skyboxPaths =                                          // cubemap faces in OpenGL order: +X, -X, +Y, -Y, +Z, -Z
    {
        "Resource/Skybox/right.jpg",
        "Resource/Skybox/left.jpg",
        "Resource/Skybox/top.jpg",
        "Resource/Skybox/bottom.jpg",
        "Resource/Skybox/front.jpg",
        "Resource/Skybox/back.jpg"
    };
    string winTexturePath = "Resource/Sprites/winImage.png";
    string loseTexturePath = "Resource/Sprites/loseImage.png";

    // classes and objects
    private int[] viewport = new int[4];
    ShaderPipeline _standard = null!;
    ShaderPipeline _current = null!;
    ShaderPipeline _ui = null!;
    MaterialPart[] materialData = null!;
    Dictionary<string, Texture> textures;
    Dictionary<string, ObjectNode> models;
    SceneManager sceneManager = null!;
    List<Mesh> meshes = null!;
    ObjectNode root = null!;
    Matrix4 scale;
    Matrix4 translation;
    Matrix4 rotation;
    Matrix4 view;
    Matrix4 projection;
    Time time = new Time();
    Camera camera = null!;
    Skybox skybox;
    Terrain terrain;
    Plane plane;
    SpecialEffects specialEffects = new SpecialEffects();
    Random random;
    List<ObjectNode> placedObjects = new List<ObjectNode>();
    // state
    enum GameState { Playing, Won, Lose }
    bool paused = false;
    GameState gameState;

    // ui
    Texture winTexture = null!;
    Texture loseTexture = null!;
    int uiQuadVao;
    int uiQuadVbo;

    // camera settings
    float cameraDistance = 11.0f;

    // game settings
    public const int balloons_total = 8;
    public const int farmBuildingsTotal = 50;
    string[] farmBuildingNames =                                    
    {
        "Barn", "BigBarn", "ChickenCoop", "Fence", "Fence2", "OpenBarn", "Silo",
        "Silo_House", "SmallBarn", "TowerWindmill", "WaterTower", "Well", "Windmill"
    };

    // collision
    const float planeGroundClearance = 0f;

    public int balloons_left = balloons_total;
    public List<BalloonState> m_balloons;

    public Game() : base(GameWindowSettings.Default, NativeWindowSettings.Default)
    {
        this.CenterWindow(new Vector2i(1280, 720));
    }

    protected override void OnLoad()
    {
        // set state
        gameState = GameState.Playing;

        // WSL TESTING FIX - CURSOR ISSUES - DELETE BEFORE BUILD
        if (OperatingSystem.IsWindows()) CursorState = CursorState.Grabbed;    // WSLg can't lock the pointer, so only grab on Windows

        // random seed
        random = new Random();

        // OpenGL Setup
        GL.Enable(EnableCap.DepthTest);
        GL.ClearColor(new Color4(0.3f, 0.4f, 0.5f, 1f));

        // Report which GPU/driver is rendering (helps diagnose software rendering, e.g. under WSL)
        Console.WriteLine($"OpenGL: {GL.GetString(StringName.Version)} | Renderer: {GL.GetString(StringName.Renderer)} | Vendor: {GL.GetString(StringName.Vendor)}");

        GL.GetInteger(GetPName.Viewport, viewport);
        Console.WriteLine(viewport[0] + ", " + viewport[1] + ", " + viewport[2] + ", " + viewport[3]);

        // Load Game Resources
        camera = new Camera(Vector3.UnitZ * 3, (float)viewport[2], (float)viewport[3]);
        skybox = new Skybox(skyboxPaths, skyboxVertShaderPath, skyboxFragShaderPath);
        plane = new Plane();
        terrain = new Terrain(terrainVertShaderPath, terrainFragShaderPath);
        sceneManager = new SceneManager();
        specialEffects = new SpecialEffects();

        // meshes
        meshes = new List<Mesh>();
        textures = new Dictionary<string, Texture>();
        models = new Dictionary<string, ObjectNode>();

        foreach (string objectPath in Directory.GetFiles("Resource/Model", "*.obj", SearchOption.AllDirectories))
        {
            materialData = ObjectLoader.ParseObjectData(objectPath);

            string objectName = Path.GetFileNameWithoutExtension(objectPath);
            ObjectNode model = new ObjectNode(objectName);
            model.AddParts(materialData);
            model.SetBoundsOnRoot();
            model.BuildMeshes();
            models.Add(objectName, model);

            // textures
            foreach (MaterialPart material in materialData)
            {
                if(material.materialPath != "" && !textures.ContainsKey(material.materialPath))
                {
                    textures[material.materialPath] = new Texture(material.materialPath);
                }
            }
        }

        // skybox
        skybox = new Skybox(skyboxPaths, skyboxVertShaderPath, skyboxFragShaderPath);

        // shaders
        _standard = new ShaderPipeline(vertShaderPath, fragShaderPath);
        _standard.BuildShaders();
        _current = _standard;

        // ui
        _ui = new ShaderPipeline(uiVertShaderPath, uiFragShaderPath);
        _ui.BuildShaders();
        winTexture = new Texture(winTexturePath);
        loseTexture = new Texture(loseTexturePath);

        // start a new game
        SetupNewGame();
        terrain.UploadHeightMap();

        float[] quadCorners = { 0f, 0f,   1f, 0f,   0f, 1f,   1f, 1f };    // triangle strip: bottom-left, bottom-right, top-left, top-right
        uiQuadVao = GL.GenVertexArray();
        GL.BindVertexArray(uiQuadVao);
        uiQuadVbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, uiQuadVbo);
        GL.BufferData(BufferTarget.ArrayBuffer, quadCorners.Length * sizeof(float), quadCorners, BufferUsageHint.StaticDraw);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 2 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.BindVertexArray(0);

        base.OnLoad();
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        // update the uniform color
        double timeValue = time.TotalTime();

        // Setup camera position and rotation
        Vector3 cam_pos = new Vector3(0f, 0f, 0f);
        Vector3 cam_dir = new Vector3(camera.Yaw, camera.Pitch, 0.0f);
        cam_pos.X = (float)(cameraDistance * -Math.Sin(cam_dir.X * (Math.PI / 180)) * Math.Cos((cam_dir.Y) * (Math.PI / 180)));
        cam_pos.Y = (float)(cameraDistance * -Math.Sin((cam_dir.Y) * (Math.PI / 180)));
        cam_pos.Z = (float)(-cameraDistance * Math.Cos((cam_dir.X) * (Math.PI / 180)) * Math.Cos((cam_dir.Y) * (Math.PI / 180)));
        Vector3 eyePos = plane.GetPosition() - cam_pos;                                     // where the camera actually is: behind and above the plane
        Matrix4 view = Matrix4.LookAt(eyePos, plane.GetPosition(), new Vector3(0f, 1f, 0f));

        Matrix4 proj = camera.GetProjectionMatrix();

        _current.UseShader();

        _current.SetVector3("lightDir", new Vector3(-0.3f, -1.0f, -0.5f));
        _current.SetVector3("viewPos", eyePos);

        // fog
        _current.SetInt("fogMode", specialEffects.fogMode);
        _current.SetVector3("fogColour", specialEffects.fogColour);
        _current.SetFloat("fogDensity", specialEffects.fogDensity);
        _current.SetFloat("fogStart", specialEffects.fogStart);
        _current.SetFloat("fogEnd", specialEffects.fogEnd);

        if (specialEffects.fogMode != 0)
        {
            camera.SetCameraDepthDistance(specialEffects.fogEnd - 500f);
        }
        else
        {
            camera.SetCameraDepthDistance(2000f);
        }

        _current.SetMatrix4("view", view);
        _current.SetMatrix4("projection", proj);
        sceneManager.RenderSceneObjects(textures, _current, Matrix4.Identity);

        // Draw Landscape
        terrain.Draw(view, proj, new Vector3(-0.3f, -1.0f, -0.5f), eyePos, specialEffects);

        // Skybox last: it only fills pixels nothing else has drawn to (depth test Lequal at the far plane)
        skybox.DrawSkyBox(view, proj);

        // UI
        DrawUI((float)timeValue);
        
        if (gameState == GameState.Won)
        {
            float imageWidth = 600f;
            float imageHeight = 300f;
            RenderImageUI(winTexture,
                          (ClientSize.X - imageWidth) / 2f,       // centred
                          (ClientSize.Y - imageHeight) / 2f,
                           imageWidth, imageHeight);
        }

        if (gameState == GameState.Lose)
        {
            float imageWidth = 600f;
            float imageHeight = 300f;
            RenderImageUI(loseTexture,
                          (ClientSize.X - imageWidth) / 2f,       // centred
                          (ClientSize.Y - imageHeight) / 2f,
                           imageWidth, imageHeight);
        }

        // Finalise Frame
        this.Context.SwapBuffers();
        base.OnRenderFrame(args);
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        Title = $"GPR2 Balloon Hunt!         Remaining: {balloons_left}         FPS: {1f / args.Time:0}";

        base.OnUpdateFrame(args);

        if (!IsFocused) // check to see if the window is focused
        {
            return;
        }

        float deltatime = (float)args.Time;

        HandleInput(deltatime);                                         // Escape and camera work in every state

        // End screens: the world stays frozen until R restarts
        if (gameState == GameState.Won || gameState == GameState.Lose)
        {
            if (KeyboardState.IsKeyPressed(Keys.R))
            {
                SetupNewGame();
                gameState = GameState.Playing;
                paused = false;
            }
            return;
        }

        if (KeyboardState.IsKeyPressed(Keys.P))                         // toggle pause
        {
            paused = !paused;
        }

        if (paused)
        {
            return;                                                     // skip plane and balloon movement
        }

        // Rotate & Move Plane
        plane.Fly(KeyboardState, deltatime);

        // Plane can collect Balloons!
        for (int i = 0; i < m_balloons.Count; i++)
        {
            bool collected = m_balloons[i].collected;
            if (m_balloons[i].Update(plane.position, deltatime))
            {
                // Destroy balloon.
            } 
            else
            {
                if (m_balloons[i].collected != collected)
                {
                    balloons_left--;
                    Console.WriteLine("Balloon Collected! " + balloons_left + " remaining.");
                }
            }
        }

        if (KeyboardState.IsKeyPressed(Keys.F))                                             
        {
            specialEffects.ChangeFogEffect();
        }

        float heightChange = 0f;
        if (KeyboardState.IsKeyDown(Keys.Equal)) heightChange = 300f * deltatime;
        if (KeyboardState.IsKeyDown(Keys.Minus)) heightChange = -300f * deltatime;

        if (heightChange != 0f)
        {
            Terrain.AdjustHeightScale(heightChange);

            foreach (ObjectNode placedObject in placedObjects)
            {
                Vector3 objectPos = placedObject.position;
                float groundHeight = Terrain.GetHeightMapAt((int)placedObject.position.X, (int)placedObject.position.Z);
                placedObject.position = new Vector3(objectPos.X, groundHeight, objectPos.Z);
            }

            foreach (BalloonState balloon in m_balloons)
            {
                if (!balloon.collected) balloon.FixBalloonHeight();
            }
        }

        if (PlaneCollisionDetection())
        {
            gameState = GameState.Lose;
        }

        if (KeyboardState.IsKeyPressed(Keys.T))
        {
            gameState = GameState.Won;
        }

        if (balloons_left == 0)
        {
            gameState = GameState.Won;
        }
    }

    protected override void OnResize(ResizeEventArgs e)
    {
        base.OnResize(e);

        GL.Viewport(0, 0, e.Width, e.Height);
        viewport[2] = e.Width;
        viewport[3] = e.Height;

        projection = Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(70f), ClientSize.X / (float)ClientSize.Y, 0.1f, 100f);
    }

    protected override void OnUnload()
    {
        base.OnUnload();

        _standard.DeleteShader();
        terrain.Cleanup();
        _ui.DeleteShader();
        winTexture.Cleanup();
        GL.DeleteVertexArray(uiQuadVao);
        GL.DeleteBuffer(uiQuadVbo);

        foreach (Texture texture in textures.Values)
        {
            texture.Cleanup();
        }

        foreach (ObjectNode model in models.Values)
        {
            model.Cleanup();
        }
        
        skybox.Cleanup();
    }

    private void SetupNewGame()
    {
        sceneManager.ClearScene();
        placedObjects.Clear();

        balloons_left = balloons_total;

        balloons_left = balloons_total;
        m_balloons = new List<BalloonState>();
        for (int i = 0; i < balloons_left; i++)
        {
            BalloonState newballoon = new BalloonState();
            newballoon.Spawn(sceneManager, models["balloon"]);
            m_balloons.Add(newballoon);
        }

        plane.Spawn(sceneManager, models["plane"], new Vector3(Terrain.width / 2f, 0f, Terrain.length / 2f));      // centre of the map (it spans 0..2048 on x/z)

        // farm buildings
        List<ObjectNode> farmBuildings = new List<ObjectNode>();

        foreach (ObjectNode objectNode in models.Values)
        {
            if (farmBuildingNames.Contains(objectNode.name))
            {
                farmBuildings.Add(objectNode);
            }
        }

        for (int i = 0; i < farmBuildingsTotal; i++)
        {
            int x = Random.Shared.Next(0, (int)Terrain.width);                                  // random heightmap pixel
            int z = Random.Shared.Next(0, (int)Terrain.length);
            Vector3 groundPos = new Vector3(x, Terrain.GetHeightMapAt(x, z), z);
            
            ObjectNode rndBuilding = farmBuildings[Random.Shared.Next(0, farmBuildings.Count)];         
            rndBuilding.position = groundPos;

            ObjectNode newObject = sceneManager.AddObjectToScene(rndBuilding, groundPos);
            placedObjects.Add(newObject);
            terrain.FlattenGeometry(rndBuilding);
        }                                     
    }

    private void DrawUI(float totalTime)
    {
        const float iconSpacingPixels = 50f;
        const float marginPixels = 50f;
        const float balloonScale = 3f;
        const float spinSpeedDegrees = 90f;

        GL.Clear(ClearBufferMask.DepthBufferBit);
        GL.Enable(EnableCap.DepthTest);

        int screenWidth = ClientSize.X;
        int screenHeight = ClientSize.Y;
        Matrix4 uiProjection = Matrix4.CreateOrthographicOffCenter(0, screenWidth, 0, screenHeight + 10f, -1000f, 1000f);

        _current.UseShader();
        _current.SetMatrix4("view", Matrix4.Identity);
        _current.SetMatrix4("projection", uiProjection);
        _current.SetVector3("viewPos", new Vector3(0f, 0f, 1000f));
        _current.SetInt("fogMode", 0);

        int iconIndex = 0;

        foreach (BalloonState balloon in m_balloons)
        {
            if (balloon.collected) continue;

            float spinRadians = MathHelper.DegreesToRadians(totalTime * spinSpeedDegrees + iconIndex * 45f);
            Vector3 screenPosition = new Vector3(marginPixels + iconIndex * iconSpacingPixels,
                                                 screenHeight - marginPixels,
                                                 0f);

            Matrix4 hudMatrix = Matrix4.CreateScale(balloonScale)
                            * Matrix4.CreateRotationY(spinRadians)
                            * Matrix4.CreateTranslation(screenPosition);

            models["balloon"].RenderNode(textures, _current, hudMatrix);
            iconIndex++;
        }
    }

    private void RenderImageUI(Texture image, float leftPixels, float bottomPixels, float widthPixels, float heightPixels)
    {
        Matrix4 uiProjection = Matrix4.CreateOrthographicOffCenter(0, ClientSize.X, 0, ClientSize.Y, -1f, 1f);
        Matrix4 placement = Matrix4.CreateScale(widthPixels, heightPixels, 1f)
                        * Matrix4.CreateTranslation(leftPixels, bottomPixels, 0f);

        GL.Disable(EnableCap.DepthTest);                                        // always on top
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha); // transparent parts of the png show the scene

        _ui.UseShader();
        _ui.SetMatrix4("projection", uiProjection);
        _ui.SetMatrix4("model", placement);
        _ui.SetInt("image", 0);
        image.UseTexture();                                                     // binds to texture unit 0

        GL.BindVertexArray(uiQuadVao);
        GL.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
        GL.BindVertexArray(0);

        GL.Disable(EnableCap.Blend);
        GL.Enable(EnableCap.DepthTest);
    }

    private bool firstMove = true;
    private Vector2 lastPos;


    private void HandleInput(float deltaT)
    {
        // Keyboard
        KeyboardState keyboard = KeyboardState;
        if (keyboard.IsKeyDown(Keys.Escape))
            Close();

        // Mouse
        MouseState mouse = this.MouseState;
        // Windows grabs the cursor, so the camera always follows the mouse.
        // WSL can't lock the cursor, so there you hold the right mouse button and drag to orbit;
        // release and move back when the cursor reaches the window edge.
        if (OperatingSystem.IsWindows() || mouse.IsButtonDown(MouseButton.Right))
        {
            camera.Yaw   -= mouse.Delta.X * camera.Sensitivity * 0.1f;
            camera.Pitch += mouse.Delta.Y * camera.Sensitivity * 0.1f;
        }
        cameraDistance -= mouse.ScrollDelta.Y;
        cameraDistance = Math.Clamp(cameraDistance, 5f, 40f);
    }

    private bool PlaneCollisionDetection()
    {
        int groundX = (int)plane.position.X;
        int groundZ = (int)plane.position.Z;

        bool outOfBounds = groundX < 0 || groundX >= Terrain.width || groundZ < 0 || groundZ >= Terrain.length;
        if (outOfBounds)
        {
            return true;
        }

        float groundHeight = Terrain.GetHeightMapAt(groundX, groundZ);
        return plane.position.Y < groundHeight + planeGroundClearance;
    }

    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);
    }
}