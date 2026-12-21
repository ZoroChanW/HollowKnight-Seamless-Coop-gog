// HKMultiplayerMOD 4b86e65, NetConnection.BaseRtt, AdjustLowRate and
// low-priority chunk budget (MIT, Yesid Robayo). HKMP pulls one piece
// per update at most. There is no second reliable channel or retry queue.
using System.Collections.Generic;
using System.Diagnostics;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Networking;

internal sealed class SkinBandwidth {
    private const double CongestionRttMargin = 0.06;
    private const double QueueTarget = 0.025;
    private const double BaseRttWindow = 60;
    private const int MaxInFlight = 32;
    private const int PieceBytes = Observation.Chunk + Observation.KeySize + 16;

    // A full piece every 17 ms uses about 51 KiB/s including its envelope.
    // Start at half that rate and leave room for timer jitter at the top.
    private double _rate = 24 * 1024;
    private double _adjustAt, _budgetAt, _budget;
    private double _baseNow = double.MaxValue, _basePrevious = double.MaxValue;
    private double _rotateAt, _smoothedRtt;
    private readonly Queue<ushort> _inFlight = new(MaxInFlight);
    private static double Now => (double) Stopwatch.GetTimestamp() / Stopwatch.Frequency;

    internal void Ack(ushort sequence, long sampleMs, float averageMs) {
        // Optional pieces expire once the peer has advanced past them,
        // including holes on UDP. Outfits.Pull requests missing pieces.
        while (_inFlight.Count != 0 && unchecked((ushort) (sequence - _inFlight.Peek())) < 32768)
            _inFlight.Dequeue();
        // ReceivedThrough starts at zero even before a peer has seen our
        // first packet. Do not use that ambiguous ACK as the route minimum.
        if (sequence == 0 && _rotateAt == 0) return;
        var now = Now;
        if (now >= _rotateAt) {
            _basePrevious = _baseNow;
            _baseNow = double.MaxValue;
            _rotateAt = now + BaseRttWindow;
        }
        _baseNow = System.Math.Min(_baseNow, sampleMs / 1000.0);
        _smoothedRtt = averageMs / 1000.0;
    }

    internal bool TrySend(ushort sequence) {
        var now = Now;
        var low = System.Math.Min(_baseNow, _basePrevious);
        var baseRtt = low == double.MaxValue ? _smoothedRtt : low;
        if (now >= _adjustAt) {
            var queue = _smoothedRtt - baseRtt;
            if (queue > CongestionRttMargin) {
                _rate = System.Math.Max(2 * 1024, _rate * 0.5);
            } else if (queue < QueueTarget) {
                _rate = System.Math.Min(64 * 1024, _rate * 1.25);
            }
            _adjustAt = now + System.Math.Max(0.1, _smoothedRtt);
        }

        // Never bank a burst while gameplay fills the packet or ACKs stop.
        _budget = System.Math.Min(_budget + (now - _budgetAt) * _rate, System.Math.Max(PieceBytes, _rate * 0.017));
        _budgetAt = now;
        // Reserve only the target queue here. Waiting for the full 60 ms
        // margin allows another two large updates per RTT at HKMP's rate.
        var limit = (int) System.Math.Min(MaxInFlight, System.Math.Max(4, _rate * (baseRtt + QueueTarget) / PieceBytes));
        if (_budget < PieceBytes || _inFlight.Count >= limit) return false;
        _budget -= PieceBytes;
        _inFlight.Enqueue(sequence);
        return true;
    }
}
