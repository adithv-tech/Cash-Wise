using Islebound.Core;
using Islebound.Core.Data;
using Islebound.Core.Locomotion;
using Islebound.Core.Serialization;
using Islebound.Core.World;
using UnityEngine;

namespace Islebound.Unity
{
    /// <summary>
    /// The 3rd-person pawn driver: gathers input, ticks the core simulation, and applies the
    /// resulting velocity through the CharacterController.
    ///
    /// Deliberately thin. No gameplay rule lives here — the component's whole job is to move data
    /// across the engine boundary, which is what keeps the simulation testable without Unity.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(UnityEnvironmentProbe))]
    public sealed class IsleboundPawn : MonoBehaviour
    {
        [Header("Camera")]
        [SerializeField] private Transform cameraRig;

        [Header("Save")]
        [SerializeField] private string saveSlot = "slot1";
        [SerializeField] private uint worldSeed = 0x5EED1E;

        [Header("Animation")]
        [SerializeField] private Animator animator;

        private static readonly int LocomotionStateHash = Animator.StringToHash("LocomotionState");
        private static readonly int PlanarSpeedHash = Animator.StringToHash("PlanarSpeed");

        private CharacterController controller;
        private UnityEnvironmentProbe probe;
        private SaveSystem saveSystem;

        /// <summary>The live simulation. UI, quests, and audio read from this.</summary>
        public GameSession Session { get; private set; }

        public void Save()
        {
            saveSystem.Save(Session, saveSlot);
        }

        public LoadOutcome Load()
        {
            LoadOutcome outcome = saveSystem.Load(Session, saveSlot);

            if (outcome == LoadOutcome.Success)
            {
                // Teleporting a CharacterController requires disabling it, or the move is
                // silently rejected by the collision solver.
                controller.enabled = false;
                transform.position = Session.Player.Position.ToUnity();
                transform.rotation = Quaternion.Euler(0f, Session.Player.FacingYawDegrees, 0f);
                controller.enabled = true;
            }

            return outcome;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            probe = GetComponent<UnityEnvironmentProbe>();

            Session = new GameSession(probe, new IslandWorld(worldSeed), new PlayerState());
            saveSystem = new SaveSystem(new FileSaveStorage(
                System.IO.Path.Combine(Application.persistentDataPath, "saves")));

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }
        }

        private void Update()
        {
            float deltaSeconds = Time.deltaTime;
            if (deltaSeconds <= 0f)
            {
                return;
            }

            MovementIntent intent = ReadInput();

            // Sample physics before the simulation runs so every state sees the same snapshot.
            probe.Sample(FacingFor(intent));

            Session.Tick(deltaSeconds, intent);

            ApplyMotion(deltaSeconds);
            DriveAnimator();

            if (Input.GetButtonDown("Interact"))
            {
                Session.Interact();
            }
        }

        private MovementIntent ReadInput()
        {
            MovementIntent intent = MovementIntent.None;

            intent.MoveAxis = new Islebound.Core.Maths.Vec3(
                Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));

            if (cameraRig != null)
            {
                intent.CameraYawDegrees = cameraRig.eulerAngles.y;

                // Unity reports pitch in [0, 360); fold it to [-180, 180] so "looking down" is
                // positive and the glide curve reads the sign correctly.
                float pitch = cameraRig.eulerAngles.x;
                intent.CameraPitchDegrees = pitch > 180f ? pitch - 360f : pitch;
            }

            intent.SprintHeld = Input.GetButton("Sprint");
            intent.JumpPressed = Input.GetButtonDown("Jump");
            intent.ClimbHeld = Input.GetButton("Climb");
            intent.GlideHeld = Input.GetButton("Glide");
            intent.DiveHeld = Input.GetButton("Dive");
            intent.DismountPressed = Input.GetButtonDown("Dismount");

            return intent;
        }

        private void ApplyMotion(float deltaSeconds)
        {
            if (Session.Motor.Current == LocomotionState.Sailing)
            {
                // The hull owns the transform while sailing; the pawn just rides it.
                controller.enabled = false;
                transform.position = Session.Player.Position.ToUnity();
                transform.rotation = Quaternion.Euler(0f, Session.Player.FacingYawDegrees, 0f);
                controller.enabled = true;
                return;
            }

            controller.Move(Session.Motor.Velocity.ToUnity() * deltaSeconds);

            // Feed the resolved position back so the simulation and the engine never drift.
            Session.Player.Position = transform.position.ToCore();

            Vector3 planar = Session.Motor.Velocity.Flat.ToUnity();
            if (planar.sqrMagnitude > 0.01f && Session.Motor.Current != LocomotionState.Climbing)
            {
                Quaternion target = Quaternion.LookRotation(planar, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, target, 720f * Time.deltaTime);
                Session.Player.FacingYawDegrees = transform.eulerAngles.y;
            }
        }

        private void DriveAnimator()
        {
            if (animator == null)
            {
                return;
            }

            animator.SetInteger(LocomotionStateHash, (int)Session.Motor.Current);
            animator.SetFloat(PlanarSpeedHash, Session.Motor.Velocity.Flat.Magnitude);
        }

        private Vector3 FacingFor(MovementIntent intent)
        {
            Vector3 worldMove = intent.WorldMoveDirection().ToUnity();
            return worldMove.sqrMagnitude > 0.0001f ? worldMove : transform.forward;
        }
    }
}
