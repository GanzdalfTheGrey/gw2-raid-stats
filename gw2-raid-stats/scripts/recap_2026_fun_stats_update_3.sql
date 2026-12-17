-- Third round of changes to the 2026 fun stat lineup: drop awards on content we barely ran
-- (Temple of Febe: 3 pulls, Decima: 12) and the HTCM ones (HTCM has its own chapter), and add
-- awards from the wing bosses we ran every week.
--   docker compose exec -T postgres psql -U app -d raidstats < scripts/recap_2026_fun_stats_update_3.sql
-- Safe to re-run.

DELETE FROM recap_fun_stats
WHERE from_year = 2026 AND to_year = 2026
  AND ((mechanic_name = 'EnvGaze.Strip' AND trigger_id = 25989)   -- Green with Envy
    OR (mechanic_name = 'FulAura.H' AND trigger_id = 26774)       -- Aura Farmer
    OR (mechanic_name = 'ChorThun.H' AND trigger_id = 26774)      -- Thunderstruck
    OR (mechanic_name = 'Orb Push' AND trigger_id = 43488)        -- Orb Pusher Supreme
    OR (mechanic_name = 'MagHail.H' AND trigger_id = 43488)       -- Bring an Umbrella
    OR (mechanic_name = 'Goop.H' AND trigger_id = 43488));        -- Goop Gourmet

-- Samarog's Favourite (Steve), Xera Lifeguard (Noot Noot), Colourblind (Pornfessor),
-- Minesweeper (Lyn), Gone With the Wind (Eve), The Chosen One (Mocha)
INSERT INTO recap_fun_stats
    (id, mechanic_name, display_title, description, is_positive, display_order, is_enabled,
     from_year, to_year, trigger_id, emoji, created_at, updated_at)
VALUES
    (gen_random_uuid(), 'S.Fix', 'Samarog''s Favourite', 'Fixated by Samarog more than twice as often as anyone else.',
     false, 21, true, 2026, 2026, 17188, '💘', now(), now()),
    (gen_random_uuid(), 'Res', 'Xera Lifeguard', 'Revived the most people on Xera, nearly twice anyone else.',
     true, 22, true, 2026, 2026, 16246, '🛟', now(), now()),
    (gen_random_uuid(), 'Gr.Fl', 'Colourblind', 'Failed Samarog''s green more than twice as often as anyone else.',
     false, 23, true, 2026, 2026, 17188, '🟢', now(), now()),
    (gen_random_uuid(), 'Mines', 'Minesweeper', 'Stepped on Adina''s mines nearly twice as often as anyone else.',
     false, 24, true, 2026, 2026, 22006, '💣', now(), now()),
    (gen_random_uuid(), 'Tornado', 'Gone With the Wind', 'Caught in Twin Largos'' water tornados more than anyone.',
     false, 25, true, 2026, 2026, 21105, '🌪️', now(), now()),
    (gen_random_uuid(), 'Green.D', 'The Chosen One', 'Chosen by Deimos'' Eye of Janthir more than anyone.',
     true, 26, true, 2026, 2026, 17154, '✨', now(), now())
ON CONFLICT DO NOTHING;

