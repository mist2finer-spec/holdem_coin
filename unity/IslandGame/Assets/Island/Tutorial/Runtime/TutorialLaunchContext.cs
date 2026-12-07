using UnityEngine;

namespace IslandGame
{
    // Tells a development automation launch apart from a player launch. A validation probe starts a debug build with
    // its own Android intent extra and expects the game scene, so a debug build launched with one of those keys
    // (TutorialProbeLaunch) skips the tutorial redirect. No probe is left after the 2026-12-07 cleanup (empty key list).
    // Release builds always follow the flag.
    public static class TutorialLaunchContext
    {
        public static bool IsAutomationLaunch()
        {
            if (!Debug.isDebugBuild || Application.isEditor)
            {
                return false;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                {
                    return TutorialProbeLaunch.IsProbeLaunch(key => intent.Call<string>("getStringExtra", key));
                }
            }
            catch (System.Exception)
            {
                return false;
            }
#else
            return false;
#endif
        }
    }
}
