using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OpenTK.Graphics.OpenGL4;
using OpenTK;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using System.Diagnostics;
using System.Reflection;
using StbImageSharp;
using System.Reflection.Metadata;
using System.IO;
using OpenTK.Windowing.GraphicsLibraryFramework;
using OpenTK.Input;
using static System.Net.Mime.MediaTypeNames;
using OpenTK.Windowing.Common.Input;
using System.Text.RegularExpressions;
using System.ComponentModel;
using Assimp;

public class Game : GameWindow
{
    // file paths
    string vertShaderPath = "Resource/Shaders/shader.vert";
    string fragShaderPath = "Resource/Shaders/shader.frag";
    string skyboxVertShaderPath = "Resource/Shaders/skybox.vert";
    string skyboxFragShaderPath = "Resource/Shaders/skybox.frag";
    string terrainVertShaderPath = "Resource/Shaders/terrain.vert";
    string terrainFragShaderPath = "Resource/Shaders/shader.frag";                  // terrain shares the standard fragment shader (lighting + texture)
    string[] skyboxPaths =                                          // cubemap faces in OpenGL order: +X, -X, +Y, -Y, +Z, -Z
    {
        "Resource/Skybox/right.jpg",
        "Resource/Skybox/left.jpg",
        "Resource/Skybox/top.jpg",
        "Resource/Skybox/bottom.jpg",
        "Resource/Skybox/front.jpg",
        "Resource/Skybox/back.jpg"
    };

    // classes and objects
    private int[] viewport = new int[4];
    ShaderPipeline _standard = null!;
    ShaderPipeline _current = null!;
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

    // game settings
    public const int balloons_total = 8;
    public const int farmBuildingsTotal = 50;
    string[] farmBuildingNames =                                    
    {
        "Barn", "BigBarn", "ChickenCoop", "Fence", "Fence2", "OpenBarn", "Silo",
        "Silo_House", "SmallBarn", "TowerWindmill", "WaterTower", "Well", "Windmill"
    };
    public int balloons_left = balloons_total;
    public List<BalloonState> m_balloons;

    public Game() : base(GameWindowSettings.Default, NativeWindowSettings.Default)
    {
        this.CenterWindow(new Vector2i(1280, 720));
    }

    protected override void OnLoad()
    {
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

        // start a new game
        SetupNewGame();
        terrain.UploadHeightMap(); 

        base.OnLoad();
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        // update the uniform color
        double timeValue = time.TotalTime();

        // Setup camera position and rotation
        Vector3 cam_pos = new Vector3(0f, 0f, 0f);
        Vector3 cam_dir = new Vector3(camera.Yaw, 20.0f, 0.0f);
        float distance = 11.0f;
        cam_pos.X = (float)(distance * -Math.Sin(cam_dir.X * (Math.PI / 180)) * Math.Cos((cam_dir.Y) * (Math.PI / 180)));
        cam_pos.Y = (float)(distance * -Math.Sin((cam_dir.Y) * (Math.PI / 180)));
        cam_pos.Z = (float)(-distance * Math.Cos((cam_dir.X) * (Math.PI / 180)) * Math.Cos((cam_dir.Y) * (Math.PI / 180)));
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


        // Rotate & Move Plane
        plane.rotation = new Vector3(0f, 180.0f + camera.Yaw, 0f);                          // degrees; 180 turns the model to face its flight direction
        plane.UpdateVertices();
        plane.position -= Vector3.Normalize(plane.Right) * plane.FlySpeed * (float)args.Time;

        // Draw Landscape
        terrain.Draw(view, proj, new Vector3(-0.3f, -1.0f, -0.5f), eyePos, specialEffects);

        // Skybox last: it only fills pixels nothing else has drawn to (depth test Lequal at the far plane)
        skybox.DrawSkyBox(view, proj);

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

        HandleInput(deltatime);

        plane.OnFrameUpdate(this.MouseState, viewport[2], viewport[3], deltatime);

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

            sceneManager.AddObjectToScene(rndBuilding, groundPos);
            terrain.FlattenGeometry(rndBuilding);
        }                                     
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
        if (firstMove) // this bool variable is initially set to true
        {
            lastPos = new Vector2(mouse.X, mouse.Y);
            firstMove = false;
        }
        else
        {
            float TurnFactor = ((1.0f / viewport[2]) * mouse.X);
            float TurnFactorN;
            float midPoint = 0.5f;
            if (TurnFactor > 0.5f)
            {
                TurnFactor = 1 - TurnFactor;
                TurnFactorN = (1 - ((TurnFactor - ((1 - TurnFactor) * TurnFactor)) * (1 / (1 - midPoint))));
            }
            else
            {
                TurnFactorN = (TurnFactor - ((1 - TurnFactor) * TurnFactor)) * (1 / midPoint);
            }

            float deltaX = ((TurnFactorN - 0.5f) * 2f) * 0.1f;

            //Apply yaw rotation to camera and plane together
            camera.Yaw -= deltaX * 1f * plane.TurnSpeed * deltaT;
            plane.Yaw -= deltaX * -1f * plane.TurnSpeed * deltaT;
        }
    }

    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);
    }
}