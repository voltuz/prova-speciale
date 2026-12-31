using Godot;

namespace RallyGame;

/// <summary>
/// The icons of the menus. Each is a few lines on a field of 48 by 48, drawn in white at exactly the size it is needed, so it
/// is sharp on every monitor, and coloured when used.
/// </summary>
public static class Icons
{
    static readonly Dictionary<string, string> Shapes = new()
    {
        // Main menu
        ["drive"] = "<circle cx='24' cy='24' r='18'/><circle cx='24' cy='24' r='4.5'/><path d='M6.5 21.5 19.6 23M41.5 21.5 28.4 23M24 28.5V42'/>",
        ["boards"] = "<path d='M14 7h20v11a10 10 0 0 1-20 0zM14 11H6.5v3a8 8 0 0 0 8 8M34 11h7.500v3a8 8 0 0 1-8 8M24 28v8M15 41h18M18.5 36h11l3.5 5H15z'/>",
        ["settings"] = "<path d='M8 13h12M29 13h11M8 24h20M37 24h3M8 35h5M22 35h18'/><circle cx='24.5' cy='13' r='4.5'/><circle cx='32.5' cy='24' r='4.5'/><circle cx='17.5' cy='35' r='4.5'/>",
        ["quit"] = "<path d='M28 8H10v32h18M20 24h22M34 16l8 8-8 8'/>",
        ["continue"] = "<path d='M10 9l15 15-15 15M24 9l15 15-15 15'/>",
        ["update"] = "<path d='M24 6v23M14 20l10 10 10-10M7 33v8h34v-8'/>",
        ["back"] = "<path d='M30 9 15 24l15 15'/>",
        ["next"] = "<path d='M18 9l15 15-15 15'/>",
        ["home"] = "<path d='M6 24 24 8l18 16M11 21v19h26V21M20 40V29h8v11'/>",
        ["restart"] = "<path d='M39 24a15 15 0 1 1-5-11.200M35 5v9h-9'/>",
        ["replay"] = "<path d='M5 16h26v22H5zM31 24l12-6v18l-12-6'/><circle cx='12' cy='10' r='4.5'/><circle cx='24' cy='10' r='4.5'/>",
        ["flag"] = "<path d='M10 6v37M10 8h29v20H10'/><path d='M10 8h7.250v5H10zM24.5 8h7.250v5H24.500zM17.250 13h7.250v5h-7.250zM31.750 13H39v5h-7.250zM10 18h7.250v5H10zM24.5 18h7.250v5H24.500zM17.250 23h7.250v5h-7.250zM31.750 23H39v5h-7.250z' fill='white' stroke='none'/>",
        // Modes
        ["trial"] = "<circle cx='24' cy='27' r='15.5'/><path d='M19 5h10M24 5v6M36 13.500l3-3M24 27l6.5-7.5'/>",
        ["rally"] = "<path d='M9 39c10 0 14-4 14-9s-8-6-8-11 6-7 13-7h4'/><circle cx='9' cy='39' r='3.5' fill='white'/><circle cx='19' cy='25' r='3.5' fill='white'/><path d='M33 21V6h9l-3 4 3 4h-9'/>",
        ["free"] = "<path d='M4 40 19 11M44 40 29 11M24 13v3M24 21.500v5M24 32v8M8 11h32'/>",
        // A stage
        ["length"] = "<path d='M6 24h36M13 17l-7 7 7 7M35 17l7 7-7 7M6 9v5M42 9v5M18 9v3M30 9v3'/>",
        ["surface"] = "<path d='M12 41 19 7M36 41 29 7M24 8v5M24 19v7M24 32v8'/>",
        ["bends"] = "<path d='M14 42V31c0-9 20-6 20-15V8M27 14l7-7 7 7'/>",
        ["climb"] = "<path d='M4 39 18 15l8 12 5-7 13 19zM14.5 21l3.5 3 3.5-3'/>",
        ["width"] = "<path d='M9 7v34M39 7v34M15 24h18M20 19l-5 5 5 5M28 19l5 5-5 5'/>",
        ["best"] = "<circle cx='24' cy='31' r='11.5'/><path d='M17 21 9 5h9l6 11M31 21l8-16h-9l-6 11M24 26v10M21 28.500l3-2.5'/>",
        ["car"] = "<path d='M5 32v-7l6-2 7-8h13l8 8 4 2v7h-4M11 32H5M31 32H19'/><circle cx='15' cy='33' r='4'/><circle cx='35' cy='33' r='4'/><path d='M12 23h27'/>",
        ["clock"] = "<circle cx='24' cy='24' r='17.5'/><path d='M24 13v11l8 5'/>",
        ["ghost"] = "<path d='M10 41V22a14 14 0 0 1 28 0v19l-4.7-4-4.6 4-4.7-4-4.7 4-4.6-4z'/><circle cx='18.5' cy='22' r='2.2' fill='white'/><circle cx='29.5' cy='22' r='2.2' fill='white'/>",
        ["sun"] = "<circle cx='24' cy='24' r='8.5' fill='white'/><path d='M24 4v6M24 38v6M4 24h6M38 24h6M9.9 9.900l4.2 4.200M33.9 33.900l4.2 4.200M9.9 38.100l4.2-4.200M33.9 14.100l4.2-4.2'/>",
        ["moon"] = "<path d='M38 29A16.5 16.5 0 1 1 20 9a13 13 0 0 0 18 20z' fill='white'/>",
        ["twilight"] = "<path d='M4 35h40M12 42h24M13 35a11 11 0 0 1 22 0M24 9v8M8 18l5 5M40 18l-5 5'/>",
        // Tyres
        ["tarmac"] = "<rect x='12' y='4' width='24' height='40' rx='6'/><path d='M20 5v38M28 5v38M12 14l5 3M36 14l-5 3M12 25l5 3M36 25l-5 3M12 36l5 3M36 36l-5 3'/>",
        ["gravel"] = "<rect x='12' y='4' width='24' height='40' rx='6'/><path d='M15 8h6v6h-6zM27 8h6v6h-6zM21 17.500h6v5h-6zM15 26h6v6h-6zM27 26h6v6h-6zM21 35.500h6v5h-6zM13 19h4v3h-4zM31 19h4v3h-4zM13 36h4v3h-4zM31 36h4v3h-4z' fill='white' stroke='none'/>",
        // A car
        ["power"] = "<path d='M27 4 11 27h11l-2 17 17-24H26z' fill='white'/>",
        ["torque"] = "<path d='M40 26A16 16 0 1 1 33.5 11M34 3v9h-9'/><circle cx='24' cy='25' r='4' fill='white'/>",
        ["weight"] = "<path d='M12 17h24l6 24H6z'/><circle cx='24' cy='11' r='5.5'/><path d='M18 30h12'/>",
        ["ratio"] = "<path d='M24 7v34M14 41h20M8 14h32M8 14 3 28h10zM40 14l-5 14h10z'/>",
        ["revs"] = "<path d='M9 38a19 19 0 1 1 30 0M24 27l9-11M10 27h3M24 10v3M35 27h3'/><circle cx='24' cy='27' r='3' fill='white'/>",
        ["turbo"] = "<circle cx='22' cy='26' r='15'/><circle cx='22' cy='26' r='4.5'/><path d='M22 11h21v10h-7M22 21.500c4-4 8-3 9.5 0M26 28c4 2 4 6 1 8.500M18 28c-4 2-7-1-7-4'/>",
        ["gearbox"] = "<path d='M11 9v30M24 9v30M37 9v15M11 24h26'/><circle cx='11' cy='8' r='3' fill='white'/><circle cx='24' cy='8' r='3' fill='white'/><circle cx='37' cy='8' r='3' fill='white'/><circle cx='11' cy='40' r='3' fill='white'/><circle cx='24' cy='40' r='3' fill='white'/>",
        // Settings
        ["helmet"] = "<path d='M7 32V24a17 17 0 0 1 34 0v3H25l-2 8h17c-1 4-4 6-8 6H15c-5 0-8-4-8-9zM25 27V18h15'/>",
        ["wrench"] = "<path d='M29 20 10 39a4 4 0 0 0 0 0 4.2 4.2 0 0 1-1-6L28 14a10 10 0 0 1 13-8l-6 6 1.5 5L42 18.500l5-6a10 10 0 0 1-14 11L14 42a4.2 4.2 0 0 1-5-3' transform='translate(-2 0)'/>",
        ["pad"] = "<path d='M14 13h20c6 0 9 6 10 15 .5 5-1 9-4.5 9-4 0-5-7-9.5-7H18c-4.5 0-5.5 7-9.5 7C5 37 3.5 33 4 28c1-9 4-15 10-15zM16 18v8M12 22h8'/><circle cx='31' cy='19.5' r='1.8' fill='white'/><circle cx='35' cy='24' r='1.8' fill='white'/>",
        ["picture"] = "<path d='M5 8h38v26H5zM17 42h14M24 34v8M10 29l9-11 7 8 4-4 8 7'/>",
        ["sound"] = "<path d='M6 18h8l11-9v30l-11-9H6zM32 17a10 10 0 0 1 0 14M37 11a18 18 0 0 1 0 26'/>",
        ["auto"] = "<circle cx='24' cy='24' r='17.5'/><path d='M16.5 33 24 14l7.5 19M19 27h10'/>",
        ["manual"] = "<circle cx='24' cy='24' r='17.5'/><path d='M15.5 32V16L24 27l8.5-11v16'/>",
        // Pace notes that are no bend
        ["note_crest"] = "<path d='M4 36c9 0 11-17 20-17s11 17 20 17M24 12V3M19 7l5-5 5 5'/>",
        ["note_jump"] = "<path d='M3 38c8 0 11-10 16-14M45 41H33M22 19c6-6 14-5 19 5M42.5 15.5 41.5 24.5 33 22'/>",
        ["note_bridge"] = "<path d='M3 20h42M7 20v20M41 20v20M14 40c0-13 20-13 20 0M7 12v8M24 12v8M41 12v8M7 12h34'/>",
        ["note_bumpy"] = "<path d='M3 32l5-9 6 9 5-13 6 15 5-11 5 8 4-9 6 10M3 41h42'/>",
        ["note_narrows"] = "<path d='M9 42c0-14 9-14 9-22V6M39 42c0-14-9-14-9-22V6'/>",
        ["note_gravel"] = "<path d='M12 41 18 8M36 41 30 8'/><circle cx='24' cy='13' r='1.6' fill='white'/><circle cx='21' cy='21' r='2' fill='white'/><circle cx='28' cy='24' r='1.800' fill='white'/><circle cx='22' cy='30' r='2.300' fill='white'/><circle cx='29' cy='34' r='2.300' fill='white'/><circle cx='19' cy='38' r='2' fill='white'/>",
        ["note_rock"] = "<path d='M3 40 8 27l9-3 5-11 10-3 7 12 6 5v13zM8 27l10 5 4-19M18 32l15-3 6-7M33 29l4 11'/>",
        ["note_asphalt"] = "<path d='M11 41 18 8h12l7 33zM24 12v5M24 22v6M24 33v7'/>",
        ["note_smooth"] = "<path d='M4 36h40M9 25l9 6 21-19'/>",
        ["note_ford"] = "<path d='M3 18c5-6 9-6 14 0s9 6 14 0 9-6 14 0M3 29c5-6 9-6 14 0s9 6 14 0 9-6 14 0M3 40c5-6 9-6 14 0s9 6 14 0 9-6 14 0'/>",
        ["note_gutter"] = "<path d='M3 21h12c3 0 3 13 9 13s6-13 9-13h12M24 6v17M18 17l6 7 6-7'/>",
        ["warn_brake"] = "<circle cx='24' cy='24' r='12.5'/><path d='M24 17v8.500M24 30.500v.6M8.500 11a20 20 0 0 0 0 26M39.500 11a20 20 0 0 1 0 26'/>",
        ["warn_watch"] = "<path d='M3 24c10-15 32-15 42 0-10 15-32 15-42 0z'/><circle cx='24' cy='24' r='6.500' fill='white'/>",
        ["note_flat"] = "<path d='M10 25 24 11l14 14M10 40l14-14 14 14'/>",
        ["lamp_off"] = "<path d='M27 10h4a14 14 0 0 1 0 28h-4c-3-9-3-19 0-28z'/>",
        ["lamp_dipped"] = "<path d='M27 10h4a14 14 0 0 1 0 28h-4c-3-9-3-19 0-28z'/><path d='M19 12 6 17M17.5 20 4.500 25M17.5 28 4.500 33M19 36 6 41'/>",
        ["lamp_full"] = "<path d='M27 10h4a14 14 0 0 1 0 28h-4c-3-9-3-19 0-28z'/><path d='M19 12H6M17.5 20h-13M17.5 28h-13M19 36H6'/>",
        // Solid, unlike the others: the shape the player chose. The gaps are wide enough to survive at its small size.
        ["handbrake"] = "<g transform='translate(-6 1.1) scale(.0568)' fill='white' stroke='none'><path d='M138 683C141 655 155 631 176 616L408 451 472 470C502 480 520 505 520 535V683z'/><path d='M436 438 607 313 643 362 505 462C497 455 488 453 480 451z'/><path d='M613 288 826 132C836 125 848 127 855 135L887 178C893 188 891 200 882 207L669 364z'/><path d='M869 126 881 118C888 113 897 114 902 121L915 139C920 146 919 156 912 161L900 170z'/></g>",
        ["check"] = "<path d='M9 25l10 10 20-22'/>",
        ["clutch"] = "<path d='M18 5v13M13 18h10l3 22H10z'/><path d='M34 14v20M28.5 28.5 34 34l5.5-5.5'/>",
        ["help"] = "<path d='M24 5 7 11v12c0 11 7 17 17 21 10-4 17-10 17-21V11zM16 24l6 6 11-12'/>",
        ["abs"] = "<circle cx='24' cy='24' r='12'/><path d='M8 10a21 21 0 0 0 0 28M40 10a21 21 0 0 1 0 28M24 17v8M24 30v.5'/>",
        ["traction"] = "<path d='M13 8h22l3 12v14H10V20zM10 20h28M15 27h3M30 27h3M12 38c-2 3 3 4 1 7M34 38c-2 3 3 4 1 7'/>",
        ["stability"] = "<path d='M17 5h14l2 8v10H15V13zM15 13h18M14 28c-5 5 6 8 1 15M31 28c-5 5 6 8 1 15'/>",
        ["balance"] = "<path d='M24 12 14 36h20zM5 12h38'/><circle cx='9' cy='12' r='4' fill='white'/><circle cx='39' cy='12' r='4' fill='white'/>",
        ["force"] = "<circle cx='24' cy='26' r='12'/><path d='M12 9A21 21 0 0 0 4 20M4 11v9h9M36 9a21 21 0 0 1 8 11M44 11v9h-9'/><circle cx='24' cy='26' r='3' fill='white'/>",
        ["crowd"] = "<circle cx='24' cy='14' r='6'/><path d='M13 40V31c0-5 4-8 11-8s11 3 11 8v9'/><circle cx='9' cy='19' r='4'/><path d='M4 38v-6c0-3 1-5 4-6M44 38v-6c0-3-1-5-4-6'/><circle cx='39' cy='19' r='4'/>",
        ["fog"] = "<path d='M5 14h26M37 14h6M5 24h8M19 24h24M5 34h20M31 34h12'/>",
        ["grid"] = "<path d='M7 7h34v34H7zM7 18.300h34M7 29.700h34M18.3 7v34M29.7 7v34'/>",
        ["voice"] = "<path d='M8 26v-3a16 16 0 0 1 32 0v3M8 25h6v11H8zM34 25h6v11h-6zM37 36c0 5-5 6-10 6'/><circle cx='25' cy='42' r='2.5' fill='white'/>",
        ["note"] = "<path d='M9 6h30v36H9zM19 34V24c0-5 10-2 10-8M25 18l4-5 4 5'/>",
        ["flame"] = "<path d='M24 4c3 9 13 13 13 25a13 13 0 0 1-26 0c0-6 3-9 6-13 1 4 3 6 5 6 1-6-1-12 2-18z'/>",
        ["pin"] = "<path d='M24 44C14 31 10 25 10 18a14 14 0 0 1 28 0c0 7-4 13-14 26z'/><circle cx='24' cy='18' r='5'/>",
        ["calendar"] = "<path d='M7 11h34v30H7zM7 20h34M15 6v9M33 6v9'/>",
    };
    public static IEnumerable<string> Names => Shapes.Keys;

    static readonly Dictionary<(string, int), Texture2D> _made = [];

    /// <summary>Draws an icon around a point. Size is its edge in layout units.</summary>
    public static void Draw(CanvasItem c, string name, Vector2 centre, float size, Color colour)
    {
        // Sizes that are only passed through while something grows share a picture.
        int px = Math.Clamp(Mathf.CeilToInt(size * Picture.Sharp / 4) * 4, 8, 512);
        if (!_made.TryGetValue((name, px), out var t))
        {
            var image = new Image(); image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='48' height='48' viewBox='0 0 48 48'><g fill='none' stroke='white' stroke-width='3.3' stroke-linecap='round' stroke-linejoin='round'>{Shapes[name]}</g></svg>", px / 48f);
            _made[(name, px)] = t = ImageTexture.CreateFromImage(image);
        }
        c.DrawTextureRect(t, new Rect2(centre - Vector2.One * size / 2, Vector2.One * size), false, colour);
    }
}
