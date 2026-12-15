using System.Collections.Generic;
using ChillCoast;
using UnityEngine;

namespace ProjectBootstrap
{
    /// <summary>
    /// Every villager's three-step story, authored here and handed to the runtime manager by
    /// NpcSetup. Steps unlock with the hull the player owns, so the far islands' errands only start
    /// once you can actually get there and back.
    /// </summary>
    static class VillagerQuestCatalog
    {
        static VillagerStep Step(QuestType type, int target, int reward, string request, string remind, string thanks,
                                 string speciesId = null, Rarity rarity = Rarity.Common, Zone zone = Zone.Shore,
                                 DayPhase phase = DayPhase.Day, float sizeCm = 0f, int boat = 0) =>
            new VillagerStep
            {
                type = type, target = target, rewardCoins = reward,
                speciesId = speciesId, rarity = rarity, zone = zone, phase = phase, sizeCm = sizeCm,
                requiresBoatLevel = boat,
                request = request, remind = remind, thanks = thanks,
            };

        public static List<VillagerChain> Build() => new List<VillagerChain>
        {
            new VillagerChain
            {
                villagerId = "basau",
                epilogue = "Con cứ ghé chơi, bà lúc nào cũng có bánh.",
                steps = new[]
                {
                    Step(QuestType.CatchSpecies, 2, 80,
                         "Con rảnh không? Bà thèm cá kèo kho tiêu mà mắt mũi kèm nhèm rồi. Kiếm cho bà hai con nghe.",
                         "Hai con cá kèo thôi con, bà chờ.",
                         "Đúng con cá kèo rồi! Tối nay bà kho, thơm cả xóm cho coi.",
                         speciesId: "mudskipper"),
                    Step(QuestType.CatchAnyN, 8, 220,
                         "Cuối tuần xóm mình ăn chung. Con câu giùm bà tám con, loại gì cũng được.",
                         "Được mấy con rồi con?",
                         "Chừng này là đủ nồi canh chua to đùng. Cảm ơn con nhiều.",
                         boat: 0),
                    Step(QuestType.CatchBigger, 1, 520,
                         "Bà kể hoài chuyện con cá to hồi xưa mà tụi nhỏ không tin. Con câu cho bà một con thiệt to — cỡ bốn mươi phân — để bà có cái mà khoe.",
                         "Phải con to cỡ bốn mươi phân lận nghe.",
                         "Trời đất ơi, to hơn bà kể nữa! Giờ tụi nhỏ hết cãi rồi.",
                         sizeCm: 40f),
                },
            },
            new VillagerChain
            {
                villagerId = "beti",
                epilogue = "Lớn lên em cũng đi câu giỏi như anh cho coi!",
                steps = new[]
                {
                    Step(QuestType.CatchSpecies, 1, 70,
                         "Anh ơi! Em khoe với tụi bạn là em có con cua đá mà em bắt hụt. Anh bắt giùm em một con đi, em năn nỉ đó.",
                         "Con cua đá đó anh, đừng quên nha!",
                         "Ưng quá đi! Mai em đem khoe cả xóm.",
                         speciesId: "rockcrab"),
                    Step(QuestType.CatchSpecies, 3, 190,
                         "Em muốn làm cái chuông sao biển treo trước nhà. Anh kiếm ba con sao biển nha?",
                         "Ba con sao biển nha anh.",
                         "Đẹp ghê! Gió thổi nó kêu leng keng luôn.",
                         speciesId: "starfish"),
                    Step(QuestType.CatchRarity, 1, 560,
                         "Tụi bạn nói em xạo, nói biển này làm gì có cá hiếm. Anh câu một con cá hiếm cho em chứng minh với!",
                         "Một con loại hiếm thôi anh, em tin anh mà.",
                         "Tụi nó câm nín luôn! Anh là nhất.",
                         rarity: Rarity.Rare),
                },
            },
            new VillagerChain
            {
                villagerId = "anhteo",
                epilogue = "Cá ở đâu nhiều thì cứ hỏi anh, anh chỉ cho.",
                steps = new[]
                {
                    Step(QuestType.CatchSpecies, 5, 90,
                         "Anh cần mồi cho chuyến ra khơi. Câu giùm anh năm con cá cơm đi, chỗ cầu tàu nhiều lắm.",
                         "Năm con cá cơm nha chú em.",
                         "Đủ mồi rồi. Chuyến này anh đi xa được đó.",
                         speciesId: "anchovy"),
                    Step(QuestType.EarnCoins, 400, 260,
                         "Lưới anh rách tơi tả, mà tiền thì chưa đủ. Chú em bán cá được bốn trăm xu rồi anh nhờ tiếp.",
                         "Bán cá đi chú em, bốn trăm xu.",
                         "Nghe nói chú em bán đắt lắm. Anh mua lưới mới được rồi, cảm ơn nghen.",
                         boat: 0),
                    Step(QuestType.CatchSpecies, 3, 540,
                         "Anh muốn bày tiệc cảm ơn cả xóm. Cá vược ba con — loại đó nướng là hết ý.",
                         "Ba con cá vược, anh chờ đó.",
                         "Tối nay nướng cá, chú em nhớ ghé nghen!",
                         speciesId: "seabass", boat: 1),
                },
            },
            new VillagerChain
            {
                villagerId = "chilan",
                epilogue = "Ghé chị lấy hoa về cắm cho vui nhà nghen.",
                steps = new[]
                {
                    Step(QuestType.CatchSpecies, 2, 100,
                         "Chị muốn nuôi hai con cá hề trong cái chum trước nhà. Em bắt giùm chị nghe?",
                         "Hai con cá hề thôi em.",
                         "Chúng nó bơi tung tăng dễ thương ghê. Cảm ơn em.",
                         speciesId: "clownfish"),
                    Step(QuestType.CatchAtPhase, 5, 240,
                         "Chị nghe nói cá lúc chiều tà ánh lên màu cam rất đẹp. Em câu năm con lúc chiều rồi kể chị nghe nhé.",
                         "Phải câu lúc chiều tà mới tính nha em.",
                         "Đúng như chị tưởng tượng. Chiều nay chị vẽ lại cảnh đó.",
                         phase: DayPhase.Dusk),
                    Step(QuestType.CatchSpecies, 2, 580,
                         "Chị đang làm một bức tranh về rạn san hô. Thiếu mỗi cá thần tiên — hai con để chị ngắm cho kỹ.",
                         "Cá thần tiên, hai con nha em.",
                         "Bức tranh xong rồi! Chị treo ngay cửa cho ai cũng thấy.",
                         speciesId: "angelfish", boat: 1),
                },
            },
            new VillagerChain
            {
                villagerId = "haillua",
                epilogue = "Rau chú lúc nào cũng sẵn, cứ hái mà ăn.",
                steps = new[]
                {
                    Step(QuestType.CatchSpecies, 4, 90,
                         "Cá bống kho tộ là món tủ của chú. Cháu kiếm bốn con, chú đãi cơm.",
                         "Bốn con cá bống nha cháu.",
                         "Thơm phức luôn! Chú để dành cho cháu một tộ.",
                         speciesId: "goby"),
                    Step(QuestType.CatchInZone, 6, 230,
                         "Chú muốn ủ phân cá bón rau, mà phải cá bắt ngay bờ mới hợp. Sáu con ở Bờ biển nghe cháu.",
                         "Cá bắt ở Bờ biển mới tính nha cháu.",
                         "Rau chú lên tốt là nhờ cháu đó. Mùa này ăn không hết.",
                         zone: Zone.Shore),
                    Step(QuestType.EarnCoins, 900, 600,
                         "Xóm mình góp tiền sửa cầu tàu. Cháu bán cá được chín trăm xu thì coi như góp phần của cháu rồi.",
                         "Chín trăm xu tiền bán cá, cháu ráng nghe.",
                         "Cầu tàu sửa xong rồi, đi hết ọp ẹp. Công cháu lớn lắm.",
                         boat: 0),
                },
            },
            new VillagerChain
            {
                villagerId = "nammuc",
                epilogue = "Xuống nước nhớ thở đều. Ông chờ nghe chuyện của cháu.",
                steps = new[]
                {
                    Step(QuestType.DiveCatch, 3, 180,
                         "Cháu biết lặn rồi hả? Vậy thử đi. Xuống bắn ba con bất kỳ, rồi lên đây ông coi tay nghề.",
                         "Ba con thôi, lặn từ từ đừng ham.",
                         "Được đó. Tay cầm lao chắc rồi, ông yên tâm.",
                         boat: 1),
                    Step(QuestType.DiveSpecies, 2, 360,
                         "Mực ống là con khó nhất rạn này — nó phun mực rồi chạy. Bắn được hai con thì cháu hơn ông hồi trẻ.",
                         "Hai con mực ống, ráng nghe cháu.",
                         "Hơn ông thiệt rồi. Ông giữ lời, khỏi cãi.",
                         speciesId: "dive_squid", boat: 1),
                    Step(QuestType.DiveTreasure, 2, 680,
                         "Hồi xưa ông thấy mấy cái rương dưới đáy mà không dám mở. Cháu mở giùm ông hai cái, coi trong đó có gì.",
                         "Hai cái rương dưới đáy biển.",
                         "Vậy là ông hết thắc mắc cả đời rồi. Cảm ơn cháu.",
                         boat: 2),
                },
            },
            new VillagerChain
            {
                villagerId = "comai",
                epilogue = "Số liệu của mình đầy đủ nhất vùng đó, cảm ơn cậu.",
                steps = new[]
                {
                    Step(QuestType.DiveSpecies, 2, 160,
                         "Cô cần đo hai con cá san hô cam. Cậu bắn giùm — nhẹ tay thôi, cô chỉ đo rồi thả.",
                         "Hai con cá san hô cam nhé cậu.",
                         "Số đo khớp với năm ngoái. Rạn này vẫn khoẻ.",
                         speciesId: "coral_orange", boat: 1),
                    Step(QuestType.DiveCatch, 6, 340,
                         "Cô muốn thống kê cả rạn. Sáu con bất kỳ, càng nhiều loài càng tốt.",
                         "Sáu con là cô đủ mẫu rồi.",
                         "Dữ liệu đẹp lắm! Cô ghi tên cậu vào sổ.",
                         boat: 1),
                    Step(QuestType.CatchSpecies, 1, 660,
                         "Cả đời cô chưa thấy cá ngựa ngoài đời. Một con thôi, cô vẽ xong là thả liền.",
                         "Một con cá ngựa, cô chờ được.",
                         "Cô ngồi vẽ hai tiếng liền. Đẹp hơn trong sách nhiều.",
                         speciesId: "seahorse", boat: 1),
                },
            },
            new VillagerChain
            {
                villagerId = "laoda",
                epilogue = "Ừ. Cậu tới thì lão cũng đỡ buồn.",
                steps = new[]
                {
                    Step(QuestType.CatchInZone, 4, 280,
                         "Cậu muốn lão nói chuyện à? Thì câu bốn con ở rạn này đi. Lão coi cậu có kiên nhẫn không.",
                         "Bốn con, câu ở rạn san hô.",
                         "Kiên nhẫn được đó. Lão nói chuyện với cậu được.",
                         zone: Zone.Reef, boat: 2),
                    Step(QuestType.DiveSpecies, 1, 520,
                         "Dưới rạn có con cá đỏ lửa. Nó nhanh, hai lao mới hạ được. Bắn về đây lão coi.",
                         "Một con cá đỏ lửa, dưới nước.",
                         "Lâu lắm rồi lão mới thấy lại màu đỏ đó.",
                         speciesId: "rock_red", boat: 2),
                    Step(QuestType.CatchSpecies, 2, 820,
                         "Bạch tuộc. Hai con. Đừng hỏi lão để làm gì.",
                         "Hai con bạch tuộc.",
                         "…Lão thả chúng về rồi. Lão chỉ muốn nhìn lại thôi. Cầm lấy, cậu xứng đáng.",
                         speciesId: "octopus", boat: 2),
                },
            },
            new VillagerChain
            {
                villagerId = "cadien",
                epilogue = "Đèn còn sáng là ông còn ở đây. Đi biển cẩn thận nghe.",
                steps = new[]
                {
                    Step(QuestType.CatchAtPhase, 5, 340,
                         "Ông trực đèn một mình, buồn lắm. Cậu câu năm con lúc đêm rồi lên đây kể ông nghe biển đêm thế nào.",
                         "Phải câu lúc đêm mới tính nghe cậu.",
                         "Nghe cậu kể mà ông thấy như mình xuống dưới đó. Cảm ơn.",
                         phase: DayPhase.Night, boat: 3),
                    Step(QuestType.CatchSpecies, 1, 700,
                         "Cá cần câu — con có cái đèn trên đầu ấy. Ông muốn xem ánh sáng của nó so với đèn ông thì sao.",
                         "Một con cá cần câu, chỉ có ban đêm thôi.",
                         "Đèn của nó ấm hơn đèn ông. Thiên nhiên vẫn hơn.",
                         speciesId: "anglerfish", boat: 3),
                    Step(QuestType.DiveSpecies, 1, 1200,
                         "Có con cá kiếm bạc lượn quanh chân hải đăng mấy năm nay. Ông già rồi, không xuống được nữa. Cậu xuống giùm ông.",
                         "Cá kiếm bạc, dưới đáy biển sâu.",
                         "Vậy là ông mãn nguyện rồi. Đèn này ông gác lại cho cậu cũng được.",
                         speciesId: "dive_swordfish", boat: 3),
                },
            },
            new VillagerChain
            {
                villagerId = "causong",
                epilogue = "Đi cùng tớ một chuyến không? Đùa thôi. Hay là thiệt?",
                steps = new[]
                {
                    Step(QuestType.CatchInZone, 5, 320,
                         "Tớ đang vẽ bản đồ cá cả vùng. Biển sâu thì tớ chưa dám ra lâu — cậu câu năm con ngoài đó giùm tớ.",
                         "Năm con ở biển sâu nha.",
                         "Bản đồ của tớ đầy thêm một mảng. Cảm ơn cậu nhiều.",
                         zone: Zone.DeepSea, boat: 3),
                    Step(QuestType.CatchRarity, 1, 780,
                         "Người ta kể ngoài khơi có cá huyền thoại. Tớ không tin tới khi thấy tận mắt. Câu một con đi.",
                         "Một con huyền thoại. Tớ chờ được.",
                         "Tớ thấy rồi. Giờ tớ mới dám kể mà không đỏ mặt.",
                         rarity: Rarity.Legendary, boat: 3),
                    Step(QuestType.CatchSpecies, 1, 1500,
                         "Còn một thứ nữa. Cua Vực Thẳm. Ai cũng nói nó không có thật. Cậu là người duy nhất tớ tin có thể câu được nó.",
                         "Cua Vực Thẳm — biển sâu, lúc chiều tối hoặc đêm.",
                         "…Nó có thật. Tớ ghi vào bản đồ, đề tên cậu ở dưới. Chuyến đi của tớ tới đây là trọn vẹn.",
                         speciesId: "riftcrab", boat: 3),
                },
            },
        };
    }
}
