using OpenTK.Mathematics;

public static class Utility
{
    public static Vector3 CalculateObjectBounds(List<Vector3> positions)
    {
        Vector3 minValues = positions[0];
        Vector3 maxValues = positions[0];

        foreach(Vector3 position in positions)
        {
            if(position.X < minValues.X) minValues.X = position.X;
            if(position.Y < minValues.Y) minValues.Y = position.Y;
            if(position.Z < minValues.Z) minValues.Z = position.Z;
            if(position.X > maxValues.X) maxValues.X = position.X;
            if(position.Y > maxValues.Y) maxValues.Y = position.Y;
            if(position.Z > maxValues.Z) maxValues.Z = position.Z;
        }

        return maxValues - minValues;   // size of the model along each axis
    }
}