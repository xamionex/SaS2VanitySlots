# SaS2VanitySlots

Vanity equipment slots for Salt and Sacrifice. Lets you change the visible appearance of each equipment slot to any item you have discovered or can craft, without affecting stats. Also supports a per-slot "naked" toggle that hides the visual for that slot.

Adds its own "Vanity" entry to the in-game pause menu and the main menu.

- The Main menu edits the global set for the current player.
- The Pause menu edits only the current save/character. That set overrides the global set but never changes it. Slots with no per-character override use the global value.
- The global set and the in-game set are independent.

Registers with SaS2ModOptions:
- Show All Items toggle (when on, the vanity picker shows every item of the matching type, not just discovered/craftable ones; does not persist discovery)
- Naked Toggle keybind (rebindable)

Made with https://github.com/xamionex/SaltAndSacrificeBepInExTemplate
