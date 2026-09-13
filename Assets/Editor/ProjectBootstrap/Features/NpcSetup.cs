using System.Collections.Generic;
using System.Linq;
using ChillCoast;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Tilemaps;

namespace ProjectBootstrap
{
    /// <summary>
    /// Populates the islands with villagers: each one gets a recoloured character sheet from
    /// Assets/Art/NPC, an idle + walk animator, a body collider, an Interactable that calls
    /// <see cref="Npc.Talk"/>, and a home cell picked near a fixed offset from its island's centre
    /// that avoids water, the pier, the shop, the other NPCs and every prop with a collider.
    /// </summary>
    [InitializeOnLoad]
    static class NpcSetup
    {
        const string ArtDir = "Assets/Art/NPC";
        const string BubbleSprite = ArtDir + "/Bubble_dots.png";

        static NpcSetup() { SceneHooks.Register("npcs", game: Install, order: 220); }

        sealed class Villager
        {
            public string Name, Sheet, Island;
            public Vector2 Offset;           // tiles from the island centre
            public float Wander = 4f;
            public float IdleMin = 2f, IdleMax = 5f;
            public string[] Lines;
            public string NightLine;
        }

        static readonly Villager[] Cast =
        {
            new Villager
            {
                Name = "Bà Sáu", Sheet = "BaSau", Island = "Bãi Dừa", Offset = new Vector2(3f, 3f), Wander = 3f, IdleMin = 3f, IdleMax = 6f,
                Lines = new[]
                {
                    "Trời hôm nay đẹp quá, con ha. Bà ngồi đây hóng gió cả buổi.",
                    "Mây kéo về phía Sương Mù là sắp mưa đó, nhớ đem áo.",
                    "Hồi trẻ bà cũng đi biển. Cá ngày xưa to lắm, to hơn cái nồi.",
                },
                NightLine = "Khuya rồi, con về ngủ đi. Bà cũng sắp vô nhà.",
            },
            new Villager
            {
                Name = "Bé Tí", Sheet = "BeTi", Island = "Bãi Dừa", Offset = new Vector2(-2f, -8f), Wander = 5f, IdleMin = 1f, IdleMax = 3f,
                Lines = new[]
                {
                    "Anh ơi, hôm qua em bắt được con cua bự chảng luôn!",
                    "Em muốn có thuyền để đi Đảo San Hô. Ở đó có cá bảy màu hả anh?",
                    "Cá nóc thích buổi trưa. Mẹ em nói vậy, mà em không tin đâu!",
                },
                NightLine = "Em trốn mẹ ra chơi nè. Đừng nói với mẹ em nha.",
            },
            new Villager
            {
                Name = "Anh Tèo", Sheet = "AnhTeo", Island = "Bãi Dừa", Offset = new Vector2(-9f, 4f), Wander = 3f,
                Lines = new[]
                {
                    "Lưới rách hoài à. Cá ở cầu tàu này khôn lắm.",
                    "Sáng sớm quăng cần ở bãi Dừa, cá mòi cắn liền tay.",
                    "Muốn cá to thì phải ra khơi. Mà ra khơi thì phải có thuyền tốt.",
                },
                NightLine = "Ban đêm cá trích nổi lên mặt nước. Thử coi.",
            },
            new Villager
            {
                Name = "Chị Lan", Sheet = "ChiLan", Island = "Bãi Dừa", Offset = new Vector2(6f, -4f), Wander = 4f,
                Lines = new[]
                {
                    "Chị tưới dừa mỗi sáng. Dừa ở đây ngọt nhất vùng đó nghen.",
                    "Ông Bảy Râu trả giá cao hơn khi em bán nhiều con một lần.",
                    "Hoa này chị hái ở Đảo San Hô. Ở đó nhiều thứ lạ lắm.",
                },
                NightLine = "Đêm nào trời trong, chị hay ra bãi ngắm sao.",
            },
            new Villager
            {
                Name = "Chú Hai Lúa", Sheet = "ChuHaiLua", Island = "Bãi Dừa", Offset = new Vector2(2f, 9f), Wander = 4f,
                Lines = new[]
                {
                    "Chú trồng rau sau nhà, cần gì cứ nói.",
                    "Cá dìa thích ăn rong. Ngày mưa nó bơi sát bờ lắm.",
                    "Cô Tư có việc cho mấy đứa trẻ hoài. Ghé bảng nhiệm vụ coi.",
                },
                NightLine = "Ngủ sớm dậy sớm, đó là bí quyết của nhà nông.",
            },
            new Villager
            {
                Name = "Ông Năm Mực", Sheet = "OngNamMuc", Island = "Đảo San Hô", Offset = new Vector2(-3f, -4f), Wander = 3f,
                Lines = new[]
                {
                    "Hồi xưa ông lặn ở rạn này mỗi ngày. Mực ở đây dạn người lắm.",
                    "Lặn xuống thì thở đều, đừng ham. Đáy biển không chạy đi đâu.",
                    "Cá nóc thích buổi trưa. Bắt nó lên rồi nhớ thả lại, độc đó.",
                },
                NightLine = "Đêm ở rạn san hô có cá phát sáng. Ông thấy rồi, thiệt đó.",
            },
            new Villager
            {
                Name = "Cô Mai", Sheet = "CoMai", Island = "Đảo San Hô", Offset = new Vector2(3f, 3f), Wander = 4f,
                Lines = new[]
                {
                    "Cô đang đếm san hô. Năm nay chúng lên màu đẹp hơn năm ngoái.",
                    "Cá ở vùng nông ăn theo thuỷ triều. Cô ghi hết vào sổ đây.",
                    "Đừng bỏ rác xuống biển nhé. San hô nhạy cảm lắm.",
                },
                NightLine = "Ban đêm cô quan sát sao biển. Chúng đi ăn khi trời tối.",
            },
            new Villager
            {
                Name = "Lão Đá", Sheet = "LaoDa", Island = "Đảo Đá Đen", Offset = new Vector2(2f, 3f), Wander = 3f, IdleMin = 4f, IdleMax = 7f,
                Lines = new[]
                {
                    "…Ai cho cậu lên đây? À, thuyền. Ừ, cứ ở, đá không cắn.",
                    "Đá đen này là núi lửa cũ. Cá ở rạn quanh đây nhiều màu lạ lắm.",
                    "Lão ở một mình cho yên. Nhưng nói chuyện chút cũng vui.",
                },
                NightLine = "Đêm nghe sóng đập vào đá. Lão thích tiếng đó.",
            },
            new Villager
            {
                Name = "Ông Cả Đèn", Sheet = "OngCaDen", Island = "Đảo Sương Mù", Offset = new Vector2(3f, 4f), Wander = 4f,
                Lines = new[]
                {
                    "Sương ở đây dày lắm, ông phải thắp đèn cả ngày.",
                    "Biển sâu quanh đảo có cá kiếm. Cần phải chắc, dây phải bền.",
                    "Ba lô này đầy dầu đèn. Ông đi bộ lên hải đăng mỗi chiều.",
                },
                NightLine = "Đèn sáng rồi. Đêm nay tàu bè an tâm.",
            },
            new Villager
            {
                Name = "Cậu Sóng", Sheet = "CauSong", Island = "Đảo Sương Mù", Offset = new Vector2(-2f, -5f), Wander = 5f, IdleMin = 1.5f, IdleMax = 4f,
                Lines = new[]
                {
                    "Tớ đi khắp các đảo rồi. Bãi Dừa vẫn là nơi tớ nhớ nhất.",
                    "Đi biển thì nhìn trời. Chim bay thấp là sắp có gió lớn.",
                    "Cá thu chạy theo đàn ngoài khơi. Đi theo mấy con hải âu là gặp.",
                },
                NightLine = "Đêm nay tớ ngủ ngoài bãi. Sao ở đây nhiều lắm.",
            },
        };

        static void Install(GameSceneContext ctx)
        {
            var world = ctx.World;
            var root = world.Root != null ? world.Root.transform : null;
            var grid = world.Grid;
            var dock = LoadDock(grid);
            var bubble = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleSprite);

            var islands = world.Zones != null ? world.Zones.islands : new List<IslandDefinition>();
            var blockers = CollectBlockers(world, root);
            var taken = new List<Vector2>();
            int placed = 0;

            foreach (var v in Cast)
            {
                var island = islands.FirstOrDefault(i => i.displayName == v.Island);
                if (island == null) { Debug.LogWarning($"[NpcSetup] Island '{v.Island}' not found for {v.Name}."); continue; }

                var wanted = island.center + v.Offset;
                if (!FindSpot(grid, dock, blockers, taken, wanted, out var pos))
                {
                    Debug.LogWarning($"[NpcSetup] No free land near {wanted} for {v.Name}; skipped.");
                    continue;
                }
                taken.Add(pos);

                Build(v, pos, root, bubble);
                placed++;
            }

            Debug.Log($"[NpcSetup] {placed}/{Cast.Length} villagers placed.");
        }

        // ------------------------------------------------------------------ building

        static void Build(Villager v, Vector2 pos, Transform parent, Sprite bubbleSprite)
        {
            var go = new GameObject($"NPC_{v.Name}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            var spriteGo = new GameObject("Sprite");
            spriteGo.transform.SetParent(go.transform, false);
            var renderer = spriteGo.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = 0;

            var animator = go.AddComponent<DirectionalSpriteAnimator>();
            animator.target = renderer;
            animator.clips = new List<DirectionalSpriteAnimator.Clip>
            {
                QuestSetup.DirectionalClip("idle", $"{ArtDir}/{v.Sheet}_idle_16px.png", $"{v.Sheet}_idle_16px", 4, fps: 3.5f, loop: true),
                QuestSetup.DirectionalClip("walk", $"{ArtDir}/{v.Sheet}_walk_16px.png", $"{v.Sheet}_walk_16px", 4, fps: 7f, loop: true),
            };
            animator.Play("idle", Facing.Down, true);

            var body = go.AddComponent<CircleCollider2D>();
            body.radius = 0.3f;
            body.offset = new Vector2(0f, -0.15f);
            body.isTrigger = false;

            SpriteRenderer bubble = null;
            if (bubbleSprite != null)
            {
                var bubbleGo = new GameObject("Bubble");
                bubbleGo.transform.SetParent(go.transform, false);
                bubbleGo.transform.localPosition = new Vector3(0.25f, 0.85f, 0f);
                bubble = bubbleGo.AddComponent<SpriteRenderer>();
                bubble.sprite = bubbleSprite;
                bubble.sortingOrder = 6;
                bubble.enabled = false;
            }

            var npc = go.AddComponent<Npc>();
            npc.displayName = v.Name;
            npc.lines = v.Lines;
            npc.nightLine = v.NightLine;
            npc.anim = animator;
            npc.bubble = bubble;
            npc.home = pos;
            npc.wanderRadius = v.Wander;
            npc.idleMin = v.IdleMin;
            npc.idleMax = v.IdleMax;

            var interactable = go.AddComponent<Interactable>();
            interactable.prompt = $"nói chuyện với {v.Name}";
            interactable.radius = 2.0f;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(interactable.onInteract, new UnityAction(npc.Talk));
        }

        // ------------------------------------------------------------------ placement

        struct Blocker { public Vector2 Pos; public float Radius; public string Why; }

        /// <summary>
        /// Everything a villager must keep clear of. Colliders can't be queried reliably in edit mode
        /// for objects created this frame, so this is a distance check against known positions.
        /// </summary>
        static List<Blocker> CollectBlockers(WorldLayout world, Transform root)
        {
            var list = new List<Blocker>
            {
                new Blocker { Pos = world.ShopPosition, Radius = 3.2f, Why = "shop" },
                new Blocker { Pos = world.ShopPosition + new Vector2(0.9f, -2.1f), Radius = 1.8f, Why = "fish buyer" },
                new Blocker { Pos = world.ShopPosition + new Vector2(-3.5f, -2.0f), Radius = 2.2f, Why = "quest giver" },
                new Blocker { Pos = world.PlayerSpawn, Radius = 2.5f, Why = "player spawn" },
                new Blocker { Pos = world.BoatSpawn, Radius = 3.0f, Why = "boat" },
            };
            if (root == null) return list;

            foreach (var col in root.GetComponentsInChildren<Collider2D>())
            {
                if (col is TilemapCollider2D || col is CompositeCollider2D) continue;
                if (col.GetComponent<Npc>() != null) continue;
                list.Add(new Blocker { Pos = col.transform.position, Radius = 1.2f, Why = col.name });
            }
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t.name.StartsWith("Sign") || t.name.StartsWith("QuestBoard"))
                    list.Add(new Blocker { Pos = t.position, Radius = 1.2f, Why = t.name });
            return list;
        }

        static Tilemap LoadDock(WorldGrid grid)
        {
            if (grid == null || grid.grid == null) return null;
            var dock = grid.grid.transform.Find("Dock");
            return dock != null ? dock.GetComponent<Tilemap>() : null;
        }

        /// <summary>The wanted cell if it is free, else the nearest free cell in a widening ring.</summary>
        static bool FindSpot(WorldGrid grid, Tilemap dock, List<Blocker> blockers, List<Vector2> taken, Vector2 wanted, out Vector2 pos)
        {
            pos = wanted;
            if (grid == null || grid.grid == null) return true;

            var origin = grid.CellOf(wanted);
            for (int r = 0; r <= 8; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        var cell = origin + new Vector3Int(dx, dy, 0);
                        if (!Free(grid, dock, blockers, taken, cell)) continue;
                        var c = grid.CellCenter(cell);
                        pos = new Vector2(c.x, c.y);
                        return true;
                    }
            return false;
        }

        static bool Free(WorldGrid grid, Tilemap dock, List<Blocker> blockers, List<Vector2> taken, Vector3Int cell)
        {
            // The cell and its four neighbours must be land, none of them pier planks.
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx != 0 && dy != 0) continue;
                    var c = cell + new Vector3Int(dx, dy, 0);
                    if (!grid.IsLand(c)) return false;
                    if (dock != null && dock.HasTile(c)) return false;
                }

            var w = grid.CellCenter(cell);
            var p = new Vector2(w.x, w.y);
            foreach (var b in blockers)
                if (Vector2.Distance(p, b.Pos) < b.Radius) return false;
            foreach (var t in taken)
                if (Vector2.Distance(p, t) < 3f) return false;
            return true;
        }
    }
}
