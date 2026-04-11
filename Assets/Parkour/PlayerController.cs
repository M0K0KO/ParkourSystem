using System;
using UnityEngine;
using UnityEngine.UIElements;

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
            _baseVelocity = Vector3.ProjectOnPlane(_baseVelocity, lastHitNormal);
        }

        ResetStuckGravity(rb.position, currentPosition, finalVelocity, dt, lastHitNormal);

        rb.MovePosition(currentPosition);
    }

    private void HandleGroundingChange(bool wasGrounded, bool isGrounded)
    {
        if (!wasGrounded && isGrounded)
        {
            _baseVelocity = new Vector3(_physicsVelocity.x, 0f, _physicsVelocity.z);
            _physicsVelocity.x = 0f;
            _physicsVelocity.z = 0f;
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
            Vector3 desiredXZ = new Vector3(_inputDir.x * speed, 0f, _inputDir.z * speed);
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
            float originalMag = remainingMovement.magnitude;
            Vector3 moveDir = remainingMovement / originalMag;

            float dot = Vector3.Dot(moveDir, hit.normal);
            float frictionFactor = 1f - Mathf.Pow(Mathf.Abs(dot), 2);

            Vector3 projected = Vector3.ProjectOnPlane(remainingMovement, hit.normal);
            if (projected.sqrMagnitude > Mathf.Epsilon)
            {
                remainingMovement = projected.normalized * originalMag * frictionFactor;
                remainingMovement.y = originalY;
            }
            else
            {
                remainingMovement = Vector3.zero;
            }


            if (lastHitNormal != Vector3.zero && Vector3.Dot(remainingMovement, lastHitNormal) < 0.99f)
            {
                Vector3 crease = Vector3.Cross(lastHitNormal, hit.normal);
                if (crease.sqrMagnitude > Mathf.Epsilon)
                {
                    crease.Normalize();

                    remainingMovement = Vector3.Project(remainingMovement, crease);
                    if (originalY <= 0f && remainingMovement.y > 0f)
                    {
                        remainingMovement.y = 0f;
                    }
                }
                else
                {
                    remainingMovement = Vector3.ProjectOnPlane(remainingMovement, hit.normal);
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

        _isGrounded = true;
        _groundNormal = hit.normal;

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

            position += direction * (distance + 0.001f);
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

    private void ResetStuckGravity(Vector3 posBefore, Vector3 posAfter, Vector3 intendedVelocity, float dt, Vector3 lastHitNormal)
    {
        if (_isGrounded || _physicsVelocity.y >= 0f)
            return;

        float intendedY = intendedVelocity.y * dt;
        float actualY = posAfter.y - posBefore.y;

        Vector3 horizontalDelta = posAfter - posBefore;
        horizontalDelta.y = 0f;

        if (lastHitNormal == Vector3.zero) return;

        if (intendedY < -0.001f && Mathf.Abs(actualY) < 0.001f)
        {
            _physicsVelocity.y = -gravity * dt;
        }
    }
}
