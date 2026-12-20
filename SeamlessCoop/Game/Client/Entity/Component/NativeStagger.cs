using System.Reflection;
using HutongGames.PlayMaker;

namespace Hkmp.Game.Client.Entity.Component;

// Native counts stay in whole hits. Preserve the fractional part across roster
// projections. Only native increments, resets and the native comparisons can
// advance the FSM. Rounding a partial combo up could trigger a stun early.
internal sealed class StaggerCount {
    private int _shown;
    private int _population = 1;
    private decimal _carry;

    public int Project(int count, int population, bool expired) {
        if (expired) {
            Reset(population);
            return 0;
        }
        if (count < _shown) _carry = 0;
        var hits = (count + _carry) * population / _population;
        // Exact boundaries can be one decimal ulp below an integer after
        // repeated thirds. The supported roster is bounded to whole Knights.
        _shown = (int)decimal.Floor(decimal.Round(hits, 12));
        _carry = hits - _shown;
        _population = population;
        return _shown;
    }

    // Exactly represent all combinations of the supported 1..4 and stress
    // populations without transporting a rounded floating-point counter.
    private const int Units = 232792560; // lcm(1..22)
    public int Remainder => (int)decimal.Round(_carry * Units);

    public void Restore(int count, int population, int remainder) {
        _shown = count;
        _population = population;
        _carry = remainder >= 0 && remainder < Units ? (decimal)remainder / Units : 0;
    }

    public void Reset(int population) {
        _carry = _shown = 0;
        _population = population;
    }
}

internal sealed class NativeStagger {
    // HKMultiplayerMOD Difficulty.StunControlField / SkipStunHit (af1e0ef0,
    // Yesid Robayo, MIT, see THIRD_PARTY.md). Bind the exact recipient of
    // STUN DAMAGE. No damage multiplier, skipped event or room headcount.
    private static readonly FieldInfo StunControlField =
        typeof(HealthManager).GetField("stunControlFSM", BindingFlags.NonPublic | BindingFlags.Instance);

    private readonly PlayMakerFSM _control;
    private readonly FsmInt _hits, _combo, _stuns;
    private int _lastStuns;
    private readonly StaggerCount _totalProgress = new(), _comboProgress = new();
    private int _population = 1;

    private NativeStagger(PlayMakerFSM control, FsmInt hits, FsmInt combo) {
        _control = control;
        _hits = hits;
        _combo = combo;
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

    internal bool Capture(int[] values, int population) {
        Project(population);
        int offset = values.Length - Extra;
        if (values[offset] == _population && values[offset + 1] == _totalProgress.Remainder &&
            values[offset + 2] == _comboProgress.Remainder) return false;
        values[offset] = _population;
        values[offset + 1] = _totalProgress.Remainder;
        values[offset + 2] = _comboProgress.Remainder;
        return true;
    }

    internal void Restore(int[] values, int population, string state) {
        int offset = values.Length - Extra;
        _population = values[offset] > 0 ? values[offset] : population;
        _lastStuns = _stuns.Value;
        _totalProgress.Restore(_hits.Value, _population, values[offset + 1]);
        _comboProgress.Restore(_combo.Value, _population, values[offset + 2]);
        Project(population, state);
    }

    internal void Project(int population, string previousState = null) {
        if (!_control) return;
        if (_stuns.Value != _lastStuns) {
            _lastStuns = _stuns.Value;
            _totalProgress.Reset(_population);
            _comboProgress.Reset(_population);
        }
        // A partial hit can project to zero. Reset Counter may then write
        // zero again. Consult the native combo window, including on a replica
        // whose disabled controller stores its prior state in FsmSnapshot.
        var state = previousState ?? _control.ActiveStateName;
        if (_population == population) {
            if (state == "Idle") ResetCombo();
            return;
        }
        _hits.Value = _totalProgress.Project(_hits.Value, population, false);
        _combo.Value = _comboProgress.Project(_combo.Value, population, state is "Idle" or "Max Check");
        _population = population;
    }

    internal void ResetCombo() => _comboProgress.Reset(_population);

    internal static bool IsCounter(string count, string limit) =>
        count == "Hits Total" && limit == "Stun Hit Max" ||
        count == "Combo Counter" && limit == "Stun Combo";
}
