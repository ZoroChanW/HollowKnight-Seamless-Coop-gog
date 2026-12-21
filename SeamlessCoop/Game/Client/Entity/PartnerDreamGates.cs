// Adapted from HKMultiplayerMOD f982e76b PartnerDreamGates, Yesid Robayo (MIT).
// The personal anchor remains on the native Knight. No reader can travel
// via a copy or run the original Cancel / Fade Control FSMs.
using System.Collections.Generic;
using System.IO;
using Hkmp.Networking.Packet.Data;
using Hkmp.Util;
using UnityEngine;

namespace Hkmp.Game.Client.Entity;

internal sealed partial class PartnerTools {
    private const float GateDrop = 1.429361f;

    private const float GateZ = -0.002f;

    private sealed class Gate {
        public string Scene = string.Empty;
        public float X;
        public float Y;
        public GameObject Copy;
        public string CopyScene = string.Empty;
    }

    private readonly Dictionary<ClientPlayerData, Gate> _gates = new();
    private readonly Gate _sentGate = new();
    private float _nextGate;

    private void UpdateGates(global::GameManager gm, PlayerData pd, float now, bool resend) {
        if (now < _nextGate && !resend) return;
        _nextGate = now + CheckInterval;
        SendLocalGate(pd, resend);
        var scene = gm.sceneName;
        var gameplay = gm.IsGameplayScene();
        foreach (var gate in _gates.Values) {
            var wanted = gameplay && gate.Scene.Length > 0 && gate.Scene == scene;
            if (!wanted) {
                DestroyCopy(gate);
                continue;
            }

            if (gate.Copy == null || gate.CopyScene != scene) {
                Spawn(gate, scene);
            }
        }
    }

    private void SendLocalGate(PlayerData data, bool resend) {
        var scene = data.GetString("dreamGateScene") ?? string.Empty;
        var x = data.GetFloat("dreamGateX");
        var y = data.GetFloat("dreamGateY");
        if (!resend && scene == _sentGate.Scene && Mathf.Approximately(x, _sentGate.X) &&
            Mathf.Approximately(y, _sentGate.Y)) return;
        _sentGate.Scene = scene;
        _sentGate.X = x;
        _sentGate.Y = y;
        if (scene.Length == 0 || !EncodeUtil.TryGetStringIndex(scene, out var id)) {
            Send(ObservationId.Gate, new byte[] { 255, 255 });
            return;
        }
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(id);
        writer.Write(x);
        writer.Write(y);
        Send(ObservationId.Gate, bytes.ToArray());
    }

    private void ReadGate(ClientPlayerData from, BinaryReader reader) {
        var id = reader.ReadUInt16();
        if (id == ushort.MaxValue) {
            if (_gates.Remove(from, out var removed)) DestroyCopy(removed);
            return;
        }
        if (!EncodeUtil.TryGetStringName(id, out var scene)) return;
        var x = reader.ReadSingle();
        var y = reader.ReadSingle();
        if (!_gates.TryGetValue(from, out var gate)) _gates.Add(from, gate = new Gate());
        if (scene == gate.Scene && Mathf.Approximately(x, gate.X) && Mathf.Approximately(y, gate.Y)) return;
        DestroyCopy(gate);
        gate.Scene = scene;
        gate.X = x;
        gate.Y = y;
        _nextGate = 0;
    }

    private static void Spawn(Gate gate, string scene) {
        DestroyCopy(gate);
        var manager = global::GameManager.instance.sm;
        var prefab = manager ? manager.dreamgateObject : null;
        if (!prefab) return;

        var copy = gate.Copy = new GameObject("Seamless Dream Gate");
        copy.SetActive(false);
        copy.transform.position = new Vector3(gate.X, gate.Y - GateDrop, GateZ);
        var art = Object.Instantiate(prefab, copy.transform, false);
        art.transform.localPosition = Vector3.zero;
        art.transform.localRotation = Quaternion.identity;
        CompanionTemplates.Strip(art, keepParticles: true);
        gate.CopyScene = scene;
        copy.SetActive(true);
    }

    private static void DestroyCopy(Gate gate) {
        if (gate.Copy != null) {
            Object.Destroy(gate.Copy);
        }

        gate.Copy = null;
        gate.CopyScene = string.Empty;
    }
}
