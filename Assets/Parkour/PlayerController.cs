using System;
using UnityEngine;
using UnityEngine.UIElements;
using static UnityEditor.PlayerSettings;
using static UnityEngine.UI.Image;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private Rigidbody rb;
    [SerializeField] private CapsuleCollider capsule;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 6f;
    [SerializeField] private float runSpeedMultiplier = 1.7f;
    [SerializeField] private float airAcceleration = 4f;
    [SerializeField] private float groundAcceleration = 30f;
    [SerializeField] private float groundDeceleration = 40f;
    [SerializeField] private AnimationCurve accelerationCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("SnapUp Settings")]
    [SerializeField] private float stepHeight = 0.35f;
    [SerializeField] private float stepForwardExtra = 0.05f;
    [SerializeField] private float stepDownProbe = 0.6f;
    [SerializeField] private float minStepDepth = 0.05f;
    [SerializeField] private float maxStepSlopeAngle = 50f;

    [Header("SnapDown Settings")]
    [SerializeField] private float snapDownDistance = 0.3f;
    [SerializeField] private float maxSnapDownSpeed = 5f;
    [SerializeField] private float maxSnapAngleChange = 40f;
    [SerializeField] private float snapDownTimeLimit = 0.1f;

    [Header("Gravity Settings")]
    [SerializeField] private float gravity = 20f;
    [SerializeField] private float jumpHeight = 2f;

    [Header("GroundCheck Settings")]
    [SerializeField] private float maxGroundCheckDistance = 0.1f;
    [SerializeField] private float maxWalkableSlopeAngle = 50f;
    [SerializeField] private float maxFallSpeed = 40f;

    [Header("Sweep Settings")]
    [SerializeField] private float maxSweepDistance = 0.1f;
    [SerializeField] private LayerMask groundLayerMask;
    [SerializeField] private float skinWidth = 0.01f;
    [SerializeField] private int maxBounces = 3;

    [Header("Depenetration Settings")]
    [SerializeField] private int maxDepenetrationIterations = 4;

    [Header("Debug Draw")]
    [SerializeField] private bool enableSweepDebug;
    [SerializeField] private bool enableGroundCheckDebug;
    [SerializeField] private bool enableSnapDownDebug;
    [SerializeField] private bool enableStepUpDebug;

    private Camera _camera;

    private Vector3 _baseVelocity;
    private Vector3 _physicsVelocity;
    private bool _justJumped;
    private float _airborneTimer;

    private bool _wasGrounded;
    private bool _isGrounded;
    private Vector3 _groundNormal;

    private Vector3 _inputDir;
    private bool _jumpPressed;
    private bool _jumping;

    private float _ungroundedTimer;

    private Collider[] _penetrationOverlaps = new Collider[10];

    private void Awake()
    {
        _camera = Camera.main;
    }


    private void Update()
    {
        PhysicsDebug.SetGroupVisible("Sweep", enableSweepDebug);
        PhysicsDebug.SetGroupVisible("GroundCheck", enableGroundCheckDebug);
        PhysicsDebug.SetGroupVisible("SnapDown", enableSnapDownDebug);
        PhysicsDebug.SetGroupVisible("StepUp", enableStepUpDebug);


        _inputDir = PlayerInputManager.instance.GetRelativeInputDirection(_camera.transform);

        if (PlayerInputManager.instance.jumpInput)
        {
            _jumpPressed = true;
            PlayerInputManager.instance.ConsumeJumpInput();
        }

    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        _justJumped = false;

        UpdateUngroundedTimer(dt);

        Vector3 currentPosition = rb.position;
        currentPosition = ResolvePenetration(currentPosition);

        float speed = PlayerInputManager.instance.runInput
            ? moveSpeed * runSpeedMultiplier
            : moveSpeed;

        bool wasGroundedBefore = _isGrounded;
        UpdateGroundState(currentPosition);

        HandleGroundingChange(wasGroundedBefore, _isGrounded);

        UpdateVelocity(dt, speed);

        Vector3 lastHitNormal = Vector3.zero;
        Vector3 finalVelocity = _baseVelocity + _physicsVelocity;
        currentPosition = PerformMovement(currentPosition, finalVelocity, dt, out lastHitNormal);

        currentPosition = TrySnapDown(currentPosition, speed);

        if (lastHitNormal != Vector3.zero && !IsWalkable(lastHitNormal))
        {
            Vector3 wallNormalXZ = new Vector3(lastHitNormal.x, 0, lastHitNormal.z).normalized;

            _baseVelocity = Vector3.ProjectOnPlane(_baseVelocity, wallNormalXZ);

            Vector3 hPhys = new Vector3(_physicsVelocity.x, 0, _physicsVelocity.z);
            hPhys = Vector3.ProjectOnPlane(hPhys, wallNormalXZ);

            _physicsVelocity.x = hPhys.x;
            _physicsVelocity.z = hPhys.z;
        }

        //ResetStuckGravity(rb.position, currentPosition, finalVelocity, dt, lastHitNormal);

        rb.MovePosition(currentPosition);
    }

    private void HandleGroundingChange(bool wasGrounded, bool isGrounded)
    {
        if (!wasGrounded && isGrounded)
        {
            _baseVelocity = new Vector3(_physicsVelocity.x, 0f, _physicsVelocity.z);
            _physicsVelocity = Vector3.zero;
        }
        else if (wasGrounded && !_isGrounded)
        {
            _physicsVelocity = _baseVelocity;
            _baseVelocity = Vector3.zero;
        }
    }

    private void UpdateGroundState(Vector3 position)
    {
        _wasGrounded = _isGrounded;

        if (_ungroundedTimer > 0f)
        {
            _isGrounded = false;
            return;
        }

        if (!TryGetGroundHit(position, out RaycastHit capsuleHit))
        {
            _isGrounded = false;
            _groundNormal = Vector3.up;
            return;
        }
        else
        {
            Vector3 normal = GetGroundNormal(position, capsuleHit);

            if (IsWalkable(normal))
            {
                _isGrounded = true;
                _groundNormal = normal;

                _jumping = false;

                return;
            }
        }
        _isGrounded = false;
    }

    private Vector3 GetGroundNormal(Vector3 position, RaycastHit capsuleHit)
    {
        float actualHitDistance = (capsule.height * 0.5f) + capsuleHit.distance + skinWidth;
        float rayDistance = actualHitDistance + 0.05f;

        if (_inputDir.sqrMagnitude > Mathf.Epsilon)
        {
            Vector3 offset = _inputDir.normalized * capsule.radius * 0.25f;

            if (MokoPhysics.Raycast(
                position + capsule.center + offset,
                Vector3.down,
                out RaycastHit forwardHit,
                rayDistance + 0.1f,
                groundLayerMask, "GroundCheck") && IsWalkable(forwardHit.normal))
            {
                return forwardHit.normal;
            }
        }

        if (MokoPhysics.Raycast(
            position + capsule.center,
            Vector3.down, out RaycastHit centerHit,
            rayDistance, groundLayerMask, "GroundCheck") && IsWalkable(centerHit.normal))
        {
            return centerHit.normal;
        }

        return capsuleHit.normal;
    }

    private bool TryGetGroundHit(Vector3 position, out RaycastHit hit)
    {
        float castRadius = capsule.radius - skinWidth;

        Vector3 capsuleTop =
            position + capsule.center +
            Vector3.up * (capsule.height * 0.5f - castRadius);

        Vector3 capsuleBottom =
            position + capsule.center -
            Vector3.up * (capsule.height * 0.5f - castRadius);

        return MokoPhysics.CapsuleCast(
            capsuleTop,
            capsuleBottom,
            castRadius,
            Vector3.down,
            out hit,
            maxGroundCheckDistance,
            groundLayerMask,
            "GroundCheck");
    }
    private bool TryGetSnapDownHit(Vector3 position, out RaycastHit hit)
    {
        float castRadius = capsule.radius - skinWidth;

        Vector3 capsuleTop =
            position + capsule.center +
            Vector3.up * (capsule.height * 0.5f - castRadius);

        Vector3 capsuleBottom =
            position + capsule.center -
            Vector3.up * (capsule.height * 0.5f - castRadius);

        return MokoPhysics.CapsuleCast(
            capsuleTop,
            capsuleBottom,
            castRadius,
            Vector3.down,
            out hit,
            snapDownDistance,
            groundLayerMask,
            "SnapDown");
    }

    private void UpdateUngroundedTimer(float deltaTime)
    {
        if (_ungroundedTimer > 0f)
            _ungroundedTimer -= deltaTime;

        if (!_isGrounded)
        {
            _airborneTimer += deltaTime;
        }
        else
        {
            _airborneTimer = 0f;
        }
    }

    private void UpdateVelocity(float deltaTime, float speed)
    {
        if (_isGrounded)
            UpdateGroundVelocity(speed);
        else
            UpdateAirVelocity(speed, deltaTime);

        HandleJump();
    }

    private void UpdateGroundVelocity(float speed)
    {
        _physicsVelocity.x = 0;
        _physicsVelocity.z = 0;
        if (_physicsVelocity.y < 0f)
            _physicsVelocity.y = 0f;

        /*
        if (_inputDir.sqrMagnitude <= Mathf.Epsilon)
        {
            _baseVelocity = Vector3.zero;
            return;
        }

        _baseVelocity = Vector3.ProjectOnPlane(_inputDir, _groundNormal).normalized * speed;
        */

        Vector3 targetVelocity = Vector3.ProjectOnPlane(_inputDir, _groundNormal).normalized * speed;
        float currentSpeedRatio = _baseVelocity.magnitude / (speed + 0.001f);

        float accelMultiplier = accelerationCurve.Evaluate(currentSpeedRatio);

        float accelRate = (_inputDir.sqrMagnitude > Mathf.Epsilon) ? groundAcceleration : groundDeceleration;

        _baseVelocity = Vector3.MoveTowards(_baseVelocity, targetVelocity, accelRate * accelMultiplier * Time.fixedDeltaTime);

        if (_inputDir.sqrMagnitude <= Mathf.Epsilon && _baseVelocity.sqrMagnitude < 0.01f)
        {
            _baseVelocity = Vector3.zero;
        }
    }

    private void UpdateAirVelocity(float speed, float deltaTime)
    {
        _baseVelocity = Vector3.zero;

        _physicsVelocity.y -= gravity * deltaTime;
        _physicsVelocity.y = Mathf.Max(_physicsVelocity.y, -maxFallSpeed);

        if (_inputDir.sqrMagnitude > Mathf.Epsilon)
        {
            Vector3 filteredInput = _inputDir;

            if (_wasGrounded == false && _isGrounded == false)
            {
                float dot = Vector3.Dot(filteredInput, _groundNormal); 
                if (dot < 0) 
                {
                    filteredInput = Vector3.ProjectOnPlane(filteredInput, _groundNormal);
                }
            }

            Vector3 desiredXZ = new Vector3(filteredInput.x * speed, 0f, filteredInput.z * speed);
            Vector3 currentXZ = new Vector3(_physicsVelocity.x, 0f, _physicsVelocity.z);

            Vector3 newXZ = Vector3.MoveTowards(currentXZ, desiredXZ, airAcceleration * deltaTime);

            _physicsVelocity.x = newXZ.x;
            _physicsVelocity.z = newXZ.z;
        }
    }

    private void HandleJump()
    {
        if (!_jumpPressed)
            return;

        _jumpPressed = false;

        if (!_isGrounded)
            return;

        _isGrounded = false;
        _justJumped = true;
        _jumping = true;
        _ungroundedTimer = 0.15f;

        _physicsVelocity.x = _baseVelocity.x;
        _physicsVelocity.z = _baseVelocity.z;
        _physicsVelocity.y = Mathf.Sqrt(jumpHeight * 2f * gravity);

        _baseVelocity = Vector3.zero;
    }

    private Vector3 PerformMovement(Vector3 startPosition, Vector3 finalVelocity, float deltaTime, out Vector3 lastHitNormal)
    {
        Vector3 currentPosition = startPosition;
        Vector3 remainingMovement = finalVelocity * deltaTime;
        lastHitNormal = Vector3.zero;

        for (int i = 0; i < maxBounces; i++)
        {
            if (remainingMovement.sqrMagnitude < 0.000001f)
                break;

            currentPosition = PerformBounce(
                currentPosition,
                ref remainingMovement,
                ref lastHitNormal);

            if (remainingMovement == Vector3.zero)
                break;
        }

        return currentPosition;
    }

    private Vector3 PerformBounce(
        Vector3 currentPosition,
        ref Vector3 remainingMovement,
        ref Vector3 lastHitNormal)
    {
        float distance = remainingMovement.magnitude;
        Vector3 direction = remainingMovement / distance;

        RaycastHit? hit = SweepDesiredDirection(
            currentPosition,
            direction,
            distance + skinWidth);
        PhysicsDebug.DrawSphere(hit.GetValueOrDefault().point, 0.25f);

        if (!hit.HasValue)
        {
            currentPosition += remainingMovement;
            remainingMovement = Vector3.zero;
            return currentPosition;
        }

        if (!IsWalkable(hit.Value.normal) && _isGrounded)
        {
            if (TryStepUp(currentPosition, direction, distance, out var stepped))
            {
                currentPosition = stepped;
                remainingMovement = Vector3.zero;

                _physicsVelocity.y = 0;
                _baseVelocity.y = 0;

                return currentPosition;
            }
        }

        return ResolveCollision(
            currentPosition,
            hit.Value,
            ref remainingMovement,
            ref lastHitNormal);
    }

    private Vector3 ResolveCollision(
    Vector3 currentPosition,
    RaycastHit hit,
    ref Vector3 remainingMovement,
    ref Vector3 lastHitNormal)
    {
        float safeDistance = Mathf.Max(0f, hit.distance - skinWidth);
        Vector3 moveDirection = remainingMovement.normalized;

        PhysicsDebug.DrawVector(currentPosition, remainingMovement, 0.1f, "CollisionResolution", DebugDrawType.Frame, 0f, Color.gray);

        currentPosition += moveDirection * safeDistance;
        remainingMovement -= moveDirection * safeDistance;

        if (IsOpposingCorner(hit.normal, lastHitNormal))
        {
            remainingMovement = Vector3.zero;
            return currentPosition;
        }

        if (!IsWalkable(hit.normal))
        {
            float originalY = remainingMovement.y;

            Vector3 slide = Vector3.ProjectOnPlane(remainingMovement, hit.normal);

            if (originalY <= 0 && slide.y > 0)
            {
                // 이때만 Y를 0으로 꺾어. 
                // 이렇게 하면 평지에서 벽에 박아도 위로 안 튀고 옆으로만 미끄러져.
                slide.y = 0;

                // Y를 0으로 만들었으면 수평 속도가 죽지 않게 다시 한번 보정해줘야 함
                // (벽의 수평 방향으로만 힘을 다시 모아줌)
                Vector3 wallHorizontal = Vector3.ProjectOnPlane(slide, Vector3.up).normalized;
                slide = wallHorizontal * slide.magnitude;
            }

            remainingMovement = slide;

            /*
            Vector3 verticalMove = new Vector3(0f, remainingMovement.y, 0f);
            Vector3 horizontalMove = new Vector3(remainingMovement.x, 0f, remainingMovement.z);

            Vector3 verticalSlide = Vector3.ProjectOnPlane(verticalMove, hit.normal);

            Vector3 wallHorizontalNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            Vector3 horizontalSlide = Vector3.ProjectOnPlane(horizontalMove, wallHorizontalNormal);

            if (!_jumping && verticalSlide.y > 0) verticalSlide.y = 0;

            remainingMovement = verticalSlide + horizontalSlide;
            */

            if (lastHitNormal != Vector3.zero && Vector3.Dot(remainingMovement, lastHitNormal) < -Mathf.Epsilon)
            {
                float normaliSimilarity = Vector3.Dot(lastHitNormal, hit.normal);

                if (normaliSimilarity < 0.9f)
                {
                    Vector3 crease = Vector3.Cross(lastHitNormal, hit.normal);
                    if (crease.sqrMagnitude > Mathf.Epsilon)
                    {
                        crease.Normalize();
                        remainingMovement = Vector3.Project(remainingMovement, crease);
                    }
                }
            }

        }
        else
        {
            remainingMovement = ProjectMovementAlongSurface(remainingMovement, hit.normal, lastHitNormal);
        }

        if (!IsWalkable(hit.normal))
        {
            lastHitNormal = hit.normal;
        }
        else
        {
            lastHitNormal = Vector3.zero;
        }
        remainingMovement *= 0.98f;

        return currentPosition; 

    }

    private bool IsOpposingCorner(Vector3 hitNormal, Vector3 lastHitNormal)
    {
        return lastHitNormal != Vector3.zero &&
               Vector3.Dot(hitNormal, lastHitNormal) < -0.99f;
    }

    private Vector3 ProjectMovementAlongSurface(
    Vector3 movement,
    Vector3 hitNormal,
    Vector3 lastHitNormal)
    {
        Vector3 projectedMovement = Vector3.ProjectOnPlane(movement, hitNormal);

        if (lastHitNormal == Vector3.zero)
            return projectedMovement;

        float dot = Vector3.Dot(hitNormal, lastHitNormal);
        if (dot > 0.99f)
            return projectedMovement;

        bool blockedByCurrent = Vector3.Dot(movement, hitNormal) < 0f;
        bool blockedByLast = Vector3.Dot(movement, lastHitNormal) < 0f;

        if (blockedByCurrent && blockedByLast)
        {
            Vector3 crease = Vector3.Cross(lastHitNormal, hitNormal);

            if (crease.sqrMagnitude > Mathf.Epsilon)
            {
                crease.Normalize();
                return Vector3.Project(movement, crease);
            }
        }

        return projectedMovement;
    }

    private Vector3 TrySnapDown(Vector3 currentPosition, float currentSpeed)
    {
        if (!CanSnapDown(currentSpeed))
            return currentPosition;

        if (!TryGetSnapDownHit(currentPosition, out RaycastHit hit))
            return currentPosition;

        Vector3 actualGroundNormal = hit.normal;
        if (MokoPhysics.Raycast(currentPosition + capsule.center, Vector3.down, out RaycastHit floorHit, (capsule.height * 0.5f) + snapDownDistance, groundLayerMask, "SnapDown"))
        {
            actualGroundNormal = floorHit.normal;
        }

        if (!IsWalkable(actualGroundNormal))
            return currentPosition;

        if (_wasGrounded && Vector3.Angle(_groundNormal, actualGroundNormal) > maxSnapAngleChange)
            return currentPosition;

        float snapAmount = hit.distance - skinWidth;
        if (snapAmount > 0f)
            currentPosition += Vector3.down * snapAmount;


        if (!_isGrounded)
        {
            _baseVelocity = new Vector3(_physicsVelocity.x, 0f, _physicsVelocity.z);

            _physicsVelocity.x = 0f;
            _physicsVelocity.z = 0f;
        }

        UpdateGroundState(currentPosition);

        if (_physicsVelocity.y < 0f)
            _physicsVelocity.y = 0f;

        return currentPosition;
    }

    private bool CanSnapDown(float currentSpeed)
    {
        float verticalSpeed = _baseVelocity.y + _physicsVelocity.y;

        return !_isGrounded &&
               _ungroundedTimer <= 0f &&
               !_jumping &&
               verticalSpeed <= Mathf.Epsilon &&
               _airborneTimer <= snapDownTimeLimit;
    }

    private RaycastHit? SweepDesiredDirection(Vector3 position, Vector3 direction, float distanceToCast)
    {
        RaycastHit hit;

        float castRadius = capsule.radius - skinWidth;

        Vector3 playerCapsuleTop = position + capsule.center + (0.5f * capsule.height * Vector3.up) - (castRadius * Vector3.up);
        Vector3 playerCapsuleBottom = position + capsule.center - (0.5f * capsule.height * Vector3.up) + (castRadius * Vector3.up);

        if (MokoPhysics.CapsuleCast(
            point1: playerCapsuleTop,
            point2: playerCapsuleBottom,
            radius: castRadius,
            direction: direction,
            hitInfo: out hit,
            maxDistance: distanceToCast,
            layerMask : groundLayerMask,

            groupName : "Sweep",
            drawType : DebugDrawType.Frame,
            duration : 0f,
            hitColor : Color.green,
            missColor : Color.red
            ))
        {
            return hit;
        }
        return null;
    }

    private Vector3 ResolvePenetration(Vector3 position)
    {
        for (int i = 0; i < maxDepenetrationIterations; i++)
        {
            if (!TryGetPenetration(position, out Vector3 direction, out float distance))
                break;

            Vector3 correction = direction * (distance + 0.001f);

            if (!IsWalkable(direction) && correction.y > 0f)
            {
                Vector3 horizontalDir = new Vector3(direction.x, 0f, direction.z);
                float horizontalLength = horizontalDir.magnitude;
                if (horizontalLength > Mathf.Epsilon)
                {
                    correction = (horizontalDir / horizontalLength) * ((distance + 0.001f) / horizontalLength);
                }
                else
                {
                    correction.y = 0f;
                }
            }
            position += correction;
        }
        return position;
    }

    private bool TryGetPenetration(
    Vector3 position,
    out Vector3 direction,
    out float distance)
    {
        float castRadius = capsule.radius - skinWidth;

        Vector3 capsuleCenter = position + capsule.center;

       int hitCount = Physics.OverlapCapsuleNonAlloc(
            capsuleCenter + Vector3.up * (capsule.height * 0.5f - castRadius),
            capsuleCenter - Vector3.up * (capsule.height * 0.5f - castRadius),
            castRadius,
            _penetrationOverlaps,
            groundLayerMask);

        for (int i = 0; i < hitCount; i++)
        {
            Collider overlap = _penetrationOverlaps[i];

            if (overlap == capsule)
                continue;

            if (Physics.ComputePenetration(
                capsule,
                position,
                rb.rotation,
                overlap,
                overlap.transform.position,
                overlap.transform.rotation,
                out direction,
                out distance))
            {
                return true;
            }
        }

        direction = Vector3.zero;
        distance = 0f;
        return false;
    }

    private bool IsWalkable(Vector3 normal)
    {
        float slopeAngle = Vector3.Angle(normal, Vector3.up);
        return slopeAngle <= maxWalkableSlopeAngle;
    }


    private bool TryStepUp(Vector3 currentPosition, Vector3 moveDir, float moveDist, out Vector3 resultPos)
    {
        resultPos = currentPosition;

        if (!TryWallHit(currentPosition, moveDir, moveDist, out RaycastHit wallHit))
            return false;

        float wallSlope = Vector3.Angle(wallHit.normal, Vector3.up);
        if (wallSlope < maxStepSlopeAngle) return false;

        Vector3 up = Vector3.up * stepHeight;
        Vector3 raised = currentPosition + up;

        bool isRaisedBlocked = CapsuleOverlaps(raised);
        PhysicsDebug.DrawCapsule(
            raised + Vector3.up * (capsule.height * 0.5f - capsule.radius),
            raised - Vector3.up * (capsule.height * 0.5f - capsule.radius),
            capsule.radius, "StepUp", DebugDrawType.Frame, 0f, isRaisedBlocked ? Color.red : Color.cyan);

        if(isRaisedBlocked) return false;

        float fwdDist = moveDist + stepForwardExtra;
        Vector3 forwardPos = raised + moveDir.normalized * fwdDist;

        if (SweepCapsule(raised, moveDir, fwdDist, out RaycastHit fwdHit))
        {
            PhysicsDebug.DrawVector(raised, moveDir * fwdDist, 0.1f, "StepUp", DebugDrawType.Frame, 0f, Color.red);
            return false;
        }
        PhysicsDebug.DrawVector(raised, moveDir * fwdDist, 0.1f, "StepUp", DebugDrawType.Frame, 0f, Color.green);

        if (!FindStepLanding(forwardPos, moveDir, wallHit.normal, out RaycastHit downHit))
            return false;

        float slope = Vector3.Angle(downHit.normal, Vector3.up);
        if (slope > maxStepSlopeAngle) return false;

        if (!HasStepDepth(raised, moveDir, downHit.point))
        {
            PhysicsDebug.DrawSphere(downHit.point, 0.1f, "StepUp", DebugDrawType.Frame, 0f, Color.magenta); 
            return false;
        }


        float actualStepDelta = downHit.point.y - (currentPosition.y - capsule.height * 0.5f);
        if (actualStepDelta > stepHeight + 0.01f || actualStepDelta <= Mathf.Epsilon)
            return false;

        float safeY = (capsule.height * 0.5f) + downHit.point.y + skinWidth;

        resultPos = new Vector3(raised.x, safeY, raised.z);
        PhysicsDebug.DrawSphere(resultPos, 0.15f, "StepUp", DebugDrawType.Frame, 0f, Color.yellow);
        PhysicsDebug.DrawArrow(currentPosition, resultPos, 0.2f, "StepUp", DebugDrawType.Frame, 0f, Color.yellow);

        return true;
    }

    private bool HasStepDepth(Vector3 raisedPos, Vector3 moveDir, Vector3 landingPoint)
    {
        Vector3 probe = landingPoint + moveDir.normalized * minStepDepth + Vector3.up * 0.05f;

        return Physics.Raycast(probe, Vector3.down, 0.2f, groundLayerMask);
    }

    private bool FindStepLanding(Vector3 raisedPos, Vector3 moveDir, Vector3 wallNormal, out RaycastHit bestHit)
    {
        bestHit = default;
        bool found = false;

        PhysicsDebug.DrawSphere(raisedPos, 0.25f, "StepUp", DebugDrawType.Frame, 0f, Color.black);

        Vector3 inwardDir = new Vector3(-wallNormal.x, 0f, -wallNormal.z).normalized;

        Vector3[] offsets = new Vector3[]
            {
                Vector3.zero,
                moveDir.normalized * (capsule.radius * 0.5f), 
                inwardDir * (capsule.radius + 0.05f), 
                (moveDir.normalized + inwardDir).normalized * (capsule.radius * 0.5f)
            };

        float bestY = float.MinValue;

        foreach(var off in offsets)
        {
            Vector3 origin = raisedPos + capsule.center + off;
            bool hit = Physics.Raycast(origin, Vector3.down, out RaycastHit tempHit, stepDownProbe, groundLayerMask);
            PhysicsDebug.DrawRaycast(origin, Vector3.down, hit, tempHit.point, stepDownProbe, "StepUp");

            if (hit)
            {
                if (!found || tempHit.point.y > bestY)
                {
                    bestHit = tempHit;
                    bestY = tempHit.point.y;
                    found = true;
                }
            }
        }
        return found;
    }

    private bool SweepCapsule(Vector3 position, Vector3 dir, float dist, out RaycastHit hit)
    {
        float r = capsule.radius - skinWidth;

        Vector3 top = position + capsule.center + Vector3.up * (capsule.height * 0.5f - r);
        Vector3 bot = position + capsule.center - Vector3.up * (capsule.height * 0.5f - r);

        return Physics.CapsuleCast(top, bot, r, dir, out hit, dist, groundLayerMask);
    }

    private bool CapsuleOverlaps(Vector3 position)
    {
        float r = capsule.radius - skinWidth;

        Vector3 c = position + capsule.center;
        Vector3 top = c + Vector3.up * (capsule.height * 0.5f - r);
        Vector3 bot = c - Vector3.up * (capsule.height * 0.5f - r);

        return Physics.CheckCapsule(top, bot, r, groundLayerMask);
    }

    private bool TryWallHit(Vector3 pos, Vector3 dir, float dist, out RaycastHit hit)
    {
        if (!SweepCapsule(pos, dir, dist, out hit)) return false;

        float slope = Vector3.Angle(hit.normal, Vector3.up);
        return slope > maxWalkableSlopeAngle;
    }
}
