using System;
using Game.Core.Guns;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Core.Systems
{
    public class PlayerSystem : ISimulationSystem
    {
        readonly GameState _state;
        readonly GameConfig _config;
        readonly PlayerActions _actions;
        private GameObject _player = new GameObject("player");
        private CharacterController characterController;
        public PlayerSystem(GameState state, GameConfig config)
        {
            _state = state;
            _config = config;
            _state.playerTransform = _player.transform;
            _actions = new();
            _actions.Enable();
            _actions.Default.Jump.started += Jumped;
            _actions.Default.Dash.started += DashPressed;
            characterController = _player.AddComponent<CharacterController>();
            characterController.center = new Vector3(0,1,0);

            //Camera
            _state.xRotation = 0;
            _state.yRotation = 0;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            //Movement
            _state.playerSpeed = Vector2.zero;
            _state.moveDirection = Vector3.zero;
            _state.jumped = false;
            Vector3 strafeDirection = Vector3.zero;

            //Knockback
            _state.knockbackVelocity = Vector3.zero;
            _state.knockbackDrag = 10.0f;
        }

        public void Tick(float deltaTime)
        {
            //CAMERA
            // Mouse delta is already per-frame pixels, so no deltaTime here
            Vector2 mouseDelta = _actions.Default.Mouse.ReadValue<Vector2>();
            float mouseX = mouseDelta.x * _state.MouseSensitivity.Value;
            float mouseY = -mouseDelta.y * _state.MouseSensitivity.Value;

            _state.yRotation += mouseX;
            _state.xRotation += mouseY;
            _state.xRotation = Mathf.Clamp(_state.xRotation, -90f, 90f);

            Camera.main.transform.rotation = Quaternion.Euler(_state.xRotation, _state.yRotation, 0);
            _player.transform.rotation = Quaternion.Euler(0, _state.yRotation, 0);


            //DASH (before knockback, so upgrades that push the player apply this tick)
            if (_state.dashPressed)
            {
                _state.dashPressed = false;
                new PlayerDashAction(DashDirection()).Trigger(_state);
            }

            //KNOCKBACK
            ApplyPendingKnockback();

            //MOVEMENT
            // Vector2 moveVector = _actions.Default.Move.ReadValue<Vector2>();

            if (characterController.isGrounded)
                _state.AirJumpsRemaining = _state.Stats.AirJumps;

            // A press in mid-air is kept only if there's an air jump to spend
            bool airJump = _state.jumped && !characterController.isGrounded && _state.AirJumpsRemaining > 0;
            if (!characterController.isGrounded && !airJump)
            {
                _state.jumped = false;
            }

            // Vector3 forward = _player.transform.TransformDirection(Vector3.forward);
            // Vector3 right = _player.transform.TransformDirection(Vector3.right);

            float oldY = _state.moveDirection.y;

            // float currentSpeed = new Vector2(_state.moveDirection.z,_state.moveDirection.x).magnitude;
            
            //walking
            walkingHelper(deltaTime);

            if (characterController.isGrounded)
                oldY = -0.1f;


            if (_state.jumped && characterController.isGrounded)
            {
                // Cleared so the same press isn't spent again as an air jump next tick
                _state.jumped = false;
                new PlayerJumpAction(_config.JumpForce).Trigger(_state);
            }
            else if (airJump)
            {
                _state.jumped = false;
                _state.AirJumpsRemaining--;
                new PlayerJumpAction(_config.JumpForce).Trigger(_state);
            }
            else
            {
                _state.moveDirection.y = oldY;
            }

            if (!characterController.isGrounded)
            {
                _state.moveDirection.y -= _config.Gravity * deltaTime;
            }


            //Ceiling collision
            if ((characterController.collisionFlags & CollisionFlags.Above) != 0)
            {
                Debug.Log("Hit Ceiling!");
                _state.moveDirection.y = 0;
            }

            characterController.Move(_state.moveDirection * deltaTime);
            _state.isGrounded = characterController.isGrounded;
            Camera.main.transform.position = _player.transform.position + new Vector3(0,1,0);
        }

        /// <summary>
        /// Velocity-based horizontal movement. Ground: move toward input * MaxWalkSpeed at a fixed rate.
        /// Air: input adds speed up to AirMaxSpeed in its direction, faster momentum is never removed.
        /// Leaves moveDirection.y for Tick to handle.
        /// </summary>
        private void walkingHelper(float deltaTime)
        {
            Vector2 moveVector = Vector2.ClampMagnitude(_actions.Default.Move.ReadValue<Vector2>(), 1f);
            Vector3 wishDirection = _player.transform.forward * moveVector.y + _player.transform.right * moveVector.x;
            Vector3 horizontal = new Vector3(_state.moveDirection.x, 0, _state.moveDirection.z);
            float currentSpeed = horizontal.magnitude;

            if (characterController.isGrounded)
            {
                float rate;
                if (currentSpeed > _config.MaxWalkSpeed)
                    rate = _config.GroundOverspeedDeceleration;
                else if (moveVector == Vector2.zero)
                    rate = _config.GroundDeceleration;
                else
                    rate = _config.GroundAcceleration;

                horizontal = Vector3.MoveTowards(horizontal, wishDirection * _config.MaxWalkSpeed, rate * deltaTime);
            }
            else if (moveVector != Vector2.zero)
            {
                // Quake-style air control: only add speed in the wish direction up to AirMaxSpeed
                float wishSpeed = _config.AirMaxSpeed * moveVector.magnitude;
                Vector3 wishNormal = wishDirection.normalized;
                float add = Mathf.Clamp(wishSpeed - Vector3.Dot(horizontal, wishNormal), 0f, _config.AirAcceleration * _state.Stats.AirAccelerationMultiplier * deltaTime);
                horizontal += wishNormal * add;
            }

            _state.moveDirection.x = horizontal.x;
            _state.moveDirection.z = horizontal.z;

            if (moveVector == Vector2.zero || currentSpeed >= _config.MaxWalkSpeed)
            {
                Vector3 playerPosition = characterController.transform.position;
                Vector3 headPosition = new Vector3(playerPosition.x, playerPosition.y + characterController.height, playerPosition.z);

                if (Physics.CapsuleCast(playerPosition + Vector3.up * 0.5f, headPosition - Vector3.up * 0.5f, characterController.radius, _state.moveDirection, out RaycastHit hitInfo, 0.1f))
                {
                    _state.moveDirection = Vector3.Project(new Vector3(_state.moveDirection.x, 0, _state.moveDirection.z), new Vector3(-hitInfo.normal.z, 0, hitInfo.normal.x));
                }
            }
        }

        /// <summary>
        /// Applies the impulse queued by PlayerKnockbackAction. If it pushes against the current
        /// vertical velocity, the vertical velocity is replaced (shooting down cancels a fall).
        /// </summary>
        private void ApplyPendingKnockback()
        {
            Vector3 impulse = _state.PendingKnockback;
            if (impulse == Vector3.zero)
                return;

            _state.PendingKnockback = Vector3.zero;
            _state.moveDirection += impulse;
            if (_state.moveDirection.y != 0f && impulse.y != 0f && Math.Sign(_state.moveDirection.y) != Math.Sign(impulse.y))
                _state.moveDirection.y = impulse.y;
        }

        private void Jumped(InputAction.CallbackContext _)
        {
            _state.jumped = true;
        }

        private void DashPressed(InputAction.CallbackContext _)
        {
            _state.dashPressed = true;
        }

        /// <summary>
        /// Horizontal move-input direction in world space, or the player's forward if there is no input
        /// </summary>
        private Vector3 DashDirection()
        {
            Vector2 input = _actions.Default.Move.ReadValue<Vector2>();
            if (input == Vector2.zero)
                return _player.transform.forward;

            Vector3 direction = _player.transform.right * input.x + _player.transform.forward * input.y;
            return direction.normalized;
        }
    }
}
