// HKMultiplayerMOD Skins.OnInfo, RequestMissing, OnRequest, FinishUnpacking
// and TextureFor (MIT, f982e76b). A single pull window per viewer replaces
// GameSession's bulk channel. Backpressure drops optional work, never play.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Hkmp.Game.Settings;
using Hkmp.Networking.Packet.Data;
using UnityEngine;
using UnityEngine.Networking;
using Object = UnityEngine.Object;

namespace Hkmp.Game.Client.Skin;

internal sealed class Outfits {
    private readonly ModSettings _settings;
    private readonly Dictionary<ushort, string> _peers = new();
    private readonly Dictionary<string, Skins> _loaded = new();
    private readonly Dictionary<(string Hash, string File), Texture2D> _textures = new();
    private readonly HashSet<string> _failed = new();
    private Skins _self;
    private Task<Skins> _local, _read;
    private string _selection, _published, _wanted;
    private ushort _owner;
    private byte[] _table, _hash, _bytes;
    private Observation _ask, _reply;
    private bool[] _have;
    private int _first, _cursor;
    private float _next, _retry, _progress;
    private bool _transfer;
    private const int Chunk = Observation.Chunk, KeySize = Observation.KeySize;

    internal Outfits(ModSettings settings) => _settings = settings;
    internal string Choice => _settings.CustomKnight ?? string.Empty;
    internal bool Allowed { get; private set; }
    internal bool Show => Allowed && _settings.ShowCustomKnights;
    internal bool HasOutfit(ushort? peer) => peer.HasValue
        ? Show && _peers.ContainsKey(peer.Value) : _self != null;
    internal bool Missing => Choice.Length > 0 && _selection == Choice && _local == null &&
        (_self == null || _textures.TryGetValue((_self.Hash, "Knight.png"), out var tex) && !tex);
    internal void Choose() => _settings.CustomKnight = Skins.Next(Choice);
    internal void Table(byte[] data) => Interlocked.Exchange(ref _table, data);
    internal void Ask(Observation data) => Interlocked.Exchange(ref _ask, data);
    internal void Reply(Observation data) => Interlocked.Exchange(ref _reply, data);

    private void ReadRoster(byte[] data) {
        _peers.Clear();
        for (var i = 0; i + KeySize + 2 <= data.Length; i += KeySize + 2) {
            var hash = Encoding.ASCII.GetString(data, i + 2, KeySize);
            if (hash.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
                _peers[(ushort) (data[i] | data[i + 1] << 8)] = hash;
        }
        _failed.RemoveWhere(h => !_peers.ContainsValue(h));
    }

    internal void Update(Action<ObservationId, Observation> send, bool allowed) {
        Allowed = allowed;
        var choice = allowed ? Choice : string.Empty;
        var roster = Interlocked.Exchange(ref _table, null);
        if (roster != null) ReadRoster(roster);
        if (_selection != choice && _local == null) {
            _selection = choice;
            _self = null;
            var folder = choice == "" ? null : Skins.Folder(choice);
            if (folder != null) _local = Task.Run(() => Skins.ReadFolder(folder));
        }
        if (_local is { IsCompleted: true }) {
            if (!_local.IsFaulted && choice == _selection) _self = _local.Result;
            _local = null;
        }
        var worn = _self?.Hash ?? string.Empty;
        if (worn != _published) {
            _published = worn;
            send(ObservationId.Outfit, new Observation { Reliable = true, Data = Encoding.ASCII.GetBytes(worn) });
        }
        var ask = Interlocked.Exchange(ref _ask, null);
        if (_self != null && ask != null && ask.Data.Length == KeySize &&
            Encoding.ASCII.GetString(ask.Data) == worn && ask.Sequence < _self.Package.Length &&
            ask.Sequence % Chunk == 0) {
            var offset = (int) ask.Sequence;
            var data = new byte[KeySize + System.Math.Min(Chunk, _self.Package.Length - offset)];
            Buffer.BlockCopy(ask.Data, 0, data, 0, KeySize);
            Buffer.BlockCopy(_self.Package, offset, data, KeySize, data.Length - KeySize);
            send(ObservationId.Piece, new Observation {
                Spare = true, Peer = ask.Peer, Token = (uint) _self.Package.Length, Sequence = ask.Sequence, Data = data
            });
        }
        var reply = Interlocked.Exchange(ref _reply, null);
        if (_wanted != null && (!Show || !_peers.TryGetValue(_owner, out var current) || current != _wanted)) Cancel();
        if (Show && _peers.Count != 0) Pull(send, reply);
        if (roster != null || _lastShow != Show || _lastWorn != worn) {
            _lastShow = Show;
            _lastWorn = worn;
            foreach (var key in _loaded.Keys.Where(h => !Show || !_peers.ContainsValue(h)).ToArray()) _loaded.Remove(key);
            foreach (var key in _textures.Keys.Where(k => k.Hash != worn && !_loaded.ContainsKey(k.Hash)).ToArray()) {
                if (_textures[key]) Object.Destroy(_textures[key]);
                _textures.Remove(key);
            }
        }
        Upload();
    }

    private bool _lastShow;
    private string _lastWorn;

    private void Pull(Action<ObservationId, Observation> send, Observation reply) {
        if (_wanted == null) {
            foreach (var peer in _peers) {
                var hash = peer.Value;
                if (hash == _self?.Hash || _loaded.ContainsKey(hash) || _failed.Contains(hash)) continue;
                _owner = peer.Key;
                _wanted = hash;
                _progress = Time.unscaledTime;
                _hash = Encoding.ASCII.GetBytes(hash);
                _read = Task.Run(() => Skins.Verified(hash, null));
                break;
            }
            return;
        }
        if (_read != null) {
            if (!_read.IsCompleted) return;
            var result = _read.IsFaulted ? null : _read.Result;
            _read = null;
            if (result != null || _transfer) {
                if (result != null) _loaded[_wanted] = result;
                else _failed.Add(_wanted);
                Cancel();
                return;
            }
        }
        if (reply != null && reply.Peer == _owner && reply.Token is > 0 and <= Skins.MaxSkinBytes + 4096 &&
            reply.Sequence < reply.Token && reply.Sequence % Chunk == 0 &&
            reply.Data.Length == KeySize + System.Math.Min(Chunk, reply.Token - (int) reply.Sequence) &&
            Encoding.ASCII.GetString(reply.Data, 0, KeySize) == _wanted &&
            (_bytes == null || _bytes.Length == reply.Token)) {
            _bytes ??= new byte[reply.Token];
            _have ??= new bool[(_bytes.Length + Chunk - 1) / Chunk];
            Buffer.BlockCopy(reply.Data, KeySize, _bytes, (int) reply.Sequence, reply.Data.Length - KeySize);
            if (!_have[reply.Sequence / Chunk]) _progress = Time.unscaledTime;
            _have[reply.Sequence / Chunk] = true;
            while (_first < _have.Length && _have[_first]) _first++;
            if (_first == _have.Length) {
                var bytes = _bytes;
                var hash = _wanted;
                _transfer = true;
                _read = Task.Run(() => Skins.Verified(hash, bytes));
                return;
            }
        }

        // Bound speculative requests to one short window. Rotate holes
        // instead of queueing retransmissions behind the combat channel.
        var now = Time.unscaledTime;
        if (now - _progress > 30f) {
            // A silent owner must not starve all other appearances.
            _failed.Add(_wanted);
            Cancel();
            return;
        }
        if (now < _next) return;
        _next = now + .016f;
        if (_have != null) {
            if (_cursor < _first) _cursor = _first;
            while (_cursor < _have.Length && _have[_cursor]) _cursor++;
            if (_cursor >= _have.Length || _cursor >= _first + 32) {
                if (now < _retry) return;
                _retry = now + .18f;
                _cursor = _first;
            }
        } else {
            _cursor = 0;
            _next = now + .25f;
        }
        send(ObservationId.Ask, new Observation {
            Spare = true, Peer = _owner, Data = _hash, Sequence = (uint) (_cursor++ * Chunk)
        });
    }

    private void Cancel() {
        _wanted = null;
        _read = null;
        _bytes = null;
        _hash = null;
        _have = null;
        _first = _cursor = 0;
        _transfer = false;
    }

    // Decode off the game thread using Unity's native local-file texture
    // loader. Only internally generated filenames can ever become URLs.
    private (string Hash, string File) _key;
    private Task<string> _write;
    private UnityWebRequest _request;
    private string _path;

    internal Texture Atlas(ushort? peer, string collection) {
        var skin = _self;
        if (peer.HasValue) {
            if (!Show || !_peers.TryGetValue(peer.Value, out var hash)) return null;
            if (hash != skin?.Hash && !_loaded.TryGetValue(hash, out skin)) return null;
        }
        if (skin == null || !Skins.CollectionFiles.TryGetValue(collection, out var file) ||
            !skin.Files.TryGetValue(file, out var data)) return null;
        var key = (skin.Hash, file);
        if (_textures.TryGetValue(key, out var tex)) return tex;
        if (_request == null && _write == null) {
            _key = key;
            _write = Task.Run(() => {
                Directory.CreateDirectory(Skins.CacheFolder);
                var path = Path.Combine(Skins.CacheFolder, Guid.NewGuid().ToString("N") + ".png.tmp");
                File.WriteAllBytes(path, data);
                return path;
            });
        }
        return null;
    }

    private static void DeleteTemporary(string file) {
        try { File.Delete(file); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private void Upload() {
        if (_write is { IsCompleted: true } file) {
            _write = null;
            if (file.IsFaulted) {
                _textures[_key] = null;
                return;
            }
            _path = file.Result;
            _request = UnityWebRequestTexture.GetTexture(new Uri(_path).AbsoluteUri, true);
            _request.SendWebRequest();
        }
        if (_request == null || !_request.isDone) return;
        Texture2D tex = null;
        if (_request.result == UnityWebRequest.Result.Success) {
            try {
                tex = DownloadHandlerTexture.GetContent(_request);
            } catch (UnityException) {
                // A failed native PNG decode leaves the original material intact.
            }
            if (tex) {
                tex.name = "CustomKnight " + _key.Hash.Substring(0, 8);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
            }
        }
        if (_self?.Hash == _key.Hash || _loaded.ContainsKey(_key.Hash)) _textures[_key] = tex;
        else if (tex) Object.Destroy(tex);
        DisposeRequest();
    }

    private void DisposeRequest() {
        if (_request != null) {
            _request.Dispose();
            _request = null;
            DeleteTemporary(_path);
        }
        if (_write != null) {
            _write.ContinueWith(t => { if (!t.IsFaulted) DeleteTemporary(t.Result); });
            _write = null;
        }
    }

    internal void Reset() {
        DisposeRequest();
        Cancel();
        foreach (var texture in _textures.Values) if (texture) Object.Destroy(texture);
        _textures.Clear();
        _loaded.Clear();
        _failed.Clear();
        _peers.Clear();
        _local = null;
        _selection = _published = null;
        _self = null;
        _ask = _reply = null;
        _table = null;
    }
}
