# Spiritual Root Affinity & Grades (`灵根亲和与品阶`)

* **Author:** [Dray4102](https://github.com/Dray4102)
* **GitHub:** [https://github.com/Dray4102](https://github.com/Dray4102)
* **Mod ID:** `custom.root_affinity` | **Version:** `1.4.1` | **Game:** *Guixu Mortal Realm* (`归墟行`) `v0.14.2`

---

## What This Mod Does

Vanilla penalizes multi-root cultivators with a flat `1.5x–3.0x` Qi requirement that never goes away. This mod replaces that with a **Grade**, **Affinity**, and **Purity** system for both you and NPCs:

* **Slow Start, Huge Payoff:** Every elemental root has its own **Grade (`1–5`)** and **Affinity (`5–150`)**. Multi-root cultivators start slower (~5x slower for 5 roots at birth) because unpurified roots interfere with each other. Once you purify your roots to `100` Affinity, that penalty disappears completely and all of your roots absorb Qi together—turning 5-root cultivators into late-game monsters.
* **Qi Only:** Only Qi cultivation (and elemental method books) uses this system. **Body (`炼体`)** and **Spirit (`炼神`)** stay at vanilla speed, and combat arts are untouched.
* **Built-In Tooltips & NPC Scaling:** Hover any spiritual root icon on the Character Sheet to see its Grade, Affinity, Purity, and final Qi speed. Starting NPCs automatically scale to match their realm and age.

---

## Root Grades

Each of your elemental roots rolls a Grade independently (`1` to `5`):

| Grade | Name | Speed Multiplier | Spawn Chance |
|---:|---|---:|---:|
| **1** | Mortal (`凡品`) | `0.8x` | `40%` |
| **2** | Spirit (`灵品`) | `1.2x` | `30%` |
| **3** | Earth (`地品`) | `1.8x` | `18%` |
| **4** | Heaven (`天品`) | `2.6x` | `9%` |
| **5** | Immortal (`仙品`) | `3.6x` | `3%` |

---

## Min / Max Qi Cultivation Speed

Affinity ranges from `5` to `150` (`100` removes all multi-root turbidity). Here is the speed range from all Grade 1 roots up to all Grade 5 roots:

| Roots | Starting Speed (Birth Roll) | At `100` Affinity (Pure) | At `150` Affinity (Max) |
|---:|---|---|---|
| **1 Root** | `0.54x` – `4.14x` | `0.80x` – `3.60x` | `1.20x` – `5.40x` |
| **2 Roots** | `0.30x` – `2.65x` | `1.60x` – `7.20x` | `2.40x` – `10.80x` |
| **3 Roots** | `0.19x` – `1.59x` | `2.40x` – `10.80x` | `3.60x` – `16.20x` |
| **4 Roots** | `0.13x` – `1.12x` | `3.20x` – `14.40x` | `4.80x` – `21.60x` |
| **5 Roots** | `0.10x` – `0.84x` | `4.00x` – `18.00x` | `6.00x` – `25.00x`* |

*\*In-game speed is clamped between `0.08x` and `25.00x` by default (5 Grade 5 roots at 150 Affinity is `27.00x` uncapped; you can raise the cap in the config).*

---

## How to Raise Affinity

1. **Minor Breakthroughs:** Every minor stage breakthrough in **Qi**, **Body**, or **Spirit** gives a random non-maxed root **`+1` (60%)**, **`+2` (30%)**, or **`+3` (10%)** Affinity. Since Body and Spirit train at vanilla speed, they are a great early way for multi-root characters to purify their roots.
2. **Elemental Cultivation Techniques:** Every completed (100%) layer of an elemental cultivation technique grants **`+2` Affinity** to each element it uses (for example, a 5-layer technique gives `+10` to its element(s)).
3. **Essence Fruits & Root Essences:** The main dedicated upgrade path—see below.

---

## Essence Fruits & Root Essence Pills

This mod adds **25 Elemental Essence Fruits** and **25 Elemental Root Essences** (5 Elements × 5 Grades).

* **Where to Get Fruits:** Rarely appear in the 12 city markets (rolled each year, up to 2 in stock). Base prices are `500 / 1,000 / 2,000 / 4,000 / 8,000` spirit stones for Grades 1–5.
* **Growing in Spirit Fields (`灵田`):** Plant 2 fruits as seed in your home Spirit Field (Grades 2–5 require matching Herbalism tier). Grade 1 trees yield `2–4` fruits/month; higher grades grow slower, though Spirit Veins and Herbalism speed them up.
* **Brewing Pills (`丹房`):** Brew **`9–18` matching Essence Fruits** in an Alchemy Furnace to make **`2` Root Essences** of that element and grade.
* **Taking Pills:** A Root Essence only works on a matching elemental root of the **same Grade**. Pills do not add pill toxin by default, and batch-consuming stops automatically at `150` Affinity so none are wasted.

### Pill Effects by Quality

| Quality | Affinity Gain (`≤ 100`) | Affinity Gain (`> 100`, Halved) | Pill Value |
|---|---|---|---|
| **Lesser (`下阶`)** | **`+2–3`** | **`+1`** | `3.0×` fruit price |
| **Mid (`中阶`)** | **`+3–4`** | **`+1–2`** | `3.5×` fruit price |
| **High (`上阶`)** | **`+4–5`** | **`+2–3`** | `4.0×` fruit price |
| **Peak (`顶阶`)** | **`+5–6`** | **`+3`** | `4.5×` fruit price |

---

## Installation

1. Extract the `custom.root_affinity` folder into your game's `mods/` directory so the manifest is at `mods/custom.root_affinity/mod.json` (with `code/custom.root_affinity.dll` inside).
2. Launch **归墟行**, open **Mods (`模组`)**, enable **Spiritual Root Affinity & Grades**, confirm the code-mod prompt, and restart the game.

### Notes & Config
* **Save-Safe:** Works on new and existing saves and never edits vanilla save files. Mod data is stored separately in `mods/custom.root_affinity/data/`.
* **Customizable:** Want to tweak speeds, drop rates, pill gains, or caps? Edit `mods/custom.root_affinity/config/root_affinity_config.json` and restart the game—no coding needed.
* **Load Order:** Load this mod before other mods that add custom Alchemy Furnace recipes.

---

## License

Copyright © 2026 **[Dray4102](https://github.com/Dray4102)**.

* **Free to Use & Edit:** You are welcome to play, fork, edit, or build add-on and derivative mods from this project.
* **Credit Required:** If you publish a fork, edited version, or mod based on this one, you **must** credit **[Dray4102](https://github.com/Dray4102)**, link back to this repository (`https://github.com/Dray4102/<repo-name>`), keep the `LICENSE` file, and note your changes.
* **Non-Commercial:** Do not sell this mod, lock it behind a paywall, or re-upload it without credit.

See [`LICENSE`](LICENSE) for full terms. Provided **"AS IS"** without warranty.