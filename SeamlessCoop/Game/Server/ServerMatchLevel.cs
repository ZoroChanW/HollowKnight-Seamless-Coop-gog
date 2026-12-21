// Adapted from HKMultiplayerMOD HostSettings.Set/Broadcast/OnPlayerJoined and
// MatchHostLevel.OnRequest (999e9563, MIT, Copyright 2026 Yesid Robayo).
using System;
using System.Linq;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Data;
using Clip = Hkmp.Animation.AnimationClip;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    protected bool AllowMatchHost;
    private int _settingsRevision;

    private byte[] MatchSettings(ServerPlayerData peer) =>
        new MatchLevel(MatchAction.Settings, peer.Gifts.Login, 0, _settingsRevision)
            .Bytes((byte)(AllowMatchHost ? 1 : 0), (byte)(OwnsLocalSave(peer.AuthKey) ? 1 : 0));

    private void SendMatch(ServerPlayerData peer, byte[] bytes) =>
        _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(MatchLevel.Index, bytes);

    // Called under the same room lock as M15, M16, admission and campaign snapshots.
    private void OnMatchLevel(ServerPlayerData peer, byte[] bytes) {
        if (!OwnsLocalSaveCampaign || !peer.MatchOffered || bytes.Length != MatchLevel.Header) return;
        var msg = MatchLevel.Read(bytes);
        if (msg.Login == 0 || msg.Login != peer.Gifts.Login) return;
        if (msg.Action is MatchAction.Enable or MatchAction.Disable) {
            if (!OwnsLocalSave(peer.AuthKey) || msg.Request != _settingsRevision) return;
            AllowMatchHost = msg.Action == MatchAction.Enable;
            _settingsRevision++;
            foreach (var target in _playerData.Values.Where(p => p.MatchOffered)) {
                if (target.MatchOffer != null) target.MatchOffer.Expires = DateTime.MinValue;
                SendMatch(target, MatchSettings(target));
            }
            OnWorldChanged();
            Logger.Info($"[M20] enabled={AllowMatchHost} revision={_settingsRevision}");
            return;
        }

        if (msg.Request <= 0 || OwnsLocalSave(peer.AuthKey)) return;
        if (msg.Action == MatchAction.Cancel) {
            peer.LastMatchRequest = System.Math.Max(msg.Request, peer.LastMatchRequest);
            if (peer.MatchOffer?.Request <= msg.Request) peer.MatchOffer = null;
            return;
        }
        var pending = peer.MatchOffer;
        if (msg.Action == MatchAction.Request && msg.Request > peer.LastMatchRequest) {
            peer.LastMatchRequest = msg.Request;
        } else if (msg.Action != MatchAction.Confirm || pending?.Request != msg.Request) return;
        peer.MatchOffer = null;

        void Reply(MatchAction action, params byte[] data) =>
            SendMatch(peer, (msg with { Action = action }).Bytes(data));

        var host = _playerData.Values.FirstOrDefault(p => OwnsLocalSave(p.AuthKey));
        if (!AllowMatchHost || host == null || msg.Visit == 0 || msg.Visit != peer.Room.Visit ||
            msg.Action == MatchAction.Confirm && (pending.Visit != msg.Visit || DateTime.UtcNow > pending.Expires) ||
            (Clip)peer.AnimationId is not (Clip.Sit or Clip.SitLean or
                Clip.SittingAsleep or Clip.SitFallAsleep or Clip.SitMapOpen or Clip.SitMapClose or Clip.SitIdle) ||
            !ServerSaveData.PlayerSaveData.TryGetValue(host.AuthKey, out var source) ||
            !ServerSaveData.PlayerSaveData.TryGetValue(peer.AuthKey, out var personal)) {
            Reply(MatchAction.Refused);
            return;
        }
        var plan = MatchProgress.Build(source, personal);
        if (plan.Changes.Count == 0) {
            Reply(MatchAction.Current);
            return;
        }
        if (msg.Action == MatchAction.Request) {
            plan.Request = msg.Request;
            plan.Visit = msg.Visit;
            plan.Expires = DateTime.UtcNow.AddSeconds(MatchLevel.ConfirmSeconds);
            peer.MatchOffer = plan;
            Reply(MatchAction.Preview, plan.Summary);
            return;
        }
        if (!pending.Same(plan)) {
            Reply(MatchAction.Refused);
            return;
        }
        var receipt = plan.Receipt();
        foreach (var entry in plan.Changes) personal[entry.Key] = entry.Value;
        OnWorldChanged();
        Reply(MatchAction.Applied, receipt);
        Logger.Info($"[M20] peer={peer.Id} request={msg.Request} gains={string.Join(",", plan.Summary)}");
    }
}
