using System.Collections.Generic;
using System.Linq;
using Generation.Core;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Generation.Runtime
{
    /// <summary>Builds the room GameObjects (tilemaps, walls, props, doors) for a DungeonLayout, and
    /// spawns enemies/loot/specials the first time a room is activated.</summary>
    public sealed class DungeonBuilder : MonoBehaviour
    {
        /// <summary>
        /// Sorting order shared by props and characters, strictly above Floor/FloorDecor/Walls.
        /// Transparency Sort Mode = Custom Axis (Y) only breaks ties *within* the same sortingOrder bucket;
        /// it never overrides sortingOrder itself. Without this gap, floor tiles and the player share
        /// order 0 and the Y-sort tie-break can put the floor on top of the player.
        /// </summary>
        public const int ActorSortingOrder = 3;

        [Header("Libraries")]
        public TemplateLibrary templateLibrary;
        public PropLibrary propLibrary;
        public EnemySpawnTable enemyTable;
        public LootTable lootTable;
        public SpecialPrefabs specialPrefabs;

        [Header("Tiles")]
        public TileBase[] floorVariants;
        public TileBase floorDecorTile;
        public TileBase wallTile; // a RuleTile asset assigned here as TileBase

        [Header("Doors")]
        [Tooltip("The door's visual. The door itself is always solid (DoorInteractor/E is the only way through, never by walking).")]
        public Sprite doorFrameSprite;

        [Header("Lighting")]
        public bool wallShadows = true;

        public DungeonLayout CurrentLayout { get; private set; }
        public Dictionary<int, RoomController> RoomsById { get; } = new Dictionary<int, RoomController>();

        public DungeonLayout Build(GenerationRequest request)
        {
            Clear();

            var enemyDefs = enemyTable != null ? enemyTable.ToDefs() : new List<EnemySpawnDef>();
            var lootDefs = lootTable != null ? lootTable.ToDefs() : new List<LootSpawnDef>();

            var layout = DungeonGenerator.Generate(request, templateLibrary.Templates, enemyDefs, lootDefs);
            CurrentLayout = layout;

            foreach (var room in layout.Rooms)
                RoomsById[room.Id] = BuildRoom(layout, room, request.Seed);

            BuildDoors(layout);

            DungeonEvents.RaiseDungeonGenerated(layout);

            return layout;
        }

        public void Clear()
        {
            foreach(var member in GetComponentsInChildren<RoomMember>(true))
            {
                member.SuppressRemovalReport();
            }
            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
            RoomsById.Clear();
            CurrentLayout = null;
        }

        RoomController BuildRoom(DungeonLayout layout, RoomNode room, int seed)
        {
            var roomGO = new GameObject($"Room_{room.Id}_{room.Type}");
            roomGO.transform.SetParent(transform, false);
            var controller = roomGO.AddComponent<RoomController>();

            var gridGO = new GameObject("Grid");
            gridGO.transform.SetParent(roomGO.transform, false);
            gridGO.AddComponent<Grid>().cellSize = Vector3.one;

            var floor = CreateTilemap(gridGO.transform, "Floor", sortingOrder: 0, withWallCollider: false);
            var floorDecor = CreateTilemap(gridGO.transform, "FloorDecor", sortingOrder: 1, withWallCollider: false);
            var walls = CreateTilemap(gridGO.transform, "Walls", sortingOrder: 2, withWallCollider: true);

            //Added fix 
            int wallLayer = LayerMask.NameToLayer("Walls");
            if (wallLayer >= 0)
            {
                walls.gameObject.layer = wallLayer;
            }
            else 
            {
                Debug.LogError("Wall layer does not exist");
            }

            var propsGO = NewChild(roomGO.transform, "Props");
            var spawnedGO = NewChild(roomGO.transform, "Spawned");
            var doorsGO = NewChild(roomGO.transform, "Doors");

            controller.Room = room;
            controller.Floor = floor;
            controller.FloorDecor = floorDecor;
            controller.Walls = walls;
            controller.Props = propsGO.transform;
            controller.Spawned = spawnedGO.transform;
            controller.Doors = doorsGO.transform;

            var template = templateLibrary.Templates[room.TemplateId];
            var grid2D = TemplateTransformUtil.ApplyToGrid(template, room.TemplateTransform, out var w, out var h);

            var anchorTileX = room.Anchor.X * ShapeDefinition.ChunkTiles;
            var anchorTileY = room.Anchor.Y * ShapeDefinition.ChunkTiles;

            var openSides = OpenSidesOf(layout, room);

            var area = new BoundsInt(anchorTileX, anchorTileY, 0, w, h, 1);
            PaintFloorAndDecor(floor, floorDecor, grid2D, area, Rng.ForStep(seed, $"tiles-{room.Id}"));
            PaintWalls(walls, room, openSides, area);
            PlaceProps(controller, grid2D, w, h, '#', PropClass.Obstacle, anchorTileX, anchorTileY, Rng.ForStep(seed, $"props-obstacle-{room.Id}"));
            PlaceProps(controller, grid2D, w, h, 'P', PropClass.SolidDecor, anchorTileX, anchorTileY, Rng.ForStep(seed, $"props-decor-{room.Id}"));

            controller.TileBounds = ComputeTileBounds(room);

            var sSlots = FindSlotPositions(grid2D, w, h, 'S');
            if (sSlots.Count > 0)
                controller.SpecialSlotWorldPosition = new Vector3(anchorTileX + sSlots[0].x + 0.5f, anchorTileY + sSlots[0].y + 0.5f, 0f);

            controller.OnFirstVisit = c => SpawnRoomContents(c, grid2D, w, h, anchorTileX, anchorTileY, seed);

            roomGO.SetActive(false); // all rooms start hidden; RoomTransitionController activates the Start room

            return controller;
        }

        void SpawnRoomContents(RoomController controller, char[,] grid2D, int w, int h, int anchorTileX, int anchorTileY, int seed)
        {
            var room = controller.Room;

            var eSlots = FindSlotPositions(grid2D, w, h, 'E');
            var lSlots = FindSlotPositions(grid2D, w, h, 'L');
            var sSlots = FindSlotPositions(grid2D, w, h, 'S');

            foreach (var spawn in room.Enemies)
            {
                if (spawn.SlotIndex < 0 || spawn.SlotIndex >= eSlots.Count) continue;
                var prefab = enemyTable != null ? enemyTable.Find(spawn.Id) : null;
                if (prefab == null) continue;
                SpawnMember(controller, prefab, eSlots[spawn.SlotIndex], anchorTileX, anchorTileY, room.Id, RoomMemberKind.Enemy);
            }

            foreach (var spawn in room.Loot)
            {
                if (spawn.SlotIndex < 0 || spawn.SlotIndex >= lSlots.Count) continue;
                var prefab = lootTable != null ? lootTable.Find(spawn.Id) : null;
                if (prefab == null) continue;
                SpawnMember(controller, prefab, lSlots[spawn.SlotIndex], anchorTileX, anchorTileY, room.Id, RoomMemberKind.Loot);
            }

            if (room.Special != null && sSlots.Count > 0 && specialPrefabs != null)
            {
                var prefab = specialPrefabs.ForId(room.Special.Id);
                if (prefab != null)
                {
                    var slot = sSlots[Mathf.Clamp(room.Special.SlotIndex, 0, sSlots.Count - 1)];
                    var kind = room.Special.Id switch
                    {
                        "boss" => RoomMemberKind.Boss,
                        "treasure" => RoomMemberKind.Treasure,
                        "shop" => RoomMemberKind.Shop,
                        "npc" => RoomMemberKind.Npc,
                        _ => RoomMemberKind.Loot,
                    };
                    SpawnMember(controller, prefab, slot, anchorTileX, anchorTileY, room.Id, kind);
                }
            }
        }

        void SpawnMember(RoomController controller, GameObject prefab, (int x, int y) localTile, int anchorTileX, int anchorTileY, int roomId, RoomMemberKind kind)
        {
            var worldPos = new Vector3(anchorTileX + localTile.x + 0.5f, anchorTileY + localTile.y + 0.5f, 0f);
            var instance = Instantiate(prefab, worldPos, Quaternion.identity, controller.Spawned);
            var member = instance.GetComponent<RoomMember>() ?? instance.AddComponent<RoomMember>();
            member.Initialize(roomId, kind);
            RoomActivity.Register(roomId, kind);
            foreach (var sr in instance.GetComponentsInChildren<SpriteRenderer>())
                sr.sortingOrder = ActorSortingOrder;
            PixelLit.Actor(instance);
        }

        static List<(int x, int y)> FindSlotPositions(char[,] grid2D, int w, int h, char symbol)
        {
            var result = new List<(int x, int y)>();
            for (var x = 0; x < w; x++)
            for (var y = 0; y < h; y++)
                if (grid2D[x, y] == symbol)
                    result.Add((x, y));
            return result;
        }

        void BuildDoors(DungeonLayout layout)
        {
            foreach (var door in layout.Doors)
            {
                var (edge, size) = DoorShape(door);
                var into = DirVector(door.SideA); // points from RoomA into RoomB
                const float entryDistance = 1.75f;
                var entryInB = edge + into * entryDistance;
                var entryInA = edge - into * entryDistance;

                // each room's copy sits in its own wall row: half a tile either side of the chunk edge
                CreateDoor(RoomsById[door.RoomA], door.RoomA, door.RoomB, edge - into * 0.5f, size, entryInB);
                CreateDoor(RoomsById[door.RoomB], door.RoomB, door.RoomA, edge + into * 0.5f, size, entryInA);
            }
        }

        static (Vector2 center, Vector2 size) DoorShape(DoorLink door)
        {
            var originX = door.ChunkA.X * ShapeDefinition.ChunkTiles;
            var originY = door.ChunkA.Y * ShapeDefinition.ChunkTiles;
            const float along = 8f; // true center of the 2-tile opening (tile 7 spans [7,8), tile 8 spans [8,9))
            const float chunkEdge = ShapeDefinition.ChunkTiles;

            // size is 2 tiles along the wall, 1 tile thick (one room's wall row)
            switch (door.SideA)
            {
                case Dir.N: return (new Vector2(originX + along, originY + chunkEdge), new Vector2(2, 1));
                case Dir.S: return (new Vector2(originX + along, originY), new Vector2(2, 1));
                case Dir.E: return (new Vector2(originX + chunkEdge, originY + along), new Vector2(1, 2));
                default: return (new Vector2(originX, originY + along), new Vector2(1, 2)); // W
            }
        }

        static Vector2 DirVector(Dir dir)
        {
            var step = dir.Step();
            return new Vector2(step.X, step.Y);
        }

        void CreateDoor(RoomController owner, int thisRoomId, int otherRoomId, Vector2 center, Vector2 size, Vector2 entryInOtherRoom)
        {
            var go = NewChild(owner.Doors, $"Door_{thisRoomId}_{otherRoomId}");
            go.transform.position = center;

            //Added fix 
            int wallLayer = LayerMask.NameToLayer("Walls");
            if (wallLayer >= 0)
            {
                go.gameObject.layer = wallLayer;
            }
            else
            {
                Debug.LogError("Wall layer does not exist");
            }

            var collider = go.AddComponent<BoxCollider2D>();
            collider.isTrigger = false; // solid: always blocks walking, used via DoorInteractor (E) instead
            collider.size = size;

            if (doorFrameSprite != null)
            {
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = doorFrameSprite;
                renderer.drawMode = SpriteDrawMode.Tiled; // before size: switching mode resets size to the sprite's
                renderer.size = size;
                renderer.sortingOrder = ActorSortingOrder - 1;
                PixelLit.World(renderer);
            }

            var door = go.AddComponent<Door>();
            door.ThisRoomId = thisRoomId;
            door.OtherRoomId = otherRoomId;
            door.EntryPositionInOtherRoom = new Vector3(entryInOtherRoom.x, entryInOtherRoom.y, 0f);
        }

        static GameObject NewChild(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        public static Tilemap CreateTilemap(Transform parent, string name, int sortingOrder, bool withWallCollider)
        {
            var go = NewChild(parent, name);
            var tilemap = go.AddComponent<Tilemap>();
            var renderer = go.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = sortingOrder;
            PixelLit.World(renderer);

            if (withWallCollider)
            {
                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;
                var tilemapCollider = go.AddComponent<TilemapCollider2D>();
                tilemapCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
                go.AddComponent<CompositeCollider2D>();
            }

            return tilemap;
        }

        void PaintFloorAndDecor(Tilemap floor, Tilemap floorDecor, char[,] grid2D,
            BoundsInt area, Rng rng)
        {
            int w = area.size.x;
            int h = area.size.y;
            var tiles = floorVariants != null && floorVariants.Length > 0
                ? new TileBase[w * h] : null;

            // Keep the original iteration order for seeded random draws.
            for (int tx = 0; tx < w; tx++)
            for (int ty = 0; ty < h; ty++)
            {
                char c = grid2D[tx, ty];
                if (c == 'X') continue;

                if (tiles != null)
                    tiles[tx + ty * w] = floorVariants[rng.NextInt(0, floorVariants.Length)];

                if (c == ',' && floorDecorTile != null)
                    floorDecor.SetTile(new Vector3Int(area.xMin + tx, area.yMin + ty, 0), floorDecorTile);
            }

            if (tiles != null) floor.SetTilesBlock(area, tiles);
        }

        static HashSet<(Cell chunk, Dir side)> OpenSidesOf(DungeonLayout layout, RoomNode room)
        {
            var openSides = new HashSet<(Cell chunk, Dir side)>();
            foreach (var door in layout.Doors)
            {
                if (door.RoomA == room.Id) openSides.Add((door.ChunkA, door.SideA));
                else if (door.RoomB == room.Id) openSides.Add((door.ChunkA + door.SideA.Step(), door.SideA.Opposite()));
            }
            return openSides;
        }

        void PaintWalls(Tilemap walls, RoomNode room,
            HashSet<(Cell chunk, Dir side)> openSides, BoundsInt area)
        {
            if (wallTile == null) return;

            var ownChunks = new HashSet<Cell>(room.Chunks);
            int w = area.size.x;
            var tiles = new TileBase[w * area.size.y];

            foreach (var chunk in room.Chunks)
            foreach (var dir in DirExtensions.All)
            {
                if (ownChunks.Contains(chunk + dir.Step())) continue;
                bool isOpen = openSides.Contains((chunk, dir));
                for (int i = 0; i < ShapeDefinition.ChunkTiles; i++)
                {
                    if (isOpen && (i == 7 || i == 8)) continue;
                    var (lx, ly) = BorderLocalTile(dir, i);
                    int x = chunk.X * ShapeDefinition.ChunkTiles + lx - area.xMin;
                    int y = chunk.Y * ShapeDefinition.ChunkTiles + ly - area.yMin;
                    tiles[x + y * w] = wallTile;
                }
            }

            walls.SetTilesBlock(area, tiles);
            if (wallShadows)
                WallShadows.Build(walls.transform, area, tiles);
        }

        static (int lx, int ly) BorderLocalTile(Dir side, int index)
        {
            var last = ShapeDefinition.ChunkTiles - 1;
            switch (side)
            {
                case Dir.N: return (index, last);
                case Dir.S: return (index, 0);
                case Dir.E: return (last, index);
                default: return (0, index); // W
            }
        }

        void PlaceProps(RoomController controller, char[,] grid2D, int w, int h, char symbol, PropClass propClass, int anchorTileX, int anchorTileY, Rng rng)
        {
            if (propLibrary == null) return;
            var entries = propLibrary.For(propClass).Where(e => e.variants != null && e.variants.Length > 0).ToList();
            if (entries.Count == 0) return;

            var sizes = entries.Select(e => new PropSize(e.width, e.height, e.weight)).ToList();
            var placements = PropPlacer.Plan(grid2D, w, h, symbol, sizes, variantCount: 0, rng);

            foreach (var p in placements)
            {
                var entry = entries.FirstOrDefault(e => e.width == p.Width && e.height == p.Height) ?? entries[0];
                var prefab = entry.variants[rng.NextInt(0, entry.variants.Length)];
                var worldX = anchorTileX + p.X + p.Width / 2f;
                var worldY = anchorTileY + p.Y + p.Height / 2f;
                var instance = Instantiate(prefab, new Vector3(worldX, worldY, 0f), Quaternion.identity, controller.Props);
                instance.name = $"{propClass}_{p.X}_{p.Y}";
                foreach (var sr in instance.GetComponentsInChildren<SpriteRenderer>())
                    sr.sortingOrder = ActorSortingOrder;
                PixelLit.World(instance);
                if (wallShadows)
                    WallShadows.AddBox(controller.Props, new RectInt(anchorTileX + p.X, anchorTileY + p.Y, p.Width, p.Height));
                // Default collides with nothing in the project's Physics2D matrix; Walls is what blocks player, enemies and projectiles.
                foreach (var col in instance.GetComponentsInChildren<Collider2D>())
                    col.gameObject.layer = LayerMask.NameToLayer("Walls");
            }
        }

        static RectInt ComputeTileBounds(RoomNode room)
        {
            var minX = room.Chunks.Min(c => c.X) * ShapeDefinition.ChunkTiles;
            var minY = room.Chunks.Min(c => c.Y) * ShapeDefinition.ChunkTiles;
            var maxX = (room.Chunks.Max(c => c.X) + 1) * ShapeDefinition.ChunkTiles;
            var maxY = (room.Chunks.Max(c => c.Y) + 1) * ShapeDefinition.ChunkTiles;
            return new RectInt(minX, minY, maxX - minX, maxY - minY);
        }
    }
}
