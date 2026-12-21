namespace Hkmp.Networking.Packet.Data;

// Optional v24 connection feature. A survivor ID is valid only on its admitted visit.
internal class BossRoster : IRoomData {
    internal static bool Supports(string room) => room == "Crossroads_10";
    internal const string HornetRoom = "Fungus1_04";
    internal const string SentinelRoom = "Deepnest_East_Hornet";
    internal const string SentinelClear = "hornetOutskirtsDefeated";
    internal static bool HornetFight(string room) => room is HornetRoom or SentinelRoom;
    internal const string HornetClear = "hornet1Defeated";
    internal const string SentinelDialogue = "HORNET END CONVO";
    internal const string HornetRetreat = "Hornet Retreat End";
    internal const string SoulRoom = "Ruins1_24";
    internal const string SoulClear = "mageLordDefeated";
    internal const string SoulBreak = "MAGE WINDOW BREAK";
    internal const string SoulPhase = "PHASE 2";
    internal const string SoulEnd = "QUAKE PICKUP START";
    internal const string Tent = "Grimm_Main_Tent";
    internal const string Nightmare = "Grimm_Nightmare";
    internal const string DefenderRoom = "Waterways_05";
    internal const string DefenderClear = "defeatedDungDefender";
    internal const string MotherRoom = "Waterways_12";
    internal const string MotherClear = "flukeMotherDefeated";
    internal const string ArchiveRoom = "Fungus3_archive_02";
    internal const string ArchiveClear = "defeatedMegaJelly";
    internal const string VesselRoom = "Abyss_19";
    internal const string GardensRoom = "Fungus3_23";
    internal const string CollectorRoom = "Ruins2_11";
    internal const string NoskRoom = "Deepnest_32";
    internal const string HiveRoom = "Hive_05";
    internal const string GruzRoom = "Crossroads_04";
    internal const string MawlekRoom = "Crossroads_09";
    internal const string ChargerRoom = "Fungus1_29";
    internal const string BuzzerRoom = "Fungus1_20_v02";
    internal const string ChargerClear = "megaMossChargerDefeated";
    internal const string BuzzerClear = "zoteRescuedBuzzer";
    internal static bool OpenBattle(string room) => room is ChargerRoom or BuzzerRoom;
    internal static bool Warrior(string room) => WarriorEssence.Field(room) != null;
    internal static bool NativeBattle(string room) => OpenBattle(room) || Warrior(room) || room is
        GardensRoom or CollectorRoom or NoskRoom or HiveRoom or GruzRoom or MawlekRoom;
    internal static bool SingleBoss(string room) => NativeBattle(room) || room is DefenderRoom or MotherRoom or VesselRoom or ArchiveRoom;
    internal const string GuardianRoom = "Mines_18";
    internal const string GuardianClear = "defeatedMegaBeamMiner";
    internal const string EnragedRoom = "Mines_32";
    internal const string GuardianEnd = "Open";
    internal const string WatcherRoom = "Ruins2_03";
    internal const string Chandelier = "watcherChandelier";
    // Stable across the six authored children, independent of transient enemies
    // registered before the additive scene arrives.
    internal const ushort WatcherFirst = ShadeRoster.FirstSlot - 6;
    internal const ushort UnderChandelier = WatcherFirst + 2;
    internal const string LordsRoom = "Fungus2_15";
    internal const string LordsClear = "defeatedMantisLords";
    internal const string LordsEnd = "Floor + Cage";
    // These native booleans accompany a persistent Battle Scene completion.
    // They are not the personal bestiary fields that some other battles read.
    internal static string CompanionFlag(string room) => room switch {
        CollectorRoom => "collectorDefeated",
        MawlekRoom => "mawlekDefeated",
        GruzRoom => "giantFlyDefeated",
        _ => null
    };

    internal static bool IsClearFlag(string key) => key is HornetClear or SentinelClear or LordsClear or SoulClear or
        GuardianClear or ChargerClear or DefenderClear or MotherClear or ArchiveClear or "collectorDefeated" or "mawlekDefeated" or "giantFlyDefeated";

    internal static string ClearFlag(string room) => room switch {
        ChargerRoom => ChargerClear,
        BuzzerRoom => BuzzerClear,
        HornetRoom => HornetClear,
        SentinelRoom => SentinelClear,
        LordsRoom => LordsClear,
        SoulRoom => SoulClear,
        GuardianRoom => GuardianClear,
        DefenderRoom => DefenderClear,
        MotherRoom => MotherClear,
        ArchiveRoom => ArchiveClear,
        "Crossroads_10" => "falseKnightDefeated",
        _ => WarriorEssence.Field(room) ?? throw new System.ArgumentOutOfRangeException(nameof(room))
    };
    // The finale and repeatable challenges have native exits and can be
    // played again. A victory must never write a permanent room clear.
    internal const string Champion = "Dream_01_False_Knight";
    internal const string Tyrant = "Dream_02_Mage_Lord";
    internal const string Kin = "Dream_03_Infected_Knight";
    internal const string White = "Dream_04_White_Defender";
    internal const string Prince = "Dream_Mighty_Zote";

    internal const string WingedNosk = "GG_Nosk_Hornet";
    internal const string Reveal = "Transform 1";

    internal const string Ordeal = "GG_Mighty_Zote";
    internal const string OrdealWave = "Ordeal";
    internal const string OrdealReward = "ordealAchieved";
    internal const int OrdealUnlock = 57;

    // Native BossSceneController combat rooms only. The endless Ordeal
    // participates in dream death and reset, but never reports victory.
    internal static bool Godhome(string room) => room is Ordeal or
        "GG_Broken_Vessel" or "GG_Brooding_Mawlek" or "GG_Brooding_Mawlek_V" or "GG_Collector" or
        "GG_Collector_V" or "GG_Crystal_Guardian" or "GG_Crystal_Guardian_2" or "GG_Dung_Defender" or
        "GG_Failed_Champion" or "GG_False_Knight" or "GG_Flukemarm" or "GG_Ghost_Galien" or
        "GG_Ghost_Gorb" or "GG_Ghost_Gorb_V" or "GG_Ghost_Hu" or "GG_Ghost_Markoth" or
        "GG_Ghost_Markoth_V" or "GG_Ghost_Marmu" or "GG_Ghost_Marmu_V" or "GG_Ghost_No_Eyes" or
        "GG_Ghost_No_Eyes_V" or "GG_Ghost_Xero" or "GG_Ghost_Xero_V" or "GG_God_Tamer" or
        "GG_Grey_Prince_Zote" or "GG_Grimm" or "GG_Grimm_Nightmare" or "GG_Gruz_Mother" or
        "GG_Gruz_Mother_V" or "GG_Hive_Knight" or "GG_Hollow_Knight" or "GG_Hornet_1" or "GG_Hornet_2" or
        "GG_Lost_Kin" or "GG_Mage_Knight" or "GG_Mage_Knight_V" or "GG_Mantis_Lords" or
        "GG_Mantis_Lords_V" or "GG_Mega_Moss_Charger" or "GG_Nailmasters" or "GG_Nosk" or
        WingedNosk or "GG_Nosk_V" or "GG_Oblobbles" or "GG_Painter" or "GG_Radiance" or "GG_Sly" or
        "GG_Soul_Master" or "GG_Soul_Tyrant" or "GG_Traitor_Lord" or "GG_Uumuu" or "GG_Uumuu_V" or
        "GG_Vengefly" or "GG_Vengefly_V" or "GG_Watcher_Knights" or "GG_White_Defender";

    // Hall and Pantheon rooms reuse campaign actors and pooled corpses.
    // Their first-encounter and world clears must stay in the campaign.
    // Personal journal, statue and door results are separate native paths.
    internal static bool IsGodhomeCampaignWrite(string room, string field) =>
        Godhome(room) && (IsClearFlag(field) || field is "falseKnightDefeated" or "falseKnightFirstPlop" or
            "openedMapperShop" or "corn_crossroadsLeft" or
            "megaMossChargerEncountered" or "infectedKnightEncountered" or "flukeMotherEncountered" or
            "mageLordEncountered" or "encounteredMegaJelly" or "whiteDefenderDefeated");

    internal static bool DreamRematch(string room) => room is Champion or Tyrant or Kin or White or Prince;
    internal static bool DreamBattle(string room) => room == Nightmare || DreamRematch(room) || Godhome(room);
    internal static bool Troupe(string room) => room is Tent or Nightmare;
    internal static bool Trial(string room) => room is "Room_Colosseum_Bronze" or "Room_Colosseum_Silver" or "Room_Colosseum_Gold";
    internal static bool Repeatable(string room) => Trial(room) || room is Finale.Core or Finale.Dream || room == Tent || DreamBattle(room);

    internal static bool SupportsAdmission(string room, bool hornet = true) =>
        Supports(room) || hornet && (Repeatable(room) || SingleBoss(room) || room is HornetRoom or SentinelRoom or
            WatcherRoom or LordsRoom or SoulRoom or GuardianRoom or EnragedRoom);
    public RoomStamp Room { get; set; }
    internal uint Revision;
    internal bool Dead;
    internal (ushort Peer, uint Visit)[] Survivors;
    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;

    public virtual void WriteData(IPacket packet) {
        Room.Write(packet);
        packet.Write(Revision);
        packet.Write(Dead);
        packet.Write(checked((ushort)Survivors.Length));
        foreach (var (id, visit) in Survivors) {
            packet.Write(id);
            packet.Write(visit);
        }
    }

    public virtual void ReadData(IPacket packet) {
        Room = RoomStamp.Read(packet);
        Revision = packet.ReadUInt();
        Dead = packet.ReadBool();
        Survivors = new (ushort, uint)[packet.ReadUShort()];
        for (var i = 0; i < Survivors.Length; i++)
            Survivors[i] = (packet.ReadUShort(), packet.ReadUInt());
    }
}

internal sealed class VictoryRoster : BossRoster {
    internal (ushort Peer, uint Visit)[] Fallen, Revived;
    public override void WriteData(IPacket packet) {
        base.WriteData(packet);
        foreach (var group in new[] { Fallen, Revived }) {
            packet.Write(checked((ushort)group.Length));
            foreach (var (peer,visit) in group) { packet.Write(peer); packet.Write(visit); }
        }
    }

    public override void ReadData(IPacket packet) {
        base.ReadData(packet);
        Fallen = ReadVisits(packet);
        Revived = ReadVisits(packet);
    }

    private static (ushort,uint)[] ReadVisits(IPacket packet) {
        var result = new (ushort,uint)[packet.ReadUShort()];
        for (int i = 0; i < result.Length; i++) result[i] = (packet.ReadUShort(),packet.ReadUInt());
        return result;
    }
}

internal sealed class VictoryArrival : IRoomData {
    public RoomStamp Room { get; set; }
    public uint RetryLease;
    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;
    public void WriteData(IPacket packet) { Room.Write(packet); packet.Write(RetryLease); }
    public void ReadData(IPacket packet) { Room = RoomStamp.Read(packet); RetryLease = packet.ReadUInt(); }
}
