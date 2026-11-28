namespace IslandGame
{
    // Camera shot tuner, "mobs from behind" (the kernel is not changed and has no spawn command): after a zone-1 restart
    // the kernel's first wave always comes from ahead (start-of-zone bounds rule). The tuner runs the hero forward through
    // that wave (an evade passes a mob that blocks the way) until every mob of it is behind; they then chase the hero from
    // behind. Pure state: the caller feeds hero x and the wave's front-most mob x each frame and sends the move / evade.
    // The caller turns AUTO off for the run (AUTO would fight the wave instead of passing it). Lost = the wave died first.
    public sealed class BehindWaveRunner
    {
        public enum Phase
        {
            Idle,
            WaitWave,
            Run,
            Passed,
            Lost,
            GaveUp,
        }

        public struct Output
        {
            public float move;   // kernel x input, +1 = forward along the path
            public bool evade;   // send one forward evade this frame
        }

        readonly CameraShotTuneLimits limits;
        float age;
        float stall;
        float lastX;
        float evadeReady;

        public BehindWaveRunner(CameraShotTuneLimits tuneLimits)
        {
            limits = tuneLimits;
        }

        public Phase State { get; private set; } = Phase.Idle;
        public bool Running => State == Phase.WaitWave || State == Phase.Run;

        public void Begin()
        {
            State = Phase.WaitWave;
            age = stall = evadeReady = 0;
            lastX = float.NaN;
        }

        public void Stop()
        {
            State = Phase.Idle;
        }

        // heroX and waveFrontX in metres; waveSeen = the wave has at least one living mob.
        public Output Step(float dt, float heroX, bool waveSeen, float waveFrontX)
        {
            var output = default(Output);
            if (!Running)
            {
                return output;
            }

            age += dt;
            if (age > limits.runPastSeconds)
            {
                State = Phase.GaveUp;
                return output;
            }

            if (State == Phase.WaitWave)
            {
                if (!waveSeen)
                {
                    return output;
                }

                State = Phase.Run;
                lastX = heroX;
            }

            if (!waveSeen)
            {
                State = Phase.Lost;
                return output;
            }

            if (waveFrontX < heroX - limits.passMargin)
            {
                State = Phase.Passed;
                return output;
            }

            output.move = 1;
            stall = heroX - lastX > .02f ? 0 : stall + dt;
            lastX = heroX;
            evadeReady -= dt;
            if (stall >= limits.stallSeconds && evadeReady <= 0)
            {
                output.evade = true;
                evadeReady = limits.evadeCooldown;
                stall = 0;
            }

            return output;
        }
    }
}
