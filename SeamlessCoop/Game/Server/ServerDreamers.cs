using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Game.Client.Save;
using Hkmp.Game.Server.Save;
using Hkmp.Logging;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server;

internal abstract partial class ServerManager {
    // The Core and Radiance arena are separate, exclusive finale rooms. The
    // first native terminal wins for this group. History never triggers travel.
    private void CommitFinale(ServerPlayerData writer, byte[] signal) {
        if (!writer.StoryFinale || writer.FinaleSent ||
            !Finale.MatchesVisit(signal, writer.Gifts.Login, writer.Room)) return;
        if (Finale.Guardian(writer.CurrentScene, signal[0]) is { } seal) {
            var fields = SaveDataMapping.Instance.PlayerDataIndices;
            if (ServerSaveData.IsSet(ServerSaveData.GlobalSaveData, fields[seal])) return;
            if (signal[0] == Finale.DreamEnter &&
                (!ServerSaveData.PlayerSaveData.TryGetValue(writer.AuthKey, out var actor) ||
                 !ServerSaveData.IsSet(actor, fields["hasDreamNail"]))) return;
            // No arbitrary destination, campaign vote, or history-based travel.
            // The receiver rechecks the visit and its own native entry FSM.
            writer.FinaleSent = true;
            foreach (var peer in _playerData.Values) {
                if (peer == writer || !peer.StoryFinale || peer.CurrentScene != writer.CurrentScene ||
                    peer.Room.Generation != writer.Room.Generation) continue;
                _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(
                    Finale.Offer, Finale.Signal(peer.Gifts.Login, peer.Room, signal[0]));
            }
            return;
        }
        var focus = signal[0] == Finale.CoreFocus;
        if (focus ? writer.CurrentScene != Finale.Core :
            !Finale.Matches(signal, writer.Gifts.Login, writer.Room, writer.CurrentScene)) return;
        _arenaLives.TryGetValue(writer.CurrentScene, out var participants);
        if (focus) {
            // Presentation only. Neither a room owner nor an old visit can
            // start this for someone else. Keep the A/B terminal independent.
            if (participants == null || !participants.Entered(writer.Id, writer.Room.Visit) ||
                !_encounters.TryGetValue(Finale.Core, out var fight) || !fight.Activated || fight.Remaining != 0)
                return;
            foreach (var peer in _playerData.Values) {
                if (peer == writer || !peer.StoryFinale || peer.FinaleSent || peer.CurrentScene != Finale.Core ||
                    peer.Room.Generation != writer.Room.Generation || !participants.Entered(peer.Id, peer.Room.Visit))
                    continue;
                _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(
                    Finale.Offer, [.. Finale.Signal(peer.Gifts.Login, peer.Room, Finale.CoreFocus),
                        .. BitConverter.GetBytes(writer.Id), .. BitConverter.GetBytes(writer.Room.Visit)]);
            }
            return;
        }
        if (participants != null && !participants.Entered(writer.Id, writer.Room.Visit) && !writer.IsSceneHost) return;
        var branch = signal[0];
        if (branch == 0 && participants?.Away.Count > 0 &&
            _encounters.TryGetValue(Finale.Core, out var origin) && !origin.Activated) {
            if (!_arenaLives.TryGetValue(Finale.Dream, out var climb)) _arenaLives[Finale.Dream] = climb = new();
            participants.CarryAbsent(climb);
        }
        var record = branch == 0 ? (ushort) 0 : Finale.Records[branch - 1];
        var changed = branch != 0 && TryCommitWorldFlag(record);
        if (changed) OnWorldChanged();
        foreach (var peer in _playerData.Values) {
            if (!peer.StoryFinale) continue;
            var sender = _netServer.GetUpdateManagerForClient(peer.Id);
            if (changed) sender?.SetSaveUpdate(record, [1]);
            if (peer.FinaleSent || peer.CurrentScene != writer.CurrentScene ||
                peer.Room.Generation != writer.Room.Generation ||
                participants != null && !participants.Entered(peer.Id, peer.Room.Visit)) continue;
            peer.FinaleSent = true;
            if (branch == 0 && participants != null)
                peer.DreamDeparture = (participants, peer.Room.Visit);
            sender?.SetSaveUpdate(Finale.Offer, Finale.Signal(peer.Gifts.Login, peer.Room, branch));
        }
        Logger.Info($"[T61] finale {Finale.Destinations[branch]} actor={writer.Id} new={changed} room={writer.Room.Generation}");
    }

    private static readonly Dictionary<string, string> Masks = new() {
        ["hegemolDefeated"] = "maskBrokenHegemol",
        ["lurienDefeated"] = "maskBrokenLurien",
        ["monomonDefeated"] = "maskBrokenMonomon"
    };

    // Control / All Guardians Defeated, excluding each Knight's conversation flags.
    private static readonly string[] FinalSealFlags = [
        "corniferAtHome", "dungDefenderSleeping", "corn_crossroadsLeft", "corn_greenpathLeft",
        "corn_fogCanyonLeft", "corn_fungalWastesLeft", "corn_cityLeft", "corn_waterwaysLeft",
        "corn_minesLeft", "corn_cliffsLeft", "corn_deepnestLeft", "corn_outskirtsLeft",
        "corn_royalGardensLeft", "corn_abyssLeft"
    ];

    private int SealCount() => Masks.Keys.Count(field =>
        ServerSaveData.IsSet(ServerSaveData.GlobalSaveData, SaveDataMapping.Instance.PlayerDataIndices[field]));

    // Repair the old additive total and missing cutscene fields on load only.
    // Never replay the third-seal increment, an achievement or a reward here.
    protected void RestoreSeals() {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        var world = ServerSaveData.GlobalSaveData;
        var count = SealCount();
        if (count == 0 && !world.ContainsKey(fields["guardiansDefeated"])) return;
        world[fields["guardiansDefeated"]] = BitConverter.GetBytes(count);
        foreach (var (flag, mask) in Masks)
            if (ServerSaveData.IsSet(world, fields[flag])) TryCommitWorldFlag(fields[mask]);
        if (count > 0) TryCommitWorldFlag(fields["crossroadsInfected"]);
    }

    // The local Control/Check reads Mushroom State. Each Convo can only
    // advance its own station, even when both Knights started the same line.
    private void CommitMushroom(ServerPlayerData speaker, ushort index, byte[] value) {
        var station = speaker.CurrentScene switch {
            "Fungus2_18" => 1,
            "Deepnest_East_01" => 2,
            "Deepnest_40" => 3,
            "Room_nailmaster" => 4,
            "Abyss_21" => 5,
            "Fungus3_44" => 6,
            "Tutorial_01" => 7,
            _ => 0
        };
        var world = ServerSaveData.GlobalSaveData;
        if (station == 0 || value.Length != sizeof(int) || BitConverter.ToInt32(value, 0) != station + 1 ||
            !world.TryGetValue(index, out var state) || BitConverter.ToInt32(state, 0) != station ||
            !ServerSaveData.PlayerSaveData.TryGetValue(speaker.AuthKey, out var save) ||
            !ServerSaveData.IsSet(save, SaveDataMapping.Instance.PlayerDataIndices["equippedCharm_17"])) return;

        world[index] = value;
        OnWorldChanged();
        foreach (var peer in _playerData.Values)
            _netServer.GetUpdateManagerForClient(peer.Id)?.SetSaveUpdate(index, value);
    }

    // The existing save lock covers the whole native outcome. A bit identifies a
    // Dreamer even if two Knights finish before either sees the other's commit.
    private void CommitDreamer(ServerPlayerData writer, string field, string mask) {
        var fields = SaveDataMapping.Instance.PlayerDataIndices;
        var world = ServerSaveData.GlobalSaveData;
        var changed = TryCommitWorldFlag(fields[field]);
        var count = SealCount();
        var updates = new List<ushort> { fields[field], fields[mask], fields["guardiansDefeated"] };
        if (changed) {
            TryCommitWorldFlag(fields[mask]);
            world[fields["guardiansDefeated"]] = BitConverter.GetBytes(count);
            SetFlag("crossroadsInfected");
            if (count == 1) SetFlag("marmOutside");
            if (count == 3) {
                foreach (var flag in FinalSealFlags) SetFlag(flag);
                SetInt("brettaState", ReadInt("brettaState") + 1);
                if (ReadInt("mrMushroomState") == 0) SetInt("mrMushroomState", 1);
            }
            OnWorldChanged();
            Logger.Info($"[T61] sealed {field} count={count} actor={writer.Id}");
        }
        foreach (var peer in _playerData.Values) {
            if (!changed && peer != writer) continue;
            var sender = _netServer.GetUpdateManagerForClient(peer.Id);
            foreach (var index in updates) sender?.SetSaveUpdate(index, world[index]);
        }

        void SetFlag(string flag) {
            if (TryCommitWorldFlag(fields[flag])) updates.Add(fields[flag]);
        }

        int ReadInt(string key) => world.TryGetValue(fields[key], out var value) ? BitConverter.ToInt32(value, 0) : 0;

        void SetInt(string key, int value) {
            world[fields[key]] = BitConverter.GetBytes(value);
            updates.Add(fields[key]);
        }
    }
}
