using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

/*
    Everything drawn on top of the scene: the spinning balloon counter (top left)
    and the win / lose screens. Owns its own shader, quad and sprite textures, like Skybox.

    Every .png in the sprites folder is loaded once at creation and stored by file name
    (e.g. "winImage"), so adding a new UI image only means dropping it in the folder.
*/
public class UserInterface
{
    // balloon counter layout
    const float iconSpacingPixels = 50f;
    const float marginPixels = 50f;
    const float balloonScale = 3f;
    const float spinSpeedDegrees = 90f;

    // end screen size
    const float endImageWidth = 600f;
    const float endImageHeight = 300f;

    ShaderPipeline _ui;
    Dictionary<string, Texture> sprites = new Dictionary<string, Texture>();
    int _vao;
    int _vbo;

    public UserInterface(string vertShaderPath, string fragShaderPath, string spritesFolder)
    {
        _ui = new ShaderPipeline(vertShaderPath, fragShaderPath);
        _ui.BuildShaders();

        // load every sprite in the folder, keyed by file name without the extension
        foreach (string spritePath in Directory.GetFiles(spritesFolder, "*.png"))
        {
            string spriteName = Path.GetFileNameWithoutExtension(spritePath);
            sprites[spriteName] = new Texture(spritePath);
        }

        // one 0..1 quad, reused for every image (moved and sized by the model matrix)
        float[] quadCorners = { 0f, 0f,   1f, 0f,   0f, 1f,   1f, 1f };    // triangle strip: bottom-left, bottom-right, top-left, top-right
        _vao = GL.GenVertexArray();
        GL.BindVertexArray(_vao);
        _vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, quadCorners.Length * sizeof(float), quadCorners, BufferUsageHint.StaticDraw);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 2 * sizeof(float), 0);
        GL.EnableVertexAttribArray(0);
        GL.BindVertexArray(0);
    }

    // Draws the whole UI. Call last in OnRenderFrame, after the skybox.
    public void Draw(Vector2i screenSize, float totalTime, GameState gameState, List<BalloonState> balloons,
                     ObjectNode balloonModel, Dictionary<string, Texture> textures, ShaderPipeline modelShader)
    {
        DrawBalloonCounter(screenSize, totalTime, balloons, balloonModel, textures, modelShader);

        float centredLeft = (screenSize.X - endImageWidth) / 2f;
        float centredBottom = (screenSize.Y - endImageHeight) / 2f;

        if (gameState == GameState.Won)
        {
            DrawImage(screenSize, sprites["winImage"], centredLeft, centredBottom, endImageWidth, endImageHeight);
        }
        else if (gameState == GameState.Lose)
        {
            DrawImage(screenSize, sprites["loseImage"], centredLeft, centredBottom, endImageWidth, endImageHeight);
        }
    }

    // One spinning 3D balloon per balloon still to collect, in the top-left corner.
    private void DrawBalloonCounter(Vector2i screenSize, float totalTime, List<BalloonState> balloons,
                                    ObjectNode balloonModel, Dictionary<string, Texture> textures, ShaderPipeline modelShader)
    {
        GL.Clear(ClearBufferMask.DepthBufferBit);                          // in front of the scene
        GL.Enable(EnableCap.DepthTest);                                    // but each balloon still hides its own back faces

        Matrix4 uiProjection = Matrix4.CreateOrthographicOffCenter(0, screenSize.X, 0, screenSize.Y + 10f, -1000f, 1000f);

        modelShader.UseShader();
        modelShader.SetMatrix4("view", Matrix4.Identity);
        modelShader.SetMatrix4("projection", uiProjection);
        modelShader.SetVector3("viewPos", new Vector3(0f, 0f, 1000f));    // "camera" looking down -z, for the specular highlight
        modelShader.SetInt("fogMode", 0);                                  // no fog on the UI

        int iconIndex = 0;
        foreach (BalloonState balloon in balloons)
        {
            if (balloon.collected) continue;

            float spinRadians = MathHelper.DegreesToRadians(totalTime * spinSpeedDegrees + iconIndex * 45f);
            Vector3 screenPosition = new Vector3(marginPixels + iconIndex * iconSpacingPixels,
                                                 screenSize.Y - marginPixels,
                                                 0f);

            // OpenTK order: scale, then rotate, then move into place
            Matrix4 iconMatrix = Matrix4.CreateScale(balloonScale)
                               * Matrix4.CreateRotationY(spinRadians)
                               * Matrix4.CreateTranslation(screenPosition);

            balloonModel.RenderNode(textures, modelShader, iconMatrix);
            iconIndex++;
        }
    }

    // A flat 2D image at a pixel position, drawn on top of everything.
    private void DrawImage(Vector2i screenSize, Texture image, float leftPixels, float bottomPixels, float widthPixels, float heightPixels)
    {
        Matrix4 uiProjection = Matrix4.CreateOrthographicOffCenter(0, screenSize.X, 0, screenSize.Y, -1f, 1f);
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

        GL.BindVertexArray(_vao);
        GL.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
        GL.BindVertexArray(0);

        GL.Disable(EnableCap.Blend);
        GL.Enable(EnableCap.DepthTest);
    }

    // Frees the shader, every sprite texture and the quad from the GPU.
    public void Cleanup()
    {
        _ui.DeleteShader();

        foreach (Texture sprite in sprites.Values)
        {
            sprite.Cleanup();
        }

        GL.DeleteVertexArray(_vao);
        GL.DeleteBuffer(_vbo);
    }
}

/*
    References

    de Vries, J. (n.d.-a). Blending. LearnOpenGL.
        https://learnopengl.com/Advanced-OpenGL/Blending

    de Vries, J. (n.d.-b). Coordinate systems. LearnOpenGL.
        https://learnopengl.com/Getting-started/Coordinate-Systems

    de Vries, J. (n.d.-c). Transformations. LearnOpenGL.
        https://learnopengl.com/Getting-started/Transformations

    Khronos Group. (n.d.-a). glBlendFunc [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glBlendFunc.xhtml

    Khronos Group. (n.d.-b). glClear [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glClear.xhtml

    Khronos Group. (n.d.-c). glDrawArrays [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glDrawArrays.xhtml

    Khronos Group. (n.d.-d). glEnable [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glEnable.xhtml

    Microsoft. (n.d.). Directory.GetFiles method [API reference]. Microsoft Learn.
        https://learn.microsoft.com/en-us/dotnet/api/system.io.directory.getfiles

    OpenTK. (n.d.). Matrix4 [API reference]. OpenTK.
        https://opentk.net/api/OpenTK.Mathematics.Matrix4.html

    Orthographic projection. (n.d.). In Wikipedia.
        https://en.wikipedia.org/wiki/Orthographic_projection
*/
