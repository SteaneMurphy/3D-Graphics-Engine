#version 330 core

layout (location = 0) in vec2 aCorner;      

uniform mat4 model;                         // places and sizes the quad in pixels
uniform mat4 projection;                    // orthographic, pixel coordinates

out vec2 vUV;

void main()
{
    vUV = aCorner;
    gl_Position = vec4(aCorner, 0.0, 1.0) * model * projection;
}