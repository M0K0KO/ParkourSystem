using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputManager : MonoBehaviour
{
    public static PlayerInputManager instance;


    private PlayerAction _playerAction;
    public Vector3 inputDirection { get; private set; }
    public bool jumpInput { get; private set; }
    public bool runInput { get; private set; }


    private void Awake()
    {
        if (instance == null) instance = this;
        else Destroy(gameObject);
    }

    private void OnEnable()
    {
        if (_playerAction == null)
            _playerAction = new PlayerAction();


        _playerAction.Player.Move.performed += HandleMovePerformed;
        _playerAction.Player.Move.canceled += HandleMoveCanceled;

        _playerAction.Player.Jump.performed += HandleJumpPerformed;
        _playerAction.Player.Run.performed += HandleRunPerformed;
        _playerAction.Player.Run.canceled += HandleRunCanceled;

        _playerAction.Enable();
    }

    private void OnDisable()
    {
        _playerAction.Player.Move.performed -= HandleMovePerformed;
        _playerAction.Player.Move.canceled -= HandleMoveCanceled;

        _playerAction.Player.Jump.performed -= HandleJumpPerformed;
        _playerAction.Player.Run.performed -= HandleRunPerformed;
        _playerAction.Player.Run.canceled -= HandleRunCanceled;

        _playerAction?.Disable();
    }

    private void HandleMovePerformed(InputAction.CallbackContext context)
    {
        var rawValue = context.ReadValue<Vector2>();

        inputDirection = new Vector3(rawValue.x, 0f, rawValue.y);
        inputDirection.Normalize();
    }

    private void HandleMoveCanceled(InputAction.CallbackContext context)
    {
        inputDirection = Vector3.zero;
    }

    private void HandleJumpPerformed(InputAction.CallbackContext context)
    {
        jumpInput = true;
    }

    public void ConsumeJumpInput()
    {
        jumpInput = false;
    }

    private void HandleRunPerformed(InputAction.CallbackContext context)
    {
        runInput = true;
    }

    private void HandleRunCanceled(InputAction.CallbackContext context)
    {
        runInput = false;
    }

    public Vector3 GetRelativeInputDirection(Transform camTransform)
    {
        Vector3 camForward = camTransform.forward;
        Vector3 camRight = camTransform.right;

        camForward.y = 0f;
        camRight.y = 0;

        camForward.Normalize();
        camRight.Normalize();

        Vector3 relativeInputDir = (camForward * inputDirection.z) + (camRight * inputDirection.x);

        relativeInputDir.Normalize();

        return relativeInputDir;
    }
}
