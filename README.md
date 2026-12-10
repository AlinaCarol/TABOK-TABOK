# TABOK TABOK (A crossy road inspired game)

A 3D arcade endless-hopper inspired by *Crossy Road*, set across vibrant streets, canals, and landmarks in **Cebu, Philippines**. Built with **Godot Engine (C#)**.

---

## Overview

Navigate bustling Cebuano streets, dodge jeepneys, habal-habal motorcycles, and tricycles, cross polluted *esteros* or clean coastal waters on floating rafts, interact with local vendors, and step inside famous Cebu landmarks for bonus points—all before the Philippine Eagle swoops in!

---

## Key Features

### Dynamic Cebu Locations & Time of Day
* **Randomized Cities & Barangays:** Each run picks a new Cebu location with distinct traffic densities, lane weights, street props, and landmark pools.
* **Day & Night Cycle:** Randomly switches between bright daylight (with crisp orthogonal shadows) and moody night runs featuring glowing street lamps, vehicle headlight beams, and illuminated signs.

### Diverse Lanes & Hazards
* **Sidewalks (`Grass`):** Features waiting commuters flagging down rides, PUJ stop signs, *sari-sari* stores, *chicharon* stalls, *bahay kubo* huts, and street furniture.
* **Roads (`Road`):**
  * **Flowing Traffic:** Jeepneys, tricycles, motorcycles (*habal-habal*), taxis, cars, and trucks moving at varying speeds.
  * **Traffic Jams:** Bumper-to-bumper gridlock with narrow 1-tile gaps to squeeze through and impatient drivers honking (`BEEP!`, `PIN PIN!`).
  * **Accident Scenes:** Multi-vehicle wrecks with smoking hoods, skid marks, traffic cones, and flashing police cars or ambulances.
  * **Pedestrian Crossings:** Marked crosswalks on 4-lane road stretches.
* **Canals & Rivers (`River`):** Hop across floating trash clumps, scavenger rafts, or bamboo rafts—and don't drift off the edge of the screen!
* **Road Works (`Construction`):** Navigate around chevron signs, striped bollards, caution tape, gravel piles, cement bags, and construction workers.

### Unpredictable Street Events & NPCs
* **Taho & Street Vendors:** Approach vendors on cleared sidewalks and press `E` to grab local snacks (`Taho`, etc.) for a temporary held item and a reset on the eagle timer.
* **Chismis (Street Gossip):** Pedestrians stop mid-walk to chat with each other on the sidewalk.
* **Barangay Tanod:** Watches marked pedestrian crossings—jaywalking outside the crosswalk triggers a chase!
* **Asong Kalye (Stray Dog):** Beware of barking street dogs that will chase you down.
* **Tricycle Special ("Walang Preno!"):** A nearby tricycle suddenly reverses at high speed.
* **Videoke Night & Bystanders:** Spontaneous sidewalk gatherings and speech-bubble banter (`Tabi-tabi po!`, `Libre sakay!`, `HOY! TABI!`).
* **The Philippine Eagle:** Stand still for too long (`5s`) and a Philippine Eagle will swoop down to carry you off.

### Walkable Cebu Landmarks (Interiors)
* Every so often, a Cebu landmark spawns on the right side of the street.
* Step onto the gold entrance tile and press `E` to enter an indoor obstacle course.
* Dodge indoor crowds to reach the far exit for a **+10 step bonus** (once per landmark).

### Progression & High Scores
* **Leaderboard (`ScoreWindow`):** Tracks your best run per player name along with the city and character used.
* **1,000-Step Trophy:** Reach `1000` steps to unlock an on-screen trophy popup, HUD badge, and a spinning golden trophy above your character.

---

## Controls

| Key | Action |
| :--- | :--- |
| **W / Up Arrow** | Hop forward |
| **S / Down Arrow** | Hop backward |
| **A / Left Arrow** | Hop left |
| **D / Right Arrow** | Hop right |
| **E** | Enter landmark door / Talk to Taho vendor |
| **Space / Enter** | Retry run (on Game Over) |
| **R / C** | Return to Character Select |
| **Esc** | Quit game (on Game Over) |

---

## Project Structure

```text
├── Main.tscn / Main.cs          # Core game loop, world generation, HUD, events, and interior transitions
├── Select.tscn                  # Character & player name selection screen
├── Lane.cs                      # Procedural row generation (sidewalks, traffic, jams, accidents, canals, construction)
├── Player.cs                    # Player movement, hopping, character models, and held items
├── Pedestrian.cs                # AI pedestrians that check traffic gaps and gossip
├── TahoMan.cs                   # Interactive street vendor NPCs
├── Eagle.cs                     # Idle-timer Philippine Eagle hazard
├── Landmarks.cs & Interior.cs   # Exterior landmark buildings and walkable indoor levels
├── City.cs & TimeOfDay.cs       # City presets, spawn weights, and day/night lighting configurations
├── SpeechBubble.cs              # 3D overhead dialogue bubbles
├── GameAudio.cs                 # Dynamic city music and street SFX (honks, sirens, barks, crowd, hops)
├── HighScores.cs & ScoreWindow.cs # Persistent leaderboard storage and secondary score window
└── Util.cs                      # Procedural 3D primitive mesh & material helpers
```

---

## Getting Started

### Prerequisites
* **Godot Engine 4.x (.NET / C# edition)**
* **.NET SDK 6.0 or 8.0**

### Running the Project
1. Clone or download the repository.
2. Open **Godot Engine (.NET)** and import `project.godot`.
3. Build the C# solution (`Build` -> `Build Project` or `dotnet build`).
4. Press **F5** (or click **Run Project**) to launch starting from the Character Select screen.

-Updates OOP presentation went well :)

-Game might be available through the DCISM.org website soon

-Game might be available for play on itch.io
