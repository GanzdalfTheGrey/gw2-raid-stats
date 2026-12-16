-- Migration: Recap fun stats per year, per boss, with an emoji
--
-- from_year / to_year: the recap years a stat appears in (NULL = no limit on that side).
-- trigger_id: only count the mechanic on this boss (NULL = any boss).
-- emoji: shown on the award card (NULL = default trophy / clown).
-- manual_winner / manual_value: hand-picked award for things the logs can't measure.
--
-- Every stat that exists before this migration belongs to the 2024/2025 lineup, so the
-- 2026 recap starts with an empty lineup and the older recaps don't change.

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'recap_fun_stats' AND column_name = 'from_year'
    ) THEN
        ALTER TABLE recap_fun_stats ADD COLUMN from_year INT NULL;
        ALTER TABLE recap_fun_stats ADD COLUMN to_year INT NULL;
        ALTER TABLE recap_fun_stats ADD COLUMN trigger_id INT NULL;
        ALTER TABLE recap_fun_stats ADD COLUMN emoji VARCHAR(16) NULL;

        UPDATE recap_fun_stats SET to_year = 2025;
    END IF;
END $$;

ALTER TABLE recap_fun_stats ADD COLUMN IF NOT EXISTS manual_winner VARCHAR(255) NULL;
ALTER TABLE recap_fun_stats ADD COLUMN IF NOT EXISTS manual_value VARCHAR(100) NULL;

-- The same mechanic can now appear in several lineups or for several bosses
ALTER TABLE recap_fun_stats DROP CONSTRAINT IF EXISTS uq_recap_fun_stats_mechanic;

CREATE UNIQUE INDEX IF NOT EXISTS uq_recap_fun_stats_scope
    ON recap_fun_stats (mechanic_name, from_year, to_year, trigger_id) NULLS NOT DISTINCT;
