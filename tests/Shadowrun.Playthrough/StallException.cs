namespace Shadowrun.Playthrough;

/// <summary>The player cannot carry out a command: no way there, nothing to point at, or Jake is dead.</summary>
internal sealed class StallException(string message) : Exception(message);
