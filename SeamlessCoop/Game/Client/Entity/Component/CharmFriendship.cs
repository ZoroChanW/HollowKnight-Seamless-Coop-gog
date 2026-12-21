// Adapted from HKMultiplayerMOD f982e76b (MIT, Yesid Robayo). See THIRD_PARTY.md.
using HutongGames.PlayMaker.Actions;
using System.Collections.Generic;

namespace Hkmp.Game.Client.Entity.Component;

internal static class CharmFriendship {
    public const byte None = 0;
    public const byte Hiveblood = 1;
    public const byte VoidHeart = 2;

    private const string FriendlyState = "Friendly?";

    public static byte KindOf(List<PlayMakerFSM> controls) {
        foreach (var fsm in controls) {
            foreach (var state in fsm.FsmStates) {
                if (state.Name != FriendlyState) {
                    continue;
                }

                foreach (var action in state.Actions) {
                    switch (action) {
                        case GetPlayerDataBool test when test.boolName?.Value == "equippedCharm_29":
                            return Hiveblood;
                        case GetPlayerDataInt test when test.intName?.Value == "royalCharmState":
                            return VoidHeart;
                    }
                }
            }
        }

        return None;
    }

    public static int LocalDamage(byte kind, int received, int baseDamage, HealthManager health, int maxHp) {
        var data = PlayerData.instance;
        if (kind == None || data == null) {
            return received;
        }

        var friendly = kind == Hiveblood
            ? data.equippedCharm_29 && (health == null || health.hp >= maxHp)
            : data.royalCharmState == 4;
        if (friendly) {
            return 0;
        }

        return received > 0 ? received : System.Math.Max(baseDamage, 1);
    }
}
