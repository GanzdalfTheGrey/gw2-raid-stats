-- Migration: Fix downed time on logs imported with older Elite Insights versions
--
-- Logs imported before mid-2026 stored player_encounters.down_duration_ms 1000x too big
-- (e.g. 80337000 for 80.3 seconds). A downed time longer than the whole fight can only be
-- one of those, so scale those rows back down. Safe to run more than once: a fixed row is
-- always shorter than its fight.

UPDATE player_encounters pe
SET down_duration_ms = pe.down_duration_ms / 1000
FROM encounters e
WHERE e.id = pe.encounter_id
  AND pe.down_duration_ms > e.duration_ms;
