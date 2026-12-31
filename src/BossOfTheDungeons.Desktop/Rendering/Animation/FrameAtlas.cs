using BossOfTheDungeons.Domain.Enemies;
using BossOfTheDungeons.Domain.Heroes;

namespace BossOfTheDungeons.Desktop.Rendering;

// Bounds include the blade, hem or tail even when it extends beyond the
// nominal grid. The last coordinate is the pivot relative to the left edge.
internal static class FrameAtlas
{
    public static Strip Hero(CharacterClassEnum kind) => kind switch
    {
        CharacterClassEnum.Warrior => Warrior,
        CharacterClassEnum.Shadow => Shadow,
        CharacterClassEnum.Mage => Mage,
        CharacterClassEnum.ShadowMage => ShadowMage,
        CharacterClassEnum.Rogue => Rogue,
        CharacterClassEnum.Thief => Thief,
        CharacterClassEnum.Paladin => Paladin,
        CharacterClassEnum.Ranger => Ranger,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static Strip Enemy(EnemyKind kind, bool enraged) => kind switch
    {
        EnemyKind.Guard => Guard,
        EnemyKind.Hound => Hound,
        EnemyKind.Viper => Viper,
        EnemyKind.Chimera => Chimera,
        EnemyKind.Revenant => Revenant,
        EnemyKind.Oracle => Oracle,
        EnemyKind.Keeper when enraged => KeeperBurning,
        EnemyKind.Keeper => Keeper,
        EnemyKind.Leech => Leech,
        EnemyKind.Bear => Bear,
        EnemyKind.Widow when enraged => WidowBurning,
        EnemyKind.Widow => Widow,
        EnemyKind.Kiln => Kiln,
        EnemyKind.Ringer => Ringer,
        EnemyKind.Cinderling => Cinderling,
        EnemyKind.Briar => Briar,
        EnemyKind.Wisp => Wisp,
        EnemyKind.Smelter => Smelter,
        EnemyKind.Gardener => Gardener,
        EnemyKind.Astronomer => Astronomer,
        EnemyKind.Namesake => Namesake,
        EnemyKind.Bran => Bran,
        EnemyKind.Iva => Iva,
        EnemyKind.Roy => Roy,
        EnemyKind.Tollkeeper when enraged => TollkeeperBurning,
        EnemyKind.Tollkeeper => Tollkeeper,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static Strip Pursuit(EnemyKind kind, bool enraged) => kind switch
    {
        EnemyKind.Guard => GuardRun,
        EnemyKind.Hound => HoundRun,
        EnemyKind.Viper => ViperRun,
        EnemyKind.Chimera => ChimeraRun,
        EnemyKind.Revenant => RevenantRun,
        EnemyKind.Oracle => OracleRun,
        EnemyKind.Keeper when enraged => KeeperBurningRun,
        EnemyKind.Keeper => KeeperRun,
        EnemyKind.Leech => LeechRun,
        EnemyKind.Bear => BearRun,
        EnemyKind.Widow when enraged => WidowBurningRun,
        EnemyKind.Widow => WidowRun,
        EnemyKind.Kiln => KilnRun,
        EnemyKind.Ringer => RingerRun,
        EnemyKind.Cinderling => CinderlingRun,
        EnemyKind.Briar => BriarRun,
        EnemyKind.Wisp => WispRun,
        EnemyKind.Smelter => SmelterRun,
        EnemyKind.Gardener => GardenerRun,
        EnemyKind.Astronomer => AstronomerRun,
        EnemyKind.Namesake => NamesakeRun,
        EnemyKind.Bran => BranRun,
        EnemyKind.Iva => IvaRun,
        EnemyKind.Roy => RoyRun,
        EnemyKind.Tollkeeper => enraged ? ChaseBurning : Chase,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static readonly Strip Warrior = new("Warrior",
        [
            new(13, 10, 222, 229, 92), new(261, 10, 221, 229, 98), new(516, 10, 213, 227, 91), new(761, 16, 222, 220, 99), new(1023, 16, 216, 220, 91),
            new(12, 280, 230, 211, 103), new(265, 273, 243, 190, 117), new(518, 268, 238, 223, 105), new(767, 276, 245, 212, 117), new(1034, 280, 212, 210, 101),
            new(12, 523, 203, 219, 87), new(252, 496, 208, 246, 103), new(495, 522, 234, 220, 96), new(732, 550, 304, 192, 116), new(1016, 543, 229, 201, 104),
            new(7, 761, 230, 227, 97), new(257, 779, 211, 208, 98), new(505, 770, 202, 217, 97), new(754, 782, 249, 204, 108), new(1016, 801, 208, 187, 95),
            new(18, 1031, 188, 206, 88), new(250, 1053, 184, 185, 103), new(478, 1089, 232, 152, 124), new(729, 1132, 244, 110, 131), new(981, 1148, 267, 93, 144),
        ]);

    private static readonly Strip Shadow = new("Shadow",
        [
            new(20, 14, 226, 224, 116), new(287, 9, 194, 228, 98), new(531, 17, 195, 220, 98), new(778, 25, 196, 213, 101), new(1026, 25, 203, 213, 102),
            new(12, 286, 222, 205, 110), new(265, 273, 252, 176, 120), new(518, 259, 210, 226, 107), new(770, 287, 224, 205, 116), new(1018, 275, 227, 217, 123),
            new(16, 563, 202, 174, 103), new(267, 504, 203, 233, 101), new(507, 536, 217, 201, 104), new(747, 555, 292, 181, 112), new(1019, 585, 219, 152, 112),
            new(13, 764, 216, 224, 110), new(261, 768, 204, 219, 106), new(498, 761, 221, 226, 102), new(738, 768, 254, 218, 118), new(1021, 804, 190, 183, 100),
            new(27, 1018, 174, 222, 92), new(266, 1053, 181, 185, 98), new(491, 1099, 221, 146, 118), new(736, 1128, 232, 113, 128), new(980, 1167, 267, 73, 143),
        ]);

    private static readonly Strip Mage = new("Mage",
        [
            new(36, 4, 188, 227, 97), new(305, 3, 166, 228, 83), new(539, 1, 172, 229, 89), new(779, 4, 179, 226, 93), new(1035, 7, 183, 223, 93),
            new(8, 277, 238, 199, 118), new(269, 259, 239, 186, 121), new(529, 257, 201, 212, 101), new(753, 272, 246, 202, 130), new(1025, 276, 206, 202, 101),
            new(24, 507, 188, 224, 93), new(272, 499, 190, 231, 94), new(506, 496, 204, 233, 102), new(734, 526, 267, 204, 102), new(1010, 506, 191, 224, 96),
            new(20, 756, 189, 217, 98), new(270, 770, 192, 203, 101), new(500, 758, 212, 214, 111), new(739, 769, 253, 204, 121), new(1027, 756, 185, 217, 91),
            new(20, 1002, 176, 226, 90), new(250, 1017, 193, 212, 101), new(481, 1041, 216, 188, 116), new(714, 1080, 246, 149, 128), new(965, 1139, 277, 90, 135),
        ]);

    private static readonly Strip ShadowMage = new("ShadowMage",
        [
            new(24, 6, 194, 233, 101), new(282, 6, 183, 234, 94), new(533, 5, 184, 235, 95), new(782, 8, 190, 231, 101), new(1038, 10, 186, 230, 97),
            new(4, 269, 221, 216, 117), new(254, 259, 239, 209, 125), new(508, 251, 226, 233, 109), new(747, 265, 247, 220, 127), new(1009, 269, 239, 216, 121),
            new(17, 492, 205, 241, 104), new(260, 496, 205, 236, 100), new(502, 498, 220, 234, 98), new(747, 506, 269, 224, 103), new(1019, 507, 215, 224, 98),
            new(18, 744, 194, 233, 99), new(264, 744, 220, 234, 102), new(505, 745, 218, 231, 110), new(750, 759, 231, 215, 116), new(1016, 767, 216, 215, 107),
            new(24, 999, 174, 236, 90), new(274, 1010, 187, 230, 95), new(504, 1022, 210, 218, 114), new(747, 1062, 242, 177, 128), new(998, 1155, 254, 85, 136),
        ]);

    private static readonly Strip Rogue = new("Rogue",
        [
            new(19, 2, 211, 241, 92), new(277, 2, 195, 241, 86), new(522, 2, 203, 241, 89), new(777, 4, 188, 239, 86), new(1041, 4, 181, 239, 78),
            new(5, 270, 240, 221, 108), new(249, 268, 256, 196, 122), new(515, 265, 234, 228, 99), new(761, 268, 239, 224, 115), new(1038, 265, 211, 228, 89),
            new(15, 508, 195, 222, 85), new(259, 503, 202, 226, 90), new(491, 515, 239, 212, 98), new(707, 526, 312, 203, 119), new(992, 532, 259, 195, 117),
            new(13, 745, 207, 237, 90), new(268, 752, 203, 230, 88), new(489, 757, 240, 225, 107), new(744, 761, 237, 220, 103), new(1011, 777, 225, 205, 106),
            new(4, 1005, 186, 238, 96), new(245, 1044, 207, 197, 105), new(475, 1076, 227, 167, 123), new(711, 1118, 248, 125, 139), new(969, 1167, 282, 79, 149),
        ]);

    private static readonly Strip Thief = new("Thief",
        [
            new(21, 11, 205, 232, 105), new(278, 8, 181, 235, 98), new(516, 11, 206, 233, 107), new(769, 17, 196, 226, 108), new(1027, 17, 187, 226, 105),
            new(7, 290, 222, 202, 116), new(257, 267, 254, 199, 128), new(522, 264, 202, 230, 111), new(757, 279, 240, 215, 130), new(1024, 277, 211, 216, 115),
            new(12, 511, 198, 234, 104), new(259, 524, 204, 219, 106), new(505, 506, 214, 237, 102), new(742, 551, 281, 190, 108), new(1017, 564, 236, 178, 111),
            new(11, 764, 201, 232, 109), new(269, 762, 194, 233, 102), new(507, 761, 203, 234, 104), new(741, 753, 257, 242, 119), new(1029, 801, 199, 191, 104),
            new(24, 1017, 191, 225, 98), new(259, 1051, 199, 192, 107), new(491, 1087, 201, 153, 109), new(712, 1127, 250, 114, 141), new(970, 1154, 281, 89, 149),
        ]);

    private static readonly Strip Paladin = new("Paladin",
        [
            new(21, 13, 196, 225, 110), new(285, 11, 188, 225, 104), new(527, 8, 193, 228, 106), new(780, 11, 182, 226, 101), new(1036, 12, 174, 225, 95),
            new(10, 285, 227, 199, 119), new(263, 272, 224, 199, 118), new(511, 266, 212, 221, 113), new(762, 280, 237, 199, 127), new(1028, 280, 204, 208, 111),
            new(7, 525, 214, 206, 117), new(261, 497, 199, 236, 109), new(510, 529, 228, 200, 119), new(745, 527, 264, 204, 101), new(1011, 532, 226, 200, 119),
            new(15, 760, 193, 222, 108), new(257, 773, 201, 209, 110), new(504, 761, 227, 221, 113), new(751, 770, 227, 213, 116), new(1011, 809, 215, 176, 115),
            new(18, 1021, 183, 211, 99), new(263, 1047, 190, 185, 105), new(493, 1079, 217, 157, 132), new(732, 1116, 253, 123, 140), new(992, 1156, 258, 80, 138),
        ]);

    private static readonly Strip Ranger = new("Ranger",
        [
            new(22, 8, 197, 238, 96), new(287, 10, 173, 238, 84), new(534, 6, 175, 240, 84), new(781, 13, 176, 233, 88), new(1031, 14, 176, 231, 86),
            new(10, 285, 219, 208, 105), new(260, 270, 248, 189, 114), new(512, 259, 209, 215, 104), new(752, 271, 236, 222, 115), new(1014, 279, 211, 214, 108),
            new(18, 495, 204, 257, 100), new(261, 500, 205, 252, 102), new(503, 495, 226, 257, 101), new(760, 496, 210, 256, 81), new(1011, 521, 205, 231, 96),
            new(21, 769, 200, 229, 97), new(265, 773, 205, 225, 104), new(502, 771, 230, 228, 104), new(746, 771, 231, 228, 106), new(1018, 811, 201, 188, 101),
            new(22, 1029, 186, 215, 96), new(257, 1060, 194, 184, 103), new(485, 1089, 245, 156, 117), new(732, 1129, 252, 113, 127), new(987, 1146, 267, 99, 136),
        ]);

    private static readonly Strip Guard = new("Vanguard",
        [
            new(27, 44, 195, 205, 116), new(302, 21, 164, 224, 84), new(468, 59, 287, 186, 169), new(780, 42, 212, 207, 122), new(1025, 100, 226, 145, 120), new(1269, 159, 266, 89, 124),
        ]);

    private static readonly Strip Hound = new("Vanguard",
        [
            new(15, 301, 238, 165, 115), new(297, 278, 187, 185, 89), new(498, 313, 265, 151, 156), new(798, 268, 191, 195, 97), new(1023, 351, 228, 114, 109), new(1268, 387, 266, 77, 122),
        ]);

    private static readonly Strip Viper = new("Vanguard",
        [
            new(40, 542, 185, 172, 91), new(291, 514, 177, 199, 86), new(470, 571, 285, 142, 168), new(793, 518, 189, 198, 107), new(1037, 575, 210, 140, 103), new(1267, 633, 268, 80, 144),
        ]);

    private static readonly Strip Chimera = new("Vanguard",
        [
            new(15, 772, 227, 206, 113), new(280, 755, 196, 224, 102), new(476, 778, 294, 198, 171), new(787, 758, 225, 220, 119), new(1023, 812, 229, 166, 113), new(1267, 869, 268, 101, 131),
        ]);

    private static readonly Strip Revenant = new("Sentinels",
        [
            new(19, 47, 224, 184, 122), new(301, 13, 170, 214, 85), new(472, 83, 297, 140, 173), new(799, 43, 204, 186, 117), new(1032, 91, 229, 136, 119), new(1280, 142, 252, 89, 129),
        ]);

    private static readonly Strip Oracle = new("Sentinels",
        [
            new(63, 254, 176, 240, 87), new(293, 254, 185, 233, 90), new(515, 274, 246, 211, 145), new(815, 266, 188, 228, 89), new(1054, 335, 207, 138, 97), new(1289, 392, 242, 79, 107),
        ]);

    private static readonly Strip Keeper = new("Sentinels",
        [
            new(20, 516, 222, 218, 122), new(283, 509, 181, 224, 97), new(464, 539, 297, 191, 172), new(784, 528, 224, 205, 128), new(1031, 575, 229, 159, 116), new(1279, 630, 253, 96, 124),
        ]);

    private static readonly Strip KeeperBurning = new("Sentinels",
        [
            new(20, 777, 221, 217, 125), new(284, 764, 180, 228, 96), new(464, 795, 300, 197, 174), new(784, 774, 222, 220, 130), new(1031, 818, 229, 176, 118), new(1279, 875, 248, 110, 122),
        ]);

    private static readonly Strip Leech = new("Brutes",
        [
            new(12, 22, 235, 223, 121), new(277, 5, 195, 238, 94), new(472, 65, 304, 178, 177), new(799, 21, 205, 222, 105), new(1020, 97, 245, 151, 130), new(1273, 155, 261, 100, 125),
        ]);

    private static readonly Strip Bear = new("Brutes",
        [
            new(8, 303, 255, 192, 131), new(264, 272, 209, 216, 112), new(474, 313, 308, 179, 179), new(791, 269, 215, 218, 117), new(1020, 332, 234, 161, 118), new(1264, 376, 271, 111, 136),
        ]);

    private static readonly Strip Widow = new("Brutes",
        [
            new(9, 547, 247, 170, 130), new(269, 528, 199, 183, 114), new(475, 551, 301, 162, 177), new(790, 530, 232, 183, 136), new(1023, 574, 238, 141, 127), new(1273, 611, 260, 102, 138),
        ]);

    private static readonly Strip Kiln = new("Brutes",
        [
            new(8, 752, 206, 233, 119), new(267, 753, 190, 227, 100), new(474, 767, 280, 213, 165), new(776, 756, 236, 225, 120), new(1026, 798, 225, 183, 103), new(1257, 860, 276, 119, 134),
        ]);

    private static readonly Strip Ringer = new("Heralds",
        [
            new(20, 24, 233, 222, 119), new(284, 9, 183, 237, 99), new(490, 69, 268, 175, 158), new(793, 27, 200, 217, 109), new(1036, 93, 230, 151, 110), new(1287, 170, 245, 75, 113),
        ]);

    private static readonly Strip Cinderling = new("Heralds",
        [
            new(19, 295, 223, 208, 117), new(283, 254, 187, 245, 95), new(471, 318, 300, 177, 176), new(789, 282, 214, 213, 110), new(1018, 334, 240, 162, 120), new(1263, 389, 270, 106, 131),
        ]);

    private static readonly Strip Briar = new("Heralds",
        [
            new(20, 507, 223, 233, 116), new(271, 509, 205, 231, 104), new(476, 546, 298, 192, 173), new(789, 511, 214, 227, 118), new(1042, 576, 209, 161, 97), new(1258, 637, 276, 98, 129),
        ]);

    private static readonly Strip Wisp = new("Heralds",
        [
            new(35, 771, 218, 212, 106), new(270, 748, 207, 234, 93), new(477, 798, 299, 162, 175), new(782, 778, 235, 196, 121), new(1018, 826, 235, 150, 112), new(1262, 878, 269, 99, 125),
        ]);

    private static readonly Strip Smelter = new("Arbiters",
        [
            new(20, 20, 220, 215, 119), new(288, 7, 203, 223, 106), new(508, 33, 257, 194, 151), new(813, 21, 193, 210, 98), new(1039, 56, 217, 179, 113), new(1288, 112, 242, 119, 120),
        ]);

    private static readonly Strip Gardener = new("Arbiters",
        [
            new(39, 250, 207, 245, 107), new(285, 251, 208, 241, 104), new(509, 268, 263, 221, 155), new(798, 268, 213, 220, 100), new(1049, 302, 210, 186, 97), new(1278, 381, 257, 113, 128),
        ]);

    private static readonly Strip Astronomer = new("Arbiters",
        [
            new(35, 512, 213, 235, 113), new(285, 501, 189, 244, 98), new(489, 534, 275, 210, 162), new(780, 516, 217, 230, 108), new(1014, 559, 245, 179, 126), new(1272, 641, 263, 94, 133),
        ]);

    private static readonly Strip Namesake = new("Arbiters",
        [
            new(28, 781, 216, 226, 103), new(283, 775, 200, 232, 101), new(498, 794, 271, 206, 159), new(791, 781, 219, 226, 115), new(1033, 838, 229, 169, 112), new(1277, 906, 259, 96, 127),
        ]);

    private static readonly Strip Bran = new("Outcasts",
        [
            new(18, 19, 226, 230, 117), new(274, 12, 205, 231, 111), new(498, 42, 270, 199, 159), new(793, 14, 214, 227, 117), new(1028, 68, 237, 170, 116), new(1279, 142, 252, 93, 123),
        ]);

    private static readonly Strip Iva = new("Outcasts",
        [
            new(32, 261, 211, 238, 110), new(294, 249, 189, 251, 93), new(493, 275, 281, 224, 165), new(799, 286, 209, 213, 109), new(1046, 310, 218, 177, 98), new(1278, 397, 255, 90, 131),
        ]);

    private static readonly Strip Roy = new("Outcasts",
        [
            new(19, 534, 227, 219, 125), new(279, 521, 207, 230, 110), new(492, 541, 275, 209, 162), new(790, 538, 219, 214, 124), new(1027, 557, 221, 184, 116), new(1263, 635, 271, 105, 141),
        ]);

    private static readonly Strip WidowBurning = new("Outcasts",
        [
            new(23, 779, 225, 226, 121), new(278, 763, 209, 238, 112), new(497, 790, 277, 205, 163), new(788, 777, 223, 220, 128), new(1024, 832, 228, 155, 122), new(1268, 878, 261, 114, 144),
        ]);

    private static readonly Strip Tollkeeper = new("Collectors",
        [
            new(35, 12, 208, 231, 108), new(289, 7, 180, 235, 98), new(505, 40, 278, 200, 163), new(801, 24, 208, 216, 113), new(1033, 68, 231, 169, 111), new(1277, 156, 257, 88, 121),
        ]);

    private static readonly Strip TollkeeperBurning = new("Collectors",
        [
            new(35, 265, 215, 231, 114), new(289, 258, 194, 236, 101), new(504, 288, 280, 203, 165), new(801, 270, 210, 222, 119), new(1033, 304, 232, 185, 114), new(1277, 392, 257, 104, 120),
        ]);

    private static readonly Strip Chase = new("Collectors",
        [
            new(18, 520, 226, 225, 114), new(275, 517, 212, 221, 115), new(511, 520, 252, 189, 129), new(787, 528, 223, 211, 119), new(1044, 548, 224, 191, 111), new(1297, 557, 223, 182, 112),
        ]);

    private static readonly Strip ChaseBurning = new("Collectors",
        [
            new(19, 772, 226, 230, 116), new(274, 769, 215, 224, 116), new(510, 772, 250, 194, 130), new(792, 778, 220, 217, 116), new(1045, 801, 222, 194, 111), new(1298, 808, 224, 188, 111),
        ]);

    private static readonly Strip GuardRun = new("VanguardRun",
        [
            new(37, 57, 227, 210, 126), new(284, 76, 227, 184, 128), new(533, 49, 224, 204, 130), new(789, 54, 224, 213, 126), new(1042, 74, 204, 186, 114), new(1288, 47, 227, 191, 126),
        ]);

    private static readonly Strip HoundRun = new("VanguardRun",
        [
            new(23, 323, 251, 147, 118), new(291, 331, 206, 140, 105), new(528, 314, 246, 138, 115), new(790, 319, 229, 154, 107), new(1039, 335, 211, 133, 97), new(1282, 320, 248, 129, 118),
        ]);

    private static readonly Strip ViperRun = new("VanguardRun",
        [
            new(37, 542, 209, 169, 101), new(281, 568, 216, 143, 107), new(500, 575, 265, 133, 141), new(808, 548, 199, 163, 89), new(1039, 524, 207, 187, 99), new(1277, 570, 241, 137, 131),
        ]);

    private static readonly Strip ChimeraRun = new("VanguardRun",
        [
            new(14, 784, 247, 179, 117), new(288, 787, 209, 175, 97), new(510, 775, 258, 174, 129), new(779, 777, 242, 184, 118), new(1038, 790, 211, 167, 100), new(1269, 783, 255, 166, 127),
        ]);

    private static readonly Strip RevenantRun = new("SentinelsRun",
        [
            new(10, 51, 243, 184, 136), new(268, 67, 232, 164, 130), new(513, 41, 248, 171, 142), new(784, 50, 251, 182, 140), new(1048, 60, 222, 171, 124), new(1283, 36, 244, 159, 131),
        ]);

    private static readonly Strip OracleRun = new("SentinelsRun",
        [
            new(40, 278, 205, 220, 104), new(297, 291, 201, 207, 95), new(556, 268, 200, 210, 100), new(809, 272, 212, 226, 107), new(1074, 291, 180, 201, 90), new(1294, 270, 226, 202, 123),
        ]);

    private static readonly Strip KeeperRun = new("SentinelsRun",
        [
            new(16, 538, 238, 200, 126), new(269, 557, 233, 177, 124), new(514, 527, 248, 190, 139), new(791, 543, 246, 195, 132), new(1062, 554, 208, 171, 106), new(1285, 525, 240, 171, 128),
        ]);

    private static readonly Strip KeeperBurningRun = new("SentinelsRun",
        [
            new(17, 793, 232, 202, 125), new(269, 806, 233, 187, 122), new(518, 775, 243, 179, 132), new(788, 785, 244, 210, 132), new(1060, 806, 208, 181, 108), new(1285, 772, 240, 178, 128),
        ]);

    private static readonly Strip LeechRun = new("BrutesRun",
        [
            new(17, 37, 240, 206, 118), new(271, 50, 239, 193, 116), new(525, 31, 234, 204, 113), new(760, 31, 256, 208, 129), new(1039, 49, 223, 191, 106), new(1281, 30, 245, 211, 118),
        ]);

    private static readonly Strip BearRun = new("BrutesRun",
        [
            new(9, 323, 257, 153, 125), new(276, 323, 217, 154, 114), new(518, 306, 231, 158, 124), new(766, 323, 261, 152, 124), new(1037, 328, 211, 146, 112), new(1279, 304, 251, 153, 120),
        ]);

    private static readonly Strip WidowRun = new("BrutesRun",
        [
            new(12, 547, 257, 158, 136), new(283, 550, 222, 150, 121), new(523, 540, 233, 160, 130), new(774, 552, 236, 147, 136), new(1037, 546, 218, 152, 121), new(1271, 546, 257, 154, 143),
        ]);

    private static readonly Strip KilnRun = new("BrutesRun",
        [
            new(12, 750, 232, 236, 121), new(264, 765, 225, 218, 123), new(517, 748, 229, 205, 123), new(766, 759, 234, 225, 122), new(1024, 772, 207, 208, 116), new(1272, 748, 239, 202, 119),
        ]);

    private static readonly Strip RingerRun = new("HeraldsRun",
        [
            new(19, 62, 229, 186, 116), new(272, 78, 236, 171, 119), new(534, 54, 219, 186, 112), new(781, 59, 232, 187, 119), new(1038, 69, 222, 176, 113), new(1290, 55, 234, 185, 120),
        ]);

    private static readonly Strip CinderlingRun = new("HeraldsRun",
        [
            new(12, 311, 227, 176, 124), new(282, 327, 224, 160, 115), new(526, 300, 222, 175, 120), new(783, 301, 232, 184, 123), new(1048, 320, 192, 162, 106), new(1279, 293, 229, 183, 123),
        ]);

    private static readonly Strip BriarRun = new("HeraldsRun",
        [
            new(19, 536, 239, 190, 120), new(286, 552, 212, 173, 115), new(524, 542, 234, 168, 127), new(788, 536, 225, 189, 119), new(1055, 552, 189, 168, 102), new(1279, 531, 243, 182, 128),
        ]);

    private static readonly Strip WispRun = new("HeraldsRun",
        [
            new(24, 791, 219, 175, 108), new(281, 814, 202, 144, 99), new(526, 789, 221, 143, 112), new(782, 797, 231, 151, 108), new(1054, 806, 204, 150, 92), new(1279, 801, 245, 124, 119),
        ]);

    private static readonly Strip SmelterRun = new("ArbitersRun",
        [
            new(22, 30, 218, 213, 118), new(267, 42, 231, 197, 127), new(530, 21, 228, 217, 128), new(793, 36, 218, 209, 117), new(1042, 35, 210, 202, 115), new(1295, 27, 226, 202, 122),
        ]);

    private static readonly Strip GardenerRun = new("ArbitersRun",
        [
            new(36, 270, 208, 227, 109), new(302, 280, 193, 217, 91), new(529, 258, 222, 229, 116), new(787, 273, 219, 224, 116), new(1054, 280, 212, 204, 101), new(1295, 279, 231, 205, 121),
        ]);

    private static readonly Strip AstronomerRun = new("ArbitersRun",
        [
            new(21, 520, 234, 223, 122), new(272, 540, 238, 204, 129), new(513, 521, 249, 208, 132), new(781, 527, 236, 215, 120), new(1035, 533, 232, 208, 122), new(1289, 525, 245, 193, 125),
        ]);

    private static readonly Strip NamesakeRun = new("ArbitersRun",
        [
            new(23, 787, 233, 198, 118), new(284, 802, 223, 195, 116), new(527, 781, 233, 190, 124), new(776, 795, 240, 201, 126), new(1056, 806, 210, 190, 103), new(1284, 781, 243, 190, 126),
        ]);

    private static readonly Strip BranRun = new("OutcastsRun",
        [
            new(19, 42, 235, 210, 115), new(283, 55, 225, 197, 109), new(532, 29, 229, 207, 116), new(794, 38, 236, 208, 112), new(1056, 49, 228, 203, 108), new(1298, 28, 228, 201, 113),
        ]);

    private static readonly Strip IvaRun = new("OutcastsRun",
        [
            new(23, 282, 235, 217, 119), new(283, 298, 228, 201, 122), new(537, 276, 225, 217, 121), new(783, 293, 240, 205, 123), new(1048, 305, 232, 193, 121), new(1294, 272, 237, 213, 130),
        ]);

    private static readonly Strip RoyRun = new("OutcastsRun",
        [
            new(10, 539, 244, 196, 131), new(270, 543, 246, 191, 134), new(520, 523, 241, 199, 136), new(779, 539, 239, 196, 128), new(1036, 545, 237, 186, 127), new(1282, 525, 248, 176, 136),
        ]);

    private static readonly Strip WidowBurningRun = new("OutcastsRun",
        [
            new(15, 790, 246, 185, 131), new(281, 791, 224, 183, 120), new(516, 770, 239, 177, 131), new(783, 784, 239, 192, 125), new(1036, 788, 216, 184, 120), new(1284, 760, 245, 184, 131),
        ]);
}
