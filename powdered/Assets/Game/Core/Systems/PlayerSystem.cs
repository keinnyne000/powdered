using System;
using Game.Core.Guns;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Core.Systems
{
    public class PlayerSystem : ISimulationSystem
    {
        readonly GameState _state;
        readonly PlayerActions _actions;
        private GameObject _player = new GameObject("player");
        private CharacterController characterController;
        public PlayerSystem(GameState state)
        {
            _state = state;
            _state.playerTransform = _player.transform;
            _actions = new();
            _actions.Enable();
            _actions.Default.Jump.started += Jumped;
            _actions.Default.Dash.started += DashPressed;
            characterController = _player.AddComponent<CharacterController>();
            characterController.center = new Vector3(0,1,0);

            //Camera
            _state.sensX = 50;
            _state.sensY = -50;
            _state.xRotation = 0;
            _state.yRotation = 0;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            //Movement
            _state.playerSpeed = Vector2.zero;
            _state.maxWalkSpeed = 5.5f;
            _state.playerAcceleration = 0.02f;
            _state.playerFriction = 0.02f;
            _state.playerJumpForce = 8.0f;
            _state.playerGravity = 20.0f;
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
            float mouseX = _actions.Default.Mouse.ReadValue<Vector2>().x * deltaTime * _state.sensX;
            float mouseY = _actions.Default.Mouse.ReadValue<Vector2>().y * deltaTime * _state.sensY;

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

            if (!characterController.isGrounded)
            {
                _state.jumped = false;
            }

            // Vector3 forward = _player.transform.TransformDirection(Vector3.forward);
            // Vector3 right = _player.transform.TransformDirection(Vector3.right);

            float oldY = _state.moveDirection.y;

            // float currentSpeed = new Vector2(_state.moveDirection.z,_state.moveDirection.x).magnitude;
            
            //walking
            if (characterController.isGrounded){
                _state.maxWalkSpeed = 5.5f;
                _state.playerAcceleration = 0.02f;
                _state.playerFriction = 0.02f;

                walkingHelper();

                oldY = -0.1f;
            }
            else if (!characterController.isGrounded)
            {
                _state.maxWalkSpeed = 10f;
                _state.playerAcceleration = 0.05f;
                _state.playerFriction = 0.01f;

                walkingHelper();
            }


            if (_state.jumped && characterController.isGrounded)
                new PlayerJumpAction(_state.playerJumpForce).Trigger(_state);
            else
            {
                _state.moveDirection.y = oldY;
            }

            if (!characterController.isGrounded)
            {
                _state.moveDirection.y -= _state.playerGravity * deltaTime;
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

        private void walkingHelper()
        {
            Vector2 moveVector = _actions.Default.Move.ReadValue<Vector2>();
            Vector3 forward = _player.transform.TransformDirection(Vector3.forward);
            Vector3 right = _player.transform.TransformDirection(Vector3.right);
            float currentSpeed = new Vector2(_state.moveDirection.z,_state.moveDirection.x).magnitude;

            if (!moveVector.Equals(Vector2.zero))
            {
                Vector3 newMoveDirection = (forward * (moveVector / moveVector.magnitude).y) + (right * (moveVector / moveVector.magnitude).x);
                if (currentSpeed > _state.maxWalkSpeed)
                {
                    _state.playerAcceleration = 0.04f;
                    _state.playerFriction = 0.04f;
                    if (Vector3.Angle(newMoveDirection, _state.moveDirection) < 90)
                    {
                        newMoveDirection = Vector3.Project(newMoveDirection, new Vector3(-_state.moveDirection.z, 0 , _state.moveDirection.x));
                    }
                }
                _state.moveDirection += newMoveDirection / newMoveDirection.magnitude * _state.playerAcceleration;
                
            }
            
            if (moveVector.Equals(Vector2.zero) || currentSpeed >= _state.maxWalkSpeed)
            {
                Vector3 frictionDirection = new Vector3(_state.moveDirection.x,0,_state.moveDirection.z);
                _state.moveDirection -= frictionDirection / frictionDirection.magnitude * _state.playerFriction;

                if(currentSpeed <= 0.02)
                {
                    _state.moveDirection = Vector3.zero;
                }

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
