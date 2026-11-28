namespace IslandGame
{
    // Camera spike (2026-11-24): which shot the hero position asks for, with a manual override (editor keys, captures).
    public sealed class TutorialCameraShotTrack
    {
        readonly TutorialShotTrigger[] triggers;
        readonly int shotCount;

        public TutorialCameraShotTrack(TutorialShotTrigger[] sectionTriggers, int shots)
        {
            triggers = sectionTriggers ?? new TutorialShotTrigger[0];
            shotCount = shots;
        }

        // -1 = follow the triggers.
        public int Manual { get; private set; } = -1;

        public void SetManual(int shot)
        {
            Manual = shot >= 0 && shot < shotCount ? shot : -1;
        }

        // The trigger with the largest x not past the hero wins (the list need not be sorted).
        // Before the first trigger: the first trigger's shot. No trigger: shot 0.
        public int ShotAt(float heroX)
        {
            if (Manual >= 0)
            {
                return Manual;
            }

            int best = -1;
            int first = -1;
            for (int i = 0; i < triggers.Length; i++)
            {
                if (first < 0 || triggers[i].x < triggers[first].x)
                {
                    first = i;
                }

                if (triggers[i].x <= heroX && (best < 0 || triggers[i].x >= triggers[best].x))
                {
                    best = i;
                }
            }

            int index = best >= 0 ? best : first;
            int shot = index >= 0 ? triggers[index].shot : 0;
            return shot >= 0 && shot < shotCount ? shot : 0;
        }
    }
}
