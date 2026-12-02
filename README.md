# Spiritual Root Affinity & Grades (`灵根亲和与品阶`)

* **Author:** [Dray4102](https://github.com/Dray4102)

* **GitHub:** [https://github.com/Dray4102](https://github.com/Dray4102)
* **Mod ID:** `custom.root_affinity`
* **Version:** `1.4.1`
* **Target Game Version:** *Guixu Mortal Realm* (`归墟行`) `v0.14.2`
* **Mod Type:** Code Mod (Harmony) + Content Data (`items`, `effects`, `craft_model`, `en.po` / `zh_CN.po`)
* **License:** Attribution Required — Free to Use & Edit with Credit (see [License](#license))
---

## Overview

**Spiritual Root Affinity & Grades** replaces vanilla's flat multi-root Qi penalty (`1.0x–3.0x` Qi requirement) with a deep per-root **Grade**, **Affinity**, and **Purity-Driven Turbidity** system for both the Player and all NPCs.

* **Multi-Root Identity:** Multi-root cultivators start **~5.2x slower** than single-root cultivators at birth due to split affinity and meridian turbidity—but as you purify your roots toward `100` Affinity, turbidity vanishes completely and multi-root cultivators unlock their full **`2x`–`5x` parallel Qi absorption** advantage.
* **Path Separation:** **Qi Cultivation** uses Spiritual Root Grades, Affinity, and Purity. **Body (`炼体`)** and **Spirit (`炼神`)** cultivation follow pure vanilla speed, and **Combat Arts** are untouched.
* **Multiple Progression Paths:** Grow Affinity organically through **Qi / Body / Spirit minor breakthroughs**, mastering **elemental Cultivation Technique layers**, or cultivating **Elemental Essence Fruits** in your Spirit Fields and refining them into **Elemental Root Essences**.
* **World-Consistent NPCs:** Existing and starting NPCs automatically receive reverse-scaled root Grades and Affinities matching their realm, stage, and age—then lock permanently so they never drift as they age.

---

## How Each System Works

### 1. Per-Root Grades & Affinity
Every possessed elemental root (`root.metal`, `root.wood`, `root.water`, `root.fire`, `root.earth`) independently holds:

* **Grade (`1–5`):** Determines the root's base Qi absorption multiplier.
* **Affinity (`5–150`):** Measures how attuned and pure that elemental channel is (`100` = fully purified baseline, `150` = maximum).

| Grade | Tier Name (EN / ZH) | Grade Multiplier ($G$) | Birth Roll Weight |
|---:|---|---:|---:|
| **1** | Mortal (`凡品`) | `0.8x` | `40%` |
| **2** | Spirit (`灵品`) | `1.2x` | `30%` |
| **3** | Earth (`地品`) | `1.8x` | `18%` |
| **4** | Heaven (`天品`) | `2.6x` | `9%` |
| **5** | Immortal (`仙品`) | `3.6x` | `3%` |

### 2. Parallel Absorption, Turbidity & Vanilla Demand Replacement
* Vanilla's `CultivationDemand.MultiplierFor(rootCount)` (`1.0x / 1.5x / 2.0x / 2.5x / 3.0x`) is neutralized to **`1.0x`** (uniform Qi required per realm).
* All possessed elemental roots absorb ambient Qi in parallel (additive), then scale by the body's **Multi-Root Purity ($T$)**.
* Single-root cultivators (`N = 1`) **never** suffer turbidity (`Purity = 100%`).
* For multi-root cultivators (`N = 2..5`), any root below `100` Affinity carries impurity that interferes with other channels. Raising Affinity reduces impurity; once all roots reach `100` Affinity, Purity hits **`100%`** and turbidity disappears.
* **Elemental Method Books (`BookLearning.Advance`):** Scaled by the book's matching elemental roots multiplied by body Purity (toggleable in config).
* **Body & Spirit Cultivation:** Do not depend on elemental roots (`scaleBodyCultivation: false`, `scaleSpiritCultivation: false`) and run at pure vanilla cultivation & technique mastery speed.

### 3. Minor Realm Breakthrough Affinity Growth
Every time the Player or an NPC advances a **minor stage** in **Qi**, **Body**, or **Spirit** (major Qi realm breakthroughs excluded), one random possessed elemental root that is still below `150` Affinity receives a weighted boost:

| Affinity Gain | Roll Chance (Weight) |
|---:|---:|
| **`+1`** | `60%` |
| **`+2`** | `30%` |
| **`+3`** | `10%` |
| **Expected Average** | **`+1.50` per minor stage** |

Because Body and Spirit cultivate at vanilla speed while still triggering this reward, multi-root cultivators can train Body/Spirit early to steadily purify their roots.

### 4. Elemental Cultivation Technique Layer Bonus
Every **100% completed layer** of any practiced elemental **Cultivation Technique** (`MethodLearning.CultivatedAll` — active or shelved Qi/Body/Spirit cultivation methods) grants a passive **`+2` Affinity** to every element listed in that technique's `requiredRoots`:

* Single-element technique (e.g., 5 layers at 100%) → **`+10`** to that element.
* Dual-element technique (e.g., 3 layers at 100%) → **`+6`** to each of its 2 elements.
* Five-element technique (e.g., *Five-Phase Return Method*, 5 layers at 100%) → **`+10`** to all 5 elements.
* Neutral techniques (`requiredRoots: []`), combat arts, and method books do **not** grant this bonus.
* The Character Sheet tooltip shows active bonuses inline (e.g., `Affinity: 46 / 150 (Tech +6 · Pure: 100)`).

### 5. Elemental Essence Fruits & Root Essences
The mod adds **25 Elemental Essence Fruits** and **25 Elemental Root Essences** (5 Elements × 5 Grades):

* **Obtaining Fruits (City Markets):** Essence Fruits rarely appear across the 12 large city markets on world creation and every Year Start (Month 1) at a `12%` annual chance per city per fruit (`2` fruits stocked, cap `2`, vanishing once sold out).
* **Growing Fruits (Home Spirit Fields / `灵田`):**
    * Plantable in any home `灵田` using `2` fruits as seed (Grades `2–5` require matching **Herbalism / `灵植`** tier).
    * Grade 1 yields **`2–4` fruits/tree/month** (base `RegenPerMonth = 3 + tending`).
    * Grades `2–5` progressively grow slower via vanilla `FieldTending.CropScale(grade) = 0.7^(grade - 1)`, offset by upgraded Spirit Veins (`+15%` per vein rank) and Herbalism tending.
* **Brewing Root Essences (Alchemy Furnace / `丹房`):**
    * Place **`9–18` matching Essence Fruits** in the freeform Alchemy Furnace to brew **`2` Elemental Root Essences** of the same element and grade.
* **Consuming Root Essences:**
    * Requires possessing the matching elemental root at the **exact same Grade** (`Grade G` essence only works on a `Grade G` root) and below `150` Affinity.
    * Batch consumption stops automatically if `150` Affinity is reached mid-stack without wasting extra pills.
    * Does not accrue pill toxin by default (`accruesPillToxin: false`).

| Pill Quality (Rarity) | Typical Brew Input | Gain (`Affinity ≤ 100`) | Halved Gain (`Affinity > 100`) | Pill Value (× Fruit Price) |
|---|---|---:|---:|---:|
| **Lesser (`下阶`, Q1)** | `9` fruits → `2` pills | **`+2–3`** *(avg `2.5`)* | **`+1`** *(avg `1.0`)* | `3.0×` |
| **Mid (`中阶`, Q2)** | `12` fruits → `2` pills | **`+3–4`** *(avg `3.5`)* | **`+1–2`** *(avg `1.5`)* | **`3.5×`** *(base)* |
| **High (`上阶`, Q3)** | `15` fruits → `2` pills | **`+4–5`** *(avg `4.5`)* | **`+2–3`** *(avg `2.5`)* | `4.0×` |
| **Peak (`顶阶`, Q4)** | `18` fruits → `2` pills | **`+5–6`** *(avg `5.5`)* | **`+3`** *(avg `3.0`)* | **`4.5×`** |

### 6. Character Sheet Hover Tooltips
Hovering any lit **Spiritual Root** icon on the Character Sheet (for the Player or any NPC whose roots are known) displays:
* Root **Grade** & multiplier (`Grade: Spirit (Tier 2 · 1.2x)`)
* **Affinity**, active **Technique Layer Bonus**, and Pure threshold (`Affinity: 26 / 150 (Tech +6 · Pure: 100)`)
* Individual **Root Absorption** (`This Root: 0.31x`)
* Combined **All-Roots Absorption × Multi-Root Purity** (`All 5 Roots: 1.16x × 20.1%`)
* Final **Qi Speed** multiplier (`Qi Speed: 0.23x`)

---

## Formulas & Calculation Reference

### 1. Effective Affinity & Root Absorption
For each possessed elemental root $i \in \{1, \dots, N\}$ with base Affinity $A_{\text{base}, i}$, technique layer bonus $A_{\text{tech}, i}$, and Grade multiplier $G_i$:

$$A_i = \text{clamp}\!\left(A_{\text{base}, i} + A_{\text{tech}, i},\; 5,\; 150\right), \qquad a_i = \frac{A_i}{100}$$

$$\text{RawAbsorption}_i = a_i \cdot G_i, \qquad \text{TotalRawAbsorption} = \sum_{i=1}^{N} (a_i \cdot G_i)$$

### 2. Impurity, Multi-Root Purity ($T$), and Net Qi Speed

$$I_i = \max(0,\; 1 - a_i), \qquad \bar{I} = \frac{1}{N}\sum_{i=1}^{N} I_i$$

$$T(N, \bar{I}) = \frac{1}{1 + k_{\text{turb}} \cdot (N - 1) \cdot \bar{I}}, \qquad k_{\text{turb}} = 1.28$$

$$\text{NetQiMultiplier} = \text{clamp}\!\left(\text{TotalRawAbsorption} \times T(N, \bar{I}),\; 0.08,\; 25.0\right)$$

**Why $k_{\text{turb}} = 1.28$?**
Solving $T$ for a target birth deceleration $D = \frac{1}{T}$ gives $k_{\text{turb}} = \frac{D - 1}{(N - 1)\bar{I}}$:
* Setting $D \approx 5\times$ for birth 5-root ($\bar{I} = 0.82$) requires $k_{\text{turb}} \ge 1.22$.
* Ensuring a 5-root cultivator at `20` Affinity each ($\bar{I} = 0.80$) stays strictly slower than a 1-root cultivator at `20` Affinity requires $k_{\text{turb}} > \frac{1}{0.80} = 1.25$.
* At **`1.28`**, birth 5-root averages **`5.20x` deceleration** vs. birth 1-root, and 5-root @ `20` (`0.157x`) is strictly slower than 1-root @ `20` (`0.160x`).

### 3. Natural Birth Generation (Player, Mortals, Newborns)
1. Roll a shared character birth affinity budget $B \sim \mathcal{U}(80,\; 100)$ deterministically from `(WorldSeed, PersonId)`.
2. Split evenly across all $N$ possessed roots ($B / N$) and apply independent per-root variance $\varepsilon_i \sim \mathcal{U}(-0.15,\; +0.15)$:

$$A_{\text{birth}, i} = \text{clamp}\!\left(\text{round}\!\left(\frac{B}{N}\cdot(1 + \varepsilon_i)\right),\; 5,\; 150\right)$$

3. Independently roll each root's Grade (`1–5`) from the configured weights (`40 / 30 / 18 / 9 / 3`).

### 4. Starting NPC Reverse Scaling
When a world is first bound, every starting NPC above Mortal (`凡俗`) is reverse-scaled once and saved permanently to `<ModFolder>/data/world_<WorldId>.json`:

1. **Progressive Minor-Stage Progress:** Each minor stage $s \in \{1 \dots 10\}$ is weighted by $w_s = 1.15^{s-1}$ (Stage 10 weighs `3.52x` Stage 1), plus current `CultivationPoints` inside the active stage and `2.0x` geometric scaling per over-stage above Stage 10.
2. **Expected Cultivation Years:** Sum prior realm baseline years (`炼气 11`, `筑基 36.5`, `金丹 84`, `元婴 265`, `化神 430`, `炼虚 800`, `合体 1500`, `大乘 2800`) plus `CurrentRealmYears × StageProgressFraction`.
3. **Target Net Rate:** Roll $k_{\text{age}} \sim \mathcal{U}(0.40,\; 0.70)$ and error factor $\eta \sim \mathcal{U}(0.80,\; 1.15)$:

$$M_{\text{target}} = \frac{\text{ExpectedYears}}{\max(1,\; \text{AgeYears} \cdot k_{\text{age}})} \times \eta$$

4. **Closed-Form Turbidity Inverse (for candidate Grade $G$ across $N$ roots):**
    * Pure regime ($M_{\text{target}} \ge N \cdot G$):
      $$a^* = \frac{M_{\text{target}}}{N \cdot G}$$
    * Impure regime ($M_{\text{target}} < N \cdot G$):
      $$a^* = \frac{M_{\text{target}}\,\big(1 + k_{\text{turb}}(N - 1)\big)}{N \cdot G + M_{\text{target}} \cdot k_{\text{turb}}(N - 1)}$$
5. If $M_{\text{target}} \le M_{\text{birth}}$, the NPC keeps their natural birth roll (`onlyScaleUpFromBirthRoll: true`). Otherwise, a feasible Grade inside a natural affinity band is chosen with `±8%` per-root affinity jitter.

### 5. Essence Fruit & Root Essence Pricing
For Grade $G \in \{1, 2, 3, 4, 5\}$:

$$\text{FruitPrice}(G) = 250 \times 2^G$$

$$\text{EssencePillPrice}(G, Q) = \text{FruitPrice}(G) \times M_Q, \qquad M_Q \in \{3.0,\; 3.5,\; 4.0,\; 4.5\}$$

| Grade | Fruit Price | Lesser Pill (`3.0×`) | Mid / Base Pill (`3.5×`) | High Pill (`4.0×`) | Peak Pill (`4.5×`) |
|---:|---:|---:|---:|---:|---:|
| **Grade 1** | `500` | `1,500` | `1,750` | `2,000` | `2,250` |
| **Grade 2** | `1,000` | `3,000` | `3,500` | `4,000` | `4,500` |
| **Grade 3** | `2,000` | `6,000` | `7,000` | `8,000` | `9,000` |
| **Grade 4** | `4,000` | `12,000` | `14,000` | `16,000` | `18,000` |
| **Grade 5** | `8,000` | `24,000` | `28,000` | `32,000` | `36,000` |

---

## Spiritual Root Multipliers: Worst, Average & Best Cases

All tables below assume all $N$ possessed roots share the listed Grade and Affinity, using default config (`k_turb = 1.28`, floor `0.08x`, cap `25.0x`).

### 1. Absolute Minimum Floor (`Affinity = 5` on All Roots)
*(Values below `0.080x` are clamped in-game to `minSpeedMultiplier = 0.08x`.)*

| Roots ($N$) | Purity ($T$) | Grade 1 (`0.8x`) Uncapped / **In-Game** | Grade 2 (`1.2x`) Uncapped / **In-Game** | Grade 3 (`1.8x`) Uncapped / **In-Game** | Grade 4 (`2.6x`) | Grade 5 (`3.6x`) |
|---:|---:|---|---|---|---|---|
| **1** | `100.0%` | `0.040x` / **`0.080x`** | `0.060x` / **`0.080x`** | `0.090x` / **`0.090x`** | `0.130x` | `0.180x` |
| **2** | `45.1%` | `0.036x` / **`0.080x`** | `0.054x` / **`0.080x`** | `0.081x` / **`0.081x`** | `0.117x` | `0.162x` |
| **3** | `29.1%` | `0.035x` / **`0.080x`** | `0.052x` / **`0.080x`** | `0.079x` / **`0.080x`** | `0.114x` | `0.157x` |
| **4** | `21.5%` | `0.034x` / **`0.080x`** | `0.052x` / **`0.080x`** | `0.078x` / **`0.080x`** | `0.112x` | `0.155x` |
| **5** | `17.1%` | `0.034x` / **`0.080x`** | `0.051x` / **`0.080x`** | `0.077x` / **`0.080x`** | `0.111x` | `0.153x` |

### 2. Worst Natural Birth Roll (`Budget = 80 / N`, `-15%` Error)

| Roots ($N$) | Min Birth Affinity | Purity ($T$) | Grade 1 (`0.8x`) | Grade 2 (`1.2x`) | Grade 3 (`1.8x`) | Grade 4 (`2.6x`) | Grade 5 (`3.6x`) |
|---:|---:|---:|---:|---:|---:|---:|---:|
| **1** | `68` | `100.0%` | `0.544x` | `0.816x` | `1.224x` | `1.768x` | `2.448x` |
| **2** | `34` | `54.2%` | `0.295x` | `0.442x` | `0.663x` | `0.958x` | `1.327x` |
| **3** | `23` | `33.7%` | `0.186x` | `0.279x` | `0.418x` | `0.604x` | `0.836x` |
| **4** | `17` | `23.9%` | `0.130x` | `0.195x` | `0.292x` | `0.422x` | `0.585x` |
| **5** | `14` | `18.5%` | `0.104x` | `0.155x` | `0.233x` | `0.337x` | `0.466x` |

### 3. Average Natural Birth Roll (`Budget = 90 / N`, `0%` Error)

| Roots ($N$) | Avg Birth Affinity | Purity ($T$) | Decel vs. 1-Root | Grade 1 (`0.8x`) | Grade 2 (`1.2x`) | Grade 3 (`1.8x`) | Grade 4 (`2.6x`) | Grade 5 (`3.6x`) |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| **1** | `90.0` | `100.0%` | `1.00×` | `0.720x` | `1.080x` | `1.620x` | `2.340x` | `3.240x` |
| **2** | `45.0` | `58.7%` | `1.70×` | `0.423x` | `0.634x` | `0.951x` | `1.373x` | `1.901x` |
| **3** | `30.0` | `35.8%` | `2.79×` | `0.258x` | `0.387x` | `0.580x` | `0.838x` | `1.160x` |
| **4** | `22.5` | `25.2%` | `3.98×` | `0.181x` | `0.272x` | `0.407x` | `0.589x` | `0.815x` |
| **5** | `18.0` | `19.2%` | **`5.20×`** | `0.139x` | `0.208x` | `0.312x` | `0.450x` | `0.623x` |

### 4. Best Natural Birth Roll (`Budget = 100 / N`, `+15%` Error)

| Roots ($N$) | Max Birth Affinity | Purity ($T$) | Grade 1 (`0.8x`) | Grade 2 (`1.2x`) | Grade 3 (`1.8x`) | Grade 4 (`2.6x`) | Grade 5 (`3.6x`) |
|---:|---:|---:|---:|---:|---:|---:|---:|
| **1** | `115` | `100.0%` | `0.920x` | `1.380x` | `2.070x` | `2.990x` | `4.140x` |
| **2** | `57` | `64.5%` | `0.588x` | `0.882x` | `1.324x` | `1.912x` | `2.647x` |
| **3** | `38` | `38.7%` | `0.353x` | `0.529x` | `0.793x` | `1.146x` | `1.586x` |
| **4** | `29` | `26.8%` | `0.249x` | `0.374x` | `0.560x` | `0.809x` | `1.121x` |
| **5** | `23` | `20.2%` | `0.186x` | `0.279x` | `0.419x` | `0.605x` | `0.838x` |

### 5. Fully Purified (`Affinity = 100`, Purity `100%`)

| Roots ($N$) | Grade 1 (`0.8x`) | Grade 2 (`1.2x`) | Grade 3 (`1.8x`) | Grade 4 (`2.6x`) | Grade 5 (`3.6x`) |
|---:|---:|---:|---:|---:|---:|
| **1** | `0.80x` | `1.20x` | `1.80x` | `2.60x` | `3.60x` |
| **2** | `1.60x` | `2.40x` | `3.60x` | `5.20x` | `7.20x` |
| **3** | `2.40x` | `3.60x` | `5.40x` | `7.80x` | `10.80x` |
| **4** | `3.20x` | `4.80x` | `7.20x` | `10.40x` | `14.40x` |
| **5** | `4.00x` | `6.00x` | `9.00x` | `13.00x` | `18.00x` |

### 6. Maximum Possible (`Affinity = 150`, Purity `100%`)
*(Values above `25.00x` are clamped in-game by `maxSpeedMultiplier = 25.0`; raise it to `27.0+` in config to uncap 5-root Immortal.)*

| Roots ($N$) | Grade 1 (`0.8x`) | Grade 2 (`1.2x`) | Grade 3 (`1.8x`) | Grade 4 (`2.6x`) | Grade 5 (`3.6x`) Uncapped / **In-Game** |
|---:|---:|---:|---:|---:|---|
| **1** | `1.20x` | `1.80x` | `2.70x` | `3.90x` | `5.40x` / **`5.40x`** |
| **2** | `2.40x` | `3.60x` | `5.40x` | `7.80x` | `10.80x` / **`10.80x`** |
| **3** | `3.60x` | `5.40x` | `8.10x` | `11.70x` | `16.20x` / **`16.20x`** |
| **4** | `4.80x` | `7.20x` | `10.80x` | `15.60x` | `21.60x` / **`21.60x`** |
| **5** | `6.00x` | `9.00x` | `13.50x` | `19.50x` | `27.00x` / **`25.00x`** *(clamped)* |

---

## Spirit Field Upgrade Timelines (3 Trees Only, Birth 5-Root → Max `150`)

Assuming a birth **5-root** cultivator (`14` worst / `18` avg / `23` best per root) relies **exclusively** on **3 Spirit Field trees** (`2–4` fruits/tree/month at Grade 1 → `6–12`/mo, avg `9`/mo) with no extra minor-breakthrough or technique bonuses:

### Grade 1 Detailed Breakdown

| Scenario | Pills Needed (5 Roots) | Total Fruits | Time to Pure `100` *(0% Turbidity)* | Time to Max `150` *(incl. Brew Days)* |
|---|---:|---:|---:|---:|
| **Best Case** (`23`/root · `12`/mo · Peak `18` fr, max rolls) | `150` (`75` brews) | `1,350` | `4.1` yrs | **`~9.6–10.0` yrs** |
| **Average — Peak** (`18`/root · `9`/mo · `18` fr/brew) | `157` (`79` brews) | `1,414` | `6.4` yrs | **`~13.3` yrs** |
| **Average — High** (`18`/root · `9`/mo · `15` fr/brew) | `190` (`95` brews) | `1,427` | `6.5` yrs | **`~13.5` yrs** |
| **Average — Mid** (`18`/root · `9`/mo · `12` fr/brew) | `281` (`141` brews) | `1,684` | `6.6` yrs | **`~16.0` yrs** |
| **Average — Lesser** (`18`/root · `9`/mo · `9` fr/brew) | `409` (`205` brews) | `1,839` | `6.9` yrs | **`~17.6` yrs** |
| **Worst Case** (`14`/root · `6`/mo · Lesser `9` fr, min rolls) | `460` (`230` brews) | `2,070` | `13.5` yrs | **`~29.4–30.0` yrs** |

### Higher Grades (`Grades 2–5`) Scaling
Because `FieldTending.CropScale(grade) = 0.7^(grade - 1)` slows higher-tier fruit growth, higher grades naturally take longer unless boosted by a Spirit Vein (`+15%` per vein rank) or higher Herbalism tending:

| Root Grade | `CropScale` | Unboosted Time Factor | 3 Trees Best → `150` *(Unboosted / Matching Vein)* | 3 Trees Avg Peak → `150` *(Unboosted / Matching Vein)* | 3 Trees Worst → `150` *(Unboosted / Matching Vein)* |
|---:|---:|---:|---|---|---|
| **Grade 1** | `1.000` | `1.00×` | **`9.6` yrs** / `9.6` yrs | `13.3` yrs / `13.3` yrs | **`29.4` yrs** / `29.4` yrs |
| **Grade 2** | `0.700` | `1.43×` | `13.7` yrs / `12.1` yrs | `19.0` yrs / `16.8` yrs | `42.0` yrs / `37.2` yrs |
| **Grade 3** | `0.490` | `2.04×` | `19.6` yrs / `15.5` yrs | `27.1` yrs / `21.5` yrs | `60.0` yrs / `47.6` yrs |
| **Grade 4** | `0.343` | `2.92×` | `28.0` yrs / `20.1` yrs | `38.8` yrs / `27.9` yrs | `85.7` yrs / `61.6` yrs |
| **Grade 5** | `0.240` | `4.16×` | `40.0` yrs / `26.3` yrs | `55.4` yrs / `36.4` yrs | `122.4` yrs / `80.5` yrs |

---

## Configuration (`config/root_affinity_config.json`)

Every gameplay parameter can be customized locally in `mods/Spiritual Root Affinity & Grades/config/root_affinity_config.json` without recompiling the DLL (restart the game after editing):

| Config Key | Default | Description |
|---|---|---|
| `applyToPlayer` / `applyToNpcs` | `true` / `true` | Toggle root scaling independently for Player and NPCs. |
| `scaleCultivationProgress` / `scaleMethodMastery` / `scaleMethodBooks` | `true` | Toggle Qi cultivation speed, Qi technique rank mastery, and elemental method book scaling. |
| `scaleBodyCultivation` / `scaleSpiritCultivation` | `false` / `false` | Keep Body & Spirit paths at vanilla speed (`true` to scale them with roots). |
| `neutralizeVanillaDemandMultiplier` | `true` | Neutralizes vanilla `1.0x–3.0x` multi-root Qi requirement to `demandMultiplierAt5Roots` (`1.0`). |
| `turbidityCoefficient` | `1.28` | Turbidity constant $k_{\text{turb}}$ (`1.28` ≈ `5.2x` birth deceleration for 5-root). |
| `nonMatchingRootWeight` | `1.0` | `1.0` = all possessed roots absorb in parallel; set to `0.0` so single-element techniques only channel matching roots. |
| `minSpeedMultiplier` / `maxSpeedMultiplier` | `0.08` / `25.0` | Final Qi cultivation multiplier floor and ceiling. |
| `affinity` | `min: 5, max: 150, birthBudget: 80–100, birthErrorPct: 0.15, baseline: 100` | Affinity bounds, birth split range, and purity threshold. |
| `grades` | `1–5` (`0.8x` to `3.6x`) | Grade names, multipliers, and birth weights. |
| `minorBreakthrough` | `+1:60, +2:30, +3:10` | Per-track toggles (`applyToQi`, `applyToBody`, `applyToSpirit`) and weighted gain table. |
| `techniqueLayerBonus` | `enabled: true, affinityPerLayer: 2` | Passive affinity per completed elemental Cultivation Technique layer. |
| `essence` | `regen: 3, yield: 2–4, marketPct: 12%, pillMults: [3.0, 3.5, 4.0, 4.5]` | Spirit Field yield, rare market arrival odds/stock, pill toxin toggle, quality pricing, and quality gain ranges. |
| `npcStartingScaling` | `age: 0.40–0.70, error: 0.80–1.15, stageGrowthRate: 1.15` | Starting NPC reverse-scaling parameters and realm baseline years. |

---

## Installation

### For Players (Precompiled Release)
1. Extract the `custom.root_affinity` folder into your game's `mods/` directory so the manifest sits at:
   `mods/Spiritual Root Affinity & Gradesy/mod.json`
2. Verify `mods/Spiritual Root Affinity & Grades/code/custom.root_affinity.dll` is present.
3. Launch **归墟行**, open **Mods (`模组`)**, accept the first-time code-mod confirmation dialog, verify `0` validation errors and the **Contains Code (`含代码`)** badge, enable **Spiritual Root Affinity & Grades**, and restart the game.

### Building From Source (.NET 8 SDK / JetBrains Rider)
1. Open `mods/Spiritual Root Affinity & Grades/src/RootAffinityMod.csproj` in JetBrains Rider (or open a terminal inside `src/`).
2. If your game is not installed at the default `<GameBin>` path in the `.csproj`, pass your game binary folder via:
   ```bash
   dotnet build -p:GameBin="C:\Path\To\data_Xgame_windows_x86_64\"
   ```
3. Confirm `mods/Spiritual Root Affinity & Grades/code/custom.root_affinity.dll` is emitted.
4. *(Before packaging/publishing, delete `src/obj/` per Chapter 70.)*

---

## Save Persistence, Compatibility & Modding API

* **Vanilla Save Safety:** Per Chapter 70 modding rules, this mod **never modifies vanilla save files**. Per-world root data is stored cleanly inside `mods/custom.root_affinity/data/world_<WorldId>.json`.
* **Existing Saves:** Works on both new games and existing saves. Existing NPCs are reverse-scaled once on load; rare Essence Fruits begin rolling into city markets on the next Year Start (Month 1).
* **Re-rolling NPC Roots After Config Edits:** Delete `mods/custom.root_affinity/data/world_<WorldId>.json` to regenerate all character roots under your new config.
* **Load Order:** Load this mod **before** other mods that add custom Alchemy Furnace (`alchemyForge`) kinds to `craft_model.json`.
* **Debug Console Item IDs (`~` key in Creator Mode):**
    * Fruits: `item.custom.root_affinity.essence_fruit_{metal|wood|water|fire|earth}_g{1..5}`
    * Essences: `item.custom.root_affinity.root_essence_{metal|wood|water|fire|earth}_g{1..5}`
* **Public Modding API for Add-On Mods:** Other C# mods may depend on and interact with this mod via `Custom.RootAffinity.RootAffinityApi` (`Evaluate`, `SetRoot`, `AddAffinity`) without bundling this mod's files.

---

## License

Copyright © 2026 **[Dray4102](https://github.com/Dray4102)**.

* **Free to Use & Edit:** You are welcome to play, fork, edit, modify, or build add-on and derivative mods from this repository.
* **Credit Required:** If you publish an edited version, fork, or mod built on this project, you **must** credit **[Dray4102](https://github.com/Dray4102)** and link back to this original repository (`https://github.com/Dray4102/<repo-name>`) in your repository `README` and mod page, keep the original `LICENSE` file, and note what you changed.
* **Non-Commercial:** Do not sell this mod, put it behind a paywall, or re-upload it without credit.
