namespace IslandGame
{
    // Zone combat camera spike (2026-11-25): living mobs per wave (kernel `pack`) in one frame, with the side the wave
    // was spawned on (kernel `spawnSide`, +1 ahead in +x). Fixed arrays: filled every frame without allocation.
    // A zone has 30 mobs in packs of 6 (packs 0-4); packs past Capacity - 1 share the last slot.
    public sealed class ZoneWaveSnapshot
    {
        public const int Capacity = 8;

        readonly int[] living = new int[Capacity];
        readonly int[] side = new int[Capacity];

        public void Clear()
        {
            for (int i = 0; i < Capacity; i++)
            {
                living[i] = 0;
                side[i] = 0;
            }
        }

        public void AddLiving(int pack, int spawnSide)
        {
            int slot = Slot(pack);
            if (slot < 0)
            {
                return;
            }

            living[slot]++;
            if (side[slot] == 0)
            {
                side[slot] = spawnSide < 0 ? -1 : 1;
            }
        }

        // The oldest wave with a living mob, or -1.
        public int LeadPack
        {
            get
            {
                for (int i = 0; i < Capacity; i++)
                {
                    if (living[i] > 0)
                    {
                        return i;
                    }
                }

                return -1;
            }
        }

        public bool Alive(int pack)
        {
            int slot = Slot(pack);
            return slot >= 0 && living[slot] > 0;
        }

        public int LivingIn(int pack)
        {
            int slot = Slot(pack);
            return slot >= 0 ? living[slot] : 0;
        }

        public int SideOf(int pack)
        {
            int slot = Slot(pack);
            return slot >= 0 ? side[slot] : 0;
        }

        static int Slot(int pack)
        {
            if (pack < 0)
            {
                return -1;
            }

            return pack < Capacity ? pack : Capacity - 1;
        }
    }
}
