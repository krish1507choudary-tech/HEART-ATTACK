# Main menu redesign

Open `Assets/Scenes/Main Menu.unity` to edit the menu.

All visuals are saved under **Canvas / Menu Layout**. The layout uses only
existing project artwork: NightGradient, Glow, Circle, Star, HeartBeat frames,
the pixel font and the normal/hover Play and Quit Aseprite assets. No new visual
assets, materials or sounds were created.

- **Background** contains the gradient, soft lights and manually placed stars.
- **Title and Actions** contains the stacked title on the left, original buttons and keyboard hint.
- **Heart Showcase** contains the rotating circle, animated heart and all five floating bosses in clockwise gameplay order.
- **Cursor Trail** contains 16 non-interactive Image objects. The controller keeps the menu pointer visible and unlocked while the menu is active.
- **Main Menu Controller** connects Play and Quit and controls the short transition.
- Button feedback loops every original hover frame with its original Aseprite timing
  while hovered or selected. The editor resolves those references after import, and
  the build processor also binds them before a build. Frames and timing are visible
  in the button's Inspector; leaving the highlighted state resets to the normal art.

Play loads **Main Scene**, which has been added to Build Settings. Quit exits the
application, or stops Play Mode inside Unity. Up/Down selects a button and Enter
activates it. The menu releases and shows the pointer on entry and focus. Gameplay manages its own cursor.

RectTransforms, text, sizes, colors, button navigation and motion settings are
editable in the Hierarchy and Inspector. No menu objects or textures are constructed
at runtime. Unused captions and decoration are inactive for easy restoration.
