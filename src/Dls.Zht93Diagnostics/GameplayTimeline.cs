// [DEV DIAGNOSTIC] Reproducible ZHT93 keyboard input. The circuit is read-only.
internal static class GameplayTimeline
{
    internal static ulong MaskAt(int frame)
    {
        if (frame < 64) return 0;
        if (frame < 128) return Key('R');
        if (frame < 192) return 0;
        if (frame < 256) return Key('C');
        if (frame < 4096) return 0;

        // Short alternating player holds exercise both paddle directions and
        // resume play after a score, without touching clock or reset again.
        int phase = (frame - 4096) % 12288;
        if (phase < 1000) return Key('W') | Key('K');
        if (phase < 3072) return 0;
        if (phase < 4072) return Key('S') | Key('I');
        if (phase < 6144) return 0;
        if (phase < 7144) return Key('I');
        if (phase < 9216) return 0;
        return phase < 10216 ? Key('K') : 0;
    }

    private static ulong Key(char name) => 1UL << (name - 'A');
}
