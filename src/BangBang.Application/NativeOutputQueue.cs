using System.Threading.Channels;
using BangBang.Contracts;

namespace BangBang.Application;

/// <summary>Ordered atomic publication batches with a strict2MiB pending-byte budget.
/// A large map entry consumes one queue slot; the existing socket still sends native frames in order.</summary>
public sealed class NativeOutputQueue
{
    public const int ByteLimit = 2 * 1024 * 1024;
    private readonly Channel<SixcubeFrame[]> _batches = Channel.CreateBounded<SixcubeFrame[]>(new BoundedChannelOptions(128) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait, AllowSynchronousContinuations = false });
    private long _bytes;
    public long PendingBytes => Interlocked.Read(ref _bytes);
    public ChannelReader<SixcubeFrame> Reader { get; }
    public NativeOutputQueue() => Reader = new FrameReader(this);
    private static int Size(SixcubeFrame f) => checked(f.Payload.Length + 16);
    public bool TryWrite(SixcubeFrame frame) => TryWriteBatch([frame]);
    public bool TryWriteBatch(IReadOnlyList<SixcubeFrame> frames)
    {
        if (frames.Count == 0) return true;
        long bytes = 0; foreach (var f in frames) { bytes += Size(f); if (bytes > ByteLimit) return false; }
        if (Interlocked.Add(ref _bytes, bytes) > ByteLimit) { Interlocked.Add(ref _bytes, -bytes); return false; }
        if (_batches.Writer.TryWrite(frames.ToArray())) return true;
        Interlocked.Add(ref _bytes, -bytes); return false;
    }
    public bool TryComplete(Exception? error = null) => _batches.Writer.TryComplete(error);
    private sealed class FrameReader(NativeOutputQueue owner) : ChannelReader<SixcubeFrame>
    {
        private SixcubeFrame[]? _current;
        private int _index;
        private readonly TaskCompletionSource _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool HasCurrent => _current is not null && _index < _current.Length;
        private void CompleteIfDrained()
        {
            var task = owner._batches.Reader.Completion;
            if (HasCurrent || !task.IsCompleted) return;
            if (task.IsFaulted) _done.TrySetException(task.Exception!.InnerExceptions); else if (task.IsCanceled) _done.TrySetCanceled(); else _done.TrySetResult();
        }
        public override Task Completion { get { CompleteIfDrained(); return _done.Task; } }
        public override bool TryRead(out SixcubeFrame item)
        {
            if (!HasCurrent) { _current = null; _index = 0; if (!owner._batches.Reader.TryRead(out _current)) { item = default!; CompleteIfDrained(); return false; } }
            item = _current![_index++]; Interlocked.Add(ref owner._bytes, -Size(item)); CompleteIfDrained(); return true;
        }
        public override async ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken = default)
        {
            if (HasCurrent) return true;
            try { bool ready = await owner._batches.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false); CompleteIfDrained(); return ready; }
            catch { CompleteIfDrained(); throw; }
        }
    }
}
