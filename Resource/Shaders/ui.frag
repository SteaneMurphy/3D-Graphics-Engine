#version 330 core

in vec2 vUV;

uniform sampler2D image;

out vec4 fragColour;

void main()
{
    fragColour = texture(image, vUV);
}