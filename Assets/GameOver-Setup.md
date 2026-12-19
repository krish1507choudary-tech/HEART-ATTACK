# Game Over panel

Open Main Scene and expand Canvas > Game Over Panel. All artwork, labels, buttons, heart halves and stars are saved scene objects and can be edited in the Hierarchy.

Select Game Over Panel and use Show Game Over Layout in its GameOverPresentation Inspector to preview the layout outside Play Mode; hide it again when finished. The health system also hides it when a run starts.

The last life triggers the existing hit/game-over sound, then shows the results and pauses gameplay. The panel uses unscaled time for its bounce, split-heart reveal, star burst, score count-up, button feedback and transition. Existing gameplay music is lowered while viewing results.

Results show the final score, saved best score and survival time. A new personal best gets a pulsing badge and an existing sound cue. The best score is stored locally in PlayerPrefs under HeartAttack.HighScore.

Retry: R, or Enter while Retry is selected. Main Menu: Escape, or select Menu using arrow keys and press Enter. Existing pointer button input also works; cursor visibility remains controlled by the game's existing system. Scene transitions restore Time.timeScale to 1.

GameOverPresentation exposes timing, music ducking, references and the menu scene name in the Inspector. Burst-star saved positions are their animation destinations. Button art and hover animations reuse the existing Play/Quit assets, with editable Retry/Menu labels over their centers. No new sprite artwork was added.

Validation: runtime/editor C# compilation, saved hierarchy/reference checks and a layout render passed. Unity Play Mode animation and input still need a local playtest.

The gameplay Canvas uses Screen Space - Camera with Main Camera and plane distance 1. This lets the existing renderer PixelCRT/DreamyGlow full-screen passes affect Game Over, including its text and buttons. Keep this mode to retain the effect; Screen Space Overlay bypasses those passes.
