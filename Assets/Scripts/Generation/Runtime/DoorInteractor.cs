using UnityEngine;
using UnityEngine.InputSystem;

namespace Generation.Runtime
{
    /// <summary>
    /// E near a door uses it: teleports into the connected room (spec: doors never close, you go through
    /// them via interaction rather than walking through an open gap). The one exception is the boss door -
    /// entering it asks for confirmation first, and leaving it is refused while DoorLockRegistry says it's locked.
    /// </summary>
    public sealed class DoorInteractor : MonoBehaviour
    {
        public Transform player;
        public DungeonBuilder builder;
        public RoomTransitionController transitionController;
        public BossEntryPrompt bossPrompt;
        public float interactRadius = 1.2f;
        public string interactActionName = "Interact";
        public string cancelActionName = "Cancel";

        InputAction interact;
        InputAction cancel;
        Door pendingBossDoor;

        void Start()
        {
            if (player == null || !player.TryGetComponent<PlayerInput>(out var input)) return;
            interact = input.actions[interactActionName];
            cancel = input.actions[cancelActionName];
        }

        void Update()
        {
            if (Time.timeScale <= 0f || interact == null)
            {
                return;
            }
            if (!ReferenceEquals(pendingBossDoor, null))
            {
                if (!CanUse(pendingBossDoor) || cancel.WasPressedThisFrame())
                {
                    CancelBossDoor();
                }
                else if (interact.WasPressedThisFrame())
                {
                    ConfirmBossDoor();
                }
                return;
            }
            if (player == null || !interact.WasPressedThisFrame())
            {
                return;
            }
            foreach (var hit in Physics2D.OverlapCircleAll(player.position, interactRadius))
            {
               if (!hit.TryGetComponent<Door>(out var door) || !CanUse(door))
                {
                    continue;
                } 
                TryUseDoor(door);
                break;
            }
        }

        bool CanUse(Door door)
        {
            if (door == null || !door.isActiveAndEnabled || player == null || transitionController == null || door.ThisRoomId != transitionController.CurrentRoomId || !door.TryGetComponent<Collider2D>(out var shape) || !shape.enabled)
            {
                return false;
            }
            Vector2 point = player.position;
            return (shape.ClosestPoint(point) - point).sqrMagnitude <= interactRadius * interactRadius;
        }
        void TryUseDoor(Door door)
        {
            var bossRoomId = builder.CurrentLayout?.BossRoomId ?? -1;

            if (door.ThisRoomId == bossRoomId && DoorLockRegistry.IsLocked(bossRoomId))
            {
                DungeonLog.Trace("[Door] locked until the boss is resolved");
                return;
            }

            if (door.OtherRoomId == bossRoomId && door.ThisRoomId != bossRoomId)
            {
                pendingBossDoor = door;
                bossPrompt?.Show(interact.GetBindingDisplayString(0), cancel.GetBindingDisplayString());
                return;
            }

            UseDoor(door);
        }

        void ConfirmBossDoor()
        {
            var door = pendingBossDoor;
            pendingBossDoor = null;
            bossPrompt?.Hide();

            UseDoor(door);
            if (RoomActivity.GetCount(door.OtherRoomId, RoomMemberKind.Boss) > 0 )
            {
                DoorLockRegistry.Lock(door.OtherRoomId);
            }
        }

        void CancelBossDoor()
        {
            pendingBossDoor = null;
            bossPrompt?.Hide();
        }

        void UseDoor(Door door)
        {
            DungeonLog.Trace($"[Door] room {door.ThisRoomId} -> room {door.OtherRoomId}");
            transitionController.Teleport(door.ThisRoomId, door.OtherRoomId, door.EntryPositionInOtherRoom);
        }
    }
}
