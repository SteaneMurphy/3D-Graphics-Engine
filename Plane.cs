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
    // plane movement
    public float Roll;
    public float RollSpeed = 90f;        // degrees per second
    public float MaxRoll = 60f;
    public float PitchSpeed = 45f;       // degrees per second
    public float BankTurnRate = 1f;      // how hard banking turns the plane

    public ObjectNode node = null!; 
    public ObjectNode propeller = null!;
    public ObjectNode rudder = null!;
    private ObjectNode rollNode = null!;            // holds roll only, so the parts are free to move
    private ObjectNode propellerPivot = null!;      // sits at the propeller hub, holds the spin
    public float PropellerSpeed = 1500f;            // degrees per second
    private ObjectNode rudderPivot = null!;         // sits on the rudder hinge, holds the swing
    public float MaxRudder = 30f;                   // degrees at full bank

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

        propeller = node.childNodes.Find(part => part.name == "P-51_Mustang_Propeller")!;
        rudder = node.childNodes.Find(part => part.name == "P-51_Mustang_Rudder")!;

        // plane → rollNode → parts
        rollNode = new ObjectNode("Roll");
        rollNode.childNodes.AddRange(node.childNodes);
        node.childNodes.Clear();
        node.childNodes.Add(rollNode);

        // move the propeller so its hub sits on the pivot, and put the pivot at the hub
        var (propMin, propMax) = PartBounds(propeller);
        propellerPivot = new ObjectNode("PropellerPivot");
        Vector3 hub = (propMin + propMax) / 2f;
        propellerPivot.position = hub;
        propeller.position = -hub;

        rollNode.childNodes.Remove(propeller);
        rollNode.childNodes.Add(propellerPivot);
        propellerPivot.childNodes.Add(propeller);

        // rudder hinges on its front edge (max Z, since the nose points +Z)
        var (rudMin, rudMax) = PartBounds(rudder);
        Vector3 hinge = new Vector3((rudMin.X + rudMax.X) / 2f, (rudMin.Y + rudMax.Y) / 2f, rudMax.Z);

        rudderPivot = new ObjectNode("RudderPivot");
        rudderPivot.position = hinge;
        rudder.position = -hinge;

        rollNode.childNodes.Remove(rudder);
        rollNode.childNodes.Add(rudderPivot);
        rudderPivot.childNodes.Add(rudder);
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

    // min and max corners of a part's vertices (8 floats per vertex, position first)
    private (Vector3 min, Vector3 max) PartBounds(ObjectNode part)
    {
        List<float> v = part.part!.vertices;
        Vector3 min = new Vector3(v[0], v[1], v[2]);
        Vector3 max = min;

        for (int i = 0; i < v.Count; i += 8)
        {
            Vector3 p = new Vector3(v[i], v[i + 1], v[i + 2]);
            min = Vector3.ComponentMin(min, p);
            max = Vector3.ComponentMax(max, p);
        }

        return (min, max);
    }

    public void Fly(KeyboardState keyboard, float deltaT)
    {
        // A/D bank left/right, level out when neither is held
        if (keyboard.IsKeyDown(Keys.A)) Roll -= RollSpeed * deltaT;
        else if (keyboard.IsKeyDown(Keys.D)) Roll += RollSpeed * deltaT;
        else Roll -= Roll * 2f * deltaT;
        Roll = Math.Clamp(Roll, -MaxRoll, MaxRoll);

        // W/S nose down/up (flight-stick style)
        if (keyboard.IsKeyDown(Keys.W)) Pitch -= PitchSpeed * deltaT;
        if (keyboard.IsKeyDown(Keys.S)) Pitch += PitchSpeed * deltaT;

        // banking is what turns the plane
        Yaw += Roll * BankTurnRate * deltaT;

        // pitch and yaw on the plane node (ObjectNode applies X then Y, the order a plane needs)
        rotation = new Vector3(-Pitch, 180f - Yaw, 0f);

        // roll on the mesh parts: children are rotated before the parent, so roll happens first
        rollNode.rotation = new Vector3(0f, 0f, Roll);

        float spin = (propellerPivot.rotation.Z + PropellerSpeed * deltaT) % 360f;
        propellerPivot.rotation = new Vector3(0f, 0f, spin);
        rudderPivot.rotation = new Vector3(0f, Roll / MaxRoll * MaxRudder, 0f);

        // fly the way the nose points (roll doesn't change where the nose points)
        Matrix4 r = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(rotation.X)) *
                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(rotation.Y));
        Vector3 forward = Vector3.TransformVector(Vector3.UnitZ, r);

        position += forward * FlySpeed * deltaT;
    }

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
