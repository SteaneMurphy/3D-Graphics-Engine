using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

/*
    Post-processing: the scene is drawn into a texture instead of the screen, then one or
    more full-screen shader passes turn that texture into the final image.

    Effects are loaded from a folder at startup, so new ones can be dropped in without code changes:
      - a loose .frag file             = a one-pass effect
      - a sub-folder of .frag files    = a multi-pass effect, run in filename order (e.g. 1_stitch.frag, 2_shade.frag)

    Every pass gets the same Shadertoy-style inputs:
      iResolution  vec3       window size in pixels (z = 1)
      iTime        float      seconds since start
      iFrame       int        frames drawn with post-processing on
      iChannel0    sampler2D  the previous pass's output (the scene, for the first pass), with mipmaps
      iChannel1    sampler2D  256x256 tiling RGBA noise
      iChannel2    sampler2D  the original scene
      iDepth       sampler2D  the scene's depth buffer (0 = near plane, 1 = far plane / sky)
      iInvProjection, iInvView  mat4   inverse camera matrices, to turn depth back into world positions
                                       (engine convention: vector on the left, e.g. ndc * iInvProjection)
      iCameraPos   vec3       camera world position
      iFocus       vec3       a world point the game says to focus on (the plane)
      iParams      vec4       four values the game sets each frame (Game.cs: x = plane roll, y = plane pitch, in radians)

    Template for a pass (a Shadertoy tab pasted between the header and footer works unchanged):

        #version 330 core
        out vec4 outColour;
        uniform vec3 iResolution;
        uniform float iTime;
        uniform int iFrame;
        uniform sampler2D iChannel0;
        uniform sampler2D iChannel1;
        uniform sampler2D iChannel2;
        uniform sampler2D iDepth;              // only if the effect needs depth
        uniform mat4 iInvProjection, iInvView;
        uniform vec3 iCameraPos, iFocus;
        uniform vec4 iParams;                  // game-driven values

        void mainImage(out vec4 fragColor, in vec2 fragCoord) { ... }

        void main() { mainImage(outColour, gl_FragCoord.xy); }
*/
public class PostProcessor
{
    class Effect
    {
        public string name = "";
        public List<ShaderPipeline> passes = new List<ShaderPipeline>();
    }

    List<Effect> effects = new List<Effect>();
    int current = -1;                                   // -1 = no post-processing

    int emptyVao;                                       // core profile needs a VAO bound to draw, even with no vertex data
    int noiseTexture;
    int sceneFbo, sceneTexture, sceneDepth;
    int[] passFbo = new int[2];                         // two targets the passes alternate between ("ping-pong"),
    int[] passTexture = new int[2];                     // so a pass never reads the texture it's writing to
    int width, height;
    int frame;                                          // iFrame: counts up each post-processed frame

    Matrix4 invProjection = Matrix4.Identity;
    Matrix4 invView = Matrix4.Identity;
    Vector3 cameraPosition;
    public Vector3 Focus;                               // iFocus: set by the game each frame (e.g. the plane's position)
    public Vector4 Params;                              // iParams: any four values the game wants effects to react to

    // Call each frame with the camera used to draw the scene, so depth-based effects can rebuild world positions.
    public void SetCamera(Matrix4 view, Matrix4 projection, Vector3 position)
    {
        invView = Matrix4.Invert(view);
        invProjection = Matrix4.Invert(projection);
        cameraPosition = position;
    }

    public string CurrentName => current < 0 ? "None" : effects[current].name;

    public PostProcessor(string effectsFolder, string vertShaderPath, int w, int h)
    {
        LoadEffects(effectsFolder, vertShaderPath);

        emptyVao = GL.GenVertexArray();
        noiseTexture = CreateNoise(256);
        Resize(w, h);
    }

    void LoadEffects(string folder, string vertShaderPath)
    {
        if (!Directory.Exists(folder))
        {
            Console.WriteLine($"Post-process folder not found: {folder}");
            return;
        }

        foreach (string file in Directory.GetFiles(folder, "*.frag").OrderBy(f => f))
        {
            AddEffect(Path.GetFileNameWithoutExtension(file), new[] { file }, vertShaderPath);
        }

        foreach (string dir in Directory.GetDirectories(folder).OrderBy(d => d))
        {
            string[] files = Directory.GetFiles(dir, "*.frag").OrderBy(f => f).ToArray();
            if (files.Length > 0) AddEffect(Path.GetFileName(dir), files, vertShaderPath);
        }

        Console.WriteLine($"Post-process effects: {string.Join(", ", effects.Select(e => e.name))}");
    }

    void AddEffect(string name, string[] passFiles, string vertShaderPath)
    {
        Effect effect = new Effect { name = name };

        foreach (string file in passFiles)
        {
            ShaderPipeline shader = new ShaderPipeline(vertShaderPath, file);
            shader.BuildShaders();                      // compile errors are printed by ShaderPipeline
            effect.passes.Add(shader);
        }

        effects.Add(effect);
    }

    // Turns post-processing on (the first loaded effect) or off.
    public void Toggle()
    {
        current = (current < 0 && effects.Count > 0) ? 0 : -1;
        Console.WriteLine($"Post-process: {CurrentName}");
    }

    // Call before drawing the scene: it goes into sceneTexture instead of the screen.
    public void Begin()
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, current < 0 ? 0 : sceneFbo);
    }

    // Call after drawing the scene, before SwapBuffers. Runs the current effect's passes; the last one draws to the screen.
    public void End(float time)
    {
        if (current < 0) return;

        GL.Disable(EnableCap.DepthTest);
        GL.BindVertexArray(emptyVao);

        GL.BindTexture(TextureTarget.Texture2D, sceneTexture);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);

        List<ShaderPipeline> passes = effects[current].passes;
        int input = sceneTexture;

        for (int i = 0; i < passes.Count; i++)
        {
            bool last = i == passes.Count - 1;
            int target = i % 2;

            GL.BindFramebuffer(FramebufferTarget.Framebuffer, last ? 0 : passFbo[target]);
            DrawPass(passes[i], input, time);

            if (!last)
            {
                input = passTexture[target];
                GL.BindTexture(TextureTarget.Texture2D, input);
                GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);     // passes can read blurred mip levels (texture(..., uv, bias))
            }
        }

        GL.BindVertexArray(0);
        GL.Enable(EnableCap.DepthTest);
        frame++;
    }

    // Draws one full-screen triangle with the given shader.
    void DrawPass(ShaderPipeline shader, int input, float time)
    {
        shader.UseShader();
        shader.SetVector3("iResolution", new Vector3(width, height, 1f));
        shader.SetFloat("iTime", time);
        shader.SetInt("iFrame", frame);

        BindTexture(TextureUnit.Texture0, input);
        shader.SetInt("iChannel0", 0);
        BindTexture(TextureUnit.Texture1, noiseTexture);
        shader.SetInt("iChannel1", 1);
        BindTexture(TextureUnit.Texture2, sceneTexture);
        shader.SetInt("iChannel2", 2);
        BindTexture(TextureUnit.Texture3, sceneDepth);
        shader.SetInt("iDepth", 3);

        shader.SetMatrix4("iInvProjection", invProjection);
        shader.SetMatrix4("iInvView", invView);
        shader.SetVector3("iCameraPos", cameraPosition);
        shader.SetVector3("iFocus", Focus);
        shader.SetVector4("iParams", Params);

        GL.DrawArrays(PrimitiveType.Triangles, 0, 3);
        GL.ActiveTexture(TextureUnit.Texture0);         // leave unit 0 active for everything else
    }

    static void BindTexture(TextureUnit unit, int texture)
    {
        GL.ActiveTexture(unit);
        GL.BindTexture(TextureTarget.Texture2D, texture);
    }

    // Rebuilds the off-screen textures at the new window size. Call from OnResize.
    public void Resize(int w, int h)
    {
        if (w <= 0 || h <= 0) return;                   // minimised
        width = w;
        height = h;

        DeleteTargets();

        // scene: colour texture + depth texture. Depth is a texture (not a renderbuffer) so effects can read it as iDepth.
        sceneTexture = CreateTarget();
        sceneDepth = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, sceneDepth);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.DepthComponent24, w, h, 0, PixelFormat.DepthComponent, PixelType.Float, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        sceneFbo = CreateFramebuffer(sceneTexture);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, sceneDepth, 0);

        FramebufferErrorCode status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != FramebufferErrorCode.FramebufferComplete) Console.WriteLine($"Post-process scene framebuffer incomplete: {status}");

        for (int i = 0; i < 2; i++)
        {
            passTexture[i] = CreateTarget();
            passFbo[i] = CreateFramebuffer(passTexture[i]);
        }

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
    }

    // Float colour texture with mipmaps: floats so passes can store values outside 0..1 (e.g. heights in alpha).
    int CreateTarget()
    {
        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba16f, width, height, 0, PixelFormat.Rgba, PixelType.Float, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        return tex;
    }

    static int CreateFramebuffer(int colourTexture)
    {
        int fbo = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, colourTexture, 0);
        return fbo;
    }

    // Random RGBA bytes that tile: the same kind of texture as Shadertoy's "RGBA Noise Medium".
    static int CreateNoise(int size)
    {
        byte[] data = new byte[size * size * 4];
        new Random(1).NextBytes(data);

        int tex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, tex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, size, size, 0, PixelFormat.Rgba, PixelType.UnsignedByte, data);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        return tex;
    }

    void DeleteTargets()
    {
        GL.DeleteFramebuffer(sceneFbo);
        GL.DeleteTexture(sceneTexture);
        GL.DeleteTexture(sceneDepth);
        for (int i = 0; i < 2; i++)
        {
            GL.DeleteFramebuffer(passFbo[i]);
            GL.DeleteTexture(passTexture[i]);
        }
    }

    public void Cleanup()
    {
        foreach (Effect effect in effects)
        {
            foreach (ShaderPipeline shader in effect.passes) shader.DeleteShader();
        }

        DeleteTargets();
        GL.DeleteTexture(noiseTexture);
        GL.DeleteVertexArray(emptyVao);
    }
}
