# Görsel üretim listesi

Görseller `frontend/public/assets/` altına, aşağıdaki yol ve adlarla konur. Kod değişmez. Dosya gelene kadar arayüz kesikli çerçeveli bir yer tutucu gösterir. Başka bir oyunun adını, ekran görüntüsünü veya görselini üreticiye vermeyin: görseller özgün olmalı.

## 1. Ortak sanat yönü

- **Kamera:** izometrik 3/4 üstten bakış, yaklaşık 35°.
- **Işık:** sol üstten serin akşam ışığı, koyu arduvaz mavisi gölge, pencere ve meşalede sıcak kehribar.
- **Boyama:** elle boyanmış, temiz kenarlı.
- **Palet:** arduvaz, çelik mavisi, lacivert, koyu yeşil, mat kızıl, antik altın. Kahverengi ve sepya tonu yok. Kütük ve tuğla kendi doğal renginde kalır.

Stil ön eki:

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast.
```

Stil son eki:

```text
cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

Aşağıdaki istemler **tamdır**; olduğu gibi kopyalayın. Portreler kendi kamera açısını kullanır.

## Nasıl üretilir

1. Aynı türdekileri aynı sohbette üretin. Önce `village`, `headquarters`, `woodcutter` ve `barracks` ile stili oturtun.
2. Gemini ve FLUX çoğunlukla gerçek şeffaflık vermez. Şeffaf isteyen görsellerin istemi düz beyaz zemin ister. Arka planı sonradan bir silme aracıyla kaldırıp WebP (kalite 90, şeffaflıkla) kaydedin.
3. Geliştirme sunucusunda sayfayı yenilemek yeter. Yayında görseller imaja gömülür; `web` imajını yeniden derleyin.

## Köy sahnesi

Sahne, sur seviyesine göre `bg/village-0..3.webp` arka planlarından birini koyar (0: sur yok, 1: çit, seviye 1-5; 2: kazık sur, 6-12; 3: taş sur, 13-20), üstüne `scene/<bina>.webp` katmanlarını yerleştirir. Dört arka plan aynı köydür ve `docs/art/village_base_0..3.jpeg` dosyalarından gelir. Katmanlar `docs/art/buildings.jpeg` (surlar hariç tüm binalar) ile `village_base_0` farkından kesilir; yerleri `frontend/src/sceneLayout.ts` dosyasındadır. Sur resmi (`buildings/wall.webp`) taş surun güney kapısından kesilir. Görseller değişirse `frontend/scripts/cut-village.py` içindeki çokgenleri güncelleyip `python frontend/scripts/cut-village.py` çalıştırın.

## 2. Dosya tablosu

| No | Dosya | Boyut | Oran | Şeffaf |
|---|---|---|---|---|
| 1 | `/assets/bg/village-0.webp` … `village-3.webp` | 1920×1080 | 16:9 | Hayır |
| 2 | `/assets/buildings/headquarters.webp` | 512×512 | 1:1 | Evet |
| 3 | `/assets/buildings/woodcutter.webp` | 512×512 | 1:1 | Evet |
| 4 | `/assets/buildings/clay-pit.webp` | 512×512 | 1:1 | Evet |
| 5 | `/assets/buildings/iron-mine.webp` | 512×512 | 1:1 | Evet |
| 6 | `/assets/buildings/farm.webp` | 512×512 | 1:1 | Evet |
| 7 | `/assets/buildings/rally-point.webp` | 512×512 | 1:1 | Evet |
| 8 | `/assets/buildings/warehouse.webp` | 512×512 | 1:1 | Evet |
| 9 | `/assets/buildings/barracks.webp` | 512×512 | 1:1 | Evet |
| 10 | `/assets/buildings/stable.webp` | 512×512 | 1:1 | Evet |
| 11 | `/assets/buildings/smithy.webp` | 512×512 | 1:1 | Evet |
| 12 | `/assets/buildings/wall.webp` | 512×512 | 1:1 | Evet |
| 13 | `/assets/buildings/market.webp` | 512×512 | 1:1 | Evet |
| 14 | `/assets/buildings/palace.webp` | 512×512 | 1:1 | Evet |
| 15 | `/assets/buildings/hidden-stash.webp` | 512×512 | 1:1 | Evet |
| 16 | `/assets/resources/wood.webp` | 256×256 | 1:1 | Evet |
| 17 | `/assets/resources/clay.webp` | 256×256 | 1:1 | Evet |
| 18 | `/assets/resources/iron.webp` | 256×256 | 1:1 | Evet |
| 19 | `/assets/resources/storage.webp` | 256×256 | 1:1 | Evet |
| 20 | `/assets/resources/population.webp` | 256×256 | 1:1 | Evet |
| 21 | `/assets/units/spearman.webp` | 384×480 | 4:5 | Evet |
| 22 | `/assets/units/swordsman.webp` | 384×480 | 4:5 | Evet |
| 23 | `/assets/units/axeman.webp` | 384×480 | 4:5 | Evet |
| 24 | `/assets/units/scout.webp` | 384×480 | 4:5 | Evet |
| 25 | `/assets/units/light-cavalry.webp` | 384×480 | 4:5 | Evet |
| 26 | `/assets/units/heavy-cavalry.webp` | 384×480 | 4:5 | Evet |
| 27 | `/assets/units/missionary.webp` | 384×480 | 4:5 | Evet |
| 28 | `/assets/ui/nav-village.webp` | 128×128 | 1:1 | Evet |
| 29 | `/assets/ui/nav-map.webp` | 128×128 | 1:1 | Evet |
| 30 | `/assets/ui/nav-overview.webp` | 128×128 | 1:1 | Evet |
| 31 | `/assets/ui/nav-reports.webp` | 128×128 | 1:1 | Evet |
| 32 | `/assets/ui/nav-messages.webp` | 128×128 | 1:1 | Evet |
| 33 | `/assets/ui/nav-clan.webp` | 128×128 | 1:1 | Evet |
| 34 | `/assets/ui/nav-rankings.webp` | 128×128 | 1:1 | Evet |
| 35 | `/assets/ui/nav-settings.webp` | 128×128 | 1:1 | Evet |
| 36 | `/assets/buildings/workshop.webp` | 512×512 | 1:1 | Evet |
| 37 | `/assets/units/ram.webp` | 384×480 | 4:5 | Evet |
| 38 | `/assets/units/catapult.webp` | 384×480 | 4:5 | Evet |

## 3. İstemler

### 1. `/assets/bg/village.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: an empty medieval village ground seen from above at dusk: a wide open dark green clearing with pale stone paths leading to a central square, a rocky hill in the upper right, pine forest only along the outer edges, no buildings, no people. Wide establishing image, dark and low contrast so that buildings placed on top stand out, horizontal 16:9 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 2. `/assets/buildings/headquarters.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: the town hall, a large stone and dark timber house with a slate blue roof and a crimson banner. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 3. `/assets/buildings/woodcutter.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a woodcutter's hut with a slate roof, stacked logs, a chopping block and an axe. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 4. `/assets/buildings/clay-pit.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a clay pit with reddish earth, a wooden crane and stacked bricks. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 5. `/assets/buildings/iron-mine.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: an iron mine entrance in a grey rocky outcrop, with timber supports and an ore cart. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 6. `/assets/buildings/farm.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a stone farmhouse with a small wheat field and a fence. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 7. `/assets/buildings/rally-point.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: an open muster ground with a tall crimson war banner, a drum and tents. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 8. `/assets/buildings/warehouse.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a large stone warehouse with a slate roof, barrels, sacks and crates at the open doors. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 9. `/assets/buildings/barracks.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: barracks, a long stone hall with weapon racks and a training dummy. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 10. `/assets/buildings/stable.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a stone stable with a fenced paddock and two dark horses. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 11. `/assets/buildings/smithy.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a blacksmith's forge with a glowing furnace, an anvil and a smoking chimney. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 12. `/assets/buildings/wall.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a short section of a sturdy grey stone defensive wall with a watchtower and a gate. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 13. `/assets/buildings/market.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a market with striped canvas stalls in deep blue and crimson, goods and a handcart. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 14. `/assets/buildings/palace.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a small noble palace with pale stone towers, deep blue roofs and golden details. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 15. `/assets/buildings/hidden-stash.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a hidden storage cellar, a camouflaged iron-bound trapdoor in a grassy mound, partly covered by bushes. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 16. `/assets/resources/wood.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: three cut logs tied with rope. Game resource icon, one compact object group, centered, bold silhouette readable at 32 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 17. `/assets/resources/clay.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a small stack of red clay bricks. Game resource icon, one compact object group, centered, bold silhouette readable at 32 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 18. `/assets/resources/iron.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a stack of blue-grey iron ingots. Game resource icon, one compact object group, centered, bold silhouette readable at 32 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 19. `/assets/resources/storage.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a closed steel-bound chest with a gold lock. Game resource icon, one compact object group, centered, bold silhouette readable at 32 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 20. `/assets/resources/population.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: the head and shoulders of a friendly medieval villager with a hood. Game resource icon, one compact object group, centered, bold silhouette readable at 32 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 21. `/assets/units/spearman.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a medieval spearman with a padded jacket, a kettle helmet and a long spear. Character portrait from the chest up, facing three quarters to the right, head in the upper third, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 22. `/assets/units/swordsman.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a medieval swordsman with chain mail, a round shield and a sword. Character portrait from the chest up, facing three quarters to the right, head in the upper third, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 23. `/assets/units/axeman.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a fierce medieval axeman with a dark leather jerkin and a large battle axe. Character portrait from the chest up, facing three quarters to the right, head in the upper third, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 24. `/assets/units/scout.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a medieval scout in a dark green hooded cloak holding a brass spyglass. Character portrait from the chest up, facing three quarters to the right, head in the upper third, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 25. `/assets/units/light-cavalry.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a light cavalry rider with a lance, the horse's head visible beside them. Character portrait from the chest up, facing three quarters to the right, head in the upper third, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 26. `/assets/units/heavy-cavalry.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a heavy cavalry knight in full plate armor with a closed helmet, the armored horse's head visible. Character portrait from the chest up, facing three quarters to the right, head in the upper third, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 27. `/assets/units/missionary.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a medieval missionary in a simple grey robe holding a staff and a book. Character portrait from the chest up, facing three quarters to the right, head in the upper third, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 28. `/assets/ui/nav-village.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a small cottage. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 29. `/assets/ui/nav-map.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a rolled map with a compass rose. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 30. `/assets/ui/nav-overview.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a leather ledger book. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 31. `/assets/ui/nav-reports.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a scroll with a red wax seal. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 32. `/assets/ui/nav-messages.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a sealed letter. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 33. `/assets/ui/nav-clan.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a heraldic shield. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 34. `/assets/ui/nav-rankings.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a golden laurel cup. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 35. `/assets/ui/nav-settings.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a steel cog wheel. Game menu icon, one simple emblem in antique gold and steel, centered, very bold silhouette readable at 28 pixels, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 36. `/assets/buildings/workshop.webp`

```text
Hand-painted medieval strategy game art, isometric 3/4 top-down view at about 35 degrees, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a medieval siege workshop, a large open timber shed with a slate roof, a half-built battering ram and wooden catapult parts, gears, ropes and tools around it. A single building centered on a small round patch of ground, filling about 85% of the frame, crisp silhouette readable at small size, isolated on a plain pure white background, square image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 37. `/assets/units/ram.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a medieval battering ram, a heavy log with an iron-capped head hanging under a wooden roofed frame on wheels. Shown at a three quarter angle from the right, filling the frame, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```

### 38. `/assets/units/catapult.webp`

```text
Hand-painted medieval strategy game art, cool evening light from the upper left, deep slate blue shadows, warm amber light in windows and torches, palette of slate grey, steel blue, deep navy, dark green, muted crimson and antique gold, no brown or sepia color cast. Subject: a medieval wooden catapult with a throwing arm loaded with a round stone, on a sturdy wheeled frame. Shown at a three quarter angle from the right, filling the frame, isolated on a plain pure white background, vertical 4:5 image, cohesive painterly style with clean edges, no text, no letters, no logo, no watermark.
```
