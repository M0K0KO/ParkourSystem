using UnityEngine;

// 실제 인게임 로직에서 사용하는 유틸리티 래퍼 클래스
public static class MokoPhysics
{
    public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hitInfo, float maxDistance, int layerMask,
        string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        // 1. 진짜 물리 연산
        bool isHit = Physics.Raycast(origin, direction, out hitInfo, maxDistance, layerMask);

        // 2. 렌더링 호출 (빌드 시 이 줄은 자동 삭제됨)
        PhysicsDebug.DrawRaycast(origin, direction, isHit, hitInfo.point, maxDistance, groupName, drawType, duration, hitColor, missColor);

        return isHit;
    }

    public static bool SphereCast(Vector3 origin, float radius, Vector3 direction, out RaycastHit hitInfo, float maxDistance, int layerMask,
        string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        bool isHit = Physics.SphereCast(origin, radius, direction, out hitInfo, maxDistance, layerMask);
        PhysicsDebug.DrawSphereCast(origin, radius, direction, isHit, hitInfo.distance, maxDistance, groupName, drawType, duration, hitColor, missColor);
        return isHit;
    }

    public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction, out RaycastHit hitInfo, float maxDistance, int layerMask,
        string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        bool isHit = Physics.CapsuleCast(point1, point2, radius, direction, out hitInfo, maxDistance, layerMask);
        PhysicsDebug.DrawCapsuleCast(point1, point2, radius, direction, isHit, hitInfo.distance, maxDistance, groupName, drawType, duration, hitColor, missColor);
        return isHit;
    }

    // --- NonAlloc 버전 ---
    // PhysicsDebug를 그리기 전용으로 뺐기 때문에, NonAlloc의 복잡한 로직을 렌더러에 넘기지 않고 여기서 거리만 계산해서 깔끔하게 그릴 수 있습니다.

    public static int SphereCastNonAlloc(Vector3 origin, float radius, Vector3 direction, RaycastHit[] results, float maxDistance, int layerMask,
        string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        int hitCount = Physics.SphereCastNonAlloc(origin, radius, direction, results, maxDistance, layerMask);
        bool isHit = hitCount > 0;

        float closestDistance = maxDistance;
        if (isHit)
        {
            for (int i = 0; i < hitCount; i++)
            {
                if (results[i].distance < closestDistance) closestDistance = results[i].distance;
            }
        }

        PhysicsDebug.DrawSphereCast(origin, radius, direction, isHit, closestDistance, maxDistance, groupName, drawType, duration, hitColor, missColor);
        return hitCount;
    }

    public static int CapsuleCastNonAlloc(Vector3 point1, Vector3 point2, float radius, Vector3 direction, RaycastHit[] results, float maxDistance, int layerMask,
        string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        int hitCount = Physics.CapsuleCastNonAlloc(point1, point2, radius, direction, results, maxDistance, layerMask);
        bool isHit = hitCount > 0;

        float closestDistance = maxDistance;
        if (isHit)
        {
            for (int i = 0; i < hitCount; i++)
            {
                if (results[i].distance < closestDistance) closestDistance = results[i].distance;
            }
        }

        PhysicsDebug.DrawCapsuleCast(point1, point2, radius, direction, isHit, closestDistance, maxDistance, groupName, drawType, duration, hitColor, missColor);
        return hitCount;
    }
}