# Heartfire - player movement and automatic gun

The gameplay order is now:
wand defense -> beam dodge -> Heartstrings -> Heartfire -> Heartstorm
-> stationary wand defense.

In Heartfire, the heart first returns to its home point, then follows the mouse
inside the saved play bounds. The gun automatically aims at the nearest active
Black Heart and spins when there is no target. Hold Space or the left mouse button
to fire. Mouse movement controls the heart, while the gun's rotation remains
automatic. The cursor remains hidden.

Select **Heartfire Phase** in Main Scene. Its Inspector has preview buttons and
all references, timings, speeds, scoring and firing settings.

- **Automatic Route** retains the old route markers for editing/history. They no
  longer move the heart. Home is used for the entrance transition. The two Play
  Bounds objects define the movement area; select the controller to see those bounds.
- **Shooting Arena / Automatic Gun Pivot** contains the gun, muzzle spawn point
  and muzzle flash. These are saved objects with editable sprites and transforms.
- **Shooting Arena / Black Heart Enemy Positions** contains four enemies using
  the existing `Assets/Sprites/Black Heart.png` asset. Each has editable hit points,
  first-shot delay and firing interval. Warning halos brighten before they fire.
- **Player Bullet Pool** contains 28 saved projectiles; **Enemy Bullet Pool**
  contains 24. Each has an editable speed, lifetime, damage and collider.
- **Canvas / Heartfire UI** contains the title. The firing instructions and timer
  objects are retained for editing but are disabled during play.
- **Assets / Sprites / Heartfire** contains HeartGun, LoveBullet, ShadowBullet
  and MuzzleFlash. All imported textures use point filtering.

Each Black Heart takes four hits and gives 20 points. Shooting an incoming
projectile down gives 5 points. Incoming shots remove one life, with a short
grace period between hits. The shooting phase lasts 18 seconds, then Heartstorm
begins. After Heartstorm, normal wand defense resumes.

The arena, enemies, route, gun, bullet pools and UI are saved in Main Scene.
The scripts move, reuse or toggle them; no replacement arena is built at runtime.

After a scene file changes outside Unity, reload Main Scene to load its new
objects and references before testing.
