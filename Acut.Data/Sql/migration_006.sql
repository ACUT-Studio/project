-- Версія 6: розширена алхімія (інгредієнти, зілля бафів, асортимент ринку), здобич ворогів і бойові бафи.

-- 1. Оновлюємо ItemDefinition: додаємо вид Material, ефекти BuffAttack/BuffDefense та прапорець SoldInShop.
CREATE TABLE ItemDefinition_New (
    ItemId       INTEGER PRIMARY KEY,
    Kind         TEXT    NOT NULL CHECK (Kind IN ('Potion', 'Weapon', 'Armor', 'Material')),
    Name         TEXT    NOT NULL UNIQUE,
    Description  TEXT    NOT NULL DEFAULT '',
    Price        INTEGER NOT NULL CHECK (Price >= 0),
    BonusAttack  INTEGER NOT NULL DEFAULT 0 CHECK (BonusAttack >= 0),
    BonusDefense INTEGER NOT NULL DEFAULT 0 CHECK (BonusDefense >= 0),
    PotionEffect TEXT    CHECK (PotionEffect IS NULL OR PotionEffect IN ('Heal', 'BuffAttack', 'BuffDefense')),
    EffectValue  INTEGER NOT NULL DEFAULT 0 CHECK (EffectValue >= 0),
    SoldInShop   INTEGER NOT NULL DEFAULT 1 CHECK (SoldInShop IN (0, 1)),
    CHECK (Kind <> 'Potion' OR PotionEffect IS NOT NULL)
);

INSERT INTO ItemDefinition_New (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, 1
FROM ItemDefinition;

DROP TABLE ItemDefinition;
ALTER TABLE ItemDefinition_New RENAME TO ItemDefinition;

-- 2. Таблиця здобичі, що випадає з ворогів (ідемпотентна).
CREATE TABLE IF NOT EXISTS EnemyLoot (
    EnemyId     INTEGER NOT NULL REFERENCES EnemyDefinition (EnemyId) ON DELETE CASCADE,
    ItemId      INTEGER NOT NULL REFERENCES ItemDefinition (ItemId) ON DELETE CASCADE,
    MinQuantity INTEGER NOT NULL CHECK (MinQuantity >= 1),
    MaxQuantity INTEGER NOT NULL CHECK (MaxQuantity >= MinQuantity),
    DropChance  INTEGER NOT NULL CHECK (DropChance BETWEEN 1 AND 100),
    PRIMARY KEY (EnemyId, ItemId)
);

-- 4. Оновлення каталогу для наявних БД (у новій БД ці дані внесе seed.sql).
UPDATE ItemDefinition
SET Price = 50, SoldInShop = 1
WHERE ItemId = 1;

UPDATE ItemDefinition
SET Name = 'Середнє зілля лікування',
    Description = 'Відновлює 60 здоров''я.',
    Price = 110,
    SoldInShop = 0
WHERE ItemId = 2;

UPDATE ItemDefinition
SET Name = 'Велике зілля лікування',
    Description = 'Відновлює 120 здоров''я.',
    Price = 220,
    SoldInShop = 0
WHERE ItemId = 3;

INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 8,  'Potion',   'Зілля люті',           'Додає +6 до атаки до кінця бою.',                         140, 0, 0, 'BuffAttack',  6, 0 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);
INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 9,  'Potion',   'Зілля кам''яної шкіри','Додає +4 до захисту до кінця бою.',                       140, 0, 0, 'BuffDefense', 4, 0 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);
INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 10, 'Material', 'Лікувальна трава',     'Цілюща трава для приготування зілля лікування.',           15, 0, 0, NULL,          0, 0 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);
INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 11, 'Material', 'Крапля слизу',         'В''язкий алхімічний згусток — основа для настоянок.',      18, 0, 0, NULL,          0, 0 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);
INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 12, 'Material', 'Ікло вовка',           'Гостре ікло хижака, що підсилює бойову лють.',             30, 0, 0, NULL,          0, 0 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);
INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 13, 'Material', 'Залізний уламок',      'Міцний уламок обладунку для зілля кам''яної шкіри.',       30, 0, 0, NULL,          0, 0 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);
INSERT OR IGNORE INTO ItemDefinition (ItemId, Kind, Name, Description, Price, BonusAttack, BonusDefense, PotionEffect, EffectValue, SoldInShop)
SELECT 14, 'Material', 'Вогняний корінь',      'Рідкісний жаркий корінь для сильних еліксирів.',           45, 0, 0, NULL,          0, 0 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 1);

-- Оновлюємо рецепти для наявного каталогу
DELETE FROM RecipeIngredient WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
DELETE FROM Recipe WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);

INSERT INTO Recipe (RecipeId, Name, ResultItemId)
SELECT 1, 'Мале зілля лікування',    1 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
INSERT INTO Recipe (RecipeId, Name, ResultItemId)
SELECT 2, 'Середнє зілля лікування', 2 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
INSERT INTO Recipe (RecipeId, Name, ResultItemId)
SELECT 3, 'Велике зілля лікування',  3 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
INSERT INTO Recipe (RecipeId, Name, ResultItemId)
SELECT 4, 'Зілля люті',              8 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
INSERT INTO Recipe (RecipeId, Name, ResultItemId)
SELECT 5, 'Зілля кам''яної шкіри',   9 WHERE EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);

INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 1, 10, 2 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 1);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 1, 11, 1 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 1);

INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 2,  1, 1 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 2);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 2, 10, 2 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 2);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 2, 11, 1 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 2);

INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 3,  2, 1 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 3);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 3, 14, 2 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 3);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 3, 10, 2 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 3);

INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 4, 12, 2 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 4);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 4, 14, 1 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 4);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 4, 11, 1 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 4);

INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 5, 13, 2 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 5);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 5, 11, 2 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 5);
INSERT INTO RecipeIngredient (RecipeId, ItemId, Quantity)
SELECT 5, 10, 1 WHERE EXISTS (SELECT 1 FROM Recipe WHERE RecipeId = 5);

-- Забезпечуємо наявність Слизу та таблиці здобичі у наявних БД
INSERT OR IGNORE INTO EnemyDefinition (EnemyId, EnemyType, Name, MaxHealth, AttackPower, Defense, RewardGold, RewardExperience, StrategyType)
SELECT 0, 'Goblin', 'Слизь', 20, 4, 0, 12, 10, 'Aggressive'
WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 0, 11, 1, 2, 85 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 0) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 11);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 0, 10, 1, 1, 50 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 0) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 1, 10, 1, 2, 80 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 1, 11, 1, 1, 45 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 11);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 1, 13, 1, 1, 35 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 1) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 2, 12, 1, 2, 85 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 2) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 12);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 2, 10, 1, 2, 60 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 2) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 2, 14, 1, 1, 30 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 2) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 3, 13, 1, 2, 80 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 3) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 3, 14, 1, 2, 65 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 3) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 3, 12, 1, 1, 35 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 3) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 12);

INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 4, 14, 2, 3, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 4) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 14);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 4, 12, 2, 2, 80  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 4) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 12);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 4, 13, 2, 2, 80  WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 4) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 13);
INSERT OR IGNORE INTO EnemyLoot (EnemyId, ItemId, MinQuantity, MaxQuantity, DropChance)
SELECT 4, 10, 2, 3, 100 WHERE EXISTS (SELECT 1 FROM EnemyDefinition WHERE EnemyId = 4) AND EXISTS (SELECT 1 FROM ItemDefinition WHERE ItemId = 10);
