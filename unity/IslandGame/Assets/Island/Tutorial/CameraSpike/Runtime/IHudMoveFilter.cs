using UnityEngine;

namespace IslandGame
{
    // Camera spike (2026-11-24): turns the HUD pad before IslandApp sends it to the kernel.
    // Only a scene component registers one (IslandApp.SetMoveFilter); without it the HUD input is unchanged.
    public interface IHudMoveFilter
    {
        // pad: screen pad (x right, y up), length = stick strength. Returns the kernel move (x along the path, y unused).
        Vector2 FilterMove(Vector2 pad);

        // screenDirection: -1/+1 from an evade key or the roll button. currentMove: the move the kernel got last.
        // Returns -1/+1 along the path, or 0 to let the kernel use the hero's facing.
        int FilterEvade(int screenDirection, float currentMove);
    }
}
