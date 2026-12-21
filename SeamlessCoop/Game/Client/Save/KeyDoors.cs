// Adapted from Yesid Robayo's MIT-licensed KeyDoors.cs at 9b6771164a4f.
// Native door discovery, selective action replay and deferred restart are retained.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet.Data;
using Hkmp.Ui;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace Hkmp.Game.Client.Save;

internal sealed class KeyDoors {
    private const string ConvoStart = "CONVO START";
    private const float ReplaySeconds = 20;
    private readonly NetClient _client;
    private KeyPayments _keys;
    private KeyPayments? _deferred;
    private HutongGames.PlayMaker.Fsm _prompt;
    private PaidDoor _requested;
    private uint _request;
    private string _username;
    internal bool Enabled { get; private set; }

    internal KeyDoors(NetClient client) => _client = client;
    internal void Load(bool full, Dictionary<ushort, byte[]> save, string username) {
        _username = username;
        _deferred = null;
        Enabled = full && save.TryGetValue(KeyPayments.UpdateIndex, out var bytes) && KeyPayments.Read(bytes, out _keys);
        if (Enabled) WriteNative();
    }

    private void WriteNative() {
        var pd = PlayerData.instance;
        pd.simpleKeys = System.Math.Max(0, _keys.Available);
        pd.hasCityKey = _keys.City;
        pd.hasWhiteKey = _keys.Elegant;
        pd.usedWhiteKey = _keys.UsedElegant;
        pd.hasLoveKey = _keys.Love;
    }

    private void Observe() {
        var pd = PlayerData.instance;
        var gain = System.Math.Max(0, pd.simpleKeys - System.Math.Max(0, _keys.Available));
        var seen = (byte)((pd.hasCityKey ? 1 : 0) | (pd.hasWhiteKey ? 2 : 0) | (pd.hasLoveKey ? 4 : 0));
        if (gain != 0 || (seen & ~_keys.Unique) != 0) {
            _keys = _keys with { Acquired = checked(_keys.Acquired + gain), Unique = (byte)(_keys.Unique | seen) };
            _client.UpdateManager.SetSaveUpdate(KeyPayments.UpdateIndex, _keys.Bytes());
        }
        // A unique pickup can already have been paid while the member was absent.
        if (pd.simpleKeys != System.Math.Max(0, _keys.Available) || pd.hasCityKey != _keys.City ||
            pd.hasWhiteKey != _keys.Elegant || pd.usedWhiteKey != _keys.UsedElegant || pd.hasLoveKey != _keys.Love)
            WriteNative();
    }

    internal void Receive(byte[] bytes) {
        if (!KeyPayments.Read(bytes, out var received)) return;
        if (!SaveManager.CanSettleReward()) {
            _deferred = (_deferred ?? _keys).Merge(received);
            return;
        }
        Observe(); // A native pickup can occur between the last Update and a remote charge.
        _keys = _keys.Merge(received);
        WriteNative();
    }

    internal void Denied(byte[] bytes) {
        if (_prompt == null || bytes.Length <= sizeof(uint) || BitConverter.ToUInt32(bytes, 0) != _request) return;
        var fsm = _prompt;
        _prompt = null;
        _requested = null;
        UiManager.InternalChatBox?.AddMessage(UiManager.Label("missingKey", Encoding.UTF8.GetString(bytes, 4, bytes.Length - 4)));
        if (fsm.GameObject && fsm.ActiveStateName == "Send Text") fsm.Event("NO");
    }

    internal void Confirm(On.HutongGames.PlayMaker.Fsm.orig_ProcessEvent orig, HutongGames.PlayMaker.Fsm fsm, FsmEvent evt, FsmEventData data) {
        if (Enabled && !_sendingSlam && evt?.Name == SlamEvent && fsm.Name == "Open" &&
            fsm.GameObject.name == CityGateName && fsm.GameObject.scene.name == CityGateScene) return;
        if (Enabled && evt?.Name is "NOKEY" or "NO KEY" && DoorFlagOf(fsm) != null)
            UiManager.InternalChatBox?.AddMessage(UiManager.Label("missingKey", _username));
        if (Enabled && evt?.Name == "YES" && fsm.ActiveStateName == "Send Text" && DoorFlagOf(fsm) is {} flag) {
            if (_prompt == fsm) return;
            _prompt = fsm;
            _requested = PaidDoor.Find(flag);
            if (PlayerData.instance.GetBoolInternal(flag)) {
                Committed(flag);
                return;
            }
            Observe();
            _client.UpdateManager.SetSaveUpdate(SaveDataMapping.Instance.PlayerDataIndices[flag], BitConverter.GetBytes(++_request));
            return;
        }
        orig(fsm, evt, data);
    }

    internal void Committed(string flag) {
        var prompt = _prompt;
        if (_requested?.Flag == flag && prompt != null && prompt.GameObject && prompt.ActiveStateName == "Send Text") {
            _requested = null;
            _prompt = null;
            var replay = new Replay { Fsm = prompt.FsmComponent, FromState = "Yes", Until = Time.unscaledTime + ReplaySeconds };
            // Keep all opener-specific dialogue and control actions. Only the server spends the key.
            foreach (var state in prompt.States) foreach (var action in state.Actions) {
                if (!action.Enabled) continue;
                var field = action switch {
                    SetPlayerDataBool b => b.boolName?.Value,
                    SetPlayerDataInt i => i.intName?.Value,
                    PlayerDataIntAdd a => a.intName?.Value,
                    _ => null
                };
                if (field != flag && !PaidDoor.IsKey(field)) continue;
                action.Enabled = false;
                replay.Disabled.Add(action);
            }
            _replays.Add(replay);
            Enter(prompt.FsmComponent, "Yes");
        } else StartReplay(flag);
    }

    internal void Update(bool sceneHost, IEnumerable<ClientPlayerData> players) {
        if (!Enabled) return;
        UpdateCityGate(sceneHost, players);
        if (_deferred is { } received) {
            if (!SaveManager.CanSettleReward()) return;
            _deferred = null;
            Receive(received.Bytes());
        } else if (SaveManager.CanSettleReward()) Observe();
        UpdateReplays();
        UpdateRestarts();
    }

    // HKMultiplayerMOD KeyDoors.FindCityGate, Passed, UpdateCityGate and SlamWithOthers
    // (af1e0ef0, MIT). Only the room authority may propose permanent closure.
    private const string CityGateScene = "Fungus2_21";
    private const string CityGateName = "Ruins_gate_main";
    private const string SlamEvent = "SLAM ENTER";
    private PlayMakerFSM _cityGate;
    private float _slamEdge;
    private int _insideSign;
    private bool _sendingSlam;

    private bool FindCityGate() {
        if (_cityGate) return true;
        var gate = GameObject.Find(CityGateName);
        if (!gate) return false;
        var region = gate.transform.Find("Slam Region");
        if (!region || !region.TryGetComponent<Collider2D>(out var trigger)) return false;
        var wasEnabled = trigger.enabled;
        trigger.enabled = true;
        var bounds = trigger.bounds;
        trigger.enabled = wasEnabled;
        _insideSign = System.Math.Sign(bounds.center.x - gate.transform.position.x);
        _slamEdge = _insideSign > 0 ? bounds.min.x : bounds.max.x;
        _cityGate = FSMUtility.LocateFSM(gate, "Open");
        return _cityGate;
    }

    private bool Passed(float x) => (x - _slamEdge) * _insideSign >= 0f;

    private void UpdateCityGate(bool sceneHost, IEnumerable<ClientPlayerData> players) {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != CityGateScene ||
            !FindCityGate() || _cityGate.ActiveStateName is not ("Open 1" or "Open 2" or "Bump" or "Opened" or "Drop")) return;
        // Native Slam writes the permanent flag and the passing Knight's respawn
        // marker. Keep the trigger active and gate just its event at the receiver.
        if (!PlayerData.instance.cityGateClosed) {
            var hero = HeroController.instance;
            if (!sceneHost || !hero || !Passed(hero.transform.position.x)) return;
            foreach (var player in players) {
                if (player.IsInLocalScene && (!player.PlayerObject || !player.PlayerObject.activeInHierarchy ||
                    !Passed(player.PlayerObject.transform.position.x))) return;
            }
        }
        _sendingSlam = true;
        try { _cityGate.SendEvent(SlamEvent); }
        finally { _sendingSlam = false; }
    }

    internal void ClearScene() {
        _cityGate = null;
        foreach (var replay in _replays) Restore(replay);
        _replays.Clear();
        _restartWhenIdle.Clear();
        DoorFsmFlag.Clear();
        _prompt = null;
        _requested = null;
    }

    internal void Disconnect() {
        var prompt = _prompt;
        ClearScene();
        Enabled = false;
        _request = 0;
        if (prompt != null && prompt.GameObject && prompt.ActiveStateName == "Send Text") prompt.Event("NO");
    }
    private static readonly HashSet<string> PlayerDataActions = new() {
        "IncrementPlayerDataInt", "DecrementPlayerDataInt", "SetPlayerDataBool", "SetPlayerDataInt", "SetPlayerDataFloat",
        "SetPlayerDataString", "PlayerDataIntAdd"
    };
    private sealed class Replay {
        public PlayMakerFSM Fsm;
        public string Flag;
        public string FromState;
        public float Until;
        public readonly List<FsmStateAction> Disabled = new();
    }

    private readonly List<Replay> _replays = new();

    /// <summary>Puertas abiertas en otro PC mientras este jugador hablaba con ellas: vuelven a empezar al acabar.</summary>
    private readonly List<PlayMakerFSM> _restartWhenIdle = new();

    /// <summary>Por FSM, si es la de una puerta de llave (pone su dato de abierta).</summary>
    private static readonly Dictionary<HutongGames.PlayMaker.Fsm, string> DoorFsmFlag = new();
    private static string DoorFlagOf(HutongGames.PlayMaker.Fsm fsm) {
        if (DoorFsmFlag.TryGetValue(fsm, out var cached)) {
            return cached;
        }

        string flag = null;
        foreach (var state in fsm.States) {
            foreach (var action in state.Actions) {
                if (action is HutongGames.PlayMaker.Actions.SetPlayerDataBool set && set.value != null && set.value.Value &&
                    set.boolName?.Value is { } name && PaidDoor.Find(name) is { } door && fsm.GameObject.scene.name == door.Scene) {
                    flag = name;
                }
            }
        }

        DoorFsmFlag[fsm] = flag;
        return flag;
    }

    private void StartReplay(string flag) {
        foreach (var fsm in PlayMakerFSM.FsmList.ToArray()) {
            if (fsm == null || fsm.Fsm == null || fsm.gameObject.scene.name != PaidDoor.Find(flag).Scene || DoorFlagOf(fsm.Fsm) != flag ||
                IsHero(fsm.gameObject)) {
                continue;
            }

            if (_replays.Exists(r => r.Fsm == fsm)) {
                continue;
            }

            var from = FlagState(fsm.Fsm, flag);
            if (from == null) {
                continue;
            }

            if (!fsm.enabled || !fsm.gameObject.activeInHierarchy || !IsIdle(fsm.Fsm)) {
                Hkmp.Logging.Logger.Debug($"{fsm.gameObject.name}/{fsm.FsmName}: abierta en otro PC con la puerta ocupada aquí " +
                         $"({fsm.ActiveStateName}); vuelve a empezar al quedar libre");
                if (!_restartWhenIdle.Contains(fsm)) {
                    _restartWhenIdle.Add(fsm);
                }

                continue;
            }

            var replay = new Replay { Fsm = fsm, Flag = flag, FromState = from, Until = Time.unscaledTime + ReplaySeconds };
            DisableForeignActions(fsm, replay.Disabled);
            _replays.Add(replay);
            Hkmp.Logging.Logger.Debug($"{fsm.gameObject.name}/{fsm.FsmName}: se repite su apertura desde «{from}» " +
                     $"({replay.Disabled.Count} acciones del caballero, del diálogo o de datos apagadas)");
            Enter(fsm, from);
        }
    }

    private static string FlagState(HutongGames.PlayMaker.Fsm fsm, string flag) {
        foreach (var state in fsm.States) {
            foreach (var action in state.Actions) {
                if (action is HutongGames.PlayMaker.Actions.SetPlayerDataBool set && set.boolName?.Value == flag &&
                    set.value != null && set.value.Value) {
                    return state.Name;
                }
            }
        }

        return null;
    }

    /// <summary>En reposo: su estado espera el comienzo de la conversación.</summary>
    private static bool IsIdle(HutongGames.PlayMaker.Fsm fsm) => fsm.ActiveState != null && HasTransition(fsm.ActiveState, ConvoStart);

    private static bool HasTransition(FsmState state, string eventName) =>
        Array.Exists(state.Transitions, t => t.EventName == eventName);

    internal static void Enter(PlayMakerFSM fsm, string state) {
        var inner = fsm.Fsm;

        FsmExecutionStack.PushFsm(inner);
        try {
            inner.SetState(state);
            inner.UpdateStateChanges();
        } catch (Exception e) {
            Hkmp.Logging.Logger.Warn($"{fsm.gameObject.name}/{fsm.FsmName}: no se pudo poner en «{state}»: {e.Message}");
        } finally {
            FsmExecutionStack.PopFsm();
        }
    }

    /// <summary>
    /// Apaga, en toda la FSM de la puerta, lo que en el PC de origen era de quien la abrió: los datos del jugador (la llave
    /// ya se gastó aparte y el dato de abierta ya llegó), lo que mueve o anima a su caballero y el cuadro de diálogo. Lo
    /// demás (el emblema que se enciende, el sonido, el temblor y el aviso a la reja) se hace igual.
    /// </summary>
    private static void DisableForeignActions(PlayMakerFSM fsm, List<FsmStateAction> disabled) {
        foreach (var state in fsm.FsmStates) {
            foreach (var action in state.Actions) {
                if (action.Enabled && (PlayerDataActions.Contains(action.GetType().Name) || TouchesHeroOrDialogue(action, fsm.Fsm))) {
                    action.Enabled = false;
                    disabled.Add(action);
                }
            }
        }
    }

    private static readonly Dictionary<Type, FieldInfo[]> TargetFields = new();

    /// <summary>Si la acción va al caballero de este PC, al gestor de diálogos o avisa a todos de un cuadro o un título de diálogo.</summary>
    private static bool TouchesHeroOrDialogue(FsmStateAction action, HutongGames.PlayMaker.Fsm fsm) {
        var type = action.GetType();
        if (!TargetFields.TryGetValue(type, out var fields)) {
            fields = Array.FindAll(type.GetFields(BindingFlags.Public | BindingFlags.Instance),
                f => f.FieldType == typeof(FsmOwnerDefault) || f.FieldType == typeof(FsmGameObject) ||
                     f.FieldType == typeof(FsmEventTarget));
            TargetFields[type] = fields;
        }

        foreach (var field in fields) {
            var value = field.GetValue(action);
            GameObject target = null;
            switch (value) {
                case FsmOwnerDefault owner:
                    target = fsm.GetOwnerDefaultTarget(owner);
                    break;
                case FsmGameObject variable:
                    target = variable.Value;
                    break;
                case FsmEventTarget eventTarget:
                    if (eventTarget.target == FsmEventTarget.EventTarget.BroadcastAll && IsDialogueEvent(action)) {
                        return true;
                    }

                    if (eventTarget.target == FsmEventTarget.EventTarget.GameObject && eventTarget.gameObject != null) {
                        target = fsm.GetOwnerDefaultTarget(eventTarget.gameObject);
                    }

                    break;
            }

            if (target != null && (IsHero(target) || IsDialogue(target))) {
                return true;
            }
        }

        return false;
    }

    private static bool IsDialogueEvent(FsmStateAction action) =>
        action is HutongGames.PlayMaker.Actions.SendEventByName send && send.sendEvent?.Value is { } name &&
        (name.Contains("NPC TITLE") || name.Contains("BOX"));

    private static bool IsHero(GameObject target) {
        var hero = HeroController.instance;
        return hero != null && (target == hero.gameObject || target.transform.IsChildOf(hero.transform));
    }

    private static bool IsDialogue(GameObject target) {
        for (var t = target.transform; t != null; t = t.parent) {
            if (t.name.Contains("Dialogue") || t.name.StartsWith("Text YN", StringComparison.Ordinal)) {
                return true;
            }
        }

        return false;
    }

    private static void Restore(Replay replay) {
        foreach (var action in replay.Disabled) {
            if (action != null) {
                action.Enabled = true;
            }
        }

        replay.Disabled.Clear();
    }

    /// <summary>
    /// Vuelve a empezar la FSM como al cargar la sala: con la puerta ya abierta se queda como abierta (el emblema puesto,
    /// sin cartel de inspeccionar).
    /// </summary>
    private static void Restart(PlayMakerFSM fsm) {
        Hkmp.Logging.Logger.Debug($"{fsm.gameObject.name}/{fsm.FsmName}: vuelve a empezar con la puerta abierta ({fsm.ActiveStateName} → {fsm.Fsm.StartState})");
        Enter(fsm, fsm.Fsm.StartState);
    }

    private void UpdateReplays() {
        for (var i = _replays.Count - 1; i >= 0; i--) {
            var replay = _replays[i];
            var fsm = replay.Fsm;
            if (fsm == null || fsm.Fsm == null) {
                _replays.RemoveAt(i);
                continue;
            }

            var state = fsm.Fsm.ActiveState;
            var backToRest = state != null && state.Name != replay.FromState && IsIdle(fsm.Fsm);
            var ended = state != null && state.Transitions.Length == 0 && state.Name != replay.FromState;
            var timedOut = Time.unscaledTime >= replay.Until;
            if (!backToRest && !ended && !timedOut) {
                continue;
            }

            Restore(replay);
            _replays.RemoveAt(i);
            Hkmp.Logging.Logger.Debug($"{fsm.gameObject.name}/{fsm.FsmName}: apertura repetida {(timedOut ? "cortada por tiempo" : "terminada")} " +
                     $"en «{state?.Name}»");
            if (backToRest || timedOut && !ended) {
                Restart(fsm);
            }
        }
    }

    private void UpdateRestarts() {
        if (_restartWhenIdle.Count == 0) {
            return;
        }

        var hero = HeroController.instance;
        if (hero == null || hero.controlReqlinquished) {
            return;
        }

        for (var i = _restartWhenIdle.Count - 1; i >= 0; i--) {
            var fsm = _restartWhenIdle[i];
            if (fsm == null || fsm.Fsm == null) {
                _restartWhenIdle.RemoveAt(i);
                continue;
            }

            if (!fsm.enabled || !fsm.gameObject.activeInHierarchy || !IsIdle(fsm.Fsm)) {
                continue;
            }

            _restartWhenIdle.RemoveAt(i);
            Restart(fsm);
        }
    }
}
