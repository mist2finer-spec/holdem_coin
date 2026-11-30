using UnityEngine;

namespace IslandGame
{
    // Hides the combat controls of the existing battle HUD (IslandBattleHud) for a tutorial stage:
    // attack (button and screen tap), the six skill slots, AUTO and the two potions.
    // Movement pad, jump, slide and evade stay. The kernel refuses the hidden inputs anyway (rpg-tutorial-stage.ts),
    // so this is presentation only; the HUD class itself is not changed.
    public static class TutorialHudFilter
    {
        static readonly string[] CombatControls =
        {
            "AttackSurface",
            "Attack",
            "Skill0",
            "Skill1",
            "Skill2",
            "Skill3",
            "Skill4",
            "Skill5",
            "Auto",
            "HealthPotion",
            "ManaPotion",
            "FlaskBelt", // portrait HUD v5 flasks (IslandHudV5)
        };

        // Ways out of the tutorial scene (maintenance/tutorial-skip-20261125): the lobby button and the menu toggle (its popup has
        // dungeon -> lobby, tavern -> poker and the boss trials). The skip button (TutorialSkipControl) takes their place.
        // The HUD only sets these active when it builds them, so hiding once is enough.
        static readonly string[] SceneExits =
        {
            "Lobby",
            "MenuToggle",
        };

        public static int HideCombatControls(Component hudOwner)
        {
            return Hide(hudOwner, CombatControls);
        }

        public static int HideSceneExits(Component hudOwner)
        {
            return Hide(hudOwner, SceneExits);
        }

        static int Hide(Component hudOwner, string[] names)
        {
            var hud = hudOwner ? hudOwner.GetComponent<IslandBattleHud>() : null;
            if (!hud)
            {
                return 0;
            }

            int hidden = 0;
            foreach (var child in hud.GetComponentsInChildren<Transform>(true))
            {
                if (System.Array.IndexOf(names, child.name) < 0)
                {
                    continue;
                }

                child.gameObject.SetActive(false);
                hidden++;
            }

            return hidden;
        }
    }
}
