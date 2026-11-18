using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using Assimp;
using Assimp.Configs;
using Assimp.Unmanaged;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using StbImageSharp;

public class Plane
{
    public ObjectNode node = null!;                     // the plane's copy in the scene, created in Spawn

    /*
        Position and rotation live on the scene node, so moving the plane here moves what
        gets drawn directly. Rotation is in degrees. Only valid after Spawn.
    */
    public Vector3 position
    {
        get => node.position;
        set => node.position = value;
    }

    public Vector3 rotation
    {
        get => node.rotation;
        set => node.rotation = value;
    }

    public Vector3 GetPosition()
    {
        return position;
    }

    // Adds a copy of the plane model to the scene at startPos.
    public void Spawn(SceneManager scene, ObjectNode model, Vector3 startPos)
    {
        node = scene.AddObjectToScene(model, startPos);
    }

    private Vector3 up = Vector3.UnitY;
    public Vector3 Up => up;

    private Vector3 front = -Vector3.UnitZ;
    public Vector3 Front => front;

    private Vector3 right = Vector3.UnitX;
    public Vector3 Right => right;

    private float _pitch;
    public float Pitch
    {
        get => _pitch;
        set
        {
            if (value > 89.0f)
            {
                _pitch = 89.0f;
            }
            else if (value <= -89.0f)
            {
                _pitch = -89.0f;
            }
            else
            {
                _pitch = value;
            }
            UpdateVertices();
        }
    }

    private float yaw;
    public float Yaw
    {
        get => yaw;
        set
        {
            yaw = value;
            UpdateVertices();
        }
    }

    public Vector3 Direction => (position + Front);

    private bool firstMove = true;
    private Vector2 lastPos;
    private float Sensitivity = -1f;
    public float FlySpeed = 35.0f;
    public float TurnSpeed = 256.0f;
    public float LiftSpeed = 256.0f;
    public float Turn = 0f;
    public float Lift = 0f;

    public void OnFrameUpdate(MouseState mouse, int viewportW, int viewportH, double deltaT)
    {
        if (firstMove) // this bool variable is initially set to true
        {
            lastPos = new Vector2(mouse.X, mouse.Y);
            firstMove = false;
        }
        else
        {
            //Calculate the offset of the mouse position
            float deltaX = mouse.X - lastPos.X;
            float deltaY = mouse.Y - lastPos.Y;
            lastPos = new Vector2(mouse.X, mouse.Y);

            Turn = ((2.0f / viewportW) * mouse.X) - 1.0f;
            Lift = ((2.0f / viewportH) * mouse.Y) - 1.0f;
            position += new Vector3(0f, Lift * 0.1f, 0f) * LiftSpeed * (float)deltaT;

        }
    }

    public void UpdateVertices()
    {
        front.X = (float)Math.Cos(MathHelper.DegreesToRadians(Pitch)) * (float)Math.Cos(MathHelper.DegreesToRadians(Yaw));
        front.Y = (float)Math.Sin(MathHelper.DegreesToRadians(Pitch));
        front.Z = (float)Math.Cos(MathHelper.DegreesToRadians(Pitch)) * (float)Math.Sin(MathHelper.DegreesToRadians(Yaw));
        front = Vector3.Normalize(front);

        right = Vector3.Normalize(Vector3.Cross(Front, Vector3.UnitY));
        up = Vector3.Normalize(Vector3.Cross(Right, Front));
    }

    public void Spawn()
    {
        
    }
}
