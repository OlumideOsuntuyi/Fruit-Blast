# FruitBlast — Game Overview

*A match-3 puzzle game for Android.*

---

## Introduction

FruitBlast is a tile-matching puzzle game in which players swap adjacent fruit to line up three
or more of a kind. Matches clear the board, send fresh fruit cascading in, and build combos that
multiply the player's score. Beneath that familiar surface sits a varied set of objectives and
board mechanics designed to keep each level feeling distinct.

This document describes the game as experienced by players. It is intended for public,
non-technical audiences — store listings, press, and design reviews.

---

## How to Play

- **Swap** two adjacent fruit to create a line of three or more matching pieces.
- **Clear** matched pieces to score points and make room for new fruit to fall in.
- **Chain** cascades together: when clearing pieces causes new matches automatically, the combo
  multiplier grows and points climb faster.
- **Create specials** with larger matches:
  - A line of four forms a **striped** piece that clears a whole row or column.
  - A square forms a **bomb** that clears the surrounding area.
  - A line of five forms a **colour bomb** that clears every fruit of one colour.
- **Finish before you run out of moves** (or time, on timed boards) to win.

Each level awards up to **three stars** based on how far the player's score exceeds the level's
target, encouraging replay for higher ratings.

---

## Game Modes

Every level is built around a single objective. Some levels layer additional twists on top.

### Pieces
Collect a set number of a specific fruit. The most direct mode: find and clear the target fruit
wherever it appears until the quota is met.

### Target Score
Reach a score goal before moves run out. Rewards efficient matching and clever use of specials
and combos.

### Freedom
The board contains **locked special pieces**. Each piece carries a lock level; breaking any piece
in the eight cells surrounding it lowers that lock by one. Reduce a piece to zero to **release**
it. Free the required number of specials to win — a mode about working the edges of the board and
planning where your clears land.

### Liquid
A flowing liquid spreads across the board from a starting point, seeping into cells as they are
cleared. The goal is to let the liquid **fill** a target number of spaces. Players guide the flow
by choosing where to make their matches.

### Gravity Shift (modifier)
On some boards, gravity periodically changes direction — pieces may fall down, then sideways, then
up — either on a timer or when a particular fruit is cleared. This twist can be combined with any
of the objectives above, reshaping how the board refills and where matches become possible.

---

## Features

- **Distinct objectives.** Four core modes plus a gravity-shifting twist keep level design fresh.
- **Satisfying specials and combos.** Striped pieces, bombs, and colour bombs reward bigger
  matches, with cascading combos that build momentum.
- **Expressive feedback.** Tiles animate as they clear, with a range of pop styles and effects.
- **Pick up where you left off.** Progress in an untimed level is saved automatically, so closing
  the app and returning later resumes the same board in moments. (Timed levels are not resumable
  and are scored as completed when revisited.)
- **Three-star scoring.** Every level can be replayed to chase a better rating.
- **Procedurally varied levels.** Levels are generated across a difficulty curve and can be made
  reproducible when a fixed layout is desired.

---

## Platform

- **Android**, designed for touch with intuitive swipe controls.

---

## Audience & Rating

FruitBlast is a casual puzzle game suitable for **all ages**. It contains no violence and no
mature content. Sessions are short and self-contained, making it well suited to brief play.

---

*This overview describes gameplay and is provided for public distribution. For technical
documentation, see the project README.*
