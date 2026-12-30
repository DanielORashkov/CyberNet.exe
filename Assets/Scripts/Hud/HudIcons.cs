using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The small pictures on the phone's buttons and beside the bars.</summary>
public enum HudIcon { Punch, Kick, Heavy, Grab, Super, Burst, Harpoon, Vines, Truck, Arrow, Pause, Triangle }

/// <summary>
/// The icons, 16 x 16 pixels each, drawn here with letters: # = the icon's colour, + = its shadow, . = nothing.
/// They are ours, so they can be in a public project. To change one, move the letters.
/// </summary>
public static class HudIcons
{
    public const int Size = 16;

    private static readonly Dictionary<HudIcon, string[]> Drawings = new Dictionary<HudIcon, string[]>
    {
        [HudIcon.Punch] = new[]
        {
            "................",
            "................",
            "..###.###.###...",
            ".####.###.###.#.",
            ".####.###.###.##",
            ".####.###.###.##",
            ".####.###.###.##",
            ".+###.+##.+##.+#",
            "................",
            ".##########.####",
            ".##########.####",
            ".+#########.####",
            "..++###########.",
            "....##########..",
            "....+########+..",
            "................",
        },
        [HudIcon.Kick] = new[]
        {
            "...#######......",
            "...#######......",
            "...+++++++......",
            "...#######......",
            "...#######......",
            "...#######......",
            "...#######......",
            "...########.....",
            "...##########...",
            "...############.",
            "...#############",
            "...#############",
            "................",
            "...+++++++++++++",
            "...++++..+++++++",
            "................",
        },
        [HudIcon.Heavy] = new[]
        {
            "#......##......#",
            ".#.....##.....#.",
            "..#..........#..",
            "....##.##.##....",
            "...###.##.##.#..",
            "...###.##.##.#..",
            "...###.##.##.#..",
            "##.+##.+#.+#.+.#",
            "##.............#",
            "...########.##..",
            "...########.##..",
            "...+#######.##..",
            "....+########...",
            "..#..#######.#..",
            ".#............#.",
            "#......##......#",
        },
        [HudIcon.Grab] = new[]
        {
            ".......##.......",
            "....##.##.##....",
            "....##.##.##....",
            "....##.##.##.##.",
            "....##.##.##.##.",
            "....##.##.##.##.",
            "....##.##.##.##.",
            "##..###########.",
            "###.###########.",
            ".##############.",
            "..#############.",
            "...############.",
            "....##########..",
            ".....########...",
            ".....++++++++...",
            "................",
        },
        [HudIcon.Super] = new[]
        {
            "..........###...",
            ".........###....",
            "........###.....",
            ".......####.....",
            "......####......",
            ".....####.......",
            "....##########..",
            "...##########...",
            "..######+###....",
            ".......###+.....",
            "......###+......",
            ".....###+.......",
            "....###+........",
            "....##+.........",
            "...##+..........",
            "...#+...........",
        },
        [HudIcon.Burst] = new[]
        {
            ".......#........",
            "#......##.....#.",
            "##.....##....##.",
            ".###...##..###..",
            ".####.####.###..",
            "..############..",
            "..####++######..",
            "...##+..+#######",
            "#######..+##....",
            "..#####++#####..",
            "..############..",
            "..###.####.####.",
            ".###..##...+###.",
            ".##....##....##.",
            ".#.....##.....#.",
            "........#.......",
        },
        [HudIcon.Harpoon] = new[]
        {
            "................",
            "................",
            "........##......",
            ".........###....",
            "..........###...",
            "..........####..",
            ".##..##....####.",
            "#..##..#########",
            "#..##..+++++++##",
            ".##..##....####.",
            "..........####..",
            "..........###...",
            ".........###....",
            "........##......",
            "................",
            "................",
        },
        [HudIcon.Vines] = new[]
        {
            "...#........#...",
            "..##........##..",
            "..##...##...##..",
            ".###...##...###.",
            "..##..###...##..",
            "..##...##...##..",
            "..###..###.###..",
            "...##..##..##...",
            "#..##..##..##..#",
            "##.###.##.###.##",
            ".#..##.##.##..#.",
            ".##.##.##.##.##.",
            "..#.##+##+##.#..",
            "..############..",
            ".+############+.",
            "++++++++++++++++",
        },
        [HudIcon.Truck] = new[]
        {
            "................",
            "................",
            "##########......",
            "##########......",
            "##########.####.",
            "#+#+#+#+##.#..#.",
            "#+#+#+#+##.#..##",
            "#+#+#+#+##.#####",
            "#+#+#+#+##.#####",
            "##########.#####",
            "################",
            "..++.......++...",
            ".++++.....++++..",
            ".++++.....++++..",
            "..++.......++...",
            "................",
        },
        [HudIcon.Arrow] = new[]
        {
            ".......##.......",
            "......####......",
            ".....######.....",
            "....########....",
            "...##########...",
            "..############..",
            ".##############.",
            ".##############.",
            ".....######.....",
            ".....######.....",
            ".....######.....",
            ".....######.....",
            ".....######.....",
            ".....++++++.....",
            "................",
            "................",
        },
        [HudIcon.Pause] = new[]
        {
            "................",
            "................",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...####..####...",
            "...++++..++++...",
            "................",
            "................",
        },
        [HudIcon.Triangle] = new[]
        {
            "................",
            "................",
            "................",
            "................",
            ".......##.......",
            "......####......",
            ".....######.....",
            "....########....",
            "...##########...",
            "..############..",
            ".##############.",
            "................",
            "................",
            "................",
            "................",
            "................",
        },
    };

    private static readonly Dictionary<HudIcon, Texture2D> Pictures = new Dictionary<HudIcon, Texture2D>();

    public static Texture2D Picture(HudIcon icon)
    {
        if (Pictures.TryGetValue(icon, out Texture2D made) && made != null) return made;
        string[] drawing = Drawings[icon];
        var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = $"Icon {icon}", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                char at = drawing[Size - 1 - y][x];
                picture.SetPixel(x, y, at == '#' ? Color.white : at == '+' ? new Color(0.62f, 0.58f, 0.75f, 1f) : Color.clear);
            }
        picture.Apply(false, true);
        Pictures[icon] = picture;
        return picture;
    }

    /// <summary>The icon of an attack on M.</summary>
    public static HudIcon Of(HealthPower power) => power is TruckPower ? HudIcon.Truck : power is HarpoonPower ? HudIcon.Harpoon : HudIcon.Vines;

    public const string TruckName = "Truck", HarpoonName = "Harpoon", VinesName = "Vines";

    /// <summary>Its name, short enough for a button.</summary>
    public static string NameOf(HealthPower power) => power is TruckPower ? TruckName : power is HarpoonPower ? HarpoonName : VinesName;

    /// <param name="turn">Degrees against the clock.</param>
    public static RawImage Create(Transform parent, HudIcon icon, Color color, float turn = 0f)
    {
        var image = new GameObject($"Icon {icon}", typeof(RectTransform)).AddComponent<RawImage>();
        image.transform.SetParent(parent, false);
        image.texture = Picture(icon);
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
        return image;
    }

    /// <summary>The biggest size up to this one at which each of its pixels covers the same number of the screen's.</summary>
    public static float Fit(float atMost, float pixelsPerUnit)
    {
        float times = Mathf.Max(1f, Mathf.Floor(atMost * pixelsPerUnit / Size + 0.05f));
        return times * Size / Mathf.Max(0.01f, pixelsPerUnit);
    }
}
