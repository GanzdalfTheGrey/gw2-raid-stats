-- Changes to the 2026 fun stat lineup after it was first loaded.
--   docker compose exec -T postgres psql -U app -d raidstats < scripts/recap_2026_fun_stats_update_1.sql
-- Safe to re-run.

-- Croc Snack: every time a croc ate you, not only while tanking
UPDATE recap_fun_stats
SET mechanic_name = 'Player Eaten',
    description = 'Eaten by a croc more than anyone. Delicious, apparently.',
    updated_at = now()
WHERE mechanic_name = 'Tank Eaten' AND trigger_id = 27124 AND from_year = 2026 AND to_year = 2026
  AND NOT EXISTS (SELECT 1 FROM recap_fun_stats x
                  WHERE x.mechanic_name = 'Player Eaten' AND x.trigger_id = 27124 AND x.from_year = 2026 AND x.to_year = 2026);

-- Connection Lost: removed
DELETE FROM recap_fun_stats
WHERE mechanic_name = 'DC' AND trigger_id IS NULL AND from_year = 2026 AND to_year = 2026;

-- Shield Hoarder -> Sword in the Stone: "Shield Collect" is a buff tick, not real pickups
UPDATE recap_fun_stats
SET mechanic_name = 'Sword.Cst',
    display_title = 'Sword in the Stone',
    description = 'Swung the conjured greatsword on Conjured Amalgamate more than anyone.',
    emoji = '⚔️',
    updated_at = now()
WHERE mechanic_name = 'Shield.C' AND trigger_id = 43974 AND from_year = 2026 AND to_year = 2026
  AND NOT EXISTS (SELECT 1 FROM recap_fun_stats x
                  WHERE x.mechanic_name = 'Sword.Cst' AND x.trigger_id = 43974 AND x.from_year = 2026 AND x.to_year = 2026);
