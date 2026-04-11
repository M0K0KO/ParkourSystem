using System.Collections.Generic;
using System.Diagnostics; // [Conditional] 사용을 위해 필요
using UnityEngine;

public enum DebugProbeType { Point, Line, Sphere, Capsule, Arrow }
public enum DebugDrawType { Frame, Durational, Persistent }

public static class PhysicsDebug
{
    private static HashSet<string> hiddenGroups = new HashSet<string>();

    private class PhysicsDebugManager : MonoBehaviour
    {
        public List<DebugProbe> activeProbes = new List<DebugProbe>();

        private void LateUpdate()
        {
            for (int i = activeProbes.Count - 1; i >= 0; i--)
            {
                var probe = activeProbes[i];
                bool shouldRemove = false;

                if (probe.DrawMode == DebugDrawType.Frame)
                {
                    if (probe.IsFixed)
                    {
                        if (Time.fixedTime > probe.CreatedFixedTime)
                            shouldRemove = true;
                    }
                    else
                    {
                        if (Time.frameCount > probe.CreatedFrame)
                            shouldRemove = true;
                    }
                }
                else if (probe.DrawMode == DebugDrawType.Durational)
                {
                    probe.RemainingTime -= Time.deltaTime;
                    if (probe.RemainingTime <= 0)
                        shouldRemove = true;
                }

                if (shouldRemove)
                {
                    activeProbes.RemoveAt(i);
                    continue; 
                }

                if (!hiddenGroups.Contains(probe.GroupName))
                {
                    DrawProbe(probe);
                }
            }
        }

        private void DrawProbe(DebugProbe probe)
        {
            Color color = probe.IsHit
                ? (probe.CustomHitColor ?? Color.green)
                : (probe.CustomMissColor ?? Color.red);

            switch (probe.Type)
            {
                case DebugProbeType.Line:
                    UnityEngine.Debug.DrawLine(probe.StartPos, probe.EndPos, color, 0f, false);
                    break;
                case DebugProbeType.Sphere:
                    DrawWireSphereCast(probe, color);
                    break;
                case DebugProbeType.Capsule:
                    DrawWireCapsuleCast(probe, color);
                    break;
                case DebugProbeType.Arrow:
                    DrawWireArrow(probe, color);
                    break;
            }
        }

        // --- 내부 드로잉 로직 (기존과 동일) ---
        private void DrawWireSphereCast(DebugProbe probe, Color color)
        {
            DrawWireSphere(probe.StartPos, probe.Radius, color);
            if (probe.StartPos != probe.EndPos)
            {
                DrawWireSphere(probe.EndPos, probe.Radius, color);
                Vector3 dir = (probe.EndPos - probe.StartPos).normalized;
                Vector3 up = Vector3.Cross(dir, Vector3.right).normalized;
                if (up == Vector3.zero) up = Vector3.Cross(dir, Vector3.forward).normalized;
                Vector3 right = Vector3.Cross(dir, up).normalized;

                UnityEngine.Debug.DrawLine(probe.StartPos + up * probe.Radius, probe.EndPos + up * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos - up * probe.Radius, probe.EndPos - up * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos + right * probe.Radius, probe.EndPos + right * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos - right * probe.Radius, probe.EndPos - right * probe.Radius, color, 0f, false);
            }
        }

        private void DrawWireSphere(Vector3 center, float radius, Color color)
        {
            int segments = 12;
            int rings = 2;
            for (int r = -rings; r <= rings; r++)
            {
                float v = r / (float)(rings + 1);
                float lat = v * Mathf.PI * 0.5f;
                float y = Mathf.Sin(lat) * radius;
                float ringRadius = Mathf.Cos(lat) * radius;
                DrawCircle(center + Vector3.up * y, Vector3.up, ringRadius, color, segments);
            }
            for (int i = 0; i < segments; i++)
            {
                float lon = i * Mathf.PI * 2f / segments;
                Vector3 axis = new Vector3(Mathf.Cos(lon), 0, Mathf.Sin(lon));
                DrawCircle(center, axis, radius, color, segments);
            }
        }

        private void DrawCircle(Vector3 center, Vector3 normal, float radius, Color color, int segments)
        {
            normal.Normalize();
            Vector3 tangent = Vector3.Cross(normal, Vector3.up);
            if (tangent.sqrMagnitude < 0.001f)
                tangent = Vector3.Cross(normal, Vector3.right);
            tangent.Normalize();
            Vector3 bitangent = Vector3.Cross(normal, tangent);
            Vector3 prev = center + tangent * radius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 next = center + (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * radius;
                UnityEngine.Debug.DrawLine(prev, next, color, 0f, false);
                prev = next;
            }
        }

        private void DrawWireCapsuleCast(DebugProbe probe, Color color)
        {
            DrawWireCapsule(probe.StartPos, probe.StartPos2, probe.Radius, color);
            if (probe.StartPos != probe.EndPos)
            {
                DrawWireCapsule(probe.EndPos, probe.EndPos2, probe.Radius, color);
                Vector3 dir = (probe.EndPos - probe.StartPos).normalized;
                Vector3 up = Vector3.Cross(dir, Vector3.right).normalized;
                if (up == Vector3.zero) up = Vector3.Cross(dir, Vector3.forward).normalized;
                Vector3 right = Vector3.Cross(dir, up).normalized;

                UnityEngine.Debug.DrawLine(probe.StartPos + up * probe.Radius, probe.EndPos + up * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos - up * probe.Radius, probe.EndPos - up * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos + right * probe.Radius, probe.EndPos + right * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos - right * probe.Radius, probe.EndPos - right * probe.Radius, color, 0f, false);

                UnityEngine.Debug.DrawLine(probe.StartPos2 + up * probe.Radius, probe.EndPos2 + up * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos2 - up * probe.Radius, probe.EndPos2 - up * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos2 + right * probe.Radius, probe.EndPos2 + right * probe.Radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(probe.StartPos2 - right * probe.Radius, probe.EndPos2 - right * probe.Radius, color, 0f, false);
            }
        }

        private void DrawWireCapsule(Vector3 p1, Vector3 p2, float radius, Color color)
        {
            DrawWireSphere(p1, radius, color);
            DrawWireSphere(p2, radius, color);
            Vector3 dir = p2 - p1;
            if (dir.sqrMagnitude > 0.001f)
            {
                dir.Normalize();
                Vector3 forward = Vector3.Cross(dir, Vector3.right).normalized;
                if (forward == Vector3.zero) forward = Vector3.Cross(dir, Vector3.forward).normalized;
                Vector3 right = Vector3.Cross(dir, forward).normalized;

                UnityEngine.Debug.DrawLine(p1 + forward * radius, p2 + forward * radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(p1 - forward * radius, p2 - forward * radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(p1 + right * radius, p2 + right * radius, color, 0f, false);
                UnityEngine.Debug.DrawLine(p1 - right * radius, p2 - right * radius, color, 0f, false);
            }
        }

        private void DrawWireArrow(DebugProbe probe, Color color)
        {
            Vector3 start = probe.StartPos;
            Vector3 end = probe.EndPos;
            float headSize = probe.Radius;
            Vector3 dir = end - start;
            float length = dir.magnitude;
            if (length < 0.001f) return;
            dir /= length;

            Vector3 up = Vector3.Cross(dir, Vector3.right).normalized;
            if (up == Vector3.zero) up = Vector3.Cross(dir, Vector3.forward).normalized;
            Vector3 right = Vector3.Cross(dir, up).normalized;

            float lineThickness = headSize * 0.15f;
            Vector3 cylinderBase = end - dir * headSize;

            UnityEngine.Debug.DrawLine(start, cylinderBase, color, 0f, false);
            UnityEngine.Debug.DrawLine(start + up * lineThickness, cylinderBase + up * lineThickness, color, 0f, false);
            UnityEngine.Debug.DrawLine(start - up * lineThickness, cylinderBase - up * lineThickness, color, 0f, false);
            UnityEngine.Debug.DrawLine(start + right * lineThickness, cylinderBase + right * lineThickness, color, 0f, false);
            UnityEngine.Debug.DrawLine(start - right * lineThickness, cylinderBase - right * lineThickness, color, 0f, false);

            Vector3 cylinderTop = end;
            float cylinderRadius = headSize * 0.5f;

            DrawCircle(cylinderBase, dir, cylinderRadius, color, 12);
            DrawCircle(cylinderTop, dir, cylinderRadius, color, 12);

            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI / 2f;
                Vector3 offset = (up * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * cylinderRadius;
                UnityEngine.Debug.DrawLine(cylinderBase + offset, cylinderTop + offset, color, 0f, false);
            }
        }
    }

    private class DebugProbe
    {
        public string GroupName;
        public DebugProbeType Type;
        public DebugDrawType DrawMode;
        public float RemainingTime;

        public bool IsFixed;
        public float CreatedFixedTime;
        public int CreatedFrame;

        public Vector3 StartPos;
        public Vector3 EndPos;
        public float Radius;
        public Vector3 StartPos2;
        public Vector3 EndPos2;

        public bool IsHit;
        public Color? CustomHitColor;
        public Color? CustomMissColor;
    }

    private static PhysicsDebugManager manager;

    // 빌드에서 완전히 제외되도록 Conditional 속성 부여
    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    private static void Init()
    {
        if (manager == null)
        {
            GameObject go = new GameObject("[PhysicsDebugManager]");
            manager = go.AddComponent<PhysicsDebugManager>();
            GameObject.DontDestroyOnLoad(go);
        }
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void SetGroupVisible(string groupName, bool isVisible)
    {
        if (isVisible) hiddenGroups.Remove(groupName);
        else hiddenGroups.Add(groupName);
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void ClearPersistent()
    {
        if (manager != null)
            manager.activeProbes.RemoveAll(p => p.DrawMode == DebugDrawType.Persistent);
    }

    // --- 공통 프로브 추가 유틸리티 (여기서 FixedUpdate 덜덜거림을 완벽히 보정) ---
    private static void AddProbe(DebugProbe probe)
    {
        Init();

        // FixedUpdate에서 Frame 모드로 그릴 경우, 물리 틱타임만큼 수명을 강제로 보장하여 Jitter 현상 방지
        if (probe.DrawMode == DebugDrawType.Frame)
        {
            probe.IsFixed = Time.inFixedTimeStep;
            probe.CreatedFixedTime = Time.fixedTime;
            probe.CreatedFrame = Time.frameCount;
        }

        manager.activeProbes.Add(probe);
    }

    // =======================================================================
    // 아래부터는 "그리기 전용" API 입니다. 물리 판정은 하지 않습니다.
    // =======================================================================

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawRaycast(Vector3 origin, Vector3 direction, bool isHit, Vector3 hitPoint, float maxDistance, string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        AddProbe(new DebugProbe
        {
            GroupName = groupName,
            Type = DebugProbeType.Line,
            DrawMode = drawType,
            RemainingTime = duration,
            StartPos = origin,
            EndPos = isHit ? hitPoint : origin + direction.normalized * maxDistance,
            IsHit = isHit,
            CustomHitColor = hitColor,
            CustomMissColor = missColor
        });
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawSphereCast(Vector3 origin, float radius, Vector3 direction, bool isHit, float distance, float maxDistance, string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        float hitDist = isHit ? distance : maxDistance;
        AddProbe(new DebugProbe
        {
            GroupName = groupName,
            Type = DebugProbeType.Sphere,
            DrawMode = drawType,
            RemainingTime = duration,
            StartPos = origin,
            EndPos = origin + direction.normalized * hitDist,
            Radius = radius,
            IsHit = isHit,
            CustomHitColor = hitColor,
            CustomMissColor = missColor
        });
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawCapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 direction, bool isHit, float distance, float maxDistance, string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? hitColor = null, Color? missColor = null)
    {
        Vector3 moveDelta = direction.normalized * (isHit ? distance : maxDistance);
        AddProbe(new DebugProbe
        {
            GroupName = groupName,
            Type = DebugProbeType.Capsule,
            DrawMode = drawType,
            RemainingTime = duration,
            StartPos = p1,
            StartPos2 = p2,
            EndPos = p1 + moveDelta,
            EndPos2 = p2 + moveDelta,
            Radius = radius,
            IsHit = isHit,
            CustomHitColor = hitColor,
            CustomMissColor = missColor
        });
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawSphere(Vector3 position, float radius, string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? color = null)
    {
        AddProbe(new DebugProbe
        {
            GroupName = groupName,
            Type = DebugProbeType.Sphere,
            DrawMode = drawType,
            RemainingTime = duration,
            StartPos = position,
            EndPos = position,
            Radius = radius,
            IsHit = true,
            CustomHitColor = color ?? Color.green
        });
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawCapsule(Vector3 p1, Vector3 p2, float radius, string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? color = null)
    {
        AddProbe(new DebugProbe
        {
            GroupName = groupName,
            Type = DebugProbeType.Capsule,
            DrawMode = drawType,
            RemainingTime = duration,
            StartPos = p1,
            StartPos2 = p2,
            EndPos = p1,
            EndPos2 = p2,
            Radius = radius,
            IsHit = true,
            CustomHitColor = color ?? Color.green
        });
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawArrow(Vector3 start, Vector3 end, float headSize = 0.3f, string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? color = null)
    {
        AddProbe(new DebugProbe
        {
            GroupName = groupName,
            Type = DebugProbeType.Arrow,
            DrawMode = drawType,
            RemainingTime = duration,
            StartPos = start,
            EndPos = end,
            Radius = headSize,
            IsHit = true,
            CustomHitColor = color ?? Color.green
        });
    }

    [Conditional("UNITY_EDITOR")]
    [Conditional("DEVELOPMENT_BUILD")]
    public static void DrawVector(Vector3 origin, Vector3 vector, float headSize = 0.2f, string groupName = "Default", DebugDrawType drawType = DebugDrawType.Frame, float duration = 2f, Color? color = null)
    {
        if (vector.sqrMagnitude < 0.0001f) return;

        AddProbe(new DebugProbe
        {
            GroupName = groupName,
            Type = DebugProbeType.Arrow,
            DrawMode = drawType,
            RemainingTime = duration,
            StartPos = origin,
            EndPos = origin + vector, // 원점에서 벡터만큼 더한 위치가 끝점
            Radius = headSize,
            IsHit = true,
            CustomHitColor = color ?? Color.yellow // 벡터는 기본적으로 노란색으로 설정 (구분 용이)
        });
    }
}