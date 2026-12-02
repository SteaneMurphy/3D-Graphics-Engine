using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

public class Terrain
{
    ShaderPipeline shader;
    int vao, vbo, ebo;                              // the flat (x, z) grid
    int textureHandle;                              // ground colour (diffuse.png)
    public static readonly uint width = 2048;
    public static readonly uint length = 2048;
    public static float OffsetY = -600;
    private static float[] heights = null!;
    private static float heightScale = 1020f;
    private int heightmapTextureInstance;

    private int gridResolution = 512;               // vertices per side of the flat grid. The heightmap is 2048, so one vertex every 4 units
    private int indexCount;                         // how many indices Draw needs to draw

    // adjustable terrain settings
    public const float minHeight = 200f;
    public const float maxHeight = 1500f;

    public Terrain(string vertShaderPath, string fragShaderPath)
    {
        shader = new ShaderPipeline(vertShaderPath, fragShaderPath);
        shader.BuildShaders();

        ImportHeightMap();
        BuildGrid();
    }

    // World-space ground height at heightmap pixel (x, z): includes OffsetY, so it matches where the terrain is drawn.
    public static float GetHeightMapAt(int x, int z)
    {
        return heights[x + z * (int)width] * heightScale + OffsetY;
    }

    private void ImportHeightMap()
    {
        StbImage.stbi_set_flip_vertically_on_load(0);                                      // same as diffuse.png below, so the ground texture lines up with the hills

        // Load Heightmap from Texture
        string hm_fullpath = "Resource/Terrain/heightmap.png";
        if (!File.Exists(hm_fullpath))
        {
            throw new FileNotFoundException("Texture not found at '" + hm_fullpath + "'");
        }

        using (var stream = File.OpenRead(hm_fullpath))
        {
            ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            //GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, image.Width, image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);

            // Store Heightmap values (0 - 255)
            heights = new float[width * length];
            for (int z = 0; z < length; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = x + z * (int)width;
                    int p = i * 4;

                    float r = image.Data[p + 0];
                    float g = image.Data[p + 1];
                    float b = image.Data[p + 2];

                    heights[i] = (r + g + b) / 3f / 255f;
                }
            }
        }

        // Load Texture for ground surface
        textureHandle = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, textureHandle);

        StbImage.stbi_set_flip_vertically_on_load(1);
        string fullpath = "Resource/Terrain/diffuse.png";
        if (!File.Exists(fullpath))
        {
            throw new FileNotFoundException("Texture not found at '" + fullpath + "'");
        }
        using (var stream = File.OpenRead(fullpath))
        {
            ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, image.Width, image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, image.Data);
        }

        GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.Repeat);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapR, (int)TextureWrapMode.Repeat);

        SmoothHeights(5);
    }

    // Sends heights[] to the GPU as the heightmap texture. Call once, after buildings have flattened the terrain.
    public void UploadHeightMap()
    {
        heightmapTextureInstance = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, heightmapTextureInstance);

        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.R32f, (int)width, (int)length, 0, PixelFormat.Red, PixelType.Float, heights);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMinFilter.Linear);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapR, (int)TextureWrapMode.ClampToEdge);
    }

    /*
        Builds a flat grid of (x, z) points covering the map (0..width), plus 2 triangles per
        grid square, and uploads it. There's no height in the vertices: terrain.vert reads it
        from the heightmap texture.
    */
    private void BuildGrid()
    {
        float spacing = (float)width / (gridResolution - 1);                               // gap between vertices so the grid spans 0..2048

        // vertices: (x, z) only
        float[] vertices = new float[gridResolution * gridResolution * 2];
        int v = 0;
        for (int z = 0; z < gridResolution; z++)
        {
            for (int x = 0; x < gridResolution; x++)
            {
                vertices[v++] = x * spacing;
                vertices[v++] = z * spacing;
            }
        }

        // indices: each grid square = 2 triangles
        List<uint> gridIndices = new List<uint>();
        for (int z = 0; z < gridResolution - 1; z++)
        {
            for (int x = 0; x < gridResolution - 1; x++)
            {
                uint topLeft = (uint)(x + z * gridResolution);
                uint topRight = topLeft + 1;
                uint bottomLeft = topLeft + (uint)gridResolution;                          // same x, next row
                uint bottomRight = bottomLeft + 1;

                gridIndices.AddRange([topLeft, bottomLeft, topRight, topRight, bottomLeft, bottomRight]);
            }
        }
        indexCount = gridIndices.Count;

        // upload: same as Mesh, but 2 floats per vertex instead of 8
        vao = GL.GenVertexArray();
        vbo = GL.GenBuffer();
        ebo = GL.GenBuffer();

        GL.BindVertexArray(vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, vertices.Length * sizeof(float), vertices, BufferUsageHint.StaticDraw);
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, ebo);
        GL.BufferData(BufferTarget.ElementArrayBuffer, indexCount * sizeof(uint), gridIndices.ToArray(), BufferUsageHint.StaticDraw);

        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 2 * sizeof(float), 0);    // location 0 = vec2 aXZ in terrain.vert
        GL.EnableVertexAttribArray(0);

        GL.BindVertexArray(0);
    }

    /*
        Draws the terrain with its own shader (terrain.vert + shader.frag)
        Ground colour on texture unit 0 (shader.frag's "tex"), heightmap on unit 1.
    */
    public void Draw(Matrix4 view, Matrix4 projection, Vector3 lightDir, Vector3 viewPos, SpecialEffects effects)
    {
        shader.UseShader();
        shader.SetMatrix4("view", view);
        shader.SetMatrix4("projection", projection);
        shader.SetVector3("lightDir", lightDir);
        shader.SetVector3("viewPos", viewPos);

        shader.SetInt("fogMode", effects.fogMode);                                         // fog uniforms: this is a separate shader program, so it needs its own copy
        shader.SetVector3("fogColour", effects.fogColour);
        shader.SetFloat("fogDensity", effects.fogDensity);
        shader.SetFloat("fogStart", effects.fogStart);
        shader.SetFloat("fogEnd", effects.fogEnd);

        shader.SetMatrix4("model", Matrix4.CreateTranslation(0f, OffsetY, 0f));             // drop the terrain by OffsetY, like the original game, so the plane at y = 0 is above it
        shader.SetFloat("heightScale", heightScale);
        shader.SetFloat("terrainSize", width);
        shader.SetVector3("colour", Vector3.One);                                          // no tint
        shader.SetBool("useTexture", true);

        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, textureHandle);
        GL.ActiveTexture(TextureUnit.Texture1);
        GL.BindTexture(TextureTarget.Texture2D, heightmapTextureInstance);
        shader.SetInt("heightMap", 1);                                                     // sampler reads texture unit 1

        GL.BindVertexArray(vao);
        GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
        GL.BindVertexArray(0);

        GL.ActiveTexture(TextureUnit.Texture0);                                            // leave unit 0 active for everything else
    }

    /*
        Flattens a circular pad of ground under a placed building, so it doesn't float or
        sink into a slope. Every height inside the circle is pulled towards the height at the
        building's centre: fully flat in the inner 70%, then blending back to the natural
        ground towards the edge so there's no cliff. The circle's radius comes from the
        model's bounds (its wider side, plus 20%).

        Only edits the CPU heights[] copy, so call it before UploadHeightMap sends them to the GPU.
    */
    public void FlattenGeometry(ObjectNode model)
    {
        int centerX = (int)model.position.X;
        int centerZ = (int)model.position.Z;

        float target = heights[centerX + centerZ * (int)width];          // ground height at the building's centre

        float bounds = MathF.Max(model.bounds.X, model.bounds.Z) * 1.2f;
        int radius = (int)MathF.Ceiling(bounds);
        
        for (int z = centerZ - radius; z <= centerZ + radius; z++)
        {
            for (int x = centerX - radius; x <= centerX + radius; x++)
            {
                float distanceX = x - centerX;
                float distanceZ = z - centerZ;
                float distance = MathF.Sqrt((distanceX * distanceX) + (distanceZ * distanceZ));

                if (distance < radius)
                {
                    if (x < 0 || z < 0 || x >= width || z >= length) continue;

                    float distanceRatio = distance / radius;
                    float blend = distanceRatio < 0.7f ? 1f : (1f - distanceRatio) / 0.3f;

                    int index = x + z * (int)width;
                    heights[index] += (target - heights[index]) * blend;
                }
            }
        }
    }

    /*
        Smooths heights[] with a box blur, so the 8-bit heightmap's steps (256 levels, about
        4 world units each) become slopes instead of terraces. Each height becomes the average
        of the heights within `radius` pixels of it.

        Done as two 1D passes, rows then columns (a separable filter). The result is the same as
        averaging the whole (2r+1) x (2r+1) square, but each pixel reads 2 x (2r+1) values instead
        of (2r+1) squared: 22 instead of 121 at radius 5. Pixels past the edge repeat the edge
        pixel, so the border is smoothed too.

        Runs once at load, before buildings flatten the ground and before the upload to the GPU.
    */
    private static void SmoothHeights(int radius)
    {
        int mapWidth = (int)width;
        int mapLength = (int)length;
        float samplesPerPixel = 2 * radius + 1;
        float[] rowBlurred = new float[heights.Length];

        // Pass 1: average along each row (x direction)
        for (int z = 0; z < mapLength; z++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                float total = 0f;
                for (int offset = -radius; offset <= radius; offset++)
                {
                    int sampleX = Math.Clamp(x + offset, 0, mapWidth - 1);     // repeat the edge pixel, so the border gets smoothed too
                    total += heights[sampleX + z * mapWidth];
                }
                rowBlurred[x + z * mapWidth] = total / samplesPerPixel;
            }
        }

        // Pass 2: average the row-blurred heights along each column (z direction)
        for (int z = 0; z < mapLength; z++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                float total = 0f;
                for (int offset = -radius; offset <= radius; offset++)
                {
                    int sampleZ = Math.Clamp(z + offset, 0, mapLength - 1);
                    total += rowBlurred[x + sampleZ * mapWidth];
                }
                heights[x + z * mapWidth] = total / samplesPerPixel;
            }
        }
    }

    public static void AdjustHeightScale(float amount)
    {
        heightScale = Math.Clamp(heightScale + amount, minHeight, maxHeight);
    }

    // Frees the shader, grid buffers and both textures from the GPU.
    public void Cleanup()
    {
        shader.DeleteShader();
        GL.DeleteVertexArray(vao);
        GL.DeleteBuffer(vbo);
        GL.DeleteBuffer(ebo);
        GL.DeleteTexture(textureHandle);
        GL.DeleteTexture(heightmapTextureInstance);
    }
}

/*
    References

    Box blur. (n.d.). In Wikipedia.
        https://en.wikipedia.org/wiki/Box_blur

    de Vries, J. (n.d.). Textures. LearnOpenGL.
        https://learnopengl.com/Getting-started/Textures

    Khronos Group. (n.d.-a). glDrawElements [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glDrawElements.xhtml

    Khronos Group. (n.d.-b). glGenerateMipmap [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glGenerateMipmap.xhtml

    Khronos Group. (n.d.-c). glTexImage2D [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glTexImage2D.xhtml

    Khronos Group. (n.d.-d). glTexParameter [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/glTexParameter.xhtml

    Paone, J. (2021). Height map. LearnOpenGL.
        https://learnopengl.com/Guest-Articles/2021/Tessellation/Height-map

    Separable filter. (n.d.). In Wikipedia.
        https://en.wikipedia.org/wiki/Separable_filter

    StbSharp. (n.d.). StbImageSharp [Computer software]. GitHub.
        https://github.com/StbSharp/StbImageSharp

    Torrens University Australia. (2025). GPR2 Balloon Hunt [Starter project, GPR202 Assessment 3]. Unpublished course material.
*/
