#version 330 core

in vec2 vUV;

uniform sampler2D image;

out vec4 fragColour;

void main()
{
    fragColour = texture(image, vUV);
}

/*
    References

    de Vries, J. (n.d.-a). Blending. LearnOpenGL.
        https://learnopengl.com/Advanced-OpenGL/Blending

    de Vries, J. (n.d.-b). Textures. LearnOpenGL.
        https://learnopengl.com/Getting-started/Textures

    Khronos Group. (n.d.). texture [OpenGL 4 reference page].
        https://registry.khronos.org/OpenGL-Refpages/gl4/html/texture.xhtml
*/
