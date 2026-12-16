-- Second round of changes to the 2026 fun stat lineup.
--   docker compose exec -T postgres psql -U app -d raidstats < scripts/recap_2026_fun_stats_update_2.sql
-- Safe to re-run.

-- Skinny Dipper (Dhuum) and Shard Collector (Matthias): both were one long stretch in a
-- pulsing AoE counted dozens of times. Counted properly, neither has a real winner.
DELETE FROM recap_fun_stats
WHERE from_year = 2026 AND to_year = 2026
  AND ((mechanic_name = 'Dip' AND trigger_id = 19450)
    OR (mechanic_name = 'Refl.Jump Shards' AND trigger_id = 16115));

-- Green with Envy: now counted once per strip (6 vs 1), so drop the "four times" claim
UPDATE recap_fun_stats
SET description = 'Had your boons stripped by Envious Gaze in Temple of Febe more than everyone else combined.',
    updated_at = now()
WHERE mechanic_name = 'EnvGaze.Strip' AND trigger_id = 25989 AND from_year = 2026 AND to_year = 2026;

-- Monkey Diff: MochaBear's 24,005 DPS on Qadim the Peerless CM (next best member: 15,862)
INSERT INTO recap_fun_stats
    (id, mechanic_name, display_title, description, is_positive, display_order, is_enabled,
     from_year, to_year, trigger_id, emoji, manual_winner, manual_value, created_at, updated_at)
VALUES
    (gen_random_uuid(), 'Manual: Peerless DPS', 'Monkey Diff', 'Pumped 24,005 DPS on Qadim the Peerless CM. Nobody else in the guild got within 8,000.',
     true, 20, true, 2026, 2026, NULL, '🐒', 'MochaBear.8301', '24,005 DPS on Qadim the Peerless CM', now(), now())
ON CONFLICT DO NOTHING;
