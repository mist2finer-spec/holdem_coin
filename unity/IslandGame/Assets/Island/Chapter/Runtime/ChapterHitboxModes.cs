namespace IslandGame {
    // The cut shapes the kernel names in motion.shape / motion.review (and hitboxReview). One row per mode: every display reads
    // this table instead of comparing the mode strings itself. A mode the table does not know is not selectable and keeps the game slash.
    public static class ChapterHitboxModes {
        public const string Line = "line", Sector = "sector", LongSector = "long-sector", Wide = "wide";

        struct Row {
            public readonly string Mode, Letter;
            public readonly bool HidesGameSlash;
            public Row(string mode, string letter, bool hidesGameSlash) { Mode = mode; Letter = letter; HidesGameSlash = hidesGameSlash; }
        }

        // B / C draw their kernel-sized pink edge (ChapterHitboxDisplay) in place of the game slash (IaiBladeVfx); A and D keep it.
        static readonly Row[] Rows = {
            new Row(Line, "A", false),
            new Row(Sector, "B", true),
            new Row(LongSector, "C", true),
            new Row(Wide, "D", false),
        };

        static int Find(string mode) {
            for (int i = 0; i < Rows.Length; i++) if (Rows[i].Mode == mode) return i;
            return -1;
        }

        public static bool IsValid(string mode) => Find(mode) >= 0;
        public static string Letter(string mode) { int i = Find(mode); return i < 0 ? "?" : Rows[i].Letter; }
        public static bool HidesGameSlash(string mode) { int i = Find(mode); return i >= 0 && Rows[i].HidesGameSlash; }
    }
}
