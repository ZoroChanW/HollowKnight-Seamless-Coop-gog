using System.Collections.Generic;
using System.Linq;
using Hkmp.Networking.Packet.Data;

namespace Hkmp.Game.Server.Save;

// World-save data. Scene keys are authored level objects, independent of occupancy and lease.
internal sealed class OrdinaryWorld {
    public uint Rest { get; set; }
    public Dictionary<string, Dictionary<ushort, SpawnLife>> Scenes { get; set; } = new();

    public Dictionary<ushort, SpawnLife> Baseline(string scene) =>
        Scenes.TryGetValue(scene, out var lives) ? new Dictionary<ushort, SpawnLife>(lives) : new();

    public SpawnLife Life(string scene, ushort id) =>
        Scenes.TryGetValue(scene, out var lives) && lives.TryGetValue(id, out var life) ? life : default;

    public void Record(string scene, ushort id, SpawnLife life) {
        if (!Scenes.TryGetValue(scene, out var lives)) Scenes.Add(scene, lives = new());
        lives[id] = life;
    }

    public Dictionary<string, ushort[]> Refresh() {
        var changed = new Dictionary<string, ushort[]>();
        var epoch = checked(++Rest);
        foreach (var scene in Scenes) {
            var affected = scene.Value.Where(pair => pair.Value.Dead || pair.Value.Hp > 0).Select(pair => pair.Key).ToArray();
            if (affected.Length == 0) continue;
            changed.Add(scene.Key, affected);
            foreach (var id in affected) scene.Value[id] = new SpawnLife(epoch, false);
        }
        return changed;
    }

    public OrdinaryWorld Copy() {
        lock (this) return new OrdinaryWorld { Rest = Rest, Scenes = Scenes.ToDictionary(s => s.Key, s => Baseline(s.Key)) };
    }
}
