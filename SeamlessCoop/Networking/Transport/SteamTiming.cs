using System.Diagnostics;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking.Transport;

internal interface ISteamTiming {
    SteamTiming Timing { get; }
}

// One anonymous window per local lobby. The host's own loopback must never
// contribute a low RTT or a fast dequeue to remote measurements.
internal sealed class SteamTiming {
    // Remote client only. A quiet stream, a high but steady RTT, and a slow
    // local frame are not evidence that motion updates arrived in a burst.
    internal struct DeliveryCadence {
        private long _now, _last, _burst, _until;
        private int _count;
        private bool _gap;
        internal bool Uneven => _now < _until;

        internal void BeginFrame(long milliseconds) {
            if (milliseconds - _now > 45) this = default;
            _now = milliseconds;
            _count = 0;
        }

        internal void Delivered() {
            if (++_count == 1) {
                _gap = _last != 0 && _now - _last >= 55;
                _last = _now;
            } else if (_count == 3 && _gap) {
                if (_burst != 0 && _now - _burst < 1500) _until = _now + 1500;
                _burst = _now;
            }
        }
    }

    internal DeliveryCadence Delivery;
    private int _samples, _last = -1, _peak, _delta, _events, _eventPeak, _native, _dispatch;
    private int _frames, _slow, _batch, _messages, _frag;
    private long _total, _frame, _frameTotal;
    internal static long Now => Stopwatch.GetTimestamp();
    internal (string Route, int Ping, long QueueMs)? Link { get; set; }
    internal (long Ack, int Slow)? LastWindow { get; private set; }


    // Only the remote client's Unity pump uses this slot. Adjacent visual-only
    // samples of one player in the same drain cannot render between callbacks.
    private PlayerUpdate _position;
    internal bool MergePosition(IPacketData data) {
        var last = _position;
        _position = null;
        if (data is not PlayerUpdate current || current.UpdateTypes.Count != 1 ||
            !current.UpdateTypes.Contains(PlayerUpdateType.Position)) return false;
        if (last == null || last.Id != current.Id) {
            _position = current;
            return false;
        }
        last.Position = current.Position;
        last.RidingLift = current.RidingLift;
        _position = last;
        return true;
    }

    private static int Ms(long ticks) => (int)(ticks * 1000 / Stopwatch.Frequency);

    internal void Ack(int ms, bool payload) {
        lock (this) {
            if (_last >= 0) _delta += System.Math.Abs(ms - _last);
            _last = ms;
            _peak = System.Math.Max(ms, _peak);
            _samples++;
            _total += ms;
            if (!payload) return;
            _events++;
            _eventPeak = System.Math.Max(ms, _eventPeak);
        }
    }

    internal void Dispatch(long start) {
        lock (this) _dispatch = System.Math.Max(_dispatch, Ms(Now - start));
    }

    internal void Frame() {
        _position = null;
        var now = Now;
        Delivery.BeginFrame(now * 1000 / Stopwatch.Frequency);
        if (_frame != 0) {
            _frames++;
            _frameTotal += now - _frame;
            _slow = System.Math.Max(_slow, Ms(now - _frame));
        }
        _frame = now;
    }

    internal void Receive(long microseconds, int batch, bool fullSegment) {
        _messages++;
        if (fullSegment) _frag++;
        _batch = System.Math.Max(batch, _batch);
        _native = System.Math.Max(_native, (int)(microseconds / 1000));
    }

    internal string Sample() {
        lock (this) {
            LastWindow = _samples == 0 ? null : (Mean(_total, _samples), _slow);
            var sample = $"app n={_samples} avg={Mean(_total, _samples)} max={_peak} " +
                $"jitter={Mean(_delta, _samples - 1)} events={_events} eventAck={_eventPeak} " +
                $"dispatch={_dispatch} native={_native} batch={_batch} rx={_messages} full={_frag} " +
                $"frames={_frames} frame={Mean(Ms(_frameTotal), _frames)} slow={_slow}";
            _samples = _peak = _delta = _events = _eventPeak = _native = _dispatch = 0;
            _frames = _slow = _batch = _messages = _frag = 0;
            _total = _frameTotal = 0;
            _last = -1;
            return sample;
        }
    }

    private static long Mean(long total, int count) => count <= 0 ? -1 : total / count;
}
