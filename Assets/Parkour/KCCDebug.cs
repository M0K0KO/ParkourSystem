using System.Diagnostics;
using UnityEngine;

public static class KCCDebug
{
    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawBounceAndSlide(Vector3 hitPoint, Vector3 normal, Vector3 slideStartPos, Vector3 slideVector, int bounceIndex)
    {
        PhysicsDebug.DrawArrow(hitPoint, hitPoint + normal * 2f, 0.05f, "Hit Normal", DebugDrawType.Frame, 0f, Color.red);

        PhysicsDebug.DrawArrow(
            start: slideStartPos,
            end: slideStartPos + slideVector,
            headSize: 0.1f,
            groupName: "Slide Trajectory",
            drawType: DebugDrawType.Frame,
            duration: 0f,
            color: Color.cyan
        );
    }

    public static Color GetBounceColor(int bounceIndex)
    {
        switch (bounceIndex)
        {
            case 0: return Color.green;
            case 1: return Color.yellow;
            case 2: return new Color(1f, 0.5f, 0f); 
            default: return Color.magenta;
        }
    }
}