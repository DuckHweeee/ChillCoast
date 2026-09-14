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
        const string MarkAvailable = ArtDir + "/Mark_available.png";
        const string MarkReady = ArtDir + "/Mark_ready.png";
        const string HouseDir = "Assets/Game/Art/Houses";

        static NpcSetup() { SceneHooks.Register("npcs", game: Install, order: 220); }

        /// <summary>What a station's offset is measured from, so routines can name real landmarks.</summary>
        enum Spot { Island, Pier, Shop, House }

        sealed class Stop
        {
            public Spot From = Spot.Island;
            public Vector2 Offset;
            public float Radius = 3f;
            public VillagerActivity Activity = VillagerActivity.Wander;
            public Facing Face = Facing.Down;
            public string Line;
        }

        sealed class Villager
        {
            public string Id, Name, Sheet, Island;
            public Vector2 Offset;           // tiles from the island centre — where their house goes
            public string House;             // sprite base name under Assets/Game/Art/Houses
            public Vector2 HouseSize = new Vector2(2.1f, 1.3f);   // blocking part of the building
            public float Wander = 4f;
            public float IdleMin = 2f, IdleMax = 5f;
            public string[] Lines;
            public string NightLine;
            public string KnockAway, KnockHome;
            public Stop Dawn, Day, Dusk;     // night is always "go home"
        }

        static readonly Villager[] Cast =
        {
            new Villager
            {
                Id = "basau", Name = "Bà Sáu", Sheet = "BaSau", Island = "Bãi Dừa",
                Offset = new Vector2(6f, 5f), House = "house_basau",
                Wander = 3f, IdleMin = 3f, IdleMax = 6f,
                KnockAway = "Cửa khép hờ, mùi bánh còn thơm. Bà đi đâu đó rồi.",
                KnockHome = "Bên trong có tiếng radio nho nhỏ. Bà chưa ngủ đâu.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(1.5f, -2f), Radius = 2f, Activity = VillagerActivity.Idle, Face = Facing.Down, Line = "Sáng nào bà cũng ra hiên ngồi ngắm biển một lúc." },
                Day  = new Stop { From = Spot.Shop, Offset = new Vector2(-2.5f, -2.5f), Radius = 3f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Bà ghé quán ông Bảy mua chút cá kho. Trưa nay nấu canh chua." },
                Dusk = new Stop { From = Spot.House, Offset = new Vector2(0f, -2.5f), Radius = 3f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Chiều mát, bà tưới mấy chậu hoa trước nhà." },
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
                Id = "beti", Name = "Bé Tí", Sheet = "BeTi", Island = "Bãi Dừa",
                Offset = new Vector2(-4f, -9f), House = "house_beti",
                Wander = 5f, IdleMin = 1f, IdleMax = 3f,
                KnockAway = "Cửa mở toang, đồ chơi vứt đầy sân. Chắc nó chạy ra bãi rồi.",
                KnockHome = "Mẹ nó đang la: 'Ngủ đi con!'. Thôi để mai.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(0f, -2.5f), Radius = 3f, Activity = VillagerActivity.Idle, Face = Facing.Down, Line = "Em dậy sớm nhất xóm đó! Mà tại mẹ kêu dậy thôi." },
                Day  = new Stop { From = Spot.Pier, Offset = new Vector2(-3f, -3f), Radius = 5f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Em ra bãi mò cua. Anh coi nè, em bắt được con này!" },
                Dusk = new Stop { From = Spot.Pier, Offset = new Vector2(2f, -2f), Radius = 4f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Chiều em ra cầu tàu ngóng thuyền về. Vui lắm." },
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
                Id = "anhteo", Name = "Anh Tèo", Sheet = "AnhTeo", Island = "Bãi Dừa",
                Offset = new Vector2(-11f, 5f), House = "house_anhteo",
                Wander = 3f, IdleMin = 2f, IdleMax = 5f,
                KnockAway = "Lưới phơi trước cửa còn ướt. Anh Tèo đi làm rồi.",
                KnockHome = "Trong nhà có tiếng vá lưới lạch cạch. Anh còn thức.",
                Dawn = new Stop { From = Spot.Pier, Offset = new Vector2(-1.5f, 1.5f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Sáng sớm là giờ cá ăn. Anh ra cầu tàu từ lúc trời còn tối." },
                Day  = new Stop { From = Spot.Shop, Offset = new Vector2(2.5f, -2f), Radius = 2f, Activity = VillagerActivity.Idle, Face = Facing.Left, Line = "Anh đem cá qua bán cho ông Bảy. Được giá thì về sớm." },
                Dusk = new Stop { From = Spot.House, Offset = new Vector2(-1.5f, -2f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Right, Line = "Chiều anh ngồi vá lưới. Ngày nào cũng rách vài chỗ." },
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
                Id = "chilan", Name = "Chị Lan", Sheet = "ChiLan", Island = "Bãi Dừa",
                Offset = new Vector2(8f, -6f), House = "house_chilan",
                Wander = 4f, IdleMin = 2f, IdleMax = 5f,
                KnockAway = "Trước cửa có giỏ hoa mới hái. Chị đi đâu gần đây thôi.",
                KnockHome = "Đèn trong nhà vàng ấm. Chị đang cắm hoa.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(-2f, -2f), Radius = 3f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Chị tưới dừa lúc sáng sớm, nước mát cây mới ngọt." },
                Day  = new Stop { From = Spot.Island, Offset = new Vector2(3f, 3f), Radius = 5f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Trưa chị đi hái hoa dại quanh đảo. Về cắm cho đẹp nhà." },
                Dusk = new Stop { From = Spot.Pier, Offset = new Vector2(3f, -3f), Radius = 4f, Activity = VillagerActivity.Idle, Face = Facing.Down, Line = "Chiều chị ra bãi ngắm hoàng hôn. Đẹp nhất trong ngày đó." },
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
                Id = "haillua", Name = "Chú Hai Lúa", Sheet = "ChuHaiLua", Island = "Bãi Dừa",
                Offset = new Vector2(3f, 11f), House = "house_haillua",
                Wander = 4f, IdleMin = 2f, IdleMax = 5f,
                KnockAway = "Cuốc dựng cạnh cửa, đất còn dính. Chú ra vườn rồi.",
                KnockHome = "Chú ngáy to thiệt. Nông dân ngủ sớm mà.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(2.5f, -1.5f), Radius = 3f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Sáng chú ra vườn nhổ cỏ. Rau lên tốt lắm." },
                Day  = new Stop { From = Spot.House, Offset = new Vector2(-2.5f, -1.5f), Radius = 3f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Trưa nắng chú tưới rau. Cực mà vui." },
                Dusk = new Stop { From = Spot.Shop, Offset = new Vector2(-3f, 2f), Radius = 3f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Chiều chú đem rau ra đổi cá. Đổi qua đổi lại, xóm mình vậy đó." },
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
                Id = "nammuc", Name = "Ông Năm Mực", Sheet = "OngNamMuc", Island = "Đảo San Hô",
                Offset = new Vector2(-5f, -5f), House = "house_nammuc",
                Wander = 3f, IdleMin = 2f, IdleMax = 5f,
                KnockAway = "Bộ đồ lặn treo ngoài hiên còn nhỏ nước. Ông xuống biển rồi.",
                KnockHome = "Ông đang hong khô đồ nghề. Mai lại lặn tiếp.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(0f, -2.5f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Sáng ông kiểm lại dây với lao. Đồ nghề hư là mất mạng như chơi." },
                Day  = new Stop { From = Spot.Island, Offset = new Vector2(-2f, -8f), Radius = 4f, Activity = VillagerActivity.Idle, Face = Facing.Down, Line = "Trưa nước trong, ông ngồi đây ngó xuống rạn cho đã mắt." },
                Dusk = new Stop { From = Spot.House, Offset = new Vector2(2.5f, -2f), Radius = 3f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Chiều ông phơi mực. Khô mực nướng thì hết sẩy." },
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
                Id = "comai", Name = "Cô Mai", Sheet = "CoMai", Island = "Đảo San Hô",
                Offset = new Vector2(5f, 4f), House = "house_comai",
                Wander = 4f, IdleMin = 2f, IdleMax = 5f,
                KnockAway = "Trên bàn ngoài hiên có xấp giấy chặn bằng vỏ ốc. Cô đi khảo sát rồi.",
                KnockHome = "Đèn bàn còn sáng. Cô ghi chép tới khuya.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(2.5f, -1.5f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Right, Line = "Sáng cô ghi lại số liệu đêm qua. Chữ xấu quá, đừng nhìn." },
                Day  = new Stop { From = Spot.Island, Offset = new Vector2(8f, -2f), Radius = 4f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Trưa cô ra bờ đếm san hô. Năm nay chúng khoẻ hơn." },
                Dusk = new Stop { From = Spot.House, Offset = new Vector2(-2f, -2f), Radius = 3f, Activity = VillagerActivity.Idle, Face = Facing.Down, Line = "Chiều cô pha trà, ngồi đọc lại ghi chép." },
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
                Id = "laoda", Name = "Lão Đá", Sheet = "LaoDa", Island = "Đảo Đá Đen",
                Offset = new Vector2(3f, 4f), House = "house_laoda",
                Wander = 3f, IdleMin = 4f, IdleMax = 7f,
                KnockAway = "Hang trống. Chỉ có tiếng gió lùa qua khe đá.",
                KnockHome = "Có ánh lửa trong hang. Lão không thích bị quấy.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(-2.5f, -2f), Radius = 2f, Activity = VillagerActivity.Idle, Face = Facing.Down, Line = "Sáng lão ngồi đây. Đá ấm dần lên theo mặt trời." },
                Day  = new Stop { From = Spot.Island, Offset = new Vector2(-4f, -4f), Radius = 3f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Lão đi lượm củi trôi. Biển cho gì thì lấy nấy." },
                Dusk = new Stop { From = Spot.House, Offset = new Vector2(2f, -2f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Chiều lão nhóm lửa. Đêm ở đây lạnh lắm." },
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
                Id = "cadien", Name = "Ông Cả Đèn", Sheet = "OngCaDen", Island = "Đảo Sương Mù",
                Offset = new Vector2(4f, 5f), House = "house_cadien",
                HouseSize = new Vector2(2.3f, 1.4f),
                Wander = 4f, IdleMin = 2f, IdleMax = 5f,
                KnockAway = "Cửa hải đăng khoá. Chắc ông đi lấy dầu.",
                KnockHome = "Trên cao có tiếng bước chân. Ông đang trực đèn.",
                Dawn = new Stop { From = Spot.House, Offset = new Vector2(0f, -3f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Sáng ông tắt đèn, lau kính. Bụi muối bám dày lắm." },
                Day  = new Stop { From = Spot.Island, Offset = new Vector2(-5f, -4f), Radius = 4f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Ban ngày ông đi dạo cho giãn chân. Đứng canh đèn hoài mỏi lắm." },
                Dusk = new Stop { From = Spot.House, Offset = new Vector2(1.5f, -2.5f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Up, Line = "Chiều là giờ ông châm dầu. Trời tối là đèn phải sáng." },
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
                Id = "causong", Name = "Cậu Sóng", Sheet = "CauSong", Island = "Đảo Sương Mù",
                Offset = new Vector2(-4f, -6f), House = "house_causong",
                Wander = 5f, IdleMin = 1.5f, IdleMax = 4f,
                KnockAway = "Chỉ có cái lều với đống tro nguội. Cậu ta lại đi lang thang.",
                KnockHome = "Trong lều có tiếng đàn nho nhỏ. Cậu ta hát dở tệ.",
                Dawn = new Stop { From = Spot.Island, Offset = new Vector2(-8f, 2f), Radius = 5f, Activity = VillagerActivity.Wander, Face = Facing.Down, Line = "Sáng tớ đi vòng quanh đảo. Mỗi ngày thấy một thứ mới." },
                Day  = new Stop { From = Spot.Pier, Offset = new Vector2(-2f, -2f), Radius = 4f, Activity = VillagerActivity.Idle, Face = Facing.Down, Line = "Trưa tớ ra bến ngồi. Có thuyền nào ghé thì hỏi chuyện." },
                Dusk = new Stop { From = Spot.House, Offset = new Vector2(1.5f, -1.5f), Radius = 2f, Activity = VillagerActivity.Work, Face = Facing.Down, Line = "Chiều tớ nhóm lửa nướng cá. Ăn không?" },
                Lines = new[]
                {
                    "Tớ đi khắp các đảo rồi. Bãi Dừa vẫn là nơi tớ nhớ nhất.",
                    "Đi biển thì nhìn trời. Chim bay thấp là sắp có gió lớn.",
                    "Cá thu chạy theo đàn ngoài khơi. Đi theo mấy con hải âu là gặp.",
                },
                NightLine = "Đêm nay tớ ngủ ngoài bãi. Sao ở đây nhiều lắm.",
            },
        };

        /// <summary>
        /// Ông Bảy Râu and cô Tư keep their posts around the clock, so the shop and the board never
        /// close — but they still live somewhere. These houses stand empty and light up at dusk.
        /// </summary>
        sealed class Cottage
        {
            public string Owner, House, Island;
            public Vector2 Offset;
            public string Knock;
        }

        static readonly Cottage[] Cottages =
        {
            new Cottage
            {
                Owner = "ông Bảy Râu", House = "house_bayrau", Island = "Bãi Dừa", Offset = new Vector2(-4f, 7f),
                Knock = "Giàn cá phơi còn đầy. Ông Bảy ở ngoài quán cả ngày, cứ ra đó tìm.",
            },
            new Cottage
            {
                Owner = "cô Tư", House = "house_cotu", Island = "Bãi Dừa", Offset = new Vector2(-9f, -4f),
                Knock = "Cô Tư đang đứng ở bảng nhiệm vụ. Nhà thì lúc nào cũng gọn gàng vậy đó.",
            },
        };

        static void Install(GameSceneContext ctx)
        {
            var world = ctx.World;
            var root = world.Root != null ? world.Root.transform : null;
            var grid = world.Grid;
            var dock = LoadDock(grid);
            var bubble = AssetDatabase.LoadAssetAtPath<Sprite>(BubbleSprite);

            var marks = (AssetDatabase.LoadAssetAtPath<Sprite>(MarkAvailable),
                         AssetDatabase.LoadAssetAtPath<Sprite>(MarkReady));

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
                // The house owns the spot; the villager starts on its doorstep.
                blockers.Add(new Blocker { Pos = pos, Radius = 2.6f, Why = $"house of {v.Name}" });

                var house = BuildHouse(v, pos, root);
                Build(v, house, island, world, root, bubble, marks, grid, dock);
                placed++;
            }

            // The shopkeeper and the quest giver live here too, even though they never go home.
            foreach (var c in Cottages)
            {
                var island = islands.FirstOrDefault(i => i.displayName == c.Island);
                if (island == null) continue;
                if (!FindSpot(grid, dock, blockers, taken, island.center + c.Offset, out var spot))
                {
                    Debug.LogWarning($"[NpcSetup] No free land for {c.Owner}'s cottage; skipped.");
                    continue;
                }
                taken.Add(spot);
                blockers.Add(new Blocker { Pos = spot, Radius = 2.6f, Why = $"cottage of {c.Owner}" });
                BuildCottage(c, spot, root);
            }

            // The villagers' own errands live on the Systems object, beside the daily board.
            var quests = ctx.Systems.GetComponent<VillagerQuestManager>() ?? ctx.Systems.AddComponent<VillagerQuestManager>();
            quests.chains = VillagerQuestCatalog.Build();

            Debug.Log($"[NpcSetup] {placed}/{Cast.Length} villagers placed, {quests.chains.Count} quest chains loaded.");
        }

        // ------------------------------------------------------------------ building

        /// <summary>The villager's house, with a lit night sprite and a door you can knock on.</summary>
        static VillagerHome BuildHouse(Villager v, Vector2 pos, Transform parent)
        {
            var day = AssetDatabase.LoadAssetAtPath<Sprite>($"{HouseDir}/{v.House}.png");
            var night = AssetDatabase.LoadAssetAtPath<Sprite>($"{HouseDir}/{v.House}_lit.png");
            if (day == null) { Debug.LogWarning($"[NpcSetup] House sprite '{v.House}' missing for {v.Name}."); return null; }

            var go = new GameObject($"House_{v.Name}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = day;
            renderer.sortingOrder = 0;

            // Only the lower wall blocks; the roof overhangs and is walked under, like the shop hut.
            var box = go.AddComponent<BoxCollider2D>();
            box.size = v.HouseSize;
            box.offset = new Vector2(0f, -0.75f);

            var home = go.AddComponent<VillagerHome>();
            home.ownerName = v.Name;
            home.body = renderer;
            home.daySprite = day;
            home.nightSprite = night != null ? night : day;
            home.knockLineAway = v.KnockAway;
            home.knockLineHome = v.KnockHome;
            // Doorstep: a tile in front of the door, clear of the wall collider.
            home.doorPosition = pos + new Vector2(0f, -1.6f);

            var knock = go.AddComponent<Interactable>();
            knock.prompt = $"gõ cửa nhà {v.Name}";
            knock.radius = 1.4f;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(knock.onInteract, new UnityAction(home.Knock));

            return home;
        }

        /// <summary>A house with nobody to walk out of it — the owner is always at their post.</summary>
        static void BuildCottage(Cottage c, Vector2 pos, Transform parent)
        {
            var day = AssetDatabase.LoadAssetAtPath<Sprite>($"{HouseDir}/{c.House}.png");
            var night = AssetDatabase.LoadAssetAtPath<Sprite>($"{HouseDir}/{c.House}_lit.png");
            if (day == null) { Debug.LogWarning($"[NpcSetup] House sprite '{c.House}' missing."); return; }

            var go = new GameObject($"House_{c.Owner}");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(pos.x, pos.y, 0f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = day;
            renderer.sortingOrder = 0;

            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2.1f, 1.3f);
            box.offset = new Vector2(0f, -0.75f);

            var home = go.AddComponent<VillagerHome>();
            home.ownerName = c.Owner;
            home.body = renderer;
            home.daySprite = day;
            home.nightSprite = night != null ? night : day;
            home.knockLineAway = c.Knock;
            home.knockLineHome = c.Knock;
            home.doorPosition = pos + new Vector2(0f, -1.6f);

            var knock = go.AddComponent<Interactable>();
            knock.prompt = $"gõ cửa nhà {c.Owner}";
            knock.radius = 1.4f;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(knock.onInteract, new UnityAction(home.Knock));
        }

        static void Build(Villager v, VillagerHome house, IslandDefinition island, WorldLayout world,
                          Transform parent, Sprite bubbleSprite, (Sprite available, Sprite ready) marks,
                          WorldGrid grid, Tilemap dock)
        {
            var pos = house != null ? house.doorPosition : island.center + v.Offset;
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

            SpriteRenderer marker = null;
            if (marks.available != null)
            {
                var markGo = new GameObject("QuestMarker");
                markGo.transform.SetParent(go.transform, false);
                markGo.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                marker = markGo.AddComponent<SpriteRenderer>();
                marker.sprite = marks.available;
                marker.sortingOrder = 7;
                marker.enabled = false;
            }

            var npc = go.AddComponent<Npc>();
            npc.villagerId = v.Id;
            npc.displayName = v.Name;
            npc.lines = v.Lines;
            npc.nightLine = v.NightLine;
            npc.anim = animator;
            npc.body = renderer;
            npc.bubble = bubble;
            npc.questMarker = marker;
            npc.questAvailableIcon = marks.available;
            npc.questReadyIcon = marks.ready;
            npc.home = pos;
            npc.house = house;
            npc.wanderRadius = v.Wander;
            npc.idleMin = v.IdleMin;
            npc.idleMax = v.IdleMax;
            npc.stations = BuildRoutine(v, house, island, world, grid, dock);

            var interactable = go.AddComponent<Interactable>();
            interactable.prompt = $"nói chuyện với {v.Name}";
            interactable.priority = 10;   // beats their own front door when both are in range
            interactable.radius = 2.0f;
            UnityEditor.Events.UnityEventTools.AddPersistentListener(interactable.onInteract, new UnityAction(npc.Talk));
        }

        /// <summary>
        /// Turns the authored routine into four world-space stations, one per DayPhase. Night always
        /// sends them home; the others resolve their landmark, then snap to the nearest walkable land
        /// so nobody spends the afternoon standing in the sea.
        /// </summary>
        static VillagerStation[] BuildRoutine(Villager v, VillagerHome house, IslandDefinition island,
                                              WorldLayout world, WorldGrid grid, Tilemap dock)
        {
            var houseAt = house != null ? (Vector2)(Vector3)house.transform.position : island.center + v.Offset;

            Vector2 Anchor(Spot from) => from switch
            {
                Spot.Pier => world.BoatSpawn,
                Spot.Shop => world.ShopPosition,
                Spot.House => houseAt,
                _ => island.center,
            };

            VillagerStation Make(Stop stop)
            {
                if (stop == null) return new VillagerStation { position = houseAt, radius = v.Wander };
                var wanted = Anchor(stop.From) + stop.Offset;
                return new VillagerStation
                {
                    position = NearestWalkable(grid, dock, wanted),
                    radius = stop.Radius,
                    activity = stop.Activity,
                    workFacing = stop.Face,
                    line = stop.Line,
                };
            }

            return new[]
            {
                Make(v.Dawn),
                Make(v.Day),
                Make(v.Dusk),
                new VillagerStation
                {
                    position = house != null ? house.doorPosition : houseAt,
                    radius = 1f,
                    activity = VillagerActivity.Home,
                    line = null,
                },
            };
        }

        /// <summary>The wanted point if it is walkable land, else the nearest cell that is.</summary>
        static Vector2 NearestWalkable(WorldGrid grid, Tilemap dock, Vector2 wanted)
        {
            if (grid == null || grid.grid == null) return wanted;
            var origin = grid.CellOf(wanted);
            for (int r = 0; r <= 10; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        var cell = origin + new Vector3Int(dx, dy, 0);
                        if (!grid.IsLand(cell)) continue;
                        if (dock != null && dock.HasTile(cell)) continue;
                        var c = grid.CellCenter(cell);
                        return new Vector2(c.x, c.y);
                    }
            return wanted;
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
