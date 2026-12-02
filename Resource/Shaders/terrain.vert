#version 330 core

/*
    Terrain vertex shader. Each vertex arrives as a flat (x, z) grid point, and its
    height is read from the heightmap texture here on the GPU. Outputs the same values
    as shader.vert, so shader.frag can light and texture the terrain.
*/

layout (location = 0) in vec2 aXZ;          // world x, z of this grid point

uniform mat4 model;
uniform mat4 view;
uniform mat4 projection;

uniform sampler2D heightMap;                // R32f texture, one 0-1 height per texel
uniform float heightScale;                  // turns 0-1 into world units
uniform float terrainSize;                  // world size of the map (2048)

out vec3 vNorm;
out vec2 vUV;
out vec3 vWorldPos;

void main()
{
    vec2 uv = aXZ / terrainSize;                            // 0..2048 -> 0..1 texture coordinates
    float h = texture(heightMap, uv).r * heightScale;       // the height lookup that used to happen on the CPU

    vec4 worldPos = vec4(aXZ.x, h, aXZ.y, 1.0) * model;
    gl_Position = worldPos * view * projection;

    // vNorm = vec3(0.0, 1.0, 0.0);                            // flat for now; normals from neighbouring heights come next

    vec2 texelStep = 1.0 / vec2(textureSize(heightMap, 0));           // one texel in uv space
    float worldSpacing = terrainSize * texelStep.x;                     // one texel in world units

    float heightLeft  = texture(heightMap, uv - vec2(texelStep.x, 0.0)).r * heightScale;
    float heightRight = texture(heightMap, uv + vec2(texelStep.x, 0.0)).r * heightScale;
    float heightDown  = texture(heightMap, uv - vec2(0.0, texelStep.y)).r * heightScale;
    float heightUp    = texture(heightMap, uv + vec2(0.0, texelStep.y)).r * heightScale;

    // slope in x and z tilts the normal away from "straight up"
    vNorm = normalize(vec3(heightLeft - heightRight, 2.0 * worldSpacing, heightDown - heightUp));

    vUV = uv;                                               // diffuse.png covers the whole map, like the old terrain
    vWorldPos = worldPos.xyz;
}

/*
    References

    de Vries, J. (n.d.). Coordinate systems. LearnOpenGL.
        https://learnopengl.com/Getting-started/Coordinate-Systems

    Finite difference. (n.d.). In Wikipedia.
        https://en.wikipedia.org/wiki/Finite_difference

    Khronos Group. (n.d.-a). normalize [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/normalize.xhtml

    Khronos Group. (n.d.-b). texture [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/texture.xhtml

    Khronos Group. (n.d.-c). textureSize [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/textureSize.xhtml

    Normal (geometry). (n.d.). In Wikipedia.
        https://en.wikipedia.org/wiki/Normal_(geometry)

    Paone, J. (2021). Height map. LearnOpenGL.
        https://learnopengl.com/Guest-Articles/2021/Tessellation/Height-map
*/
