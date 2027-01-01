using Shadowrun.Core;
using Shadowrun.Core.World;

namespace Shadowrun.Tests;

internal static class PortraitWaits
{
    private const int Limit = 200;

    /// <summary>Lets the portraits of a talk or a status sheet finish opening or closing.</summary>
    public static void WaitForPortraits(this GameSession session)
    {
        var idle = new SessionInput(WalkInput.None, PointerInput.None, false, false, 0);
        for (int frame = 0; PortraitsMove(session); frame++)
        {
            Assert.InRange(frame, 0, Limit);
            session.Tick(idle);
        }
    }

    private static bool PortraitsMove(GameSession session) =>
        session.Conversation is { Portraits.Opened: false } || session.StatusView is { Portrait.Opened: false };
}
