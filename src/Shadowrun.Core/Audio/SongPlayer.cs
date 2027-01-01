namespace Shadowrun.Core.Audio;

/// <summary>
/// Walks a song's tracks one step at a time. A track that reaches the end of its list stays silent;
/// the song ends when every track has. The marker counts 96-step groups since a track last began a pattern.
/// </summary>
public sealed class SongPlayer
{
    public const int MarkerSteps = 96;

    private readonly TrackCursor[] _tracks = new TrackCursor[8];
    private Song? _song;
    private int _markerSteps;

    public int Marker { get; private set; }

    public bool Playing => _song is not null && _tracks.Any(track => track.Active);

    public void Start(Song song)
    {
        _song = song;
        _markerSteps = 0;
        Marker = 0;
        Array.Fill(_tracks, new TrackCursor { Active = true, Wait = 1 });
    }

    public void Stop() => _song = null;

    public void Step(Action<int, SongEvent>? play = null)
    {
        if (_song is null)
        {
            return;
        }

        for (int track = 0; track < _tracks.Length; track++)
        {
            Advance(_song, track, play);
        }

        if (++_markerSteps == MarkerSteps)
        {
            _markerSteps = 0;
            Marker++;
        }
    }

    private void Advance(Song song, int track, Action<int, SongEvent>? play)
    {
        ref TrackCursor cursor = ref _tracks[track];
        if (!cursor.Active || --cursor.Wait > 0)
        {
            return;
        }

        IReadOnlyList<int> list = song.Tracks[track];
        while (true)
        {
            if (!cursor.InPattern)
            {
                if (cursor.Pattern >= list.Count)
                {
                    cursor.Active = false;
                    return;
                }

                cursor.InPattern = true;
                cursor.Event = 0;
                Marker = 0;
            }

            IReadOnlyList<SongEvent> events = song.Patterns[list[cursor.Pattern]];
            if (cursor.Event >= events.Count)
            {
                cursor.InPattern = false;
                cursor.Pattern++;
                continue;
            }

            SongEvent next = events[cursor.Event++];
            if (next.Kind == SongEventKind.Wait)
            {
                cursor.Wait = next.A + 1;
                return;
            }

            play?.Invoke(track, next);
        }
    }

    private struct TrackCursor
    {
        public bool Active;
        public bool InPattern;
        public int Pattern;
        public int Event;
        public int Wait;
    }
}
