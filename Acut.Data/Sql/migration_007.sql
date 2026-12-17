-- Версія 7: рівні ворогів, 5 нових високорівневих ворогів (рівні 6-10) та 4 нові предмети спорядження (2 мечі, 2 броні).

-- 1. Призначаємо рівні наявним ворогам (1-5).
UPDATE EnemyDefinition SET Level = 1 WHERE EnemyId = 0;
UPDATE EnemyDefinition SET Level = 2 WHERE EnemyId = 1;
UPDATE EnemyDefinition SET Level = 3 WHERE EnemyId = 2;
UPDATE EnemyDefinition SET Level = 4 WHERE EnemyId = 3;
UPDATE EnemyDefinition SET Level = 5 WHERE EnemyId = 4;

-- 2. Додаємо 5 нових сильніших ворогів (рівні 6-10).
INSERT OR IGNORE INTO EnemyDefinition (EnemyId, EnemyType, Name, MaxHealth, AttackPower, Defense, RewardGold, RewardExperience, StrategyType, Level)
SELECT 5, 'Bandit', 'Скелет-воїн',    195, 26, 11,  280,  220, 'Aggressive', 6
WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1);

INSERT OR IGNORE INTO EnemyDefinition (EnemyId, EnemyType, Name, MaxHealth, AttackPower, Defense, RewardGold, RewardExperience, StrategyType, Level)
SELECT 6, 'Bandit', 'Орк-берсерк',    270, 34, 14,  420,  340, 'Aggressive', 7
WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1);

INSERT OR IGNORE INTO EnemyDefinition (EnemyId, EnemyType, Name, MaxHealth, AttackPower, Defense, RewardGold, RewardExperience, StrategyType, Level)
SELECT 7, 'Boss',   'Темний лицар',   360, 40, 20,  650,  500, 'Defensive',  8
WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1);

INSERT OR IGNORE INTO EnemyDefinition (EnemyId, EnemyType, Name, MaxHealth, AttackPower, Defense, RewardGold, RewardExperience, StrategyType, Level)
SELECT 8, 'Boss',   'Кам''яний голем', 480, 48, 26,  950,  720, 'Defensive',  9
WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1);

INSERT OR IGNORE INTO EnemyDefinition (EnemyId, EnemyType, Name, MaxHealth, AttackPower, Defense, RewardGold, RewardExperience, StrategyType, Level)
SELECT 9, 'Boss',   'Володар попелу', 650, 56, 30, 1500, 1100, 'Balanced',  10
WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1);

-- 3. Здобич алхімічних інгредієнтів із нових ворогів.
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 5, 13, 2, 3, 85  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 5) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 5, 14, 1, 2, 70  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 5) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 6, 12, 2, 3, 90  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 6) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 12);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 6, 14, 2, 3, 85  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 6) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 6, 13, 2, 2, 75  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 6) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 7, 13, 3, 4, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 7) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 7, 14, 2, 3, 90  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 7) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 7, 12, 2, 3, 80  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 7) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 12);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 8, 13, 4, 5, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 8) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 8, 14, 3, 4, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 8) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 8, 11, 3, 4, 90  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 8) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 11);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 9, 14, 4, 6, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 9) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 9, 12, 3, 5, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 9) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 12);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 9, 13, 3, 5, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 9) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 9, 10, 4, 6, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 9) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);

-- 4. Два нові сильніші мечі та два нові набори броні у крамниці.
INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 15, 'Weapon', 'Міфриловий меч',       'Легкий ельфійський клинок із міфрилу. Додає 22 до атаки.',       1200, 22,  0, NULL, 0, 1
WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);

INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 16, 'Weapon', 'Обсидіановий клинок',  'Загартований вогнем обсидіановий меч. Додає 36 до атаки.',       3200, 36,  0, NULL, 0, 1
WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);

INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 17, 'Armor',  'Лицарські лати',       'Важка сталева броня королівської варти. Додає 15 до захисту.',   1050,  0, 15, NULL, 0, 1
WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);

INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 18, 'Armor',  'Обсидіанова броня',    'Непробивний обладунок із вулканічного обсидіану. Додає 24 до захисту.', 2900, 0, 24, NULL, 0, 1
WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);
