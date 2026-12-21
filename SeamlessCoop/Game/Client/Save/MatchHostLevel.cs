// MatchHostLevel.Sitting, Request, OnData, Summarize, Confirm and session reset
// adapted from HKMultiplayerMOD 999e9563 (MIT, Copyright 2026 Yesid Robayo).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Hkmp.Game.Server;
using Hkmp.Networking.Client;
using Hkmp.Networking.Packet;
using Hkmp.Networking.Packet.Data;
using UnityEngine;
using static Hkmp.Ui.UiManager;

namespace Hkmp.Game.Client.Save;

internal sealed class MatchHostLevel(NetClient net, ulong login) {
    internal bool Host { get; private set; }
    internal bool Allowed { get; private set; }
    private string _status = string.Empty;
    internal string Status {
        get => _pending && !WaitingConfirm ? Label("matchRetry") : _status;
        private set => _status = value;
    }
    private int _revision = -1, _request;
    private uint _visit;
    private bool _waiting, _pending, _committing;
    private float _pendingUntil;
    internal bool WaitingConfirm => _pending && Time.unscaledTime < _pendingUntil;

    internal static MatchHostLevel Load(NetClient net, ulong login, Dictionary<ushort, byte[]> save) {
        if (login == 0 || !save.TryGetValue(MatchLevel.Index, out var bytes)) return null;
        save.Remove(MatchLevel.Index);
        var match = new MatchHostLevel(net, login);
        match.Receive(bytes, null);
        return match._revision < 0 ? null : match;
    }

    internal bool Resting { get; set; }

    private bool Sitting() {
        var pd = PlayerData.instance;
        var hero = HeroController.instance;
        return Resting && pd != null && hero != null && pd.atBench && hero.controlReqlinquished &&
            !hero.cState.dead && !hero.cState.transitioning;
    }

    private void Send(MatchAction action, int number) =>
        net.UpdateManager.SetSaveUpdate(MatchLevel.Index, new MatchLevel(action, login, _visit, number).Bytes());

    internal void Toggle() {
        if (Host && net.IsConnected) Send(Allowed ? MatchAction.Disable : MatchAction.Enable, _revision);
    }

    internal void Request() {
        if (_committing) return;
        if (!net.IsConnected || Host || !Allowed) { Status = Label("matchOff"); return; }
        if (!Sitting()) { Status = Label("matchBench"); return; }
        _visit = net.UpdateManager.Room.Visit;
        _waiting = true;
        _pending = false;
        Status = Label("matchWait");
        Send(MatchAction.Request, ++_request);
    }

    internal void Cancel() {
        if (_committing) return;
        if ((_waiting || _pending) && net.IsConnected) Send(MatchAction.Cancel, _request);
        _pending = _waiting = false;
        Status = string.Empty;
    }

    internal void Confirm() {
        if (!WaitingConfirm || !Sitting() || !Allowed || !net.IsConnected ||
            net.UpdateManager.Room.Visit != _visit) {
            Cancel();
            Status = Label("matchRetry");
            return;
        }
        _pending = false;
        _committing = true;
        Status = Label("matchWait");
        Send(MatchAction.Confirm, _request);
    }

    internal void Receive(byte[] bytes, Action<ushort, byte[]> apply) {
        var msg = MatchLevel.Read(bytes);
        if (msg.Login != login) return;
        if (msg.Action == MatchAction.Settings && bytes.Length == MatchLevel.Header + 2) {
            if (msg.Request <= _revision) return;
            _revision = msg.Request;
            Allowed = bytes[MatchLevel.Header] == 1;
            Host = bytes[MatchLevel.Header + 1] == 1;
            if (_pending || _waiting) {
                _pending = _waiting = false;
                Status = Label(Allowed ? "matchRetry" : "matchOff");
            }
            return;
        }
        if (msg.Request != _request || msg.Visit != _visit || (!_waiting && !_committing)) return;
        if (msg.Action == MatchAction.Preview && _waiting && bytes.Length == MatchLevel.Header + 7) {
            _waiting = false;
            _pending = true;
            _pendingUntil = Time.unscaledTime + MatchLevel.ConfirmSeconds;
            Status = Summarize(bytes);
        } else if (msg.Action == MatchAction.Applied && _committing && apply != null) {
            var data = new CurrentSave();
            data.ReadData(new Packet(bytes.Skip(MatchLevel.Header).ToArray()));
            _committing = false;
            if (data.SaveData.Any(entry => !MatchProgress.IsGain(entry.Key, entry.Value))) {
                Status = Label("matchRetry");
                return;
            }
            foreach (var entry in data.SaveData) apply(entry.Key, entry.Value);
            Status = Label("matchDone");
        } else if (msg.Action is MatchAction.Refused or MatchAction.Current) {
            _waiting = _committing = false;
            Status = Label(msg.Action == MatchAction.Current ? "matchCurrent" : "matchRetry");
        }
    }

    private static string Summarize(byte[] bytes) {
        var text = new StringBuilder();
        void Add(string part) {
            if (text.Length > 0) text.Append(", ");
            text.Append(part);
        }
        for (var i = 0; i < 7; i++) {
            var count = bytes[MatchLevel.Header + i];
            if (count != 0) Add(Label("matchGain" + i, count));
        }
        return text.ToString();
    }
}
