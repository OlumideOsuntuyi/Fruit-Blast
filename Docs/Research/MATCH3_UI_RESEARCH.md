# Match-3 UI and flow research

What the big match-3 games do around the board, and what Fruit Blast takes from them. The
focus is everything the player sees between "I want to play" and "I want one more level":
the map, the level start, the HUD, shuffles, results, characters, sound and retention.

Sources are the games themselves (screenshots taken during research, saved in `img/`), King's
public level-type history, and community wikis. Where a detail isn't certain, this document
says what the behaviour is without quoting numbers.

---

## 1. Map and progression

<p align="center">
  <img src="img/candy-crush-saga-map.jpg" width="30%" alt="Candy Crush Saga map after the 2023 makeover">
</p>

**What Candy Crush does.** The map is a vertical, winding road of numbered level nodes over a
pastel world. The current level is marked with the player's avatar, and finished levels show
their stars. An episode banner at the top names the area and shows progress through it
(for example "Candy Factory 3/15"). Side buttons carry events and offers. A bottom tab bar
switches between Map, Events and Shop, and a top bar holds lives, gold and boosters. The 2023
"map makeover" cleaned this up: bigger nodes, calmer colours, fewer competing buttons.

**Why it works.**
- The road gives a constant sense of direction. You always see the next node and a hint of
  what lies beyond it.
- Areas (episodes) turn an endless sequence into short, finishable chapters. "3 of 15" is a
  goal a player can see the end of.
- The map is also the main menu. Everything else (events, shop) hangs off it, so the player
  is never more than one tap from the next level.
- Scrolling to the current level on open removes friction on every session start.

**Patterns worth copying.**
- One clearly highlighted current node with the character on it.
- Area name and progress always visible.
- Star rating shown on completed nodes, so replaying for stars is discoverable.
- Milestone nodes (chest, boss, area gate) drawn larger than normal nodes.
- Side buttons limited to the few things that change often.

**Pitfalls.** Too many badges and offers around the road bury the level nodes; the map feels
like a shop. Long maps with no visible chapter structure feel endless.

---

## 2. Level start popup

<p align="center">
  <img src="img/royal-match-level-start.jpg" width="30%" alt="Royal Match level start popups">
</p>

**What Royal Match does.** A large banner reads "Level 54". Under it sits a Goal box showing
the target item and its count. Below that, a "Select Boosters" row offers three pre-level
boosters with counts or a check mark once chosen. A big green Play button is the one loud
element, and a small red close button sits in a corner.

**Why it works.**
- It answers two questions before the board appears: what do I have to do, and do I want
  help?
- One dominant call to action. Play is the largest, brightest control; everything else is
  quieter.
- The goal is shown as the same icon and number the HUD will show during play, so the player
  learns to read the HUD before they need it.

**Patterns worth copying.**
- Level number as a banner title.
- Goal as icon plus count, reused exactly in the HUD.
- Optional help (boosters) as a short row, never a wall of options.
- Close is always available and clearly secondary.
- Hard levels are labelled. Candy Crush marks "super hard" levels, which lowers frustration
  because the player knows what they are walking into.

**Pitfalls.** Popups that stack several screens before play (offer, then goal, then boosters)
add taps to every attempt. The start popup is shown on every retry, so it has to be fast.

---

## 3. In-level HUD

**What the leaders do.**
- Royal Match: a Target panel on the left, a character in the centre, Moves on the right. The
  moves counter is the most important number, so it sits where the eye lands after a swap.
- Candy Crush and Farm Heroes: goal counters in a column or strip, moves in a fixed corner,
  boosters along one edge.
- Every game shows **remaining** quantities: moves left, items still needed. Goals tick
  down and show a check mark when done.

**Patterns worth copying.**
- Goal and moves are always visible and never overlap the board.
- Goal counters animate when they change (pop, flash, fly-to-counter) so the player sees cause
  and effect between a match and progress.
- Completed goals show a clear tick, not just "0".
- Boosters live at the edge of thumb reach, away from the swipe area.
- In portrait, the board takes the middle of the screen and the HUD uses the top and bottom
  margins.

**Low-moves pressure.** Most games change something when moves run low: the counter pulses or
turns red, music tightens, the character looks worried. This costs nothing to build and adds
stakes.

---

## 4. Shuffle and board reset feedback

<p align="center">
  <img src="img/candy-crush-shuffle-banner.jpg" width="30%" alt="Candy Crush shuffle banner reading No more possible switches! Shuffling.">
</p>

**What Candy Crush does.** When no legal swap exists, a striped candy-cane banner drops
across the board and reads "No more possible switches! Shuffling." The candies dissolve into
sparkles and reappear in new places.

**Rules from the Candy Crush wiki.**
- A shuffle keeps the same pieces: the distribution of colours does not change.
- Blockers, special pieces and ingredients are not moved by the shuffle.
- Every shuffle guarantees that at least one move exists afterwards.
- If no rearrangement could ever produce a move, the level fails; the board is unwinnable.
- More than one shuffle can happen in a row if needed.
- Shuffles no longer cost a move.

**Why it works.** Without the banner the board would change under the player's finger and feel
like a bug. The banner names the cause ("no more moves"), the sparkle dissolve shows that the
pieces were rearranged rather than replaced, and the level continues without a penalty.

**Patterns worth copying.**
- Always tell the player why the board moved.
- Keep pieces the same; only positions change.
- Leave locked and special content where it is.
- Guarantee a move after the shuffle, and have a fallback (refill with new fruit) for the rare
  case where no rearrangement works.
- Play a dedicated sound. A silent reshuffle feels wrong.
- Don't charge a move.

---

## 5. Win and lose flow

**Win.**
1. The last goal completes and the board freezes briefly.
2. Leftover moves convert to special pieces that fire (Candy Crush "Sugar Crush", Royal Match
   and Farm Heroes have equivalents). This turns unspent moves into spectacle and score.
3. The results popup slides in. Stars appear one at a time, each with a pop and a sound, the
   third slightly bigger. The count-up of the score runs alongside.
4. Rewards (coins, chest progress) appear after the stars, not during them.
5. One clear button: Next. A quieter Replay sits beside it.

**Reward pacing.** Show one thing at a time. Stars, then score or best, then reward, then
button. If everything lands at once none of it registers. Keep the whole sequence short
enough that a player on their twentieth win doesn't feel it is in the way; allow a tap to
skip the count-up.

**Lose.**
- Say what went wrong in plain words ("Out of moves") and show how close it was.
- **Near-miss framing.** "You were 2 away!" is one of the most effective lines in the genre
  because it is true and it makes the retry feel cheap. Show the remaining goal count, not
  just the failure.
- Offer a single extra-moves choice where the game has an economy, with the price clear, and
  a plain Retry beside it.
- Lives: a failed level costs a life in most games. The popup shows lives left so the cost is
  not a surprise.
- Keep the character's reaction sympathetic, not mocking.

**Pitfalls.** Multi-page lose flows; hiding the free Retry; a win screen where the player
can't tell how many stars they earned.

---

## 6. Characters and mascots

<p align="center">
  <img src="img/farm-heroes-saga-mascot.jpg" width="30%" alt="Farm Heroes Saga chick mascot explaining a mechanic with a speech bubble">
</p>

**Farm Heroes Saga.** A cute chick mascot with a speech bubble explains a mechanic in plain
words ("Cropsies sitting on grass are worth 2 more than normal..."). The backdrop is a barn
and fence, goal counters sit on the left and boosters in a column on the right. The character
is the teacher: new rule, one short sentence, then play.

**Royal Match.** A character sits in the centre of the HUD and reacts to what is happening on the board. It carries the emotional read of the level without adding any
text.

**Homescapes and similar.** Characters drive a story that frames the meta layer (renovate a
house), so winning levels has a reason beyond the stars.

**Uses of characters across these games.**
- **Tutorials:** a mascot introduces each new mechanic in one line, at the level where it
  first appears.
- **Reactions:** short idle, cheer and worry animations tied to combos, low moves, win and
  lose.
- **Stakes:** a creature that needs help ("the chick is stuck in the jam") gives an
  abstract goal a face.
- **Collection:** characters unlocked over time give a reason to keep progressing and
  something to show off.
- **Guidance:** the same character appearing on the map, in popups and in results ties the
  screens together.

**Pitfalls.** Tutorial speech that repeats on every attempt; reactions that cover the board;
characters so large they steal the HUD.

---

## 7. Audio feedback conventions

Sound carries most of the "juice" of a match-3, and it is also how players know a move
worked without looking.

- **Rising pitch on chains.** Each step of a cascade plays the match sound a little higher, so
  a long cascade sounds like climbing. Reset the pitch when the cascade ends.
- **Distinct sounds per special piece.** Creating a striped piece, a bomb and a colour bomb
  each have their own sound, and firing them has a different one again. Players learn to
  recognise what just happened by ear.
- **Swap sounds.** A light sound for a valid swap and a soft "nope" for an invalid one.
- **Jingles.** A short rising phrase for a win, a short falling one for a lose. Kept brief so
  they don't grate on the twentieth play.
- **Combo words.** A voice or sting on the big combo words (the genre's "Sweet!", "Delicious!").
- **UI clicks.** Every button has a click; primary buttons get a slightly richer one. Popups
  have a soft whoosh in and out.
- **Star sounds.** Three ascending notes for the three stars.
- **Mix.** Music ducks under key sounds, and every category can be muted separately.

---

## 8. Retention and fatigue patterns

The genre's main risk is repetition: the same swap, the same goal, for hundreds of levels.
The leaders fight it on several layers.

- **Episodes and areas.** Short named chapters with a visible "3 of N", each with its own
  backdrop and sometimes its own mechanic.
- **Level variety.** King's 2024 Candy Crush lineup uses the level types Jelly, Ingredients,
  Candy Order, Mixed Mode and Rainbow Rapids; the older Moves-score and Timed types were
  removed. On top of those, "subtypes" change how a board plays: Excavation, Sniping, Puzzle,
  Endurance, Limited play space and Explosive. Same engine, different feel.
- **Difficulty rhythm.** Easy levels after hard ones, and labelled hard levels, so players
  get a breather.
- **Star chests and milestones.** Stars feed a progress bar that pays out a chest, so replaying
  for three stars has a point.
- **Daily rewards and streaks.** A reason to open the game each day, with a streak that
  rewards consistency without punishing one missed day harshly.
- **Events.** Time-limited challenges and seasonal themes that change the look and sometimes
  the rules.
- **Meta layers.** Renovation, decorating and collections turn stars into visible progress.
- **Lives and timers.** Pacing tools that need careful handling in a game that wants to stay
  friendly to young players.

---

## 9. Lost Oasis / BCU style, re-skinned for the farm

Fruit Blast's UI adapts the style of the Lost Oasis and BCU projects:

- Soft rounded SDF panels.
- One warm accent colour for the primary action on each screen.
- Uppercase, tracked button labels.
- A small "eyebrow" label above each title.
- Springy press and hover motion: a squash to about 1.03 wide by 0.94 tall on press, and an
  overshoot on release.
- Staggered reveals: header first, body 60 ms later, footer 120 ms later, then 30 ms per list
  item.
- A gentle idle breathing pulse on the main call-to-action.

For the farm the palette and shapes change while the motion stays: cream and butter panels,
meadow greens, sky blue, strawberry-red primary buttons, chunky brown outlines, and wooden
sign-style title ribbons.

---

## 10. What Fruit Blast takes from this

Checklist of the ideas above, mapped to what this update implements.

| Idea from the research | Fruit Blast implementation |
|---|---|
| Winding map with current-level marker and area banner | Farm-style map with the four areas (Sunny Farm, Tropical Beach, Fruit Orchard, Sunset Bay). The player can switch area on the map and sees progress through the area (20-level chapters). |
| Area progress always visible | Area name and progress shown on the map, matching the 20-level chapter structure. |
| Level start popup with goal, optional help, one big Play button | Level start popup with the level title ribbon, the goal (icon and count, same as the HUD), a mode badge (Collect, Score, Thaw, Unchain, Clean, Demolish, Freedom, Liquid) and a character tip. Strawberry-red Play is the only loud control. |
| Character as tutor | A farm creature gives a one-line tip for the level's mode or new mechanic in the start popup. |
| Clear, portrait-friendly HUD | Farm HUD: goal and moves in fixed places, score bar, creature reacting in the HUD, wooden-sign styling. |
| Explain a board reset | "No more moves" banner when no legal swap exists, then a shuffle of the existing fruit. If a shuffle cannot produce a move, the board refills instead. The banner has its own audio cue. No move is charged. |
| Star reveal with sequencing | Results popup reveals stars one at a time, with a matching cue per star. |
| Character reaction on results | The creature cheers on a win and looks sorry on a loss. |
| Audio conventions | Audio cue system: match and cascade cues, special-piece cues, swap and invalid-swap cues, win and lose jingles, UI clicks. |
| Characters as collection | Characters collection of farm creatures (chick, duckling, piglet, calf, lamb, bunny, bee, frog, hedgehog, puppy, kitten, hen), loaded from the ArkPlay avatar service. |
| Variety to fight fatigue | See `Docs/GAMEPLAY_IDEAS.md` for new modes and a pacing plan. |

**Not yet covered (candidates):** near-miss lose framing ("you were 2 away") and an extra-moves
offer, a pre-level boosters row, star chests, daily rewards and streaks, events, low-moves
pressure effects. These are the
natural next UI steps and the ones most tied to retention.
