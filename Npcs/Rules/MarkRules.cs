using System;

namespace PeonsPeasants.Npcs
{
    // THE MARK A TOWNSPERSON CARRIES: the rules, with no Unity in them (the off-game harness compiles this file as it is).
    //
    // Another mod says, per townsperson and for the player whose game asks, one of four things (PeonsNpcs.MarkerFor and AddMarkSource): nothing, an
    // offer, something ready to hand in, something in progress. Peons & Peasants marks the person for the last three and knows nothing else about why.
    // THE PERSON IS MARKED, NOT THE AIR (the owner, 2026-12-13): a ring on the ground at their feet, in the mark's colour and with its symbol.
    // Nothing floats over a head.
    // Everything here is decided on each client for itself: a mark is never sent, never saved, and changes nothing in the world.
    internal static class MarkRules
    {
        internal const int None = 0, Offer = 1, Ready = 2, InProgress = 3;

        /// <summary>The marks that are drawn (1 to 3); 0 draws nothing.</summary>
        internal const int Kinds = 3;

        /// <summary>How often the people in range are asked again, in seconds. PeonsNpcs.MarkersChanged() asks at once.</summary>
        internal const float PollSeconds = 0.5f;

        /// <summary>A source that has thrown this many times is asked no more.</summary>
        internal const int FaultLimit = 5;

        /// <summary>A mark that is showing stays until its person is this much farther than the setting, so it does not flicker at the edge.</summary>
        internal const float Hysteresis = 2f;

        /// <summary>The ring's outer radius at size 1, in metres: it lies round the feet of a 1.8 m body with room to spare.</summary>
        internal const float RingRadius = 0.60f;

        /// <summary>How far the ring is lifted off the ground it lies on, in metres, so the two never fight for the same depth.</summary>
        internal const float Lift = 0.04f;

        /// <summary>How fast the ring turns about the person, in degrees a second: one turn in 36 seconds.</summary>
        internal const float TurnDegreesPerSecond = 10f;

        /// <summary>A slope steeper than this (degrees from level) is not followed: the ring lies level there instead of standing on edge.</summary>
        internal const float MaxTiltDegrees = 35f;

        /// <summary>The twirl (the rune mark's ribbons) is given to this many marked people at most, the nearest to the player.</summary>
        internal const int TwirlCap = 8;

        /// <summary>Within this distance (metres) the twirl runs both its heads; beyond it, one.</summary>
        internal const float TwirlNear = 15f;

        /// <summary>How much brighter the rune mark's added light is at noon than at night (1 = the same all day). Added light is a fixed
        /// amount laid over the scene, and the scene is many times brighter by day: in the game's first frames (2026-12-13) the value that
        /// was crisp by night was thin in the sun, and the value that read well in the sun bled into the game's bloom by night, in every
        /// layer by about the same ratio.</summary>
        internal const float DayBoost = 1.4f;

        /// <summary>How much of the day's light there is at this fraction of the day (0 midnight, 0.5 noon): 0 by night, 1 at noon, the
        /// game's own curve for its sun (EnvMan: sqrt(1 - |f - 0.5| / 0.25), 0 outside 0.25 to 0.75).</summary>
        internal static float Daylight(float dayFraction)
        {
            double d = 1.0 - Math.Abs(dayFraction - 0.5) / 0.25;
            return d <= 0.0 ? 0f : d >= 1.0 ? 1f : (float)Math.Sqrt(d);
        }

        /// <summary>What the rune mark's tints are multiplied by at this fraction of the day: 1 by night, DayBoost at noon.</summary>
        internal static float LightGain(float dayFraction) => 1f + (DayBoost - 1f) * Daylight(dayFraction);

        /// <summary>
        /// How many of the twirl's heads run for a marked person: none when they are farther than the cap's last place, or when the cap is
        /// already full (two people at the very same distance); two near the player, one beyond TwirlNear. Everyone keeps the ring.
        /// </summary>
        /// <summary>
        /// The first <paramref name="count"/> values of <paramref name="a"/>, smallest first, in place, allocating nothing (an insertion sort).
        /// It replaced Array.Sort(a, 0, count) in NpcMarks.Twirls (2026-12-13): the .NET sort Unity's Mono runs made a new Comparison delegate
        /// at every call, and phase M measured about 86 bytes at every asking. The buffer holds the marked people's squared distances: a few
        /// dozen at most, twice a second. TIES: the values are bare distances, not people, so two equal ones are indistinguishable and their
        /// order cannot matter; only the cap's value (the TwirlCap-th smallest) is read from it. Who of two people at the same distance gets
        /// the twirl is decided after the sort, by the order of the shown list (the order they were first marked), which the sort does not
        /// touch: the lit eight do not swap between askings.
        /// </summary>
        internal static void SortAscending(float[] a, int count)
        {
            for (int i = 1; i < count; i++)
            {
                float v = a[i];
                int j = i - 1;
                while (j >= 0 && a[j] > v) { a[j + 1] = a[j]; j--; }
                a[j + 1] = v;
            }
        }

        internal static int TwirlHeads(float sqrDistance, float capSqrDistance, int alreadyTwirling)
        {
            if (alreadyTwirling >= TwirlCap || sqrDistance > capSqrDistance) return 0;
            return sqrDistance <= TwirlNear * TwirlNear ? 2 : 1;
        }

        /// <summary>Any answer that is not one of the three marks draws nothing (the contract since 0.1.0: 0 none, 1 offer, 2 ready, 3 in progress).</summary>
        internal static int Clean(int answer) => answer >= Offer && answer <= InProgress ? answer : None;

        // ready to hand in beats an offer, an offer beats in progress: come here now, then something new, then something already known
        private static int Rank(int kind) => kind == Ready ? 3 : kind == Offer ? 2 : kind == InProgress ? 1 : 0;

        /// <summary>Of two sources' answers for one person, the one that is drawn.</summary>
        internal static int Stronger(int a, int b) => Rank(b) > Rank(a) ? b : a;

        /// <summary>Whether a person this far away (squared metres) is asked and drawn, given the setting and whether their mark shows now.</summary>
        internal static bool InRange(float sqrDistance, float range, bool shownNow)
        {
            if (range <= 0f) return false;
            float r = shownNow ? range + Hysteresis : range;
            return sqrDistance <= r * r;
        }

        /// <summary>The ring's scale with the player's size setting. It is a thing on the ground: it does not grow with the distance.</summary>
        internal static float Scale(float size) => size < 0.1f ? 0.1f : size;

        /// <summary>The ring's turn at a time, in degrees (0 to 360); each person starts somewhere else in it (phase 0 to 1).</summary>
        internal static float Turn(float time, float phase)
        {
            double d = (time * (double)TurnDegreesPerSecond + phase * 360.0) % 360.0;
            return (float)(d < 0 ? d + 360.0 : d);
        }

        /// <summary>Whether the ring leans with ground that slopes this much (the cosine of the slope: 1 level, 0 a wall).</summary>
        internal static bool Follows(float upDotNormal) => upDotNormal >= (float)Math.Cos(MaxTiltDegrees * Math.PI / 180.0) && upDotNormal < 0.9999f;

        /// <summary>A person's place in the turn, from their id: the same on every frame, different between neighbours.</summary>
        internal static float Phase(string id)
        {
            uint h = 2166136261;
            if (id != null) foreach (char c in id) { h ^= c; h *= 16777619; }
            return (h & 1023) / 1024f;
        }
    }

    /// <summary>What asking a source came to.</summary>
    internal enum MarkAsk
    {
        Answered,
        /// <summary>It threw for the first time: say so once.</summary>
        FirstFault,
        /// <summary>It threw again: nothing is said.</summary>
        Fault,
        /// <summary>It threw for the last time and is asked no more: say so once.</summary>
        Dropped,
        /// <summary>It was dropped earlier and was not asked.</summary>
        Silent
    }

    /// <summary>
    /// One mod's answers, guarded: a delegate that throws never breaks the townsperson or the frame. The first fault is reported, the ones after it are
    /// counted, and at <see cref="MarkRules.FaultLimit"/> the source is dropped for good (a mod that sets a new delegate starts again from nothing).
    /// </summary>
    internal sealed class MarkSource
    {
        internal readonly Func<string, int> Ask;
        internal int Faults { get; private set; }
        internal bool Dropped { get; private set; }
        internal Exception LastFault { get; private set; }

        internal MarkSource(Func<string, int> ask) { Ask = ask; }

        /// <summary>The source's mark for a person (0 to 3, never anything else), and how the asking went.</summary>
        internal MarkAsk Answer(string id, out int kind)
        {
            kind = MarkRules.None;
            if (Dropped || Ask == null) return MarkAsk.Silent;
            try
            {
                kind = MarkRules.Clean(Ask(id));
                return MarkAsk.Answered;
            }
            catch (Exception e)
            {
                LastFault = e;
                Faults++;
                if (Faults >= MarkRules.FaultLimit) { Dropped = true; return MarkAsk.Dropped; }
                return Faults == 1 ? MarkAsk.FirstFault : MarkAsk.Fault;
            }
        }
    }
}
