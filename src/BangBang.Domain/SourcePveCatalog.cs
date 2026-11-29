namespace BangBang.Domain;

public sealed record SourcePveStage(int MapId, int CityId, int Chapter, string Name);
public sealed record SourcePveRequest(int RequestId, SourcePveStage Stage, int Difficulty)
{
    public int LayoutId => Stage.MapId;
}

/// <summary>Danh mục ID gốc từ pve_catalog.py; không dùng phép cộng để đoán map khó.</summary>
public static class SourcePveCatalog
{
    public static IReadOnlyList<SourcePveStage> Stages { get; } = Array.AsReadOnly(new SourcePveStage[]
    {
        new(201, 10100, 1, "Lính đánh thuê gian ác"),
        new(204, 10200, 1, "Đột kích sấm sét"),
        new(205, 10300, 1, "Trận chiến quyết liệt"),
        new(203, 10400, 1, "Mỏ vàng"),
        new(206, 10500, 1, "Anh hùng cứu mỹ nhân"),
        new(211, 20100, 2, "Thoát khỏi trại giam"),
        new(212, 20200, 2, "Nhảy vực cầu sinh"),
        new(213, 20300, 2, "Thoát khỏi miệng hổ"),
        new(401, 20400, 2, "Tàu ngầm đáng sợ"),
        new(402, 20500, 2, "Con đường dũng sĩ"),
        new(403, 20600, 2, "Nhện đấu Tank Siêu Cấp"),
        new(404, 30100, 3, "Truy kích cường địch"),
        new(405, 30200, 3, "Bảo vệ cầu"),
        new(406, 30300, 3, "Xe lửa cuồng bạo"),
        new(301, 30400, 3, "Cuộc chiến bờ biển"),
        new(302, 30500, 3, "Phá hủy đạn đạo"),
        new(303, 30600, 3, "Chiến hạm trọng yếu"),
        new(701, 40100, 4, "Sân bay gặp nạn"),
        new(702, 40200, 4, "Nhà ga phục kích"),
        new(703, 40300, 4, "Chiến hạm cuồng phong"),
        new(304, 40400, 4, "Rừng dã chiến"),
        new(305, 40500, 4, "Công xưởng tank"),
        new(306, 40600, 4, "Tank cuồng bạo"),
        new(501, 50100, 5, "Người ngoài hành tinh xâm lược"),
        new(502, 50200, 5, "Giải cứu sinh tử"),
        new(503, 50300, 5, "Thu hồi trạm không gian"),
        new(504, 50400, 5, "Phản công tuyệt địa"),
        new(505, 50500, 5, "Đại chiến người ngoài hành tinh"),
        new(506, 50600, 5, "Trận chiến thủ lĩnh"),
        new(601, 60100, 6, "Giải cứu nữ vương"),
        new(602, 60200, 6, "Thu hồi động cơ"),
        new(603, 60300, 6, "Chiến binh Sith"),
        new(30101, 60400, 6, "Người phán quyết"),
        new(30102, 60500, 6, "Behemoth Tinh Không"),
        new(30103, 60600, 6, "Bá Tước Dooku"),
        new(31201, 70100, 7, "Resident Evil"),
        new(31202, 70200, 7, "Tìm kiếm bệnh dịch"),
        new(31203, 70300, 7, "Lính sinh hóa"),
        new(31301, 70400, 7, "Thành phố chết"),
        new(31302, 70500, 7, "Red Bee"),
        new(31303, 70600, 7, "Sống hay chết"),
        new(31401, 80100, 8, "Hoang mạc chết chóc"),
        new(31402, 80200, 8, "Căn cứ hoang mạc"),
        new(31403, 80300, 8, "Bình minh đẫm máu"),
        new(31501, 80400, 8, "Trở lại thành phố"),
        new(31502, 80500, 8, "Bóng ma căn cứ"),
        new(31503, 80600, 8, "Nguồn gốc tận thế"),
        new(31601, 90100, 9, "Mê cung kinh hoàng"),
        new(31602, 90200, 9, "Nữ thần báo thù"),
    });
    private static readonly IReadOnlyDictionary<int, int> Hard = new Dictionary<int, int>
    {
        [5211] = 211,
        [5212] = 212,
        [5213] = 213,
        [5401] = 401,
        [5402] = 402,
        [5403] = 403,
        [5404] = 404,
        [5405] = 405,
        [5406] = 406,
        [5301] = 301,
        [5302] = 302,
        [5303] = 303,
        [5701] = 701,
        [5702] = 702,
        [5703] = 703,
        [5304] = 304,
        [5305] = 305,
        [5306] = 306,
        [5501] = 501,
        [5502] = 502,
        [5503] = 503,
        [5504] = 504,
        [5505] = 505,
        [5506] = 506,
        [5601] = 601,
        [5602] = 602,
        [5603] = 603,
        [31101] = 30101,
        [31102] = 30102,
        [31103] = 30103,
        [32201] = 31201,
        [32202] = 31202,
        [32203] = 31203,
        [32301] = 31301,
        [32302] = 31302,
        [32303] = 31303,
        [32401] = 31401,
        [32402] = 31402,
        [32403] = 31403,
        [32501] = 31501,
        [32502] = 31502,
        [32503] = 31503,
        [32601] = 31601,
        [32602] = 31602
    };
    public static IReadOnlyList<int> RequestIds { get; } = Array.AsReadOnly(Stages.Select(s => s.MapId).Concat(Hard.Keys).ToArray());
    public static SourcePveRequest Resolve(int request)
    {
        int layout = Hard.GetValueOrDefault(request, request);
        var stage = Stages.SingleOrDefault(s => s.MapId == layout) ?? throw new ArgumentException("Mã màn phụ bản chưa được hỗ trợ.");
        return new(request, stage, Hard.ContainsKey(request) ? 1 : 0);
    }
}
