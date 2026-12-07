namespace IslandGame {
    // The cut shapes the kernel names in motion.shape (the chapter field uses "wide", D). One row per mode: the debug-line readout
    // reads its letter here. The A-D comparison buttons and the kernel hitboxReview override were removed 2026-12-07 (D decided).
    public static class ChapterHitboxModes {
        public const string Line = "line", Sector = "sector", LongSector = "long-sector", Wide = "wide";

        struct Row {
            public readonly string Mode, Letter;
            public Row(string mode, string letter) { Mode = mode; Letter = letter; }
        }

        static readonly Row[] Rows = {
            new Row(Line, "A"),
            new Row(Sector, "B"),
            new Row(LongSector, "C"),
            new Row(Wide, "D"),
        };

        static int Find(string mode) {
            for (int i = 0; i < Rows.Length; i++) if (Rows[i].Mode == mode) return i;
            return -1;
        }

        public static string Letter(string mode) { int i = Find(mode); return i < 0 ? "?" : Rows[i].Letter; }
    }
}
