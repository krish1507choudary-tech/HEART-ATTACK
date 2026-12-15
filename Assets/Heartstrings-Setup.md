# Heartstrings phase

Main Scene now plays: wand defense → beam dodge → Heartstrings → Heartfire → stationary wand defense.

Select **Heartstrings Phase** in the Hierarchy. Its Inspector contains the duration,
warning time, spawn interval, movement speed, grace period and dodge score.

Use **Show Arena Preview** / **Hide Arena Preview** in that Inspector to edit the
layout outside Play Mode. The arena and UI hide automatically when the game starts.

- **Arena / Lane Guides**: seven lanes, ordered from bottom to top. Move a lane to
  change its height; keep its left and right signals at the same height.
- **Arena / Left Entrance Signals** and **Right Entrance Signals**: the launch and
  exit positions for each lane. These flash before a pulse arrives.
- **Arena / Projectile Pool**: fourteen saved projectile objects. Each has its own
  SpriteRenderer, Rigidbody2D, BoxCollider2D and speed setting. They are inactive
  until launched, but remain selectable and editable in the Hierarchy.
- **Canvas / Heartstrings UI**: editable title, controls and countdown labels.
- **Assets / Sprites / Heartstrings**: the three new pixel-art textures.
- **Assets / Sprites / BeamWarningDash.png**: the existing warning texture was moved
  here while keeping its GUID and scene reference.

During Heartstrings, move the mouse vertically or press W/S or Up/Down to choose
a lane. The heart stays centered horizontally. A pulse hitting the heart costs one
life; a pulse that crosses safely awards 10 points. The phase lasts 12 seconds plus
time for the final pulses to leave. Heartfire then starts with automatic movement
and shooting. The heart returns home and normal wand defense resumes after Heartfire.

All phase visuals, projectiles and labels are authored in Main Scene. The scripts
only move or toggle those objects; they do not construct a replacement arena at runtime.
