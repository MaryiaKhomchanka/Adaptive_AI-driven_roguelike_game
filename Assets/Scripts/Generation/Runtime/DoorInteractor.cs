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
            if (Time.timeScale <= 0f)
            {
                return;
            }
            if (interact == null) return;

            if (pendingBossDoor != null)
            {
                if (interact.WasPressedThisFrame()) ConfirmBossDoor();
                else if (cancel.WasPressedThisFrame()) CancelBossDoor();
                return;
            }

            if (!interact.WasPressedThisFrame()) return;

            foreach (var hit in Physics2D.OverlapCircleAll(player.position, interactRadius))
            {
                var door = hit.GetComponent<Door>();
                if (door == null) continue;
                TryUseDoor(door);
                break;
            }
        }

        void TryUseDoor(Door door)
        {
            var bossRoomId = builder.CurrentLayout?.BossRoomId ?? -1;

            if (door.ThisRoomId == bossRoomId && DoorLockRegistry.IsLocked(bossRoomId))
            {
                Debug.Log("[Door] locked until the boss is resolved");
                return;
            }

            if (door.OtherRoomId == bossRoomId && door.ThisRoomId != bossRoomId)
            {
                pendingBossDoor = door;
                bossPrompt?.Show();
                Debug.Log("[Door] boss room ahead - E to confirm, Q/Esc to cancel");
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
            Debug.Log($"[Door] room {door.ThisRoomId} -> room {door.OtherRoomId}");
            transitionController.Teleport(door.ThisRoomId, door.OtherRoomId, door.EntryPositionInOtherRoom);
        }
    }
}
