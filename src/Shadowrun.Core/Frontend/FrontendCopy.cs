namespace Shadowrun.Core.Frontend;

public sealed record FrontendCopy(
    IReadOnlyList<string> IntroLines,
    string Copyright,
    string StartNewGame,
    string StartSavedGame,
    string Options,
    string ResumeGame1,
    string ResumeGame2,
    string Exit,
    string Stereophonic,
    string Monophonic,
    string ControlTypeA,
    string ControlTypeB,
    string OptionsExit,
    string MusicFull,
    string MusicEvent,
    string MusicOff);
