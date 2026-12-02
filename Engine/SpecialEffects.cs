using OpenTK.Mathematics;

public class SpecialEffects()
{
    public int fogMode = 0;                 // 0: no fog, 1: linear, 2: exponential, 3: exponential squared
    public Vector3 fogColour = new Vector3(0.72f, 0.87f, 0.94f);
    public float fogDensity = 0.003f;
    public float fogStart = 200f;
    public float fogEnd = 1500f;

    public void ChangeFogEffect()
    {
        if (fogMode == 0)
        {
            fogMode = 1;
        }
        else if (fogMode == 1)
        {
            fogMode = 2;
        }
        else if (fogMode == 2)
        {
            fogMode = 3;
        }
        else if (fogMode == 3)
        {
            fogMode = 0;
        }
    }
}

/*
    References

    Microsoft. (n.d.). Fog formulas (Direct3D 9). Microsoft Learn.
        https://learn.microsoft.com/en-us/windows/win32/direct3d9/fog-formulas
*/
