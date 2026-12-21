namespace Hkmp.Networking.Packet.Data;

// Optional member-wallet data offered by a hosted campaign in CurrentSave.
// A committed native nail grade is the durable receipt for that upgrade.
internal sealed record NailEconomy(int Ore, byte Grade) {
    internal const ushort OfferIndex = ushort.MaxValue;
    internal const byte Version = 1;
    internal const byte OroLesson = 43;
    internal const int OroPrice = 800;

    // T63 uses the native charm id in the existing transaction byte. IDs 1–4
    // remain Nailsmith grades. No additional wallet format or payment ledger.
    internal static readonly DivineService[] Divine = [
        new(23, 12000, "gaveFragileHeart", "pooedFragileHeart", "fragileHealth_unbreakable"),
        new(24, 9000, "gaveFragileGreed", "pooedFragileGreed", "fragileGreed_unbreakable"),
        new(25, 15000, "gaveFragileStrength", "pooedFragileStrength", "fragileStrength_unbreakable")
    ];

    internal sealed record DivineService(byte Charm, int Price, string Held, string Paid, string Upgraded) {
        internal string Owned { get; } = "gotCharm_" + Charm;
    }

    internal static DivineService Service(int id) => id is >= 23 and <= 25 ? Divine[id - 23] : null;

    internal const string Foyer = "Room_Colosseum_01";
    internal const ushort TrialDoor = ushort.MaxValue - 10;
    internal record SharedToll(byte Code, int Price, string Opened, string Scene);
    internal sealed record Trial(byte Code, int Price, string Opened, string Arena)
        : SharedToll(Code, Price, Opened, Foyer);
    // Little Fool NPC / Conversation Control, Prices sheet. Completion is a separate, personal pickup.
    internal static readonly Trial[] Trials = [
        new(26, 100, "colosseumBronzeOpened", "Room_Colosseum_Bronze"),
        new(27, 450, "colosseumSilverOpened", "Room_Colosseum_Silver"),
        new(28, 800, "colosseumGoldOpened", "Room_Colosseum_Gold")
    ];

    internal static Trial Board(int code) => code is >= 26 and <= 28 ? Trials[code - 26] : null;

    // Station Bell / Stag Bell. Use the resolved Prices sheet values, not
    // the prefab's initial Toll Cost. Town and the free lever are not tolls.
    private static readonly SharedToll[] Stations = [
        new(29, 50, "openedCrossroads", "Crossroads_47"),
        new(30, 140, "openedGreenpath", "Fungus1_16_alt"),
        new(31, 120, "openedFungalWastes", "Fungus2_02"),
        new(32, 200, "openedRuins1", "Ruins1_29"),
        new(33, 300, "openedRuins2", "Ruins2_08"),
        new(34, 250, "openedDeepnest", "Deepnest_09"),
        new(35, 200, "openedRoyalGardens", "Fungus3_40"),
        new(36, 300, "openedHiddenStation", "Abyss_22")
    ];

    // Toll Machine Bench / Yes. All three use TOLL_BENCH_RUINS_1.
    internal sealed record Bench(byte Code, string Opened, string Scene) : SharedToll(Code, 150, Opened, Scene);
    internal const string BenchMachine = "Toll Machine Bench";
    internal static readonly Bench[] Benches = [
        new(39, "tollBenchCity", "Ruins1_31"),
        new(40, "tollBenchAbyss", "Abyss_18"),
        new(41, "tollBenchQueensGardens", "Fungus3_50")
    ];

    internal static Bench BenchIn(string scene) {
        foreach (var bench in Benches)
            if (bench.Scene == scene) return bench;
        return null;
    }

    // Two terminals for one gate. The shared receipt is their existing pair
    // of PersistentBoolItems. Both resolved Prices entries are 50, not 80.
    internal const string LiftMachine = "Toll Machine Lift";
    internal static readonly SharedToll CityLift = new(42, 150, "cityLift1", "Crossroads_49b");

    internal static SharedToll MachineIn(string scene) =>
        scene == CityLift.Scene ? CityLift : BenchIn(scene) ?? Station(scene) ?? GateIn(scene);

    internal const string Terminal = "Toll Gate Machine";
    internal const string OtherTerminal = Terminal + " (1)";
    internal sealed record Gate(byte Code, string Room) : SharedToll(Code, 50, Terminal, Room);
    private static readonly Gate[] Gates = [new(37, "Fungus1_31"), new(38, "Mines_33")];

    internal static Gate GateIn(string scene) {
        foreach (var gate in Gates)
            if (gate.Scene == scene) return gate;
        return null;
    }

    internal static bool IsTerminal(string scene, string id) =>
        id is Terminal or OtherTerminal && GateIn(scene) != null;

    internal static bool IsPaidMachine(string scene, string id) =>
        IsTerminal(scene, id) || id == BenchMachine && BenchIn(scene) != null;

    internal static SharedToll Toll(int code) => code switch {
        >= 29 and <= 36 => Stations[code - 29],
        37 or 38 => Gates[code - 37],
        >= 39 and <= 41 => Benches[code - 39],
        _ when code == CityLift.Code => CityLift,
        _ => Board(code)
    };

    internal static SharedToll Station(string scene) {
        foreach (var toll in Stations)
            if (toll.Scene == scene) return toll;
        return null;
    }

    internal static bool MachineFlag(string field) {
        if (field == CityLift.Opened) return true;
        foreach (var bench in Benches)
            if (bench.Opened == field) return true;
        foreach (var toll in Stations)
            if (toll.Opened == field) return true;
        return false;
    }

    internal static bool IsBoard(string name) => name is "colosseumBronzeOpened" or "colosseumSilverOpened" or "colosseumGoldOpened";

    internal static bool IsField(string name) => name is "ore" or "nailDamage" or "nailSmithUpgrades" or "honedNail";

    internal static (int Geo, int Ore) Cost(int grade) => grade switch {
        1 => (250, 0), 2 => (800, 1), 3 => (2000, 2), 4 => (4000, 3), _ => (0, 0)
    };
}
