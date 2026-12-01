// ============================================================================
//  FirstPersonController.cs
//  Controlador FPS para el proyecto (CharacterController + Input System).
//
//  - Caminar / correr / saltar (con coyote time y buffer de salto).
//  - Mirada con ratón (delta) o stick derecho del gamepad (velocidad angular).
//  - Cámara de Cinemachine: este script mueve el pivote "CameraRoot" y la
//    CinemachineCamera va como hija, por lo que hereda todo el movimiento.
//  - Movimiento de reposo (respiración) sutil cuando el jugador está quieto,
//    head-bob al caminar/correr, inclinación al hacer strafe y pequeña
//    compresión al aterrizar.
//
//  Controles (Assets/InputSystem_Actions.inputactions, mapa "Player"):
//    WASD / stick izquierdo  -> mover
//    Shift / stick pulsado   -> correr
//    Espacio / botón sur     -> saltar
//    Ratón / stick derecho   -> mirar
//    Esc                     -> liberar el cursor (clic para volver a bloquear)
// ============================================================================
using GC.Settings;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GC.FPS
{
    [RequireComponent(typeof(CharacterController))]
    [DefaultExecutionOrder(-50)]
    [AddComponentMenu("GC/FPS/First Person Controller")]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Entrada (Input System)")]
        [Tooltip("Assets/InputSystem_Actions.inputactions")]
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string actionMapName = "Player";

        [Header("Referencias")]
        [Tooltip("Pivote de la cabeza. Debe ser hijo del jugador y contener la CinemachineCamera.")]
        [SerializeField] private Transform cameraRoot;

        [Header("Movimiento")]
        [SerializeField] private float walkSpeed = 3.2f;
        [SerializeField] private float runSpeed = 6.4f;
        [Tooltip("Aceleración en el suelo (m/s²).")]
        [SerializeField] private float acceleration = 24f;
        [Tooltip("Aceleración en el aire (m/s²).")]
        [SerializeField] private float airAcceleration = 7f;
        [SerializeField] private float jumpHeight = 1.15f;
        [SerializeField] private float gravity = -20f;
        [Tooltip("Margen para saltar justo después de dejar el suelo.")]
        [SerializeField] private float coyoteTime = 0.12f;
        [Tooltip("Margen para registrar el salto antes de tocar el suelo.")]
        [SerializeField] private float jumpBuffer = 0.12f;

        [Header("Cámara / mirada")]
        [Tooltip("Grados por píxel de ratón.")]
        [SerializeField] private float mouseSensitivity = 0.09f;
        [Tooltip("Grados por segundo con el stick derecho.")]
        [SerializeField] private float gamepadSensitivity = 140f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;
        [Tooltip("Inclinación lateral al desplazarse en strafe (grados).")]
        [SerializeField] private float strafeTilt = 1.1f;
        [SerializeField] private bool lockCursorOnStart = true;

        [Header("Reposo (respiración)")]
        [Tooltip("Velocidad del ciclo de respiración (rad/s).")]
        [SerializeField] private float idleSpeed = 1.25f;
        [Tooltip("Desplazamiento vertical máximo en reposo (m).")]
        [SerializeField] private float idleOffsetAmount = 0.009f;
        [Tooltip("Rotación máxima en reposo (grados).")]
        [SerializeField] private float idleRotationAmount = 0.16f;
        [Tooltip("Velocidad con la que entra/sale el movimiento de reposo.")]
        [SerializeField] private float idleBlendSpeed = 2.5f;

        [Header("Head bob")]
        [SerializeField] private float bobAmount = 0.035f;
        [SerializeField] private float bobFrequency = 9f;
        [SerializeField] private float runBobMultiplier = 1.3f;
        [SerializeField] private float bobBlendSpeed = 8f;

        [Header("Aterrizaje")]
        [SerializeField] private float landingDip = 0.07f;

        // ------------------------------------------------------------------
        private CharacterController controller;
        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction jumpAction;
        private InputAction sprintAction;

        private Vector3 velocity;
        private Vector3 eyeBasePosition;
        private float yaw;
        private float pitch;
        private float lastGroundedTime = -999f;
        private float jumpQueuedTime = -999f;
        private bool grounded;
        private bool cursorLocked;
        private bool actionsReady;
        private bool paused;

        private float idlePhase;
        private float idleWeight;
        private float bobPhase;
        private float bobWeight;
        private float landingOffset;
        private Vector2 moveInput;
        private float ignoreLookUntil;

        /// <summary>Velocidad horizontal actual (m/s).</summary>
        public float CurrentSpeed => new Vector2(velocity.x, velocity.z).magnitude;

        /// <summary>¿Está tocando el suelo?</summary>
        public bool IsGrounded => grounded;

        /// <summary>¿Está corriendo?</summary>
        public bool IsRunning => CurrentSpeed > (walkSpeed + 0.2f);

        /// <summary>Se dispara al iniciar un salto (útil para sonidos/animaciones).</summary>
        public event System.Action Jumped;

        /// <summary>Momento del último salto (Time.time).</summary>
        public float LastJumpTime { get; private set; } = -999f;

        /// <summary>Sensibilidad del ratón en grados por píxel.</summary>
        public float MouseSensitivity
        {
            get => mouseSensitivity;
            set => mouseSensitivity = Mathf.Clamp(value, 0.01f, 1f);
        }

        /// <summary>¿El controlador está suspendido por una pausa/menú?</summary>
        public bool IsPaused => paused;

        // ------------------------------------------------------------------
        private void Awake()
        {
            controller = GetComponent<CharacterController>();

            if (cameraRoot == null)
            {
                // Busca un hijo habitual para no romper el prefab si falta la referencia.
                Transform found = transform.Find("CameraRoot");
                if (found != null) cameraRoot = found;
                else
                {
                    var cam = GetComponentInChildren<Camera>(true);
                    if (cam != null) cameraRoot = cam.transform;
                }
            }

            if (cameraRoot != null) eyeBasePosition = cameraRoot.localPosition;
        }

        private void Start()
        {
            yaw = transform.eulerAngles.y;
            // Recoge la sensibilidad guardada desde el menú de opciones.
            mouseSensitivity = GameSettings.MouseSensitivity;
            if (lockCursorOnStart) SetCursorLocked(true);
        }

        private void OnEnable()
        {
            CacheActions();
            if (jumpAction != null) jumpAction.performed += OnJumpPerformed;
            if (moveAction != null) moveAction.Enable();
            if (lookAction != null) lookAction.Enable();
        }

        private void OnDisable()
        {
            if (jumpAction != null) jumpAction.performed -= OnJumpPerformed;
            SetCursorLocked(false);
        }

        private void OnDestroy()
        {
            SetCursorLocked(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // Al recuperar el foco el cursor puede "saltar": evita un giro brusco.
            if (hasFocus && cursorLocked)
                ignoreLookUntil = Time.unscaledTime + 0.25f;
        }

        private void CacheActions()
        {
            moveAction = lookAction = jumpAction = sprintAction = null;
            actionsReady = false;

            if (inputActions == null) return;
            var map = inputActions.FindActionMap(actionMapName, false);
            if (map == null)
            {
                Debug.LogWarning($"[FPS] No existe el mapa de acciones '{actionMapName}' en {inputActions.name}.", this);
                return;
            }

            moveAction = map.FindAction("Move", false);
            lookAction = map.FindAction("Look", false);
            jumpAction = map.FindAction("Jump", false);
            sprintAction = map.FindAction("Sprint", false);
            actionsReady = moveAction != null && lookAction != null;

            if (!actionsReady)
                Debug.LogWarning("[FPS] Faltan las acciones Move/Look en el asset de entrada.", this);
        }

        private void OnJumpPerformed(InputAction.CallbackContext ctx)
        {
            jumpQueuedTime = Time.time;
        }

        // ------------------------------------------------------------------
        private void Update()
        {
            if (paused) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            HandleCursor();
            if (!actionsReady) return;

            HandleLook();
            HandleMovement(dt);
            UpdateCameraEffects(dt);
        }

        private void HandleCursor()
        {
            if (!lockCursorOnStart) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                SetCursorLocked(false);
                return;
            }

            if (Application.isFocused && !cursorLocked &&
                Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                SetCursorLocked(true);
            }
        }

        /// <summary>
        /// Bloquea o libera el cursor. Público para que el menú de pausa controle
        /// el puntero sin pelearse con el controlador.
        /// </summary>
        public void SetCursorLocked(bool locked)
        {
            cursorLocked = locked;
            // Al bloquear, el cursor "salta" al centro y genera un delta enorme:
            // ignoramos la mirada unos milisegundos para que la cámara no gire sola.
            if (locked) ignoreLookUntil = Time.unscaledTime + 0.25f;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void HandleLook()
        {
            if (Time.unscaledTime < ignoreLookUntil) return;

            Vector2 look = lookAction.ReadValue<Vector2>();
            if (look.sqrMagnitude < 0.0001f) return;

            // El ratón entrega delta por frame; el stick entrega una dirección
            // que hay que tratar como velocidad angular.
            bool pointer = lookAction.activeControl != null &&
                           lookAction.activeControl.device is Pointer;

            if (pointer)
            {
                // Salvaguarda ante deltas absurdos (cambio de foco, alt-tab...).
                const float maxDelta = 400f;
                if (look.sqrMagnitude > maxDelta * maxDelta)
                    look = look.normalized * maxDelta;
            }

            float sx = pointer ? mouseSensitivity : gamepadSensitivity * Time.unscaledDeltaTime;
            float sy = pointer ? mouseSensitivity : gamepadSensitivity * Time.unscaledDeltaTime;

            yaw += look.x * sx;
            pitch = Mathf.Clamp(pitch - look.y * sy, minPitch, maxPitch);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        private void HandleMovement(float dt)
        {
            moveInput = moveAction.ReadValue<Vector2>();
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

            Vector3 wishDir = transform.right * moveInput.x + transform.forward * moveInput.y;
            bool wantRun = sprintAction != null && sprintAction.IsPressed() && moveInput.y > 0.1f;
            float targetSpeed = wantRun ? runSpeed : walkSpeed;

            Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
            float accel = grounded ? acceleration : airAcceleration;
            horizontal = Vector3.MoveTowards(horizontal, wishDir * targetSpeed, accel * dt);
            velocity.x = horizontal.x;
            velocity.z = horizontal.z;

            if (grounded && velocity.y < 0f) velocity.y = -2f;
            velocity.y += gravity * dt;

            // Salto con buffer + coyote time.
            bool canJump = Time.time - jumpQueuedTime <= jumpBuffer &&
                           (grounded || Time.time - lastGroundedTime <= coyoteTime) &&
                           velocity.y < 0.1f;
            if (canJump)
            {
                velocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
                jumpQueuedTime = -999f;
                lastGroundedTime = -999f;
                grounded = false;
                LastJumpTime = Time.time;
                Jumped?.Invoke();
            }

            bool wasGrounded = grounded;
            controller.Move(velocity * dt);
            grounded = controller.isGrounded;

            if (grounded)
            {
                if (!wasGrounded && velocity.y < -3f)
                    landingOffset = Mathf.Clamp01(-velocity.y / 12f) * landingDip;

                if (velocity.y < 0f) velocity.y = -2f;
                lastGroundedTime = Time.time;
            }
        }

        private void UpdateCameraEffects(float dt)
        {
            if (cameraRoot == null) return;

            float speed01 = Mathf.Clamp01(CurrentSpeed / Mathf.Max(0.01f, runSpeed));
            bool isMoving = moveInput.sqrMagnitude > 0.01f || CurrentSpeed > 0.15f;

            // --- Reposo: respiración sutil ---------------------------------
            float idleTarget = (!isMoving && grounded) ? 1f : 0f;
            idleWeight = Mathf.MoveTowards(idleWeight, idleTarget, dt * idleBlendSpeed);
            idlePhase += dt * idleSpeed;

            Vector3 idleOffset = new Vector3(
                Mathf.Sin(idlePhase * 0.61f) * idleOffsetAmount * 0.5f,
                Mathf.Sin(idlePhase) * idleOffsetAmount,
                Mathf.Sin(idlePhase * 0.43f) * idleOffsetAmount * 0.35f);

            Vector3 idleEuler = new Vector3(
                Mathf.Sin(idlePhase * 0.53f) * idleRotationAmount * 0.6f,
                Mathf.Sin(idlePhase * 0.37f) * idleRotationAmount * 0.8f,
                Mathf.Sin(idlePhase * 0.47f) * idleRotationAmount) * idleWeight;

            // --- Head bob al caminar/correr --------------------------------
            float bobTarget = grounded ? speed01 : 0f;
            bobWeight = Mathf.MoveTowards(bobWeight, bobTarget, dt * bobBlendSpeed);
            bobPhase += dt * bobFrequency * Mathf.Lerp(1f, runBobMultiplier, speed01);

            float floorBob = Mathf.Sin(bobPhase * 2f) * bobAmount;
            float sideBob = Mathf.Cos(bobPhase) * bobAmount * 0.55f;
            Vector3 bobOffset = new Vector3(sideBob * 0.6f, floorBob, 0f) * bobWeight;

            // --- Aterrizaje -------------------------------------------------
            landingOffset = Mathf.MoveTowards(landingOffset, 0f, dt * 0.9f);

            // --- Strafe tilt ------------------------------------------------
            float tilt = -moveInput.x * strafeTilt * bobWeight;

            cameraRoot.localPosition = eyeBasePosition
                + idleOffset * idleWeight
                + bobOffset
                - Vector3.up * landingOffset;

            cameraRoot.localRotation =
                Quaternion.Euler(pitch, 0f, 0f) *
                Quaternion.Euler(idleEuler) *
                Quaternion.Euler(0f, 0f, tilt);
        }

        // ------------------------------------------------------------------
        /// <summary>
        /// Suspende o reanuda el control. Al pausar libera el cursor; al
        /// reanudar lo vuelve a bloquear si el controlador lo hacía al inicio.
        /// </summary>
        public void SetPaused(bool value)
        {
            paused = value;
            if (paused)
            {
                SetCursorLocked(false);
            }
            else if (lockCursorOnStart)
            {
                SetCursorLocked(true);
            }
        }

        /// <summary>Coloca al jugador en una posición (y activa el controller).</summary>
        public void Teleport(Vector3 position)
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = position;
            controller.enabled = wasEnabled;
            velocity = Vector3.zero;
        }
    }
}
