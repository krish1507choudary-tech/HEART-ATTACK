# Heartfire - automatic movement and shooting

The gameplay order is now:
wand defense -> beam dodge -> Heartstrings -> Heartfire -> stationary wand defense.

In Heartfire, the heart first returns to its home point, then moves automatically
through Top, Right, Bottom and Left. The gun automatically aims at the nearest
active Black Heart. Hold Space or the left mouse button to fire. Mouse position
and movement keys do not steer the heart. The cursor remains hidden.

Select **Heartfire Phase** in Main Scene. Its Inspector has preview buttons and
all references, timings, speeds, scoring and firing settings.

- **Automatic Route** contains Home, Top, Right, Bottom and Left points. Move
  these by hand to change the route. The route array defines the travel order.
  Select the phase controller to see the route and arena bounds as editor gizmos.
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
grace period between hits. The shooting phase lasts 18 seconds; surviving returns
the heart home and restores the wand, shield and normal enemy spawning.

The arena, enemies, route, gun, bullet pools and UI are saved in Main Scene.
The scripts move, reuse or toggle them; no replacement arena is built at runtime.

After a scene file changes outside Unity, reload Main Scene to load its new
objects and references before testing.
