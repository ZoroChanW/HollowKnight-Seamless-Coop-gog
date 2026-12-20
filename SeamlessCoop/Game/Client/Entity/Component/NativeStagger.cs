using System.Reflection;
using Hkmp.Networking.Packet.Data;
using HutongGames.PlayMaker;

namespace Hkmp.Game.Client.Entity.Component;

// Native counts stay in whole hits. Preserve the fractional part across roster
// projections. Only native increments, resets and the native comparisons can
// advance the FSM. Rounding a partial combo up could trigger a stun early.
internal sealed class StaggerCount {
    private int _shown;
    private int _limit = 1;
    private decimal _carry;

    public int Project(int count, int limit, bool expired) {
        if (expired) {
            Reset(limit);
            return 0;
        }
        if (count < _shown) _carry = 0;
        var hits = (count + _carry) * limit / _limit;
        // At handover, the trailing integer rounds the carry to half a unit.
        // Only snap boundaries within that error, never round a partial hit up.
        var nearest = decimal.Round(hits);
        if (System.Math.Abs(hits - nearest) <= (decimal)limit / (2L * Units * _limit) + 0.000000000001m)
            hits = nearest;
        _shown = (int)decimal.Floor(hits);
        _carry = hits - _shown;
        _limit = limit;
        return _shown;
    }

    // Scale by each actual integer threshold. Hit and combo can round
    // differently. Use the live native limit on both sides for Heavy Blow.
    internal int Resize(int count, int native, int before, int after, bool expired) {
        if (native <= 0) return Project(count, _limit, expired);
        _limit = HealthScale.AtPercent(native, before);
        return Project(count, HealthScale.AtPercent(native, after), expired);
    }

    private const int Units = 232792560; // lcm(1..22)
    public int Remainder => (int)decimal.Round(_carry * Units);

    public void Restore(int count, int limit, int remainder) {
        _shown = count;
        _limit = limit;
        _carry = remainder >= 0 && remainder < Units ? (decimal)remainder / Units : 0;
    }

    public void Reset(int limit) {
        _carry = _shown = 0;
        _limit = limit;
    }
}

internal sealed class NativeStagger {
    // HKMultiplayerMOD Difficulty.StunControlField / SkipStunHit (af1e0ef0,
    // Yesid Robayo, MIT, see THIRD_PARTY.md). Bind the exact recipient of
    // STUN DAMAGE. No damage multiplier, skipped event or room headcount.
    private static readonly FieldInfo StunControlField =
        typeof(HealthManager).GetField("stunControlFSM", BindingFlags.NonPublic | BindingFlags.Instance);

    private readonly PlayMakerFSM _control;
    private readonly FsmInt _hits, _combo, _stuns, _hitLimit, _comboLimit;
    private int _lastStuns;
    private readonly StaggerCount _totalProgress = new(), _comboProgress = new();
    private int _scale = 100;

    private NativeStagger(PlayMakerFSM control, FsmInt hits, FsmInt combo) {
        _control = control;
        _hits = hits;
        _combo = combo;
        _hitLimit = control.FsmVariables.FindFsmInt("Stun Hit Max");
        _comboLimit = control.FsmVariables.FindFsmInt("Stun Combo");
        _stuns = control.FsmVariables.FindFsmInt("Stuns Total");
        _lastStuns = _stuns.Value;
    }

    internal static NativeStagger Bind(HealthManager enemy) {
        if (StunControlField?.GetValue(enemy) is not PlayMakerFSM control || !control) return null;
        var vars = control.FsmVariables;
        return HasCounts(control) ? new NativeStagger(control, vars.FindFsmInt("Hits Total"),
            vars.FindFsmInt("Combo Counter")) : null;
    }

    internal bool Owns(HutongGames.PlayMaker.Fsm fsm) => _control && _control.Fsm == fsm;

    // Three passive trailing values in the existing v25 reliable Ints map.
    // They never become PlayMaker variables or alter authored variable indices.
    internal const int Extra = 3;
    internal static bool HasCounts(PlayMakerFSM fsm) =>
        fsm.FsmVariables.FindFsmInt("Stun Hit Max") != null &&
        fsm.FsmVariables.FindFsmInt("Stun Combo") != null &&
        fsm.FsmVariables.FindFsmInt("Hits Total") != null &&
        fsm.FsmVariables.FindFsmInt("Combo Counter") != null &&
        fsm.FsmVariables.FindFsmInt("Stuns Total") != null;

    internal bool Capture(int[] values, int scale) {
        Project(scale);
        int offset = values.Length - Extra;
        if (values[offset] == _scale && values[offset + 1] == _totalProgress.Remainder &&
            values[offset + 2] == _comboProgress.Remainder) return false;
        values[offset] = _scale;
        values[offset + 1] = _totalProgress.Remainder;
        values[offset + 2] = _comboProgress.Remainder;
        return true;
    }

    internal void Restore(int[] values, int scale, string state) {
        int offset = values.Length - Extra;
        var saved = values[offset];
        // Existing campaign snapshots stored whole population counts.
        _scale = saved is >= 1 and <= SessionPopulation.Capacity ? saved * 100 :
            saved >= 100 && saved <= HealthScale.Percent(SessionPopulation.Capacity, SessionPopulation.MaxBossBonus)
                ? saved : scale;
        _lastStuns = _stuns.Value;
        _totalProgress.Restore(_hits.Value, _scale, values[offset + 1]);
        _comboProgress.Restore(_combo.Value, _scale, values[offset + 2]);
        Project(scale, state);
    }

    internal void Project(int scale, string previousState = null) {
        if (!_control) return;
        if (_stuns.Value != _lastStuns) {
            _lastStuns = _stuns.Value;
            _totalProgress.Reset(_scale);
            _comboProgress.Reset(_scale);
        }
        // A partial hit can project to zero. Reset Counter may then write
        // zero again. Consult the native combo window, including on a replica
        // whose disabled controller stores its prior state in FsmSnapshot.
        var state = previousState ?? _control.ActiveStateName;
        if (_scale == scale) {
            if (state == "Idle") ResetCombo();
            return;
        }
        _hits.Value = _totalProgress.Resize(_hits.Value, _hitLimit.Value, _scale, scale, false);
        _combo.Value = _comboProgress.Resize(_combo.Value, _comboLimit.Value, _scale, scale, state is "Idle" or "Max Check");
        _scale = scale;
    }

    internal void ResetCombo() => _comboProgress.Reset(_scale);

    internal static bool IsCounter(string count, string limit) =>
        count == "Hits Total" && limit == "Stun Hit Max" ||
        count == "Combo Counter" && limit == "Stun Combo";
}
