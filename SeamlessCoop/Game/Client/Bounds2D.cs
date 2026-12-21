// Adapted from HKMultiplayerMOD Game/Players/Bounds2D.cs at f982e76b.
// Copyright (c) 2026 Yesid Robayo. MIT, see docs/licenses/HKMultiplayerMOD.txt.
using UnityEngine;

namespace Hkmp.Game.Client;

// Ignore sprite depth when comparing gameplay bounds.
internal static class Bounds2D {
    public static bool Overlaps(UnityEngine.Bounds a, UnityEngine.Bounds b) =>
        a.min.x <= b.max.x && b.min.x <= a.max.x && a.min.y <= b.max.y && b.min.y <= a.max.y;
}
