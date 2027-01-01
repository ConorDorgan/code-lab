using System;

namespace FootRace
{
    public enum WireProblem { NoRoom, Taken, Unreachable, Lost }

    /// <summary>
    /// Carries bytes between the host and everyone else. PurrWire is the real one and the tests have a pretend one.
    /// Everything is told from Step, never from another thread.
    /// </summary>
    public interface IWire
    {
        /// <summary>The room is open, or this computer is in it.</summary>
        event Action Opened;
        /// <summary>It didn't open, or it closed by itself. Not told after Close.</summary>
        event Action<WireProblem> Failed;
        /// <summary>Host only.</summary>
        event Action<int> Came, Went;
        /// <summary>Who it's from (always 0 for a joiner, who only hears the host) and what they sent.</summary>
        event Action<int, byte[]> Got;

        void Host(string room);
        void Join(string room);
        /// <summary>A joiner can only send to the host, as 0. canBeLost is for things that are out of date by the time they could be sent again.</summary>
        void Send(int to, byte[] bytes, bool canBeLost);
        /// <summary>Host only.</summary>
        void Kick(int peer);
        void Close();
        /// <summary>Call at the start of every frame: tells what has come.</summary>
        void Step();
        /// <summary>Call at the end of every frame: whatever was sent goes now, rather than waiting for the next one.</summary>
        void Flush();
    }
}
