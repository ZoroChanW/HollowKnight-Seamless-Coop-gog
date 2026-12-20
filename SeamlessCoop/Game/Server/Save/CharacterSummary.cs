// HKMultiplayerMOD 9b677116, MIT, Yesid Robayo. See THIRD_PARTY.md.
using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Hkmp.Game.Server.Save;

/// <summary>
/// Lo principal del progreso de un personaje, leído de su JSON (el de un invitado en <c>players/</c> o el
/// <c>playerData</c> del mundo, que es el del host): para enseñarlo en las copias de seguridad, escribirlo en el
/// registro al guardar y cargar, y notar cuándo un personaje llega con menos de lo que tenía.
/// </summary>
internal sealed class CharacterSummary {
    /// <summary>Habilidades que cuentan (movimiento, aguijón onírico, marca del rey); los hechizos van por nivel.</summary>
    private static readonly string[] AbilityFlags = {
        "hasDash", "hasShadowDash", "hasWalljump", "hasDoubleJump", "hasSuperDash", "hasAcidArmour", "hasDreamNail",
        "dreamNailUpgraded", "hasDreamGate", "hasKingsBrand"
    };

    private static readonly string[] SpellLevels = { "fireballLevel", "quakeLevel", "screamLevel" };

    /// <summary>Segundos que el tiempo jugado puede bajar sin contar como pérdida (redondeos y guardados cruzados).</summary>
    private const float PlayTimeSlack = 120f;

    public float PlayTime { get; private set; }
    public int Masks { get; private set; }
    public int Vessels { get; private set; }
    public int NailUpgrades { get; private set; }
    public int Abilities { get; private set; }
    public int Charms { get; private set; }
    public int Geo { get; private set; }
    public int Essence { get; private set; }

    public static CharacterSummary From(JObject data) {
        var summary = new CharacterSummary();
        if (data == null) {
            return summary;
        }

        summary.PlayTime = Number(data, "playTime");
        summary.Masks = (int) Number(data, "maxHealthBase");
        // Cada vasija son 33 de alma de reserva
        summary.Vessels = (int) Number(data, "MPReserveMax") / 33;
        summary.NailUpgrades = (int) Number(data, "nailSmithUpgrades");
        summary.Abilities = AbilityFlags.Count(name => Flag(data, name)) + SpellLevels.Sum(name => (int) Number(data, name));
        summary.Charms = Enumerable.Range(1, 40).Count(i => Flag(data, "gotCharm_" + i));
        summary.Geo = (int) Number(data, "geo");
        summary.Essence = (int) Number(data, "dreamOrbs");
        return summary;
    }

    // A warning only. Geo and Essence are spendable, and one charm may disappear normally.
    internal static bool LostProgress(CharacterSummary before, CharacterSummary after) =>
        after.PlayTime < before.PlayTime - PlayTimeSlack || (after.Masks > 0 && after.Masks < before.Masks) ||
        after.Vessels < before.Vessels || after.NailUpgrades < before.NailUpgrades ||
        after.Abilities < before.Abilities || before.Charms - after.Charms >= 2;

    private static float Number(JObject data, string name) {
        var token = data[name];
        if (token == null) {
            return 0f;
        }

        try {
            return token.Type is JTokenType.Integer or JTokenType.Float ? token.Value<float>() : 0f;
        } catch (Exception e) when (e is FormatException or InvalidCastException or OverflowException) {
            return 0f;
        }
    }

    private static bool Flag(JObject data, string name) =>
        data[name] is JValue { Type: JTokenType.Boolean } value && (bool) value;
}
