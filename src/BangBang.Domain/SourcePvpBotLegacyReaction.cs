namespace BangBang.Domain;

/// <summary>
/// Nhịp phản ứng legacy theo bot_ai.tick.
///
/// TSnapshot phải là dữ liệu bất biến, ví dụ record chứa các giá trị
/// đã chụp. Không truyền actor sống hoặc collection đang bị sửa.
///
/// Lớp này không đọc thế giới, không gọi Advance và không chạy timer.
/// Thời gian, RNG, quyết định và quan sát đều do bộ điều khiển truyền vào.
/// </summary>
public sealed class SourcePvpBotLegacyReaction<TSnapshot>
    where TSnapshot : notnull
{
    private readonly Func<TSnapshot> _emptySnapshot;
    private readonly double _reactionScale;

    private TSnapshot _pending = default!;
    private int? _generation;
    private long _noticeAt;
    private long _lastNow = -1;
    private bool _insideTick;

    public long? NextNoticeAt =>
        _generation.HasValue ? _noticeAt : null;

    public SourcePvpBotLegacyReaction(
        Func<TSnapshot> emptySnapshot,
        double reactionScale = 1d)
    {
        ArgumentNullException.ThrowIfNull(emptySnapshot);
        if (!double.IsFinite(reactionScale) || reactionScale <= 0d)
            throw new ArgumentOutOfRangeException(nameof(reactionScale));

        _emptySnapshot = emptySnapshot;
        _reactionScale = reactionScale;
    }

    public void Reset()
    {
        if (_insideTick)
        {
            throw new InvalidOperationException(
                "Không reset nhịp bot trong lúc đang xử lý phản ứng.");
        }

        // Bỏ cả dữ liệu quan sát và thời gian của trận/lần sống cũ.
        _pending = default!;
        _generation = null;
        _noticeAt = 0;
        _lastNow = -1;
    }

    public bool Tick(
        int generation,
        long now,
        bool alive,
        Func<int, int, int> randomIntInclusive,
        Action<TSnapshot> decide,
        Func<TSnapshot> observe)
    {
        ArgumentNullException.ThrowIfNull(randomIntInclusive);
        ArgumentNullException.ThrowIfNull(decide);
        ArgumentNullException.ThrowIfNull(observe);

        if (_insideTick)
        {
            throw new InvalidOperationException(
                "Không gọi lồng nhịp phản ứng của cùng một bot.");
        }

        if (generation < 0 || now < 0)
        {
            throw new ArgumentException(
                "Thế hệ hoặc thời gian bot không hợp lệ.");
        }

        if (now < _lastNow)
        {
            throw new ArgumentException(
                "Thời gian bot không được chạy lùi.");
        }

        _lastNow = now;
        _insideTick = true;

        try
        {
            // Bot chết không quan sát, quyết định hoặc tiêu thụ RNG.
            if (!alive)
                return false;

            if (!_generation.HasValue)
            {
                // Lần đầu có brain: chờ ngẫu nhiên 180–350 ms.
                Initialize(
                    generation,
                    now,
                    DrawDelay(randomIntInclusive));

                return false;
            }

            if (_generation.Value != generation)
            {
                // Brain đã tồn tại nhưng actor vừa sang thế hệ mới:
                // nguồn dùng thời gian chờ cố định 250 ms, không lấy RNG.
                Initialize(generation, now, 250);
                return false;
            }

            if (now < _noticeAt)
                return false;

            // Thứ tự bắt buộc:
            // 1. Quyết định bằng dữ liệu đã chụp ở phản ứng trước.
            decide(_pending);

            // 2. Sau quyết định mới quan sát trạng thái hiện tại.
            // Dữ liệu này chỉ được đưa vào decide ở phản ứng sau.
            var next = observe();

            if (next is null)
            {
                throw new InvalidOperationException(
                    "Bộ quan sát bot trả về dữ liệu null.");
            }

            _pending = next;

            // 3. Hẹn phản ứng tiếp theo, dùng RNG do trận cung cấp.
            _noticeAt = checked(now + DrawDelay(randomIntInclusive));

            return true;
        }
        finally
        {
            _insideTick = false;
        }
    }

    private void Initialize(int generation, long now, int delay)
    {
        var empty = _emptySnapshot();

        if (empty is null)
        {
            throw new InvalidOperationException(
                "Bản quan sát rỗng của bot không được null.");
        }

        long noticeAt = checked(now + delay);

        _pending = empty;
        _generation = generation;
        _noticeAt = noticeAt;
    }

    private int DrawDelay(Func<int, int, int> randomIntInclusive)
    {
        int delay = randomIntInclusive(180, 350);

        if (delay is < 180 or > 350)
        {
            throw new InvalidOperationException(
                "RNG nhịp bot phải trả giá trị trong khoảng 180–350.");
        }

        return _reactionScale == 1d
            ? delay
            : Math.Max(60, (int)Math.Round(delay * _reactionScale, MidpointRounding.ToEven));
    }
}