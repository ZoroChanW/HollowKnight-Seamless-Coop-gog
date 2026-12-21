// HKMultiplayerMOD f982e76b, TramWaits and StagTogether (MIT, see THIRD_PARTY.md).
// Native prompts, controls and passenger transitions stay local. Reconcile
// only the vehicle with the position committed by a caller or passenger.
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal static class TramWaits {
    private const float CheckInterval = 0.25f;

    private const float LostConvoGrace = 0.5f;

    private const float StationGrace = 0.5f;

    private const float ConsoleGrace = 1.5f;

    private const string ArriveEvent = "TRAM ARRIVE";
    private const string ConvoEndEvent = "CONVO END";
    private const string PromptFsm = "npc_control";
    private const string PromptWaiting = "Convo Start";
    private const string CallBoxName = "Tram Call Box";
    private const string CallBoxFsm = "Conversation Control";
    private const string CallBoxWaiting = "Stop Shake";
    private const string CallBoxCalled = "Tram Called";
    private const string StationTramName = "Tram Main";
    private const string StationTramFsm = "Tram Control";
    private const string InsideTramName = "Tram Control";
    private const string InsideTramFsm = "Control";
    private const string InsideTramIdle = "Idle";
    private const string ConsoleFsm = "Control";
    private const string ConsoleWaiting = "Send Event";

    private static readonly string[] Stations = { "Crossroads_46", "Crossroads_46b", "Abyss_03", "Abyss_03_b", "Abyss_03_c" };
    private static readonly string[] Insides = { "Room_Tram", "Room_Tram_RG" };
    private static readonly string[] ConsolePaths = { "Tram Console L/Inspect Region", "Tram Console R/Inspect Region" };

    private static readonly string[] TramHereStates = { "Closed", "Opened", "Door Open", "Arrived" };

    private sealed class Talker {
        public string Path;
        public string ConvoFsm;
        public PlayMakerFSM Prompt;
        public PlayMakerFSM Convo;

        public string LastConvoState;

        public bool WasAsking;

        public float LostSince = -1f;
    }

    private const float DepartGrace = 1.5f;

    private const float ArriveDelay = 3.5f;


    private const float DoorShift = 3.47f;

    private const float DoorTime = 0.6f;
    private const float DepartTime = 4f;

    private const float DepartDistance = 40f;

    private const string CallTramEvent = "CALL TRAM";
    private const string TramAwayState = "Away";
    private const string CallBoxAway = "Tram Away";
    private const string CallBoxHere = "Tram Here";

    private static string _scene;
    private static bool _station;
    private static bool _inside;
    private static float _nextCheck;
    private static PlayMakerFSM _tram;
    private static Talker[] _talkers = { };
    private static float _waitingSince = -1f;

    private static float _mismatchSince = -1f;


    private static bool _departed;

    private static float _departStart = -1f;

    private static float _departDir;
    private static Vector3 _departFrom;
    private static Transform _door;
    private static Vector3 _doorFrom;

    private static PlayMakerFSM _stag, _stationTram;
    private static Vector3 _home;

    private static PlayMakerFSM _console;
    private static bool _expired;

    // The native increment is relative to PlayerData, not to the displayed
    // station. A concurrent rider may have already moved it while we were
    // answering. Finish this prompt without issuing another TRAM MOVE.
    internal static bool FinishExpiredPrompt(HutongGames.PlayMaker.FsmState state) {
        if (!_inside || state.Fsm.Name != ConsoleFsm || state.Fsm.GameObject.name != "Inspect Region") return false;
        if (state.Name == "Prompt") {
            _console = state.Fsm.FsmComponent;
            _expired = false;
        }
        if (_console != state.Fsm.FsmComponent || state.Name != ConsoleWaiting) return false;
        _console = null;
        if (!_expired) {
            if (!_tram || _tram.ActiveStateName != InsideTramIdle) return false;
            var shown = _tram.FsmVariables.FindFsmInt("Tram Position");
            if (shown == null || shown.Value == PlayerData.instance.GetInt(PositionField)) return false;
        }
        state.Fsm.FsmComponent.SetState("Convo End");
        return true;
    }

    private static string PositionField => _scene == "Room_Tram" ? "tramLowerPosition" : "tramRestingGroundsPosition";

    internal static void Enter(HutongGames.PlayMaker.FsmState state) {
        if (_console && state.Fsm.Name == InsideTramFsm && state.Name == "Shake" &&
            state.Fsm.GameObject.name == InsideTramName) _expired = true;
        if (state.Fsm.Name == StationTramFsm && state.Name == "Init") {
            _stationTram = state.Fsm.FsmComponent;
            _home = _stationTram.transform.position;
        }
        if (state.Fsm.Name != "Stag Control") return;
        // Only track a station the native gate has already opened here.
        if (state.Name is "Station Opened" or "Arrive Anim" or "Activate") _stag = state.Fsm.FsmComponent;
        if (state.Name == "Fade") {
            // Travel accepted on this Knight's own map. The final native write is
            // immediately before LoadLevel, after the last ordinary save poll.
            var destination = state.Fsm.Variables.FindFsmInt("To Position");
            if (destination != null) PlayerData.instance.SetInt("stagPosition", destination.Value);
        }
    }

    private static void ReconcileStag() {
        if (!_stag || !_stag.isActiveAndEnabled || PlayerData.instance == null) return;
        var station = _stag.FsmVariables.FindFsmInt("Station Position Number");
        if (station == null) return;
        var here = PlayerData.instance.stagPosition == station.Value;
        var state = _stag.ActiveStateName;
        // Do not interrupt dialogue, native destination selection or a rider's fade.
        if (here && state == "Set Can Talk") _stag.SetState("Check Position");
        if (!here && state is "Idle" or "In Range") {
            if (state == "In Range") _stag.SendEvent("OUT OF RANGE");
            _stag.SetState("Away");
        }
    }

    public static void Update(string scene) {
        if (scene == null) _stag = _stationTram = null;
        else ReconcileStag();
        if (scene != _scene) {
            _scene = scene;
            _console = null;
            _station = System.Array.IndexOf(Stations, scene) >= 0;
            _inside = System.Array.IndexOf(Insides, scene) >= 0;
            _tram = null;
            _waitingSince = -1f;
            _mismatchSince = -1f;
            _departed = false;
            _departStart = -1f;
            _door = null;
            _talkers = _station ? new[] { NewTalker(CallBoxName, CallBoxFsm) }
                : _inside ? new[] { NewTalker(ConsolePaths[0], ConsoleFsm), NewTalker(ConsolePaths[1], ConsoleFsm) }
                : new Talker[0];
        }

        if (!_station && !_inside) {
            return;
        }

        var now = Time.unscaledTime;
        var hero = HeroController.instance;
        var stuck = hero != null && hero.controlReqlinquished;
        foreach (var talker in _talkers) {
            CheckLostConvo(talker, stuck, now);
        }

        if (_departStart >= 0f) {
            AnimateDeparture(now);
        }

        if (now < _nextCheck) {
            return;
        }

        _nextCheck = now + CheckInterval;

        if (_station) {
            HideCalledBox();
            CheckStation(stuck, now);
            ReconcileStation(stuck, now);
        } else {
            CheckInside(stuck, now);
            ReconcileInside();
        }
    }

    private static Talker NewTalker(string path, string convoFsm) => new() { Path = path, ConvoFsm = convoFsm };

    private static void CheckLostConvo(Talker talker, bool stuck, float now) {
        if (talker.Prompt == null || talker.Convo == null) {
            talker.Prompt = Find(talker.Path, PromptFsm);
            talker.Convo = Find(talker.Path, talker.ConvoFsm);
            talker.LastConvoState = null;
            talker.LostSince = -1f;
            if (talker.Prompt == null || talker.Convo == null) {
                return;
            }

            talker.WasAsking = talker.Prompt.ActiveStateName == PromptWaiting;
        }

        var convoState = talker.Convo.ActiveStateName;
        var asking = talker.Prompt.ActiveStateName == PromptWaiting;
        if (asking && !talker.WasAsking && talker.LastConvoState != null && convoState == talker.LastConvoState) {
            talker.LostSince = now;
        } else if (!asking) {
            talker.LostSince = -1f;
        }

        talker.WasAsking = asking;
        talker.LastConvoState = convoState;
        if (talker.LostSince < 0f || now - talker.LostSince < LostConvoGrace) {
            return;
        }

        talker.LostSince = -1f;
        if (!stuck) {
            return;
        }

        talker.Prompt.SendEvent(ConvoEndEvent);
    }

    private static void HideCalledBox() {
        var box = _talkers.Length > 0 ? _talkers[0].Convo : null;
        if (box == null || box.ActiveStateName != CallBoxCalled) {
            return;
        }

        var prompt = _talkers[0].Prompt;
        if (prompt && prompt.ActiveStateName == PromptWaiting) prompt.SendEvent(ConvoEndEvent);
        var collider = box.GetComponent<Collider2D>();
        if (collider != null && collider.enabled) {
            collider.enabled = false;
        }
    }

    private static void CheckStation(bool stuck, float now) {
        var callBox = _talkers.Length > 0 ? _talkers[0].Convo : null;
        if (_tram == null) {
            _tram = Find(StationTramName, StationTramFsm);
        }

        if (!stuck || callBox == null || _tram == null || callBox.ActiveStateName != CallBoxWaiting ||
            System.Array.IndexOf(TramHereStates, _tram.ActiveStateName) < 0) {
            _waitingSince = -1f;
            return;
        }

        if (_waitingSince < 0f) {
            _waitingSince = now;
        }

        if (now - _waitingSince < StationGrace) {
            return;
        }

        _waitingSince = -1f;
        callBox.SendEvent(ArriveEvent);
    }

    private static void CheckInside(bool stuck, float now) {
        if (_tram == null) {
            _tram = Find(InsideTramName, InsideTramFsm);
        }

        PlayMakerFSM waiting = null;
        foreach (var talker in _talkers) {
            if (talker.Convo != null && talker.Convo.ActiveStateName == ConsoleWaiting) {
                waiting = talker.Convo;
            }
        }

        if (!stuck || waiting == null || _tram == null || _tram.ActiveStateName != InsideTramIdle) {
            _waitingSince = -1f;
            return;
        }

        if (_waitingSince < 0f) {
            _waitingSince = now;
        }

        if (now - _waitingSince < ConsoleGrace) {
            return;
        }

        _waitingSince = -1f;
        waiting.SendEvent(ArriveEvent);
    }

    private static void ReconcileStation(bool stuck, float now) {
        var box = _talkers.Length > 0 ? _talkers[0] : null;
        if (_tram == null || box?.Convo == null || PlayerData.instance == null) {
            return;
        }

        var pdName = _tram.FsmVariables.FindFsmString("PD Position Int")?.Value;
        var station = _tram.FsmVariables.FindFsmInt("Station Position");
        if (string.IsNullOrEmpty(pdName) || station == null) {
            return;
        }

        var position = PlayerData.instance.GetInt(pdName);
        var here = position == station.Value;
        var tramState = _tram.ActiveStateName;
        var tramHere = System.Array.IndexOf(TramHereStates, tramState) >= 0;
        var tramAway = tramState == TramAwayState;
        var boxState = box.Convo.ActiveStateName;
        var calling = boxState != CallBoxAway && boxState != CallBoxHere && boxState != CallBoxCalled;
        if (!tramHere) {
            _departed = false;
        }

        ReconcileCallBox(box, here, tramHere, tramAway, boxState, stuck);

        var depart = !here && tramHere && !calling && !_departed;
        var arrive = here && tramAway && !calling;
        if (!depart && !arrive) {
            _mismatchSince = -1f;
            return;
        }

        if (_mismatchSince < 0f) {
            _mismatchSince = now;
        }

        if (now - _mismatchSince < (depart ? DepartGrace : ArriveDelay)) {
            return;
        }

        _mismatchSince = -1f;
        if (depart) {
            StartDeparture(position > station.Value ? 1f : -1f, tramState, now);
        } else {
            var tram = _tram;
            // CALL TRAM opens the door unconditionally for the caller.
            // A bystander must still inspect the door and present their own pass.
            var opened = tram.FsmVariables.FindFsmString("PD Opened Bool")?.Value;
            if (tram == _stationTram && !string.IsNullOrEmpty(opened) && !PlayerData.instance.GetBool(opened)) {
                tram.transform.position = _home;
                tram.SetState("Init");
            } else {
                tram.SendEvent(CallTramEvent);
            }
        }
    }

    private static void ReconcileCallBox(Talker box, bool here, bool tramHere, bool tramAway, string boxState, bool stuck) {
        var convo = box.Convo;
        if (!here && tramAway && (boxState == CallBoxHere || boxState == CallBoxCalled)) {
            convo.SetState(CallBoxAway);
            boxState = convo.ActiveStateName;
        }

        if (here && tramHere && boxState == CallBoxAway) {
            convo.SetState(CallBoxHere);
            return;
        }

        if (here || boxState != CallBoxAway) {
            return;
        }

        var collider = convo.GetComponent<Collider2D>();
        if (collider != null && !collider.enabled) {
            collider.enabled = true;
        }

        if (!stuck && box.Prompt != null && box.Prompt.ActiveStateName == PromptWaiting) {
            box.Prompt.SendEvent(ConvoEndEvent);
        }
    }

    private static void StartDeparture(float direction, string tramState, float now) {
        _departed = true;
        _departStart = now;
        _departDir = direction;
        _departFrom = _tram.transform.position;

        _door = tramState != "Closed" ? _tram.transform.Find("Door") : null;
        if (_door != null) {
            _doorFrom = _door.position;
        }

        var region = _tram.transform.Find("door_tram");
        if (region != null) {
            region.gameObject.SetActive(false);
        }
    }

    private static void AnimateDeparture(float now) {
        if (_tram == null) {
            _departStart = -1f;
            return;
        }

        var t = now - _departStart;
        if (_door != null) {
            var k = Mathf.Clamp01(t / DoorTime);
            _door.position = _doorFrom + new Vector3(DoorShift * (1f - (1f - k) * (1f - k)), 0f, 0f);
        }

        var move = Mathf.Clamp01((t - DoorTime) / DepartTime);
        if (t >= DoorTime) {
            _tram.transform.position = _departFrom + new Vector3(_departDir * DepartDistance * move * move * move, 0f, 0f);
        }

        if (move < 1f) {
            return;
        }

        _departStart = -1f;
        _tram.transform.position = _departFrom;
        var tram = _tram;
        var state = _departDir > 0f ? "Set Right" : "Set Left";
        tram.SetState(state);
    }

    private static void ReconcileInside() {
        if (_tram == null || PlayerData.instance == null) {
            return;
        }

        var position = PlayerData.instance.GetInt(PositionField);
        var shown = _tram.FsmVariables.FindFsmInt("Tram Position");
        if (_tram.ActiveStateName != InsideTramIdle || shown == null || shown.Value == position) {
            return;
        }

        var tram = _tram;
        var vector = tram.FsmVariables.FindFsmVector3("BG Tween Vector");
        var forward = position > shown.Value;
        if (vector != null) vector.Value = new Vector3(forward ? -30f : 30f, 0f, 0f);
        // Set L/R would increment the shared destination a second time.
        tram.SetState("Shake");
    }

    private static PlayMakerFSM Find(string path, string fsmName) {
        var go = GameObject.Find(path);
        return go != null ? PlayMakerFSM.FindFsmOnGameObject(go, fsmName) : null;
    }
}
