namespace March7thHoney.GameServer.Game.GridFight;

/// <summary>
///     Quest lookups omitted by the 4.8.51 cache. Unknown IDs contribute no progress.
/// </summary>
internal static class GridFightQuestTables
{
    // GridFightPetPalEffHandBook groups multiple effects under a single collectible GroupID.
    // GridFightHandBookStatus counts unique groups, even across different runs with the same partner.
    internal static uint PetPalGroup(uint effectId) => effectId switch
    {
        102001 or 102002 or 102003 => 1000,
        102007 => 1001,
        102004 or 102005 or 102006 => 1002 + effectId - 102004,
        103001 => 1005,
        103002 or 103004 => 1006,
        103006 or 103007 => 1007,
        103005 => 1008,
        103008 => 1009,
        104001 or 104002 => 1010,
        104003 or 104004 => 1011,
        >= 105001 and <= 105007 => 1012 + effectId - 105001,
        106001 or 106002 or 106007 => 1019,
        106005 => 1020,
        106003 or 106004 => 1021,
        106008 or 106009 => 1022,
        106006 => 1023,
        107001 => 1024,
        107002 or 107003 or 107004 => 1025,
        107005 => 1026,
        108001 or 108002 or 108003 => 1027,
        108004 or 108005 => 1028,
        >= 109001 and <= 109007 => 1029 + effectId - 109001,
        110001 => 1036,
        110002 => 1037,
        110003 or 110004 => 1038,
        111006 or 111007 => 1039,
        111001 => 1040,
        111002 => 1041,
        111004 => 1042,
        111005 => 1043,
        111003 => 1044,
        112002 => 1045,
        112001 => 1046,
        112005 or 112006 or 112007 or 112008 => 1047,
        112003 => 1048,
        112004 => 1049,
        _ => 0
    };

    // Lowest Gold layer per GridFightTraitLayer. Multicolor also qualifies. Unique traits never do.
    internal static bool IsGoldOrHigher(GridFightTraitLayerState trait) => trait.SubTraitId != 0
        ? trait.SubTraitLayer >= FirstGoldLayer(trait.SubTraitId)
        : trait.Layer >= FirstGoldLayer(trait.TraitId);

    private static uint FirstGoldLayer(uint traitId) => traitId switch
    {
        1014 or 101302 or 400102 or 400202 or 400302 => 2u,
        1004 or 1009 => 3u,
        1002 or 1005 or 2009 or 1013 or 10131 or 10132 or 100702 or 100902 or 101002 or 101102 or 101202 => 4u,
        1006 or 1010 or 2012 or >= 2501 and <= 2507 or 100402 or 100802 => 5u,
        1001 or 1003 or 1008 or 1011 or 2002 or 2005 or 2006 or 2007 or 2008 or 2011 or 200402 or 200202
            or 200302 or 200602 or 200702 or 200802 or 200902 or 201002 or 100102 or 100502 or 2005021
            or 2005022 => 6u,
        1007 or 1012 or 2001 or 2003 or 2004 or 200102 or 100202 or 100302 or 1003021 or 1003022 or 1003023 => 7u,
        400402 or 400502 => 1u,
        _ => uint.MaxValue
    };
}
