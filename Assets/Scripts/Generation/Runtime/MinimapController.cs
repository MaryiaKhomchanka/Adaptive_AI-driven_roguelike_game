using System.Collections.Generic;
using System.Linq;
using Generation.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Generation.Runtime
{
    enum MinimapRoomState { Hidden, Seen, BossHint, Visited, Current }

    /// <summary>
    /// Each chunk has a fixed center on one shared grid. A chunk extends
    /// halfway into the gap on sides that touch its own room.
    /// </summary>
    public sealed class MinimapController : MonoBehaviour
    {
        public DungeonBuilder builder;
        public RoomTransitionController transitionController;
        public Transform player;

        [Header("Layout")]
        public RectTransform content;
        public float chunkSize = 26f;
        public float chunkGap = 3f;
        public bool showDoorConnectors = true;
        public bool revealBossRoom = true;

        [Header("Colors")]
        public Color seenColor = new Color32(55, 55, 55, 255);
        public Color bossHintColor = new Color32(85, 70, 70, 255);
        public Color visitedColor = new Color32(190, 190, 190, 255);
        public Color currentColor = Color.white;
        public Color doorConnectorColor = new Color32(130, 130, 130, 255);

        [Header("Icons (placeholder colors, spec 13)")]
        public Color enemyIconColor = new Color32(200, 40, 40, 255);
        public Color lootIconColor = new Color32(230, 200, 60, 255);
        public Color treasureIconColor = new Color32(210, 170, 40, 255);
        public Color shopIconColor = new Color32(40, 90, 200, 255);
        public Color npcIconColor = new Color32(40, 160, 70, 255);
        public Color bossIconColor = new Color32(140, 20, 20, 255);
        public float iconSize = 5f;

        static readonly RoomMemberKind[] IconKinds =
        {
            RoomMemberKind.Enemy, RoomMemberKind.Loot, RoomMemberKind.Treasure,
            RoomMemberKind.Shop, RoomMemberKind.Npc, RoomMemberKind.Boss,
        };
        readonly List<(int roomA, int roomB, Image image)> doorImages = new List<(int roomA, int roomB, Image image)>();
        readonly Dictionary<int, List<Image>> roomChunkImages = new Dictionary<int, List<Image>>();
        readonly Dictionary<int, Image[]> roomIconPool = new Dictionary<int, Image[]>();
        RectTransform playerDot;
        DungeonLayout layout;
        bool revealAll;

        void OnEnable()
        {
            DungeonEvents.DungeonGenerated += OnDungeonGenerated;
            DungeonEvents.RoomEntered += OnRoomChanged;
            DungeonEvents.RoomCleared += OnRoomContentChanged;
            DungeonEvents.RoomLooted += OnRoomContentChanged;
            DungeonEvents.BossResolved += OnRoomContentChanged;
        }

        void OnDisable()
        {
            DungeonEvents.DungeonGenerated -= OnDungeonGenerated;
            DungeonEvents.RoomEntered -= OnRoomChanged;
            DungeonEvents.RoomCleared -= OnRoomContentChanged;
            DungeonEvents.RoomLooted -= OnRoomContentChanged;
            DungeonEvents.BossResolved -= OnRoomContentChanged;
        }

        void Update()
        {
            RecenterOnPlayer();
        }

        void OnDungeonGenerated(DungeonLayout newLayout)
        {
            layout = newLayout;
            Build();
        }

        void OnRoomChanged(int roomId, RoomType type, bool isFirstVisit) => RefreshStatesAndIcons();

        void OnRoomContentChanged(int roomId) => RefreshStatesAndIcons();

        void Build()
        {
            foreach (Transform child in content) Destroy(child.gameObject);
            roomChunkImages.Clear();
            roomIconPool.Clear();
            doorImages.Clear();

            foreach (var room in layout.Rooms)
            {
                var images = new List<Image>(room.Chunks.Length);
                Vector2 centerLocal = Vector2.zero;
                foreach (var chunk in room.Chunks)
                {
                    GetChunkRect(room, chunk, out var center, out var size);
                    var image = CreateImage($"Chunk_{room.Id}_{chunk.X}_{chunk.Y}", content, size);
                    image.rectTransform.anchoredPosition = center;
                    images.Add(image);
                    centerLocal += ChunkCenter(chunk);
                }
                roomChunkImages[room.Id] = images;
                centerLocal /= room.Chunks.Length;

                var iconRowGO = new GameObject($"Icons_{room.Id}", typeof(RectTransform));
                iconRowGO.transform.SetParent(content, false);
                ((RectTransform)iconRowGO.transform).anchoredPosition = centerLocal;

                var pool = new Image[IconKinds.Length];
                var startX = -(IconKinds.Length - 1) * iconSize / 2f;
                for (var i = 0; i < IconKinds.Length; i++)
                {
                    var icon = CreateImage("Icon", iconRowGO.transform, new Vector2(iconSize, iconSize));
                    icon.rectTransform.anchoredPosition = new Vector2(startX + i * iconSize, 0);
                    icon.gameObject.SetActive(false);
                    pool[i] = icon;
                }
                roomIconPool[room.Id] = pool;
            }

            if (showDoorConnectors) BuildDoorConnectors();

            var dotImage = CreateImage("PlayerDot", content, new Vector2(iconSize, iconSize));
            dotImage.color = Color.cyan;
            playerDot = dotImage.rectTransform;

            RecenterOnPlayer();
            RefreshStatesAndIcons();
        }

        void BuildDoorConnectors()
        {
            foreach (var door in layout.Doors)
            {
                var a = ChunkCenter(door.ChunkA);
                var b = ChunkCenter(door.ChunkA + door.SideA.Step());
                bool verticalTravel = door.SideA == Dir.N || door.SideA == Dir.S;
                float width = chunkSize * 0.4f;
                var size = verticalTravel
                    ? new Vector2(width, chunkGap)
                    : new Vector2(chunkGap, width);

                var image = CreateImage($"Door_{door.RoomA}_{door.RoomB}", content, size);
                image.color = doorConnectorColor;
                image.rectTransform.anchoredPosition = (a + b) * 0.5f;
                doorImages.Add((door.RoomA, door.RoomB, image));
            }
        }

        static Image CreateImage(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = size;
            return image;
        }

        float GridStep => chunkSize + chunkGap;

        Vector2 ChunkCenter(Cell chunk) =>
            new Vector2(chunk.X + 0.5f, chunk.Y + 0.5f) * GridStep;

        void GetChunkRect(RoomNode room, Cell chunk, out Vector2 center, out Vector2 size)
        {
            float halfGap = chunkGap * 0.5f;
            float left  = room.Chunks.Contains(chunk + Dir.W.Step()) ? halfGap : 0f;
            float right = room.Chunks.Contains(chunk + Dir.E.Step()) ? halfGap : 0f;
            float down  = room.Chunks.Contains(chunk + Dir.S.Step()) ? halfGap : 0f;
            float up    = room.Chunks.Contains(chunk + Dir.N.Step()) ? halfGap : 0f;

            center = ChunkCenter(chunk) + new Vector2(right - left, up - down) * 0.5f;
            size = new Vector2(chunkSize + left + right, chunkSize + down + up);
        }

        void RecenterOnPlayer()
        {
            if (playerDot == null || player == null) return;
            Vector2 playerLocal = (Vector2)player.position *
                (GridStep / ShapeDefinition.ChunkTiles);
            playerDot.anchoredPosition = playerLocal;
            content.anchoredPosition = -playerLocal;
        }

        void RefreshStatesAndIcons()
        {
            if (layout == null) return;

            var visited = new HashSet<int>(layout.Rooms.Where(r => IsVisited(r.Id)).Select(r => r.Id));
            var seen = new HashSet<int>();
            foreach (var door in layout.Doors)
            {
                if (visited.Contains(door.RoomA) && !visited.Contains(door.RoomB)) seen.Add(door.RoomB);
                if (visited.Contains(door.RoomB) && !visited.Contains(door.RoomA)) seen.Add(door.RoomA);
            }

            foreach (var room in layout.Rooms)
            {
                var state = ComputeState(room, visited, seen);
                var color = StateColor(state);
                foreach (var image in roomChunkImages[room.Id]) image.color = color;

                var showIcons = revealAll || state == MinimapRoomState.Visited || state == MinimapRoomState.Current;
                RefreshIcons(room, showIcons);
            }
            foreach (var connector in doorImages)
            {
                bool visible = revealAll || visited.Contains(connector.roomA) || visited.Contains(connector.roomB);
                connector.image.gameObject.SetActive(visible);
            }
        }

        MinimapRoomState ComputeState(RoomNode room, HashSet<int> visited, HashSet<int> seen)
        {
            if (revealAll) return room.Id == transitionController?.CurrentRoomId ? MinimapRoomState.Current : MinimapRoomState.Visited;
            if (transitionController != null && room.Id == transitionController.CurrentRoomId) return MinimapRoomState.Current;
            if (visited.Contains(room.Id)) return MinimapRoomState.Visited;
            if (revealBossRoom && room.Id == layout.BossRoomId) return MinimapRoomState.BossHint;
            if (seen.Contains(room.Id)) return MinimapRoomState.Seen;
            return MinimapRoomState.Hidden;
        }

        Color StateColor(MinimapRoomState state)
        {
            switch (state)
            {
                case MinimapRoomState.Seen: return seenColor;
                case MinimapRoomState.BossHint: return bossHintColor;
                case MinimapRoomState.Visited: return visitedColor;
                case MinimapRoomState.Current: return currentColor;
                default: return new Color(0, 0, 0, 0); // Hidden: not drawn
            }
        }

        bool IsVisited(int roomId) =>
            builder != null && builder.RoomsById.TryGetValue(roomId, out var rc) && rc.HasBeenVisited;

        void RefreshIcons(RoomNode room, bool show)
        {
            var pool = roomIconPool[room.Id];
            for (var i = 0; i < IconKinds.Length; i++)
            {
                var present = show && RoomActivity.GetCount(room.Id, IconKinds[i]) > 0;
                pool[i].gameObject.SetActive(present);
            }

            // Re-pack visible icons so removed ones don't leave a gap in the row.
            var visibleIndex = 0;
            var visibleCount = pool.Count(p => p.gameObject.activeSelf);
            var startX = -(visibleCount - 1) * iconSize / 2f;
            foreach (var icon in pool)
            {
                if (!icon.gameObject.activeSelf) continue;
                icon.color = IconColor(System.Array.IndexOf(pool, icon));
                icon.rectTransform.anchoredPosition = new Vector2(startX + visibleIndex * iconSize, 0);
                visibleIndex++;
            }
        }

        Color IconColor(int kindIndex)
        {
            switch (IconKinds[kindIndex])
            {
                case RoomMemberKind.Enemy: return enemyIconColor;
                case RoomMemberKind.Loot: return lootIconColor;
                case RoomMemberKind.Treasure: return treasureIconColor;
                case RoomMemberKind.Shop: return shopIconColor;
                case RoomMemberKind.Npc: return npcIconColor;
                default: return bossIconColor;
            }
        }
    }
}
