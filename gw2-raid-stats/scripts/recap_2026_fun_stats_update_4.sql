-- Fourth round of changes to the 2026 fun stat lineup: even out the awards so everyone gets 3-4.
-- Drops awards whose winner already has plenty (or that just mean "was on a job"), adds three new
-- ones, and fills in Rikka's real portal count (from scripts/count_portals.py).
--   docker compose exec -T postgres psql -U app -d raidstats < scripts/recap_2026_fun_stats_update_4.sql
-- Or paste into pgAdmin. Safe to re-run.

DELETE FROM recap_fun_stats
WHERE from_year = 2026 AND to_year = 2026
  AND ((mechanic_name = 'Mess Fix' AND trigger_id = 19450)        -- Pied Piper
    OR (mechanic_name = 'W.Breath' AND trigger_id = 20934)        -- Dragon's Breath
    OR (mechanic_name = 'Eye' AND trigger_id = 22006)             -- Made Eye Contact
    OR (mechanic_name = 'Sword.Cst' AND trigger_id = 43974));     -- Sword in the Stone

-- Caught in the Cyclone (Lyn), Not Today, Dhuum (Noot Noot), This Is Sparta (Pornfessor)
INSERT INTO recap_fun_stats
    (id, mechanic_name, display_title, description, is_positive, display_order, is_enabled,
     from_year, to_year, trigger_id, emoji, created_at, updated_at)
SELECT gen_random_uuid(), v.mechanic_name, v.display_title, v.description, v.is_positive, v.display_order,
       true, 2026, 2026, v.trigger_id, v.emoji, now(), now()
FROM (VALUES
    ('Y Field', 'Caught in the Cyclone', 'Stood in Twin Largos'' cyclone field more than anyone.',
     false, 27, 21105, '🌊'),
    ('Got up', 'Not Today, Dhuum', 'Got back up on Dhuum more than anyone. Death said no.',
     true, 28, 19450, '💀'),
    ('Kick Bomb', 'This Is Sparta', 'Kicked Sabetha''s bombs away twice as often as anyone else.',
     true, 29, 15375, '🦵')
) AS v(mechanic_name, display_title, description, is_positive, display_order, trigger_id, emoji)
WHERE NOT EXISTS (
    SELECT 1 FROM recap_fun_stats f
    WHERE f.from_year = 2026 AND f.to_year = 2026
      AND f.mechanic_name = v.mechanic_name AND f.trigger_id = v.trigger_id);

-- Resident Rikka: the real count
UPDATE recap_fun_stats
SET manual_value = '2,729 portals', updated_at = now()
WHERE from_year = 2026 AND to_year = 2026 AND mechanic_name = 'Manual: Portals';
