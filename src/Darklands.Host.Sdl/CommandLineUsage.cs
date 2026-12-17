namespace Darklands.Host.Sdl;

/// <summary>
/// The program's command line as the player reads it (--help) and the check of what is left once the known options are taken:
/// a leftover word that starts with '-' is an unknown option (or an option without its value), never the game folder.
/// </summary>
internal static class CommandLineUsage
{
    public const string Text = """
        Usage: Walpurgis [game folder] [options] [-- <the game's DOS command line: -Q, -O, -A<letter>>]
          --settings <file>          the settings file (else next to the program, else %APPDATA%\Walpurgis)
          --write-settings <file>    write a commented settings file there and stop
          --setup | --no-launcher    always show the launcher | never (or hold Shift as the program starts)
          --sound <card>             adlib, sb, sbpro2, mt32, cm32l, speaker or none
          --mt32-roms <folder>       the MT-32 / CM-32L ROM files (default: MT32_ROMS next to the program)
          --no-audio                 no sound at all
          --audio-pack <folder>      replace the music and sounds (docs/PACKS.md)
          --language-pack <folder>   a translation pack (docs/LOCALISATION.md)
          --font-pack <folder>       a font pack: the game's text in its fonts, at the window's resolution (the "HD fonts" pack)
          --start-at card:<$FILE#n> | screen:<name>    (with --language-pack) a translation test: start at that card text or screen
                                            on a Quick Start party; saves go to the pack's .workshop\saves
          --scenario <file>          a scenario of the Workshop's Cards page: a Quick Start party at a card, the world set as the
                                            file says (darklands-scenario/1), a preview
          --translator-template <folder>    write the translator's template of your game there, then stop
          --check-language-pack <folder>    list what is wrong with a translation pack, then stop
          --pseudo-language-pack <folder>   write the pseudo-locale pack (longer texts) there and list what does not fit, then stop
          --edition-pack <folder> --from-edition <game folder> [--edition-language de] [--edition-variables <file.ftl>]
                                            write a pack of another edition's card texts there (yours, not to share) and check it
          --text-boxes <file or folder>     the texts' boxes for the two above (docs/LOCALISATION.md)
          --make-font-pack <folder> [--scripts latin,greek,cyrillic]
                                            write pixel fonts in the game's style with those letters there (from your FONTS.FNT)
          --strip-text-boxes <file>         (developers) write the boxes of --text-boxes without the game's words, then stop
          --soundfont <file>         the SoundFont for the pack's .mid music (default: the first .sf2 in SOUNDFONT next to the program)
          --hd-pack <folder>         replace the pictures
          --mod <folder or name>     play a mod; once per mod (docs/MODS.md)
          --no-mods                  play without mods, whatever the settings file lists
          --check-mod <folder, name or zip>   check a mod as the game reads it (once per mod: checked together, in that
                                            order), then stop; --json for the form tools read (docs/MODS.md)
          --scale <N> | --resolution <WxH>    the window's size
          --fullscreen               full screen
          --clean-drawing            the cleaner drawing of 0.9.5
          --filter <name>            how the picture is drawn: sharp (default), even, soft, softcrt, hq, crt, crtplus
          --mod-pictures <how>       a mod's own card pictures: full (default, as large as made) or matched (320x200)
          --no-natural-terrain       a picture pack's taller terrain pictures not used (its standard ones are)
          --no-smooth-travel         a picture pack's traveller atlas not used (the eight original frames, original order)
          --no-traveller-shadow      no shadow under a picture pack's traveller
          --terrain-layering | --no-terrain-layering   a picture pack's foreground masks put the traveller behind
                                     trees, ridges and roofs | not (the default)
          --no-banner | --no-intro   skip the start-up screen | the opening animation
          --saves <folder>           where the saved games go
          --screenshots <folder>     where the screenshots go
          --text-font <file>         the text screen's 8x16 font
          --sdl <file>               the SDL3 library to use
          --no-console               no developer console (F11)
          --dev                      developer mode, for making mods: F9 names what is under the pointer; the
                                     console's rule and reload (dev.mode)
          --no-mouse-wheel           with the Comfort interface, the mouse wheel does not give up / down in the menus and lists
          --no-card-menu-keys        with the Comfort interface, card menus take up / down only over a line (as the original)
          --interface <mode>         the Interface switch: comfort (default: the comfort features) or classic (the original's)
          --rules <preset>           the rules of new games: fixed (default: the gameplay bugs fixed) or original
          --log-window               a window with the program's messages (Windows; they always go to the log)
          --sound-test               check the sound without the game, then stop
          --version | --help         the version | this text
        """;

    /// <summary>The first leftover argument that looks like an option, or null when there is none.</summary>
    public static string? Unknown(IEnumerable<string> leftover) =>
        leftover.FirstOrDefault(a => a.StartsWith('-'));
}
